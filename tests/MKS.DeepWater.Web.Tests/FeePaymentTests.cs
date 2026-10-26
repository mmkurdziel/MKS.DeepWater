using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MKS.DeepWater.Web.Controllers;
using MKS.DeepWater.Web.Models.Domain;
using MKS.DeepWater.Web.Models.ViewModels;
using MKS.DeepWater.Web.Services;

namespace MKS.DeepWater.Web.Tests;

/// <summary>
/// Wpłaty składek: powiązanie z wymiarem roku, audyt, miękkie usuwanie i deduplikacja
/// importu z wyciągu bankowego.
/// </summary>
public class FeePaymentTests
{
    private const int ArchiveYear = 2025;
    private const int OpenYear = 2026;

    /// <summary>
    /// Wpłaty na lata wcześniejsze muszą wchodzić. Guard zamkniętego roku pilnuje wymiaru,
    /// nie wpłat - zaległości za rok poprzedni realnie spływają ratami przez pół
    /// następnego roku i nie wolno ich zablokować.
    /// </summary>
    [Fact]
    public async Task Wplata_na_rok_wczesniejszy_przechodzi()
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db, personCount: 1m);

        db.Context.FeePayments.Add(TestData.Payment(member.Id, ArchiveYear, 180m, month: 6));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        await using var check = db.NewContext();
        var payment = await check.FeePayments.SingleAsync();

        Assert.Equal(ArchiveYear, payment.FeeYear);
        Assert.Equal(180m, payment.Amount);
    }

    /// <summary>
    /// Wpłata na rok, którego nikt nie otworzył, nie ma gdzie wylądować - klucz obcy
    /// do wymiaru roku to odbija. Bez tego pieniądze księgowałyby się w nieistniejące
    /// rozliczenie i nie wyszłyby w żadnym raporcie.
    /// </summary>
    [Fact]
    public async Task Wplata_na_rok_bez_wymiaru_jest_odrzucana()
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db, personCount: 1m);

        db.Context.FeePayments.Add(TestData.Payment(member.Id, year: 2024, amount: 180m));

        var blad = await Assert.ThrowsAsync<DbUpdateException>(
            () => db.Context.SaveChangesAsync(CancellationToken.None));

        var sqlite = Assert.IsType<SqliteException>(blad.InnerException);
        Assert.Equal(19, sqlite.SqliteErrorCode);
        Assert.Contains("FOREIGN KEY", sqlite.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Liczba osób zadeklarowana przez wpłacającego jest odrębną informacją i nie wolno jej
    /// nadpisać zmianą na karcie członka - przy rozbieżności to właśnie ona mówi,
    /// co poszło nie tak.
    /// </summary>
    [Fact]
    public async Task Deklaracja_wplacajacego_nie_jest_nadpisywana_zmiana_na_karcie()
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db, personCount: 4m);

        var payment = TestData.Payment(member.Id, OpenYear, 720m);
        payment.DeclaredPersonCount = 4m;
        payment.Source = PaymentSource.BankCsv;
        payment.BankTitle = "Skladka czlonkowska za 4 osoby";
        db.Context.FeePayments.Add(payment);
        await db.Context.SaveChangesAsync(CancellationToken.None);

        member.PersonCount = 5m;
        await new MembershipFeeService(db.Context)
            .SyncOpenYearPersonCountAsync(member, CancellationToken.None);
        await db.Context.SaveChangesAsync(CancellationToken.None);

        await using var check = db.NewContext();
        var saved = await check.FeePayments.SingleAsync();
        var dimension = await check.MemberFeeYears.SingleAsync(y => y.Year == OpenYear);

        Assert.Equal(4m, saved.DeclaredPersonCount);
        Assert.Equal(5m, dimension.PersonCount);
    }

    [Fact]
    public async Task Miekko_usunieta_wplata_znika_z_zapytan_ale_zostaje_w_bazie()
    {
        using var db = TestDb.Create("anna.admin");
        var member = await PrepareAsync(db, personCount: 1m);
        db.Context.FeePayments.Add(TestData.Payment(member.Id, OpenYear, 180m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var payment = await db.Context.FeePayments.SingleAsync();
        payment.DeletedAt = DateTimeOffset.UtcNow;
        await db.Context.SaveChangesAsync(CancellationToken.None);

        await using var check = db.NewContext();
        Assert.Empty(await check.FeePayments.ToListAsync());

        var archived = await check.FeePayments.IgnoreQueryFilters().SingleAsync();
        Assert.True(archived.IsDeleted);
        Assert.Equal("anna.admin", archived.DeletedBy);
        Assert.Equal(1, db.QuerySingleNumber(@"SELECT COUNT(*) FROM ""FeePayments"";"));
    }

    [Fact]
    public async Task Przywrocenie_wplaty_czysci_autora_usuniecia()
    {
        using var db = TestDb.Create("anna.admin");
        var member = await PrepareAsync(db, personCount: 1m);
        db.Context.FeePayments.Add(TestData.Payment(member.Id, OpenYear, 180m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var payment = await db.Context.FeePayments.SingleAsync();
        payment.DeletedAt = DateTimeOffset.UtcNow;
        await db.Context.SaveChangesAsync(CancellationToken.None);

        payment.DeletedAt = null;
        await db.Context.SaveChangesAsync(CancellationToken.None);

        await using var check = db.NewContext();
        var restored = await check.FeePayments.SingleAsync();

        Assert.False(restored.IsDeleted);
        Assert.Null(restored.DeletedBy);
    }

    /// <summary>
    /// Suma wpłat na liście członków nie może wliczać wpłat usuniętych - także wtedy, gdy
    /// lista idzie przez IgnoreQueryFilters(), żeby pokazać usuniętych członków. To jest
    /// dokładnie ten przypadek, w którym globalny filtr przestaje działać.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Usunieta_wplata_nie_wchodzi_do_sumy_na_liscie(bool showDeleted)
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db, personCount: 2m);

        db.Context.FeePayments.AddRange(
            TestData.Payment(member.Id, OpenYear, 180m, month: 2),
            TestData.Payment(member.Id, OpenYear, 180m, month: 5));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var toDelete = await db.Context.FeePayments
            .OrderBy(p => p.PaymentDate)
            .FirstAsync();
        toDelete.DeletedAt = DateTimeOffset.UtcNow;
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var controller = new MembersController(db.Context, new MembershipFeeService(db.Context));
        var result = await controller.Index(search: null, status: null, feeYear: OpenYear,
            showDeleted: showDeleted, ct: CancellationToken.None);

        var model = Assert.IsType<MemberListViewModel>(
            Assert.IsType<ViewResult>(result).Model);

        Assert.Equal(180m, Assert.Single(model.Items).PaidInSelectedYear);
    }

    [Fact]
    public async Task Dodanie_wplaty_stempluje_autora_a_edycja_nie_rusza_pol_utworzenia()
    {
        using var db = TestDb.Create("anna.admin");
        var member = await PrepareAsync(db, personCount: 1m);

        db.Context.FeePayments.Add(TestData.Payment(member.Id, OpenYear, 180m));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var created = await db.Context.FeePayments.AsNoTracking().SingleAsync();

        Assert.Equal("anna.admin", created.CreatedBy);
        Assert.Null(created.UpdatedAt);
        Assert.Null(created.UpdatedBy);

        var payment = await db.Context.FeePayments.SingleAsync();
        payment.Amount = 200m;
        // Próba podmiany śladu powstania rekordu musi zostać zignorowana.
        payment.CreatedBy = "ktos.inny";
        payment.CreatedAt = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await db.Context.SaveChangesAsync(CancellationToken.None);

        await using var check = db.NewContext();
        var updated = await check.FeePayments.SingleAsync();

        Assert.Equal("anna.admin", updated.CreatedBy);
        Assert.Equal(created.CreatedAt, updated.CreatedAt);
        Assert.Equal("anna.admin", updated.UpdatedBy);
        Assert.NotNull(updated.UpdatedAt);
    }

    /// <summary>
    /// Wyciąg bankowy nie ma identyfikatora operacji, więc powtórny import tego samego pliku
    /// jest odbijany haszem wiersza.
    /// </summary>
    [Fact]
    public async Task Ten_sam_hasz_wiersza_banku_jest_odrzucany()
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db, personCount: 1m);

        db.Context.FeePayments.Add(Imported(member.Id, "a1b2c3", month: 2));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        await using var second = db.NewContext();
        second.FeePayments.Add(Imported(member.Id, "a1b2c3", month: 7));

        var blad = await Assert.ThrowsAsync<DbUpdateException>(
            () => second.SaveChangesAsync(CancellationToken.None));

        Assert.Equal(19, Assert.IsType<SqliteException>(blad.InnerException).SqliteErrorCode);
    }

    /// <summary>
    /// Wpłaty wpisane ręcznie hasza nie mają i nie mogą się o siebie potykać - indeks
    /// unikalny jest filtrowany po NOT NULL.
    /// </summary>
    [Fact]
    public async Task Wiele_wplat_bez_hasza_przechodzi()
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db, personCount: 3m);

        db.Context.FeePayments.AddRange(
            TestData.Payment(member.Id, OpenYear, 180m, month: 2),
            TestData.Payment(member.Id, OpenYear, 180m, month: 5),
            TestData.Payment(member.Id, OpenYear, 180m, month: 8));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        Assert.Equal(3, await db.NewContext().FeePayments.CountAsync());
    }

    /// <summary>
    /// Kontrola negatywna: po zdjęciu indeksu ten sam hasz przechodzi. Bez niej test
    /// unikalności byłby zielony również wtedy, gdyby indeksu w ogóle nie było.
    /// </summary>
    [Fact]
    public async Task Bez_indeksu_ten_sam_hasz_przechodzi()
    {
        using var db = TestDb.Create();
        var member = await PrepareAsync(db, personCount: 1m);

        db.Execute(@"DROP INDEX IF EXISTS ""IX_FeePayments_BankRowHash"";");

        db.Context.FeePayments.AddRange(
            Imported(member.Id, "a1b2c3", month: 2),
            Imported(member.Id, "a1b2c3", month: 7));
        await db.Context.SaveChangesAsync(CancellationToken.None);

        Assert.Equal(2, await db.NewContext().FeePayments.CountAsync());
    }

    [Fact]
    public void Indeks_hasza_jest_unikalny_i_pomija_null()
    {
        using var db = TestDb.Create();

        var definition = db.QuerySingleText(
            @"SELECT sql FROM sqlite_master WHERE name = 'IX_FeePayments_BankRowHash';");

        Assert.NotNull(definition);
        Assert.Contains("UNIQUE", definition!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("BankRowHash\" IS NOT NULL", definition);
    }

    /// <summary>
    /// Kolumny czytane ze schematu bazy, nie z modelu C# - brak migracji ma zapalić test,
    /// a nie przejść niezauważony.
    /// </summary>
    [Theory]
    [InlineData("FeePayments", "DeclaredPersonCount")]
    [InlineData("FeePayments", "Source")]
    [InlineData("FeePayments", "ImportedAt")]
    [InlineData("FeePayments", "BankOperationDate")]
    [InlineData("FeePayments", "BankBookingDate")]
    [InlineData("FeePayments", "CounterpartyName")]
    [InlineData("FeePayments", "CounterpartyAccount")]
    [InlineData("FeePayments", "BankTitle")]
    [InlineData("FeePayments", "BankRowHash")]
    [InlineData("FeePayments", "CreatedBy")]
    [InlineData("FeePayments", "UpdatedAt")]
    [InlineData("FeePayments", "UpdatedBy")]
    [InlineData("FeePayments", "DeletedAt")]
    [InlineData("FeePayments", "DeletedBy")]
    [InlineData("MemberFeeYears", "PersonCount")]
    [InlineData("MemberFeeYears", "BaseFeeAmount")]
    [InlineData("Members", "PersonCount")]
    public void Tabela_ma_kolumne(string table, string column)
    {
        using var db = TestDb.Create();

        var found = db.QuerySingleNumber(
            $@"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = '{column}';");

        Assert.Equal(1, found);
    }

    [Fact]
    public void Tabela_czlonkow_nie_ma_juz_liczby_udzialow()
    {
        using var db = TestDb.Create();

        Assert.Equal(0, db.QuerySingleNumber(
            @"SELECT COUNT(*) FROM pragma_table_info('Members') WHERE name = 'SharesCount';"));
    }

    private static FeePayment Imported(int memberId, string hash, int month)
    {
        var payment = TestData.Payment(memberId, OpenYear, 180m, month);
        payment.Source = PaymentSource.BankCsv;
        payment.ImportedAt = DateTimeOffset.UtcNow;
        payment.BankRowHash = hash;
        payment.BankOperationDate = payment.PaymentDate;
        payment.BankBookingDate = payment.PaymentDate.AddDays(1);
        payment.CounterpartyName = "Jan Testowy";
        payment.CounterpartyAccount = "PL00000000000000000000000000";
        payment.BankTitle = "Skladka czlonkowska";
        return payment;
    }

    /// <summary>Członek z wymiarem na rok archiwalny i otwarty, gotowy na wpłaty.</summary>
    private static async Task<Member> PrepareAsync(TestDb db, decimal personCount)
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
}
