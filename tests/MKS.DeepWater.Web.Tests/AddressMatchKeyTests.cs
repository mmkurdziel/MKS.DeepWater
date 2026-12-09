using MKS.DeepWater.Web.Models.Domain;

namespace MKS.DeepWater.Web.Tests;

/// <summary>
/// Normalizacja adresu do klucza dopasowania. Sedno importu wyciągu: ten sam adres zapisany
/// na pięć sposobów musi dać jeden klucz, a adres bez miejscowości - żadnego.
/// </summary>
public class AddressMatchKeyTests
{
    private const string Oczekiwany = "81001|GDYNIA|MORSKA|14A";

    [Theory]
    [InlineData("Morska", "14A", "81-001", "Gdynia")]
    [InlineData("ul. Morska", "14A", "81-001", "Gdynia")]
    [InlineData("UL. MORSKA", "14 A", "81001", "GDYNIA")]
    [InlineData("  Morska  ", "14a", "81 001", "gdynia")]
    [InlineData("Ulica Morska", "14.A", "81-001", "Gdynia ")]
    public void Warianty_tego_samego_adresu_daja_ten_sam_klucz(
        string ulica, string numer, string kod, string miejscowosc)
    {
        Assert.Equal(Oczekiwany, AddressMatchKey.Create(ulica, numer, kod, miejscowosc));
    }

    [Fact]
    public void Diakrytyki_sa_zdejmowane()
    {
        var klucz = AddressMatchKey.Create("Świętojańska", "3", "81-372", "Gdynia");

        Assert.Equal("81372|GDYNIA|SWIETOJANSKA|3", klucz);
    }

    [Fact]
    public void Litera_l_z_kreska_tez_jest_zdejmowana()
    {
        var klucz = AddressMatchKey.Create("Łąkowa", "7", "84-240", "Reda");

        Assert.Equal("84240|REDA|LAKOWA|7", klucz);
    }

    [Theory]
    [InlineData("ul. Morska")]
    [InlineData("UL Morska")]
    [InlineData("Ulica Morska")]
    [InlineData("al. Morska")]
    [InlineData("ALEJA Morska")]
    [InlineData("os. Morska")]
    [InlineData("Osiedle Morska")]
    [InlineData("pl. Morska")]
    [InlineData("PLAC Morska")]
    public void Prefiks_rodzaju_ulicy_jest_scinany(string ulica)
    {
        var klucz = AddressMatchKey.Create(ulica, "14A", "81-001", "Gdynia");

        Assert.Equal(Oczekiwany, klucz);
    }

    [Theory]
    [InlineData("Placowa", "PLACOWA")]
    [InlineData("Ułanów", "ULANOW")]
    [InlineData("Alabastrowa", "ALABASTROWA")]
    [InlineData("Ostrowska", "OSTROWSKA")]
    public void Nazwa_ulicy_zaczynajaca_sie_jak_prefiks_zostaje_cala(string ulica, string oczekiwana)
    {
        var klucz = AddressMatchKey.Create(ulica, "1", "81-001", "Gdynia");

        Assert.Equal($"81001|GDYNIA|{oczekiwana}|1", klucz);
    }

    [Fact]
    public void Cyfra_w_nazwie_ulicy_zostaje()
    {
        var klucz = AddressMatchKey.Create("3 Maja", "5", "81-001", "Gdynia");

        Assert.Equal("81001|GDYNIA|3 MAJA|5", klucz);
    }

    [Theory]
    [InlineData("14/2")]
    [InlineData("14 / 2")]
    [InlineData("14-2")]
    [InlineData("14\\2")]
    public void Rozdzielnik_w_numerze_domu_jest_sprowadzony_do_jednego_znaku(string numer)
    {
        var klucz = AddressMatchKey.Create("Morska", numer, "81-001", "Gdynia");

        Assert.Equal("81001|GDYNIA|MORSKA|14/2", klucz);
    }

    [Fact]
    public void Brak_miejscowosci_nie_daje_klucza()
    {
        Assert.Null(AddressMatchKey.Create("Morska", "14A", "81-001", null));
        Assert.Null(AddressMatchKey.Create("Morska", "14A", "81-001", "   "));
    }

    [Fact]
    public void Pusty_adres_nie_daje_klucza()
    {
        Assert.Null(AddressMatchKey.Create(null, null, null, null));
    }

    [Fact]
    public void Niepelny_kod_pocztowy_jest_pomijany()
    {
        Assert.Equal("|GDYNIA|MORSKA|14", AddressMatchKey.Create("Morska", "14", "81-0", "Gdynia"));
        Assert.Equal("|GDYNIA|MORSKA|14", AddressMatchKey.Create("Morska", "14", "810011", "Gdynia"));
    }

    [Fact]
    public void Sama_miejscowosc_daje_klucz_z_pustymi_segmentami()
    {
        Assert.Equal("|GDYNIA||", AddressMatchKey.Create(null, null, null, "Gdynia"));
    }

    [Fact]
    public void Uklad_jest_pozycyjny_wiec_brak_numeru_to_inny_adres()
    {
        var zNumerem = AddressMatchKey.Create("Morska", "14", "81-001", "Gdynia");
        var bezNumeru = AddressMatchKey.Create("Morska", null, "81-001", "Gdynia");

        Assert.NotEqual(zNumerem, bezNumeru);
    }

    [Fact]
    public void Klucz_z_karty_czlonka_jest_taki_sam_jak_z_pojedynczych_pol()
    {
        var member = new Member
        {
            MembershipNumber = "001",
            FirstName = "Anna",
            LastName = "Kowalska",
            Street = "ul. Morska",
            HouseNumber = "14 A",
            PostalCode = "81-001",
            City = "Gdynia"
        };

        Assert.Equal(Oczekiwany, AddressMatchKey.Create(member));
    }
}
