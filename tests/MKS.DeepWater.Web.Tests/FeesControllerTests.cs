using System.Reflection;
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
/// Ekran rozliczenia składek: filtr lat, płaska lista członków, wyróżnienie zalegających
/// i rozwijane szczegóły wpłat.
/// </summary>
public class FeesControllerTests
{
    private const int ArchiveYear = 2025;
    private const int OpenYear = 2026;

    // --- Filtr lat i rok domyślny ---

    /// <summary>
    /// Domyślnie otwarty rok składkowy, nie rok z kalendarza. 1 stycznia rok kalendarzowy
    /// wskazywałby rok bez stawki i bez wpłat, a ekran otwierałby się pusty.
    /// </summary>
    [Fact]
    public async Task Domyslnie_pokazuje_otwarty_rok_skladkowy()
    {
        using var db = TestDb.Create();
        await PrepareAsync(db);

        var model = await IndexAsync(db, year: null);

        Assert.Equal(OpenYear, model.Year);
    }

    [Fact]
    public async Task Wybrany_rok_ma_pierwszenstwo_przed_domyslnym()
    {
        using var db = TestDb.Create();
        await PrepareAsync(db);

        var model = await IndexAsync(db, year: ArchiveYear);

        Assert.Equal(ArchiveYear, model.Year);
    }

    [Fact]
    public async Task Filtr_pokazuje_wszystkie_lata_z_danymi_malejaco()
    {
        using var db = TestDb.Create();
        await PrepareAsync(db);

        var model = await IndexAsync(db, year: null);

        Assert.Equal(new[] { OpenYear, ArchiveYear }, model.AvailableYears);
    }

    /// <summary>
    /// Lata liczą się z wymiarów, nie z wpłat. Rok dopiero otwarty, w którym nikt jeszcze
    /// nie zapłacił, przy liczeniu z wpłat zniknąłby z filtra - a to jest rok, który
    /// w styczniu interesuje najbardziej.
    /// </summary>
    [Fact]
    public async Task Rok_bez_ani_jednej_wplaty_jest_w_filtrze()
    {
        using var db = TestDb.Create();
        db.Context.FeeRates.Add(TestData.Rate(OpenYear));
        var member = TestData.Member("001", personCount: 2m);
        db.Context.Members.Add(member);
        await db.Context.SaveChangesAsync(CancellationToken.None);
        db.Context.MemberFeeYears.Add(TestData.FeeYear(member.Id, OpenYear, 2m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var model = await IndexAsync(db, year: null);

        Assert.Contains(OpenYear, model.AvailableYears);
        Assert.Empty(await db.NewContext().FeePayments.ToListAsync());
    }

    // --- Kolumny ---

    [Fact]
    public async Task Kwota_lacznie_to_stawka_razy_liczba_osob()
    {
        using var db = TestDb.Create();
        await PrepareAsync(db);

        var model = await IndexAsync(db, OpenYear);
        var marek = model.Rows.Single(r => r.LastName == "Testowy 002");

        Assert.Equal(180m, marek.BaseFeeAmount);
        Assert.Equal(4.5m, marek.PersonCount);
        Assert.Equal(810m, marek.TargetAmount);
    }

    [Fact]
    public async Task Kwota_aktualna_sumuje_wplaty_a_pozostalo_to_roznica()
    {
        using var db = TestDb.Create();
        await PrepareAsync(db);

        var model = await IndexAsync(db, OpenYear);
        var anna = model.Rows.Single(r => r.LastName == "Testowy 001");

        // 2 osoby x 180 = 360; wpłacone 180 + 90 = 270.
        Assert.Equal(360m, anna.TargetAmount);
        Assert.Equal(270m, anna.PaidAmount);
        Assert.Equal(90m, anna.Outstanding);
    }

    /// <summary>
    /// Rok archiwalny ma pokazywać stawkę i liczbę osób z wymiaru, nie dzisiejsze.
    /// Sięgnięcie po słownik stawek dałoby bieżącą stawkę przy zeszłorocznym rozliczeniu -
    /// cicho i bez błędu.
    /// </summary>
    [Fact]
    public async Task Rok_archiwalny_pokazuje_stawke_i_liczbe_osob_z_wymiaru()
    {
        using var db = TestDb.Create();
        await PrepareAsync(db);

        var model = await IndexAsync(db, ArchiveYear);
        var anna = model.Rows.Single(r => r.LastName == "Testowy 001");

        Assert.Equal(150m, anna.BaseFeeAmount);   // stawka 2025, inna niż 2026
        Assert.Equal(1m, anna.PersonCount);       // mniejsze gospodarstwo niż dziś
        Assert.Equal(150m, anna.TargetAmount);
    }

    // --- Wyróżnienie zalegających ---

    /// <summary>
    /// Sedno wymagania: członek bez ani jednej wpłaty ma być widoczny i rzucać się w oczy.
    /// </summary>
    [Fact]
    public async Task Czlonek_bez_wplat_jest_na_liscie_i_wyrozniony()
    {
        using var db = TestDb.Create();
        await PrepareAsync(db);

        var model = await IndexAsync(db, OpenYear);
        var marek = model.Rows.Single(r => r.LastName == "Testowy 002");

        Assert.True(marek.HasNoPayments);
        Assert.Equal("Brak wpłat", marek.StateLabel);
        Assert.Equal("table-danger", marek.RowCss);
        Assert.Equal(810m, marek.Outstanding);
        Assert.Equal(1, model.NothingPaidCount);
    }

    /// <summary>
    /// „Nic nie wpłacił" i „nie dopłacił" to dwa różne stany i mają wyglądać inaczej -
    /// w obu robi się co innego.
    /// </summary>
    [Fact]
    public async Task Niedoplata_jest_wyrozniona_inaczej_niz_brak_wplat()
    {
        using var db = TestDb.Create();
        await PrepareAsync(db);

        var model = await IndexAsync(db, OpenYear);
        var anna = model.Rows.Single(r => r.LastName == "Testowy 001");

        Assert.False(anna.HasNoPayments);
        Assert.True(anna.IsUnderpaid);
        Assert.Equal("Niedopłata", anna.StateLabel);
        Assert.Equal("table-warning", anna.RowCss);
    }

    [Fact]
    public async Task Oplacone_w_calosci_nie_jest_zalegloscia()
    {
        using var db = TestDb.Create();
        var member = await SingleMemberAsync(db, personCount: 1m, rate: 180m);
        db.Context.FeePayments.Add(TestData.Payment(member.Id, OpenYear, 180m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var row = (await IndexAsync(db, OpenYear)).Rows.Single();

        Assert.True(row.IsSettled);
        Assert.False(row.IsOutstanding);
        Assert.Equal("Opłacone", row.StateLabel);
        Assert.Equal(string.Empty, row.RowCss);
    }

    [Fact]
    public async Task Nadplata_nie_jest_zalegloscia()
    {
        using var db = TestDb.Create();
        var member = await SingleMemberAsync(db, personCount: 1m, rate: 180m);
        db.Context.FeePayments.Add(TestData.Payment(member.Id, OpenYear, 200m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var row = (await IndexAsync(db, OpenYear)).Rows.Single();

        Assert.True(row.IsOverpaid);
        Assert.False(row.IsOutstanding);
        Assert.Equal(-20m, row.Outstanding);
        Assert.Equal("Nadpłata", row.StateLabel);
    }

    // --- Rozwijane szczegóły ---

    [Fact]
    public async Task Szczegoly_pokazuja_kazda_wplate_z_data_i_kwota_po_kolei()
    {
        using var db = TestDb.Create();
        await PrepareAsync(db);

        var anna = (await IndexAsync(db, OpenYear)).Rows.Single(r => r.LastName == "Testowy 001");

        Assert.Equal(2, anna.PaymentCount);
        Assert.Equal(new DateOnly(OpenYear, 2, 15), anna.Payments[0].PaymentDate);
        Assert.Equal(180m, anna.Payments[0].Amount);
        Assert.Equal(new DateOnly(OpenYear, 6, 15), anna.Payments[1].PaymentDate);
        Assert.Equal(90m, anna.Payments[1].Amount);
    }

    [Fact]
    public async Task Czlonek_bez_wplat_ma_pusta_liste_szczegolow()
    {
        using var db = TestDb.Create();
        await PrepareAsync(db);

        var marek = (await IndexAsync(db, OpenYear)).Rows.Single(r => r.LastName == "Testowy 002");

        Assert.Empty(marek.Payments);
    }

    [Fact]
    public async Task Usunieta_wplata_nie_wchodzi_ani_do_sumy_ani_do_szczegolow()
    {
        using var db = TestDb.Create();
        await PrepareAsync(db);

        var usuwana = await db.Context.FeePayments
            .OrderBy(p => p.PaymentDate)
            .FirstAsync(p => p.FeeYear == OpenYear);
        usuwana.DeletedAt = DateTimeOffset.UtcNow;
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var anna = (await IndexAsync(db, OpenYear)).Rows.Single(r => r.LastName == "Testowy 001");

        Assert.Equal(1, anna.PaymentCount);
        Assert.Equal(90m, anna.PaidAmount);
        Assert.Equal(270m, anna.Outstanding);
    }

    // --- Filtr zalegających i podsumowanie ---

    /// <summary>
    /// Sumy mają zostać sumami całego roku - inaczej zaznaczenie filtra zmieniałoby je
    /// i nie dałoby się ich czytać.
    /// </summary>
    [Fact]
    public async Task Filtr_tylko_zalegajacy_zaweza_liste_ale_nie_sumy()
    {
        using var db = TestDb.Create();
        await PrepareAsync(db);

        // Trzeci członek, który zapłacił całość - ma wypaść z przefiltrowanej listy.
        var zaplacil = TestData.Member("003", personCount: 1m);
        db.Context.Members.Add(zaplacil);
        await db.Context.SaveChangesAsync(CancellationToken.None);
        db.Context.MemberFeeYears.Add(TestData.FeeYear(zaplacil.Id, OpenYear, 1m));
        await db.Context.SaveChangesAsync(CancellationToken.None);
        db.Context.FeePayments.Add(TestData.Payment(zaplacil.Id, OpenYear, 180m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var wszyscy = await IndexAsync(db, OpenYear);
        var zalegajacy = await IndexAsync(db, OpenYear, onlyOutstanding: true);

        Assert.Equal(3, wszyscy.Rows.Count);
        Assert.Equal(2, zalegajacy.Rows.Count);
        Assert.DoesNotContain(zalegajacy.Rows, r => r.LastName == "Testowy 003");

        // 360 + 810 + 180
        Assert.Equal(1350m, zalegajacy.TotalTarget);
        Assert.Equal(1350m, wszyscy.TotalTarget);
        Assert.Equal(3, zalegajacy.MemberCount);
    }

    [Fact]
    public async Task Podsumowanie_liczy_cele_wplaty_i_zaleglosc()
    {
        using var db = TestDb.Create();
        await PrepareAsync(db);

        var model = await IndexAsync(db, OpenYear);

        Assert.Equal(1170m, model.TotalTarget);      // 360 + 810
        Assert.Equal(270m, model.TotalPaid);
        Assert.Equal(900m, model.TotalOutstanding);
        Assert.Equal(2, model.OutstandingCount);
    }

    // --- Członkowie bez wymiaru ---

    [Fact]
    public async Task Czlonek_dopisany_po_otwarciu_roku_jest_policzony_w_ostrzezeniu()
    {
        using var db = TestDb.Create();
        await PrepareAsync(db);

        db.Context.Members.Add(TestData.Member("009", personCount: 3m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var model = await IndexAsync(db, OpenYear);

        Assert.Equal(1, model.MissingDimensionCount);
        Assert.DoesNotContain(model.Rows, r => r.LastName == "Testowy 009");
        Assert.True(model.CanOpenYear);
    }

    [Fact]
    public async Task Otwarcie_roku_z_ekranu_zaklada_brakujace_wymiary()
    {
        using var db = TestDb.Create();
        await PrepareAsync(db);
        db.Context.Members.Add(TestData.Member("009", personCount: 3m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var controller = NewController(db);
        var result = await controller.OpenYear(OpenYear, onlyOutstanding: false,
            ct: CancellationToken.None);

        Assert.IsType<RedirectToActionResult>(result);

        var model = await IndexAsync(db, OpenYear);
        Assert.Equal(0, model.MissingDimensionCount);
        var nowy = model.Rows.Single(r => r.LastName == "Testowy 009");
        Assert.Equal(540m, nowy.TargetAmount);   // 3 osoby x 180
        Assert.True(nowy.HasNoPayments);
    }

    [Fact]
    public async Task Rok_bez_uchwalonej_stawki_nie_daje_sie_otworzyc()
    {
        using var db = TestDb.Create();
        await PrepareAsync(db);

        var model = await IndexAsync(db, year: 2024);

        Assert.False(model.CanOpenYear);
        Assert.True(model.IsEmpty);
    }

    // --- Standardy kodu ---

    [Fact]
    public async Task Index_przerywa_sie_na_anulowanym_tokenie()
    {
        using var db = TestDb.Create();
        var controller = NewController(db);
        var source = new CancellationTokenSource();
        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => controller.Index(year: null, onlyOutstanding: false, showDeleted: false,
                ct: source.Token));
    }

    [Fact]
    public void Kazda_akcja_async_ma_parametr_CancellationToken()
    {
        var bezTokenu = Akcje()
            .Where(m => typeof(Task).IsAssignableFrom(m.ReturnType))
            .Where(m => m.GetParameters().All(p => p.ParameterType != typeof(CancellationToken)))
            .Select(m => m.Name)
            .ToList();

        Assert.Empty(bezTokenu);
    }

    /// <summary>
    /// Straż na przyszłość: akcja POST bez ochrony przed CSRF ma zapalić test,
    /// a nie przejść niezauważona w przeglądzie.
    /// </summary>
    [Fact]
    public void Kazda_akcja_POST_ma_ValidateAntiForgeryToken()
    {
        var bezOchrony = Akcje()
            .Where(m => m.GetCustomAttributes<HttpPostAttribute>().Any())
            .Where(m => !m.GetCustomAttributes<ValidateAntiForgeryTokenAttribute>().Any())
            .Select(m => m.Name)
            .ToList();

        Assert.Empty(bezOchrony);
    }

    private static IEnumerable<MethodInfo> Akcje() =>
        typeof(FeesController).GetMethods(
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

    // --- Pomocnicze ---

    /// <summary>
    /// Dwa lata i dwaj członkowie:
    /// 2025 stawka 150 (Anna za 1 osobę), 2026 stawka 180 (Anna za 2 osoby, Marek za 4,5).
    /// Anna wpłaciła w 2026 dwie raty: 180 i 90. Marek nic.
    /// </summary>
    private static async Task PrepareAsync(TestDb db)
    {
        db.Context.FeeRates.AddRange(
            TestData.Rate(ArchiveYear, 150m),
            TestData.Rate(OpenYear, 180m));

        var anna = TestData.Member("001", personCount: 2m);
        var marek = TestData.Member("002", personCount: 4.5m);
        db.Context.Members.AddRange(anna, marek);
        await db.Context.SaveChangesAsync(CancellationToken.None);

        db.Context.MemberFeeYears.AddRange(
            TestData.FeeYear(anna.Id, ArchiveYear, 1m, baseFee: 150m),
            TestData.FeeYear(anna.Id, OpenYear, 2m, baseFee: 180m),
            TestData.FeeYear(marek.Id, OpenYear, 4.5m, baseFee: 180m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        db.Context.FeePayments.AddRange(
            TestData.Payment(anna.Id, OpenYear, 180m, month: 2),
            TestData.Payment(anna.Id, OpenYear, 90m, month: 6));
        await db.Context.SaveChangesAsync(CancellationToken.None);
    }

    private static async Task<Member> SingleMemberAsync(TestDb db, decimal personCount, decimal rate)
    {
        db.Context.FeeRates.Add(TestData.Rate(OpenYear, rate));
        var member = TestData.Member("001", personCount);
        db.Context.Members.Add(member);
        await db.Context.SaveChangesAsync(CancellationToken.None);

        db.Context.MemberFeeYears.Add(TestData.FeeYear(member.Id, OpenYear, personCount, rate));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        return member;
    }

    private static async Task<FeeYearListViewModel> IndexAsync(TestDb db, int? year,
        bool onlyOutstanding = false, bool showDeleted = false)
    {
        await using var context = db.NewContext();
        var controller = new FeesController(context, new MembershipFeeService(context));

        var result = await controller.Index(year, onlyOutstanding, showDeleted,
            CancellationToken.None);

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
