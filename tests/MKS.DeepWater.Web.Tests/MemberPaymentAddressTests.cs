using MKS.DeepWater.Web.Models.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MKS.DeepWater.Web.Tests;

/// <summary>
/// Adresy, z których mogą przychodzić wpłaty za członka - podstawa dopasowywania wpłat
/// z wyciągu bankowego. Dane są w całości wymyślone.
/// </summary>
public class MemberPaymentAddressTests
{
    private const string KluczMorska = "81001|GDYNIA|MORSKA|14";

    [Fact]
    public void Klucz_adresu_z_karty_czlonka_wypelnia_sie_przy_zapisie()
    {
        using var db = TestDb.Create();
        db.Context.Members.Add(Czlonek("001", "ul. Morska", "14", "81-001", "Gdynia"));
        db.Context.SaveChanges();

        using var verification = db.NewContext();

        Assert.Equal(KluczMorska, verification.Members.Single().AddressMatchKey);
    }

    [Fact]
    public void Edycja_adresu_czlonka_przelicza_klucz()
    {
        using var db = TestDb.Create();
        db.Context.Members.Add(Czlonek("001", "Morska", "14", "81-001", "Gdynia"));
        db.Context.SaveChanges();

        var member = db.Context.Members.Single();
        member.Street = "Leśna";
        member.HouseNumber = "7";
        member.PostalCode = "80-180";
        member.City = "Gdańsk";
        db.Context.SaveChanges();

        using var verification = db.NewContext();

        Assert.Equal("80180|GDANSK|LESNA|7", verification.Members.Single().AddressMatchKey);
    }

    [Fact]
    public void Czlonek_bez_miejscowosci_nie_dostaje_klucza()
    {
        using var db = TestDb.Create();
        db.Context.Members.Add(Czlonek("001", "Morska", "14", "81-001", null));
        db.Context.SaveChanges();

        using var verification = db.NewContext();

        Assert.Null(verification.Members.Single().AddressMatchKey);
    }

    [Fact]
    public void Klucz_adresu_wplaty_wypelnia_sie_przy_zapisie()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db, "001");

        db.Context.MemberPaymentAddresses.Add(new MemberPaymentAddress
        {
            MemberId = memberId,
            Street = "UL. KWIATOWA",
            HouseNumber = "3 B",
            PostalCode = "02-495",
            City = "WARSZAWA",
            PayerName = "Jan Testowy, syn"
        });
        db.Context.SaveChanges();

        using var verification = db.NewContext();
        var address = verification.MemberPaymentAddresses.Single();

        Assert.Equal("02495|WARSZAWA|KWIATOWA|3B", address.MatchKey);
        Assert.Equal(PaymentAddressSource.Manual, address.Source);
    }

    [Fact]
    public void Czlonek_moze_miec_wiele_adresow_wplat()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db, "001");

        db.Context.MemberPaymentAddresses.AddRange(
            Adres(memberId, "Kwiatowa", "3", "02-495", "Warszawa"),
            Adres(memberId, "Leśna", "7", "80-180", "Gdańsk"));
        db.Context.SaveChanges();

        using var verification = db.NewContext();
        var klucze = verification.MemberPaymentAddresses
            .Where(a => a.MemberId == memberId)
            .Select(a => a.MatchKey)
            .ToList();

        Assert.Equal(2, klucze.Count);
        Assert.Contains("02495|WARSZAWA|KWIATOWA|3", klucze);
        Assert.Contains("80180|GDANSK|LESNA|7", klucze);
    }

    /// <summary>
    /// Dwóch członków pod jednym adresem to rzeczywistość (bracia, rozdzielone gospodarstwo),
    /// więc baza musi to przyjąć. Rozstrzygnięcie wielu trafień należy do importu.
    /// </summary>
    [Fact]
    public void Ten_sam_adres_u_dwoch_czlonkow_jest_dozwolony()
    {
        using var db = TestDb.Create();
        var pierwszy = DodajCzlonka(db, "001");
        var drugi = DodajCzlonka(db, "002");

        db.Context.MemberPaymentAddresses.AddRange(
            Adres(pierwszy, "Morska", "14", "81-001", "Gdynia"),
            Adres(drugi, "ul. Morska", "14", "81001", "GDYNIA"));
        db.Context.SaveChanges();

        using var verification = db.NewContext();
        var adresy = verification.MemberPaymentAddresses
            .Where(a => a.MatchKey == KluczMorska)
            .ToList();

        Assert.Equal(2, adresy.Count);
        Assert.Equal([pierwszy, drugi], adresy.Select(a => a.MemberId).Order().ToArray());
    }

    [Fact]
    public void Duplikat_adresu_u_jednego_czlonka_jest_odrzucany()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db, "001");

        db.Context.MemberPaymentAddresses.Add(Adres(memberId, "Morska", "14", "81-001", "Gdynia"));
        db.Context.SaveChanges();

        db.Context.MemberPaymentAddresses.Add(Adres(memberId, "UL. MORSKA", "14", "81001", "Gdynia"));

        var blad = Assert.Throws<DbUpdateException>(() => db.Context.SaveChanges());

        Assert.Equal(19, Assert.IsType<SqliteException>(blad.InnerException).SqliteErrorCode);
    }

    /// <summary>
    /// Powód, dla którego indeks unikalny jest filtrowany po <c>DeletedAt</c>: bez filtru
    /// administrator dostawałby błąd bazy o duplikacie wiersza, którego nie widzi na
    /// żadnym ekranie.
    /// </summary>
    [Fact]
    public void Usuniety_adres_mozna_wpisac_ponownie()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db, "001");

        db.Context.MemberPaymentAddresses.Add(Adres(memberId, "Morska", "14", "81-001", "Gdynia"));
        db.Context.SaveChanges();

        var usuwany = db.Context.MemberPaymentAddresses.Single();
        usuwany.DeletedAt = DateTimeOffset.UtcNow;
        db.Context.SaveChanges();

        db.Context.MemberPaymentAddresses.Add(Adres(memberId, "Morska", "14", "81-001", "Gdynia"));
        db.Context.SaveChanges();

        using var verification = db.NewContext();

        Assert.Single(verification.MemberPaymentAddresses);
        Assert.Equal(2, verification.MemberPaymentAddresses.IgnoreQueryFilters().Count());
    }

    [Fact]
    public void Usuniety_adres_jest_niewidoczny_w_zapytaniach()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db, "001");

        db.Context.MemberPaymentAddresses.Add(Adres(memberId, "Morska", "14", "81-001", "Gdynia"));
        db.Context.SaveChanges();

        var usuwany = db.Context.MemberPaymentAddresses.Single();
        usuwany.DeletedAt = DateTimeOffset.UtcNow;
        db.Context.SaveChanges();

        using var verification = db.NewContext();

        Assert.Empty(verification.MemberPaymentAddresses);
        Assert.Single(verification.MemberPaymentAddresses.IgnoreQueryFilters());
    }

    [Fact]
    public void Adresy_usunietego_czlonka_sa_niewidoczne()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db, "001");

        db.Context.MemberPaymentAddresses.Add(Adres(memberId, "Morska", "14", "81-001", "Gdynia"));
        db.Context.SaveChanges();

        var member = db.Context.Members.Single();
        member.DeletedAt = DateTimeOffset.UtcNow;
        db.Context.SaveChanges();

        using var verification = db.NewContext();

        Assert.Empty(verification.MemberPaymentAddresses);
        Assert.Single(verification.MemberPaymentAddresses.IgnoreQueryFilters());
    }

    [Fact]
    public void Adres_wplaty_bez_miejscowosci_nie_dostaje_klucza()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db, "001");

        db.Context.MemberPaymentAddresses.Add(new MemberPaymentAddress
        {
            MemberId = memberId,
            Street = "Morska",
            HouseNumber = "14",
            PostalCode = "81-001",
            City = string.Empty
        });
        db.Context.SaveChanges();

        using var verification = db.NewContext();

        Assert.Null(verification.MemberPaymentAddresses.Single().MatchKey);
    }

    [Fact]
    public void Usuniecie_czlonka_z_bazy_usuwa_jego_adresy_wplat()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db, "001");

        db.Context.MemberPaymentAddresses.Add(Adres(memberId, "Morska", "14", "81-001", "Gdynia"));
        db.Context.SaveChanges();

        db.Context.Members.Remove(db.Context.Members.Single());
        db.Context.SaveChanges();

        using var verification = db.NewContext();

        Assert.Empty(verification.MemberPaymentAddresses.IgnoreQueryFilters());
    }

    private static Member Czlonek(string numer, string? ulica, string? numerDomu,
        string? kod, string? miejscowosc)
    {
        var member = TestData.Member(numer);
        member.Street = ulica;
        member.HouseNumber = numerDomu;
        member.PostalCode = kod;
        member.City = miejscowosc;
        return member;
    }

    private static int DodajCzlonka(TestDb db, string numer)
    {
        var member = TestData.Member(numer);
        db.Context.Members.Add(member);
        db.Context.SaveChanges();
        return member.Id;
    }

    private static MemberPaymentAddress Adres(int memberId, string? ulica, string? numerDomu,
        string? kod, string miejscowosc) => new()
    {
        MemberId = memberId,
        Street = ulica,
        HouseNumber = numerDomu,
        PostalCode = kod,
        City = miejscowosc
    };
}
