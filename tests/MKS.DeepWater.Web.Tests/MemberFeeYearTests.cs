using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MKS.DeepWater.Web.Controllers;
using MKS.DeepWater.Web.Data;
using MKS.DeepWater.Web.Models.Domain;
using MKS.DeepWater.Web.Models.ViewModels;
using MKS.DeepWater.Web.Services;

namespace MKS.DeepWater.Web.Tests;

/// <summary>
/// Wymiar składki na członka i rok: skąd bierze liczbę osób, kiedy wolno ją zmienić
/// i dlaczego lata archiwalne mają zostać nietknięte.
/// </summary>
public class MemberFeeYearTests
{
    private const int ArchiveYear = 2025;
    private const int OpenYear = 2026;

    [Theory]
    [InlineData(1, 180, 180)]
    [InlineData(5, 180, 900)]
    [InlineData(2.5, 180, 450)]      // Gospodarstwo rozliczane za pół osoby - realny przypadek.
    [InlineData(0, 180, 0)]
    public void Kwota_docelowa_to_stawka_razy_liczba_osob(decimal persons, decimal rate,
        decimal expected)
    {
        var dimension = TestData.FeeYear(memberId: 1, OpenYear, persons, rate);

        Assert.Equal(expected, dimension.TargetAmount);
    }

    [Fact]
    public void Liczba_osob_ujemna_jest_odrzucana_przez_walidacje()
    {
        var form = Form(personCount: -1m);

        var errors = Validate(form);

        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(form.PersonCount)));
    }

    [Fact]
    public void Liczba_osob_zero_przechodzi_walidacje()
    {
        var errors = Validate(Form(personCount: 0m));

        Assert.DoesNotContain(errors,
            e => e.MemberNames.Contains(nameof(MemberFormViewModel.PersonCount)));
    }

    /// <summary>
    /// Walidacja formularza nie dowodzi niczego o bazie. Import i skrypty naprawcze nie
    /// przechodzą przez model, więc "nigdy mniej niż zero" musi stać w samej tabeli.
    /// </summary>
    [Fact]
    public void Liczba_osob_ujemna_jest_odrzucana_przez_baze()
    {
        using var db = TestDb.Create();

        var blad = Assert.Throws<SqliteException>(() => db.Execute(
            @"INSERT INTO ""Members""
                (""MembershipNumber"", ""FirstName"", ""LastName"", ""Status"",
                 ""PersonCount"", ""CreatedAt"")
              VALUES ('900', 'Jan', 'Testowy', 0, -1, '2026-01-01 00:00:00.0000000+00:00');"));

        Assert.Equal(19, blad.SqliteErrorCode);
        Assert.Contains("CK_Members_PersonCount", blad.Message);
    }

    [Fact]
    public void Liczba_osob_ujemna_w_wymiarze_jest_odrzucana_przez_baze()
    {
        using var db = TestDb.Create();
        db.Context.Members.Add(TestData.Member("001"));
        db.Context.SaveChanges();

        var blad = Assert.Throws<SqliteException>(() => db.Execute(
            @"INSERT INTO ""MemberFeeYears""
                (""MemberId"", ""Year"", ""PersonCount"", ""BaseFeeAmount"", ""CreatedAt"")
              VALUES (1, 2026, -2, 180, '2026-01-01 00:00:00.0000000+00:00');"));

        Assert.Equal(19, blad.SqliteErrorCode);
        Assert.Contains("CK_MemberFeeYears_PersonCount", blad.Message);
    }

    /// <summary>
    /// Sedno zadania: zmiana liczby osób na karcie członka przelicza wyłącznie rok otwarty.
    /// Rok archiwalny musi zostać dokładnie taki, jaki był - inaczej rozliczenie sprzed roku
    /// pokazywałoby zaległość, której nigdy nie było.
    /// </summary>
    [Fact]
    public async Task Zmiana_liczby_osob_aktualizuje_tylko_otwarty_rok()
    {
        using var db = TestDb.Create();
        var member = await PrepareTwoYearsAsync(db, personCount: 4m);
        var fees = new MembershipFeeService(db.Context);

        member.PersonCount = 5m;
        var sync = await fees.SyncOpenYearPersonCountAsync(member, CancellationToken.None);
        await db.Context.SaveChangesAsync(CancellationToken.None);

        Assert.NotNull(sync);
        Assert.Equal(OpenYear, sync!.Year);
        Assert.Equal(4m, sync.PersonCountBefore);
        Assert.Equal(5m, sync.PersonCountAfter);
        Assert.Equal(720m, sync.TargetBefore);
        Assert.Equal(900m, sync.TargetAfter);

        // Drugim kontekstem - sprawdzamy, co faktycznie leży w bazie.
        await using var check = db.NewContext();
        var archive = await check.MemberFeeYears.SingleAsync(y => y.Year == ArchiveYear);
        var open = await check.MemberFeeYears.SingleAsync(y => y.Year == OpenYear);

        Assert.Equal(4m, archive.PersonCount);
        Assert.Equal(720m, archive.TargetAmount);
        Assert.Equal(5m, open.PersonCount);
        Assert.Equal(900m, open.TargetAmount);
    }

    /// <summary>
    /// Ta sama reguła, ale sprawdzona przez kontroler - wiring jest tym, o czym najłatwiej
    /// zapomnieć przy następnej zmianie formularza.
    /// </summary>
    [Fact]
    public async Task Edycja_czlonka_przez_kontroler_przelicza_tylko_otwarty_rok()
    {
        using var db = TestDb.Create();
        var member = await PrepareTwoYearsAsync(db, personCount: 4m);
        var controller = NewController(db);

        var form = Form(personCount: 5m);
        form.Id = member.Id;
        form.MembershipNumber = member.MembershipNumber;

        var result = await controller.Edit(member.Id, form, CancellationToken.None);

        Assert.IsType<RedirectToActionResult>(result);

        await using var check = db.NewContext();
        Assert.Equal(4m, (await check.MemberFeeYears.SingleAsync(y => y.Year == ArchiveYear)).PersonCount);
        Assert.Equal(5m, (await check.MemberFeeYears.SingleAsync(y => y.Year == OpenYear)).PersonCount);
    }

    /// <summary>
    /// Reguła nietykalności lat archiwalnych nie może opierać się na tym, że kontroler
    /// o niej pamięta - pilnuje jej warstwa danych, więc obejście jej wprost rzuca wyjątkiem.
    /// </summary>
    [Fact]
    public async Task Zmiana_wymiaru_zamknietego_roku_jest_odrzucana()
    {
        using var db = TestDb.Create();
        await PrepareTwoYearsAsync(db, personCount: 4m);

        var archive = await db.Context.MemberFeeYears.SingleAsync(y => y.Year == ArchiveYear);
        archive.PersonCount = 9m;

        var blad = await Assert.ThrowsAsync<ClosedFeeYearException>(
            () => db.Context.SaveChangesAsync(CancellationToken.None));

        Assert.Equal(ArchiveYear, blad.Year);
        Assert.Equal(OpenYear, blad.OpenYear);
    }

    [Fact]
    public async Task Miekkie_usuniecie_wymiaru_zamknietego_roku_jest_odrzucane()
    {
        using var db = TestDb.Create();
        await PrepareTwoYearsAsync(db, personCount: 4m);

        var archive = await db.Context.MemberFeeYears.SingleAsync(y => y.Year == ArchiveYear);
        archive.DeletedAt = DateTimeOffset.UtcNow;

        await Assert.ThrowsAsync<ClosedFeeYearException>(
            () => db.Context.SaveChangesAsync(CancellationToken.None));
    }

    /// <summary>
    /// To jest test, którego układ jednotabelowy nie mógł przejść: członek, który nie wpłacił
    /// ani złotówki, i tak ma zapisany wymiar oraz kwotę docelową - więc da się go pokazać
    /// w zaległościach.
    /// </summary>
    [Fact]
    public async Task Czlonek_bez_wplat_ma_wymiar_i_kwote_docelowa()
    {
        using var db = TestDb.Create();
        db.Context.FeeRates.Add(TestData.Rate(OpenYear));
        db.Context.Members.Add(TestData.Member("001", personCount: 3m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        await new MembershipFeeService(db.Context).OpenFeeYearAsync(OpenYear, CancellationToken.None);

        await using var check = db.NewContext();
        var dimension = await check.MemberFeeYears.SingleAsync();

        Assert.Equal(3m, dimension.PersonCount);
        Assert.Equal(540m, dimension.TargetAmount);
        Assert.Empty(await check.FeePayments.ToListAsync());
    }

    [Fact]
    public async Task Otwarcie_roku_jest_idempotentne()
    {
        using var db = TestDb.Create();
        db.Context.FeeRates.Add(TestData.Rate(OpenYear));
        db.Context.Members.AddRange(TestData.Member("001"), TestData.Member("002"));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var fees = new MembershipFeeService(db.Context);
        var first = await fees.OpenFeeYearAsync(OpenYear, CancellationToken.None);
        var second = await fees.OpenFeeYearAsync(OpenYear, CancellationToken.None);

        Assert.Equal(2, first.Created);
        Assert.Equal(0, second.Created);
        Assert.Equal(2, second.AlreadyOpen);
        Assert.Equal(2, await db.NewContext().MemberFeeYears.CountAsync());
    }

    /// <summary>
    /// Zawieszenie wstrzymuje prawa, nie obowiązek składkowy - zawieszony ma wyjść
    /// w zaległościach. Byłemu członkowi składki się już nie wymierza.
    /// </summary>
    [Fact]
    public async Task Otwarcie_roku_obejmuje_zawieszonych_ale_nie_bylych_czlonkow()
    {
        using var db = TestDb.Create();
        db.Context.FeeRates.Add(TestData.Rate(OpenYear));
        db.Context.Members.AddRange(
            TestData.Member("001", status: MemberStatus.Active),
            TestData.Member("002", status: MemberStatus.Suspended),
            TestData.Member("003", status: MemberStatus.Former));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var result = await new MembershipFeeService(db.Context)
            .OpenFeeYearAsync(OpenYear, CancellationToken.None);

        Assert.Equal(2, result.Created);

        await using var check = db.NewContext();
        var numbers = await check.MemberFeeYears
            .Select(y => y.Member!.MembershipNumber)
            .OrderBy(n => n)
            .ToListAsync();

        Assert.Equal(new[] { "001", "002" }, numbers);
    }

    [Fact]
    public async Task Otwarcie_roku_bez_uchwalonej_stawki_jest_odrzucane()
    {
        using var db = TestDb.Create();
        db.Context.Members.Add(TestData.Member("001"));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var blad = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new MembershipFeeService(db.Context).OpenFeeYearAsync(OpenYear, CancellationToken.None));

        Assert.Contains("brak uchwalonej stawki", blad.Message);
    }

    /// <summary>
    /// Otwarty rok bierze się z najwyższej uchwalonej stawki, nie z zegarka - zaległości
    /// za rok poprzedni spływają jeszcze w połowie następnego roku.
    /// </summary>
    [Fact]
    public async Task Otwarty_rok_to_najwyzsza_uchwalona_stawka()
    {
        using var db = TestDb.Create();
        db.Context.FeeRates.AddRange(TestData.Rate(ArchiveYear), TestData.Rate(OpenYear));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var openYear = await new MembershipFeeService(db.Context)
            .GetOpenFeeYearAsync(CancellationToken.None);

        Assert.Equal(OpenYear, openYear);
    }

    [Fact]
    public async Task Bez_zadnej_stawki_nie_ma_otwartego_roku()
    {
        using var db = TestDb.Create();

        Assert.Null(await new MembershipFeeService(db.Context)
            .GetOpenFeeYearAsync(CancellationToken.None));
    }

    /// <summary>
    /// Para (członek, rok) jest kluczem alternatywnym - drugi wymiar na ten sam rok
    /// nie ma prawa wejść, bo rozliczenie roku przestałoby być jednoznaczne.
    /// </summary>
    [Fact]
    public async Task Drugi_wymiar_na_ten_sam_rok_jest_odrzucany()
    {
        using var db = TestDb.Create();
        db.Context.FeeRates.Add(TestData.Rate(OpenYear));
        var member = TestData.Member("001");
        db.Context.Members.Add(member);
        // Członek musi mieć nadane Id przed wymiarem: MemberId wchodzi w klucz alternatywny,
        // a EF nie potrafi go uzupełnić w tym samym zapisie.
        await db.Context.SaveChangesAsync(CancellationToken.None);

        db.Context.MemberFeeYears.Add(TestData.FeeYear(member.Id, OpenYear, 2m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        await using var second = db.NewContext();
        second.MemberFeeYears.Add(TestData.FeeYear(member.Id, OpenYear, 3m));

        var blad = await Assert.ThrowsAsync<DbUpdateException>(
            () => second.SaveChangesAsync(CancellationToken.None));

        Assert.Equal(19, Assert.IsType<SqliteException>(blad.InnerException).SqliteErrorCode);
    }

    /// <summary>
    /// Ograniczenie unikalności pary (członek, rok) czytane ze schematu bazy, nie z modelu C#.
    /// <para>
    /// Zamierzona była kontrola negatywna przez <c>DROP INDEX</c>, jak w zadaniu 1 - nie da
    /// się jej tu zrobić: klucz alternatywny jest w SQLite częścią <c>CREATE TABLE</c>,
    /// a jego automatyczny indeks (<c>sqlite_autoindex_*</c>) nie jest usuwalny. Zamiast tego
    /// test czyta definicję tabeli, więc utrata ograniczenia przy przyszłej migracji zapali
    /// się tak samo. Zdolność sondy do dawania wyniku negatywnego jest dowiedziona osobno,
    /// na indeksie hasza wyciągu (<c>Bez_indeksu_ten_sam_hasz_przechodzi</c>).
    /// </para>
    /// </summary>
    [Fact]
    public void Schemat_wymusza_unikalnosc_pary_czlonek_rok()
    {
        using var db = TestDb.Create();

        var definition = db.QuerySingleText(
            @"SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'MemberFeeYears';");

        Assert.NotNull(definition);
        Assert.Contains("UNIQUE", definition!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(@"""MemberId"", ""Year""", definition!);
    }

    /// <summary>Członek z wymiarem na rok archiwalny i otwarty, bez wpłat.</summary>
    private static async Task<Member> PrepareTwoYearsAsync(TestDb db, decimal personCount)
    {
        db.Context.FeeRates.AddRange(TestData.Rate(ArchiveYear), TestData.Rate(OpenYear));

        var member = TestData.Member("001", personCount);
        db.Context.Members.Add(member);
        await db.Context.SaveChangesAsync(CancellationToken.None);

        db.Context.MemberFeeYears.AddRange(
            TestData.FeeYear(member.Id, ArchiveYear, personCount),
            TestData.FeeYear(member.Id, OpenYear, personCount));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        return member;
    }

    private static MembersController NewController(TestDb db)
    {
        var controller = new MembersController(db.Context, new MembershipFeeService(db.Context))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        controller.TempData = new TempDataDictionary(controller.HttpContext,
            new FakeTempDataProvider());

        return controller;
    }

    private static MemberFormViewModel Form(decimal personCount) => new()
    {
        MembershipNumber = "001",
        FirstName = "Jan",
        LastName = "Testowy 001",
        Status = MemberStatus.Active,
        PersonCount = personCount
    };

    private static List<ValidationResult> Validate(MemberFormViewModel form)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(form, new ValidationContext(form), results,
            validateAllProperties: true);
        return results;
    }
}
