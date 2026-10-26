using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using MKS.DeepWater.Web.Controllers;
using MKS.DeepWater.Web.Models.Domain;
using MKS.DeepWater.Web.Models.ViewModels;
using MKS.DeepWater.Web.Services;

namespace MKS.DeepWater.Web.Tests;

/// <summary>
/// Formularz wpłaty: dodawanie, edycja, miękkie usuwanie i przywracanie.
/// </summary>
public class FeePaymentFormTests
{
    private const int ArchiveYear = 2025;
    private const int OpenYear = 2026;

    // --- Dodawanie ---

    [Fact]
    public async Task Zapisana_wplata_wchodzi_do_rozliczenia_roku()
    {
        using var db = TestDb.Create("anna.admin");
        var member = await PrepareAsync(db);
        var controller = NewController(db);

        var result = await controller.Create(Form(member.Id, OpenYear, 250m), CancellationToken.None);

        Assert.IsType<RedirectToActionResult>(result);

        var row = (await IndexAsync(db, OpenYear)).Rows.Single();
        Assert.Equal(250m, row.PaidAmount);
        Assert.Equal(1, row.PaymentCount);

        await using var check = db.NewContext();
        var payment = await check.FeePayments.SingleAsync();
        Assert.Equal(PaymentSource.Manual, payment.Source);
        Assert.Equal("anna.admin", payment.CreatedBy);
    }

    /// <summary>
    /// Wpłaty na lata wcześniejsze muszą wchodzić - zaległości realnie spływają ratami
    /// przez pół następnego roku.
    /// </summary>
    [Fact]
    public async Task Wplata_na_rok_wczesniejszy_przechodzi()
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db);
        var controller = NewController(db);

        var result = await controller.Create(Form(member.Id, ArchiveYear, 150m),
            CancellationToken.None);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(150m, (await IndexAsync(db, ArchiveYear)).Rows.Single().PaidAmount);
    }

    /// <summary>
    /// Rok bez wymiaru ma dać czytelny błąd walidacji, a nie wyjątek z klucza obcego.
    /// </summary>
    [Fact]
    public async Task Wplata_na_rok_bez_wymiaru_daje_blad_walidacji_a_nie_wyjatek()
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db);
        var controller = NewController(db);

        var result = await controller.Create(Form(member.Id, 2024, 180m), CancellationToken.None);

        Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);
        Assert.Contains(nameof(FeePaymentFormViewModel.FeeYear), controller.ModelState.Keys);
        Assert.Empty(await db.NewContext().FeePayments.ToListAsync());
    }

    [Fact]
    public async Task Data_wplaty_z_przyszlosci_jest_odrzucana()
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db);
        var controller = NewController(db);

        var form = Form(member.Id, OpenYear, 180m);
        form.PaymentDate = DateOnly.FromDateTime(DateTime.Today).AddDays(1);

        var result = await controller.Create(form, CancellationToken.None);

        Assert.IsType<ViewResult>(result);
        Assert.Contains(nameof(FeePaymentFormViewModel.PaymentDate), controller.ModelState.Keys);
        Assert.Empty(await db.NewContext().FeePayments.ToListAsync());
    }

    [Fact]
    public async Task Wejscie_na_formularz_dla_roku_bez_wymiaru_wraca_na_liste()
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db);
        var controller = NewController(db);

        var result = await controller.Create(member.Id, year: 2024, ct: CancellationToken.None);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(FeesController.Index), redirect.ActionName);
        Assert.NotNull(controller.TempData["Error"]);
    }

    /// <summary>
    /// Formularz dostaje kontekst z bazy, nie z tego, co przyszło od klienta.
    /// </summary>
    [Fact]
    public async Task Formularz_pokazuje_wymiar_roku_i_dotychczasowe_wplaty()
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db);
        db.Context.FeePayments.Add(TestData.Payment(member.Id, OpenYear, 100m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var controller = NewController(db);
        var result = await controller.Create(member.Id, OpenYear, CancellationToken.None);

        var form = Assert.IsType<FeePaymentFormViewModel>(Assert.IsType<ViewResult>(result).Model);

        Assert.Equal(180m, form.BaseFeeAmount);
        Assert.Equal(2m, form.PersonCount);
        Assert.Equal(360m, form.TargetAmount);
        Assert.Equal(100m, form.AlreadyPaid);
        Assert.Equal(260m, form.OutstandingBefore);
        Assert.Equal(new[] { OpenYear, ArchiveYear }, form.AvailableYears);
    }

    // --- Walidacja atrybutami (model binding w teście jednostkowym jej nie uruchamia) ---

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Kwota_nie_wieksza_od_zera_jest_odrzucana(decimal amount)
    {
        var form = Form(memberId: 1, OpenYear, amount);

        Assert.Contains(Validate(form),
            e => e.MemberNames.Contains(nameof(FeePaymentFormViewModel.Amount)));
    }

    [Fact]
    public void Ujemna_deklaracja_liczby_osob_jest_odrzucana()
    {
        var form = Form(memberId: 1, OpenYear, 180m);
        form.DeclaredPersonCount = -1m;

        Assert.Contains(Validate(form),
            e => e.MemberNames.Contains(nameof(FeePaymentFormViewModel.DeclaredPersonCount)));
    }

    [Fact]
    public void Poprawny_formularz_przechodzi_walidacje()
    {
        Assert.Empty(Validate(Form(memberId: 1, OpenYear, 180m)));
    }

    // --- Edycja ---

    [Fact]
    public async Task Edycja_zmienia_kwote_i_date()
    {
        using var db = TestDb.Create("anna.admin");
        var member = await PrepareAsync(db);
        db.Context.FeePayments.Add(TestData.Payment(member.Id, OpenYear, 100m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var id = (await db.NewContext().FeePayments.SingleAsync()).Id;
        var controller = NewController(db);

        var form = Form(member.Id, OpenYear, 175m);
        form.Id = id;
        form.PaymentDate = new DateOnly(OpenYear, 4, 1);

        var result = await controller.Edit(id, form, CancellationToken.None);

        Assert.IsType<RedirectToActionResult>(result);

        await using var check = db.NewContext();
        var payment = await check.FeePayments.SingleAsync();
        Assert.Equal(175m, payment.Amount);
        Assert.Equal(new DateOnly(OpenYear, 4, 1), payment.PaymentDate);
        Assert.Equal("anna.admin", payment.UpdatedBy);
    }

    [Fact]
    public async Task Edycja_na_rok_bez_wymiaru_jest_odrzucana()
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db);
        db.Context.FeePayments.Add(TestData.Payment(member.Id, OpenYear, 100m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var id = (await db.NewContext().FeePayments.SingleAsync()).Id;
        var controller = NewController(db);

        var form = Form(member.Id, 2024, 100m);
        form.Id = id;

        var result = await controller.Edit(id, form, CancellationToken.None);

        Assert.IsType<ViewResult>(result);
        Assert.Equal(OpenYear, (await db.NewContext().FeePayments.SingleAsync()).FeeYear);
    }

    [Fact]
    public async Task Edycja_nieistniejacej_wplaty_to_NotFound()
    {
        using var db = TestDb.Create();
        await PrepareAsync(db);
        var controller = NewController(db);

        Assert.IsType<NotFoundResult>(await controller.Edit(999, CancellationToken.None));
    }

    [Fact]
    public async Task Niezgodne_id_w_adresie_i_formularzu_to_BadRequest()
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db);
        var controller = NewController(db);

        var form = Form(member.Id, OpenYear, 100m);
        form.Id = 7;

        Assert.IsType<BadRequestResult>(await controller.Edit(8, form, CancellationToken.None));
    }

    // --- Usuwanie i przywracanie ---

    [Fact]
    public async Task Usunieta_wplata_wypada_z_sumy_ale_zostaje_w_bazie()
    {
        using var db = TestDb.Create("anna.admin");
        var member = await PrepareAsync(db);
        db.Context.FeePayments.Add(TestData.Payment(member.Id, OpenYear, 100m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var id = (await db.NewContext().FeePayments.SingleAsync()).Id;
        var controller = NewController(db);

        Assert.IsType<RedirectToActionResult>(await controller.Delete(id, CancellationToken.None));

        Assert.Equal(0m, (await IndexAsync(db, OpenYear)).Rows.Single().PaidAmount);
        Assert.Equal(1, db.QuerySingleNumber(@"SELECT COUNT(*) FROM ""FeePayments"";"));

        await using var check = db.NewContext();
        var payment = await check.FeePayments.IgnoreQueryFilters().SingleAsync();
        Assert.Equal("anna.admin", payment.DeletedBy);
    }

    [Fact]
    public async Task Przywrocona_wplata_wraca_do_sumy()
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db);
        db.Context.FeePayments.Add(TestData.Payment(member.Id, OpenYear, 100m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var id = (await db.NewContext().FeePayments.SingleAsync()).Id;
        var controller = NewController(db);

        await controller.Delete(id, CancellationToken.None);
        Assert.IsType<RedirectToActionResult>(await controller.Restore(id, CancellationToken.None));

        Assert.Equal(100m, (await IndexAsync(db, OpenYear)).Rows.Single().PaidAmount);
    }

    [Fact]
    public async Task Przywracanie_nieusunietej_wplaty_to_NotFound()
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db);
        db.Context.FeePayments.Add(TestData.Payment(member.Id, OpenYear, 100m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var id = (await db.NewContext().FeePayments.SingleAsync()).Id;
        var controller = NewController(db);

        Assert.IsType<NotFoundResult>(await controller.Restore(id, CancellationToken.None));
    }

    /// <summary>
    /// Tryb „pokaż usunięte" odsłania usunięte wpłaty, ale do sumy ich nie wlicza -
    /// inaczej saldo po skasowaniu wpłaty nadal pokazywałoby ją jako zapłaconą.
    /// </summary>
    [Fact]
    public async Task Tryb_pokaz_usuniete_odslania_wplate_ale_nie_wlicza_jej_do_sumy()
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db);
        db.Context.FeePayments.AddRange(
            TestData.Payment(member.Id, OpenYear, 100m, month: 2),
            TestData.Payment(member.Id, OpenYear, 60m, month: 5));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var usuwana = await db.NewContext().FeePayments
            .OrderBy(p => p.PaymentDate).FirstAsync();
        await NewController(db).Delete(usuwana.Id, CancellationToken.None);

        var bez = (await IndexAsync(db, OpenYear)).Rows.Single();
        var z = (await IndexAsync(db, OpenYear, showDeleted: true)).Rows.Single();

        Assert.Single(bez.Payments);
        Assert.Equal(2, z.Payments.Count);
        Assert.Equal(60m, bez.PaidAmount);
        Assert.Equal(60m, z.PaidAmount);
        Assert.Equal(1, z.PaymentCount);
        Assert.Contains(z.Payments, p => p.IsDeleted);
    }

    /// <summary>
    /// Tryb „pokaż usunięte" dotyczy wpłat, nie członków - usunięty członek ma zostać
    /// poza rozliczeniem.
    /// </summary>
    [Fact]
    public async Task Tryb_pokaz_usuniete_nie_odslania_usunietych_czlonkow()
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db);

        var tracked = await db.Context.Members.SingleAsync(m => m.Id == member.Id);
        tracked.DeletedAt = DateTimeOffset.UtcNow;
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var model = await IndexAsync(db, OpenYear, showDeleted: true);

        Assert.Empty(model.Rows);
    }

    // --- Pomocnicze ---

    private static async Task<Member> PrepareAsync(TestDb db)
    {
        db.Context.FeeRates.AddRange(
            TestData.Rate(ArchiveYear, 150m),
            TestData.Rate(OpenYear, 180m));

        var member = TestData.Member("001", personCount: 2m);
        db.Context.Members.Add(member);
        await db.Context.SaveChangesAsync(CancellationToken.None);

        db.Context.MemberFeeYears.AddRange(
            TestData.FeeYear(member.Id, ArchiveYear, 1m, baseFee: 150m),
            TestData.FeeYear(member.Id, OpenYear, 2m, baseFee: 180m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        return member;
    }

    private static FeePaymentFormViewModel Form(int memberId, int year, decimal amount) => new()
    {
        MemberId = memberId,
        FeeYear = year,
        Amount = amount,
        PaymentDate = new DateOnly(year, 3, 10),
        Method = PaymentMethod.Transfer,
        DocumentNumber = $"WB/1/{year}"
    };

    private static List<ValidationResult> Validate(FeePaymentFormViewModel form)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(form, new ValidationContext(form), results,
            validateAllProperties: true);
        return results;
    }

    private static async Task<FeeYearListViewModel> IndexAsync(TestDb db, int year,
        bool showDeleted = false)
    {
        await using var context = db.NewContext();
        var controller = new FeesController(context, new MembershipFeeService(context));

        var result = await controller.Index(year, onlyOutstanding: false, showDeleted: showDeleted,
            ct: CancellationToken.None);

        return Assert.IsType<FeeYearListViewModel>(Assert.IsType<ViewResult>(result).Model);
    }

    private static FeesController NewController(TestDb db)
    {
        var controller = new FeesController(db.Context, new MembershipFeeService(db.Context))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        controller.TempData = new TempDataDictionary(controller.HttpContext,
            new FakeTempDataProvider());

        return controller;
    }
}
