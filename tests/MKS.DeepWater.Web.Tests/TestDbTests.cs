using MKS.DeepWater.Web.Models.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MKS.DeepWater.Web.Tests;

/// <summary>
/// Testy samego narzędzia testowego. Zanim zacznie się nim badać kod produkcyjny, trzeba
/// wiedzieć, że potrafi dać wynik negatywny - sonda, która zawsze świeci zielono, nie jest sondą.
/// <para>
/// Sondą jest tu indeks unikalny adresów wpłat. Wcześniej tę rolę pełnił indeks numeru
/// członkowskiego; numer zniknął z modelu, więc badanie przeniosło się na indeks, który
/// w schemacie został.
/// </para>
/// </summary>
public class TestDbTests
{
    private const string IndexName = "IX_MemberPaymentAddresses_MemberId_MatchKey";

    [Fact]
    public void TestDb_tworzy_baze_z_migracjami()
    {
        using var db = TestDb.Create();

        Assert.Empty(db.Context.Members);
        Assert.Empty(db.Context.Users);
    }

    [Fact]
    public void TestDb_ma_unikalny_indeks_w_schemacie()
    {
        using var db = TestDb.Create();

        var indexSql = db.QuerySingleText(
            $"SELECT sql FROM sqlite_master WHERE type = 'index' AND name = '{IndexName}'");

        Assert.NotNull(indexSql);
        Assert.Contains("UNIQUE", indexSql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TestDb_wymusza_unikalny_indeks()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db);
        db.Context.MemberPaymentAddresses.Add(Adres(memberId));
        db.Context.SaveChanges();

        using var second = db.NewContext();
        second.MemberPaymentAddresses.Add(Adres(memberId));

        var ex = Assert.Throws<DbUpdateException>(() => second.SaveChanges());
        var sqlite = Assert.IsType<SqliteException>(ex.InnerException);
        Assert.Equal(19, sqlite.SqliteErrorCode);
        Assert.Contains("MemberPaymentAddresses.MatchKey", sqlite.Message,
            StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Kontrola negatywna dla testu wyżej: po zdjęciu indeksu ten sam zapis przechodzi.
    /// Bez tego nie wiadomo, czy <see cref="TestDb_wymusza_unikalny_indeks"/> rzeczywiście
    /// bada indeks, czy przypadkiem coś innego.
    /// </summary>
    [Fact]
    public void Bez_indeksu_ten_sam_adres_przechodzi()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db);
        db.Execute($"DROP INDEX {IndexName}");

        db.Context.MemberPaymentAddresses.Add(Adres(memberId));
        db.Context.SaveChanges();

        using var second = db.NewContext();
        second.MemberPaymentAddresses.Add(Adres(memberId));
        second.SaveChanges();

        using var verification = db.NewContext();
        Assert.Equal(2, verification.MemberPaymentAddresses.Count(a => a.MemberId == memberId));
    }

    private static int DodajCzlonka(TestDb db)
    {
        var member = new Member { FirstName = "Jan", LastName = "Testowy" };
        db.Context.Members.Add(member);
        db.Context.SaveChanges();
        return member.Id;
    }

    private static MemberPaymentAddress Adres(int memberId) => new()
    {
        MemberId = memberId,
        Street = "Morska",
        HouseNumber = "14",
        PostalCode = "81-001",
        City = "Gdynia"
    };
}
