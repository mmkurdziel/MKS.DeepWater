using MKS.DeepWater.Web.Models.Domain;
using MKS.DeepWater.Web.Services;

namespace MKS.DeepWater.Web.Tests;

/// <summary>
/// Mapowanie arkusza z listą członków na rekordy bazy. Wszystkie wiersze w tych testach są
/// wymyślone - prawdziwy arkusz spółki nie trafia do repozytorium.
/// </summary>
public class MemberCsvImporterTests
{
    private const string Header =
        "Nr;Nazwisko;Imię;Ulica;Nr domu;Kod pocztowy;Miejscowość;Dawny adres;Udziały;" +
        "Telefon;Pewność;Uwagi;Osoby powiązane;Adres płatności";

    [Fact]
    public void Podstawowe_pola_czlonka_wchodza_z_arkusza()
    {
        var plan = Build("1;Kowalska;Anna;Szkolna;12;84-100;Mieroszyno;;3;;pewne;Uwaga testowa;;główny");

        var member = Assert.Single(plan.Items).Member;

        Assert.Equal("Kowalska", member.LastName);
        Assert.Equal("Anna", member.FirstName);
        Assert.Equal("Szkolna 12, 84-100 Mieroszyno", member.AddressLine);
        Assert.Equal(3m, member.PersonCount);
        Assert.Equal("Uwaga testowa", member.Notes);
        Assert.Empty(plan.Errors);
    }

    [Fact]
    public void Kolumny_spoza_modelu_sa_pomijane()
    {
        var plan = Build("1;Kowalska;Anna;Szkolna;12;84-100;Mieroszyno;;3;600100200;pewne;;;główny");

        Assert.Contains("Nr", plan.IgnoredColumns);
        Assert.Contains("Pewność", plan.IgnoredColumns);
        Assert.Contains("Telefon", plan.IgnoredColumns);
        Assert.Null(Assert.Single(plan.Items).Member.PhoneNumber);
    }

    /// <summary>
    /// Sedno importu: stary numer domu sprzed nadania nazw ulicom jest adresem, z którego
    /// przyszły wpłaty za 2025 rok, bo tyle mają w szablonach przelewów członkowie.
    /// </summary>
    [Fact]
    public void Dawny_numer_domu_staje_sie_adresem_wplaty()
    {
        var plan = Build("1;Kowalska;Anna;Szkolna;12;84-100;Mieroszyno;45;3;;;;;główny");

        var address = Assert.Single(Assert.Single(plan.Items).PaymentAddresses);

        Assert.Null(address.Street);
        Assert.Equal("45", address.HouseNumber);
        Assert.Equal("84-100", address.PostalCode);
        Assert.Equal("Mieroszyno", address.City);
        Assert.Equal("dawny numer domu", address.Label);
        Assert.Equal("84100|MIEROSZYNO||45", AddressMatchKey.Create(address));
    }

    [Fact]
    public void Dawny_numer_rowny_obecnemu_jest_pomijany()
    {
        var plan = Build("1;Kowalska;Anna;Szkolna;12;84-100;Mieroszyno;12;3;;;;;główny");

        var item = Assert.Single(plan.Items);

        Assert.Empty(item.PaymentAddresses);
        Assert.Contains(item.Warnings, w => w.Contains("taki sam jak obecny"));
    }

    [Fact]
    public void Znacznik_glowny_nie_tworzy_adresu_a_platnik_trafia_do_uwag()
    {
        var plan = Build("1;Kowalska;Anna;Szkolna;12;84-100;Mieroszyno;;3;;;;Jan Kowalski;główny");

        var item = Assert.Single(plan.Items);

        Assert.Empty(item.PaymentAddresses);
        Assert.Equal("Płaci: Jan Kowalski", item.Member.Notes);
    }

    [Theory]
    [InlineData("ul. Kwiatowa 3, 02-495 Warszawa", "Kwiatowa", "3", "02-495", "Warszawa")]
    [InlineData("ul. Kwiatowa 3/9, 02-495 Warszawa", "Kwiatowa", "3/9", "02-495", "Warszawa")]
    [InlineData("ul.Kwiatowa 3, 02-495 Nowa Wieś", "Kwiatowa", "3", "02-495", "Nowa Wieś")]
    [InlineData("Kwiatowa 3B, 02-495 Warszawa", "Kwiatowa", "3B", "02-495", "Warszawa")]
    public void Pelny_adres_platnosci_jest_rozbijany_na_czesci(string wpis, string ulica,
        string numer, string kod, string miejscowosc)
    {
        var plan = Build($"1;Kowalska;Anna;Szkolna;12;84-100;Mieroszyno;;3;;;;;{wpis}");

        var address = Assert.Single(Assert.Single(plan.Items).PaymentAddresses);

        Assert.Equal(ulica, address.Street);
        Assert.Equal(numer, address.HouseNumber);
        Assert.Equal(kod, address.PostalCode);
        Assert.Equal(miejscowosc, address.City);
    }

    [Fact]
    public void Platnik_trafia_na_adres_platnosci_gdy_ten_powstaje()
    {
        var plan = Build("1;Kowalska;Anna;Szkolna;12;84-100;Mieroszyno;;3;;;;Jan Nowak;" +
                         "ul. Kwiatowa 3, 02-495 Warszawa");

        var item = Assert.Single(plan.Items);

        Assert.Equal("Jan Nowak", Assert.Single(item.PaymentAddresses).PayerName);
        Assert.Null(item.Member.Notes);
    }

    /// <summary>
    /// Sama miejscowość nie dopasuje przelewu - wyciąg podaje pełny adres nadawcy. Rekord
    /// i tak powstaje, bo jest podpowiedzią przy ręcznym wiązaniu, ale musi być widać,
    /// że jest niepełny.
    /// </summary>
    [Fact]
    public void Sama_miejscowosc_daje_adres_niepelny_z_ostrzezeniem()
    {
        var plan = Build("1;Kowalska;Anna;Szkolna;12;84-100;Mieroszyno;;3;;;;;Zabierzów");

        var item = Assert.Single(plan.Items);
        var address = Assert.Single(item.PaymentAddresses);

        Assert.Equal("Zabierzów", address.City);
        Assert.Null(address.Street);
        Assert.Equal("|ZABIERZOW||", AddressMatchKey.Create(address));
        Assert.Contains(item.Warnings, w => w.Contains("sama miejscowość"));
    }

    [Fact]
    public void Nierozbijalny_adres_platnosci_daje_ostrzezenie_zamiast_zgadywania()
    {
        var plan = Build("1;Kowalska;Anna;Szkolna;12;84-100;Mieroszyno;;3;;;;;" +
                         "gdzieś koło lasu, za mostem");

        var item = Assert.Single(plan.Items);

        Assert.Empty(item.PaymentAddresses);
        Assert.Contains(item.Warnings, w => w.Contains("nie udało się rozbić"));
    }

    [Fact]
    public void Adres_platnosci_rowny_adresowi_z_karty_jest_pomijany()
    {
        var plan = Build("1;Kowalska;Anna;Szkolna;12;84-100;Mieroszyno;;3;;;;;" +
                         "ul. Szkolna 12, 84-100 Mieroszyno");

        var item = Assert.Single(plan.Items);

        Assert.Empty(item.PaymentAddresses);
        Assert.Contains(item.Warnings, w => w.Contains("taki sam jak"));
    }

    [Fact]
    public void Brak_liczby_osob_daje_zero_i_ostrzezenie()
    {
        var plan = Build("1;Kowalska;Anna;Szkolna;12;84-100;Mieroszyno;;;;;;;główny");

        var item = Assert.Single(plan.Items);

        Assert.Equal(0m, item.Member.PersonCount);
        Assert.Contains(item.Warnings, w => w.Contains("brak liczby osób"));
    }

    [Fact]
    public void Liczba_osob_z_przecinkiem_dziesietnym_jest_czytana()
    {
        var plan = Build("1;Kowalska;Anna;Szkolna;12;84-100;Mieroszyno;;2,5;;;;;główny");

        Assert.Equal(2.5m, Assert.Single(plan.Items).Member.PersonCount);
    }

    [Fact]
    public void Wiersz_bez_nazwiska_jest_odrzucany()
    {
        var plan = Build("1;;Anna;Szkolna;12;84-100;Mieroszyno;;3;;;;;główny");

        Assert.Empty(plan.Items);
        Assert.Contains(plan.Errors, e => e.Contains("Wiersz 2"));
    }

    [Fact]
    public void Brak_wymaganej_kolumny_przerywa_import()
    {
        var plan = MemberCsvImporter.Build("Nazwisko;Imię\nKowalska;Anna");

        Assert.Empty(plan.Items);
        Assert.Contains(plan.Errors, e => e.Contains("Brak wymaganych kolumn"));
    }

    [Fact]
    public void Zly_kod_pocztowy_daje_ostrzezenie_a_wiersz_wchodzi()
    {
        var plan = Build("1;Kowalska;Anna;Szkolna;12;84100;Mieroszyno;;3;;;;;główny");

        var item = Assert.Single(plan.Items);

        Assert.Equal("84100", item.Member.PostalCode);
        Assert.Contains(item.Warnings, w => w.Contains("00-000"));
    }

    [Fact]
    public void Uwagi_w_cudzyslowie_moga_zawierac_srednik()
    {
        var plan = Build("1;Kowalska;Anna;Szkolna;12;84-100;Mieroszyno;;3;;;" +
                         "\"część działki; reszta u sąsiada\";;główny");

        Assert.Equal("część działki; reszta u sąsiada", Assert.Single(plan.Items).Member.Notes);
    }

    [Fact]
    public void Puste_wiersze_sa_pomijane()
    {
        var plan = MemberCsvImporter.Build(
            Header + "\n1;Kowalska;Anna;Szkolna;12;84-100;Mieroszyno;;3;;;;;główny\n;;;;;;;;;;;;;\n");

        Assert.Single(plan.Items);
        Assert.Empty(plan.Errors);
    }

    /// <summary>
    /// Dwóch członków pod jednym adresem rozliczanych osobno to w danych spółki fakt,
    /// nie błąd - import ma ich wpuścić, a nie odrzucić.
    /// </summary>
    [Fact]
    public void Dwoch_czlonkow_pod_jednym_adresem_wchodzi()
    {
        var plan = MemberCsvImporter.Build(Header +
            "\n1;Kowalska;Anna;Szkolna;166;84-100;Mieroszyno;;1;;;;;główny" +
            "\n2;Nowak;Marek;Szkolna;166;84-100;Mieroszyno;;3;;;;;główny");

        Assert.Equal(2, plan.Items.Count);
        Assert.Empty(plan.Errors);
        Assert.Equal(plan.Items[0].Member.AddressLine, plan.Items[1].Member.AddressLine);
    }

    private static MemberImportPlan Build(string row) =>
        MemberCsvImporter.Build(Header + "\n" + row);
}
