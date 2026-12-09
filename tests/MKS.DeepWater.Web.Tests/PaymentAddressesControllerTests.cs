using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using MKS.DeepWater.Web.Controllers;
using MKS.DeepWater.Web.Models.Domain;
using MKS.DeepWater.Web.Models.ViewModels;

namespace MKS.DeepWater.Web.Tests;

/// <summary>
/// Ekran adresów wpłat członka: lista, dodawanie, edycja, miękkie usuwanie i przywracanie.
/// Dane są w całości wymyślone.
/// </summary>
public class PaymentAddressesControllerTests
{
    // --- Lista ---

    [Fact]
    public async Task Lista_pokazuje_adresy_wplat_czlonka_z_kluczem()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db);

        db.Context.MemberPaymentAddresses.Add(new MemberPaymentAddress
        {
            MemberId = memberId,
            Street = "Kwiatowa",
            HouseNumber = "3",
            PostalCode = "02-495",
            City = "Warszawa",
            PayerName = "Anna Kowalska",
            Label = "córka"
        });
        await db.Context.SaveChangesAsync(CancellationToken.None);

        var model = await IndexAsync(db, memberId);

        var item = Assert.Single(model.Items);
        Assert.Equal("Kwiatowa 3, 02-495 Warszawa", item.AddressLine);
        Assert.Equal("02495|WARSZAWA|KWIATOWA|3", item.MatchKey);
        Assert.Equal("Anna Kowalska", item.PayerName);
        Assert.Equal("córka", item.Label);
    }

    /// <summary>
    /// Adres z karty członka jest na ekranie widoczny, ale nie jako wiersz listy - nie jest
    /// rekordem tej tabeli i nie da się go tu edytować ani usunąć.
    /// </summary>
    [Fact]
    public async Task Lista_pokazuje_adres_z_karty_czlonka_w_naglowku()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db);

        var model = await IndexAsync(db, memberId);

        Assert.Empty(model.Items);
        Assert.Equal("Morska 14, 81-001 Gdynia", model.MemberAddressLine);
        Assert.Equal("81001|GDYNIA|MORSKA|14", model.MemberAddressMatchKey);
    }

    [Fact]
    public async Task Usuniety_adres_wchodzi_na_liste_tylko_po_wlaczeniu_archiwum()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db);
        var addressId = DodajAdres(db, memberId);

        var usuwany = db.Context.MemberPaymentAddresses.Single(a => a.Id == addressId);
        usuwany.DeletedAt = DateTimeOffset.UtcNow;
        await db.Context.SaveChangesAsync(CancellationToken.None);

        Assert.Empty((await IndexAsync(db, memberId)).Items);

        var zArchiwum = await IndexAsync(db, memberId, showDeleted: true);

        Assert.True(Assert.Single(zArchiwum.Items).IsDeleted);
    }

    [Fact]
    public async Task Lista_dla_nieistniejacego_czlonka_daje_NotFound()
    {
        using var db = TestDb.Create();
        await using var context = db.NewContext();
        var controller = new PaymentAddressesController(context);

        var result = await controller.Index(memberId: 999, showDeleted: false,
            ct: CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Lista_dla_usunietego_czlonka_daje_NotFound()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db);

        var member = db.Context.Members.Single();
        member.DeletedAt = DateTimeOffset.UtcNow;
        await db.Context.SaveChangesAsync(CancellationToken.None);

        await using var context = db.NewContext();
        var controller = new PaymentAddressesController(context);

        var result = await controller.Index(memberId, showDeleted: false,
            ct: CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    // --- Dodawanie ---

    [Fact]
    public async Task Zapisany_adres_dostaje_klucz_zrodlo_i_autora()
    {
        using var db = TestDb.Create("admin");
        var memberId = DodajCzlonka(db);
        var controller = NewController(db);

        var result = await controller.Create(Formularz(memberId), CancellationToken.None);

        Assert.IsType<RedirectToActionResult>(result);

        await using var verification = db.NewContext();
        var address = verification.MemberPaymentAddresses.Single();

        Assert.Equal("02495|WARSZAWA|KWIATOWA|3", address.MatchKey);
        Assert.Equal(PaymentAddressSource.Manual, address.Source);
        Assert.Equal("admin", address.CreatedBy);
    }

    [Fact]
    public async Task Zapis_obcina_biale_znaki_z_pol_adresu()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db);
        var controller = NewController(db);

        var form = Formularz(memberId);
        form.Street = "  Kwiatowa  ";
        form.City = "  Warszawa  ";
        form.Label = "   ";

        await controller.Create(form, CancellationToken.None);

        await using var verification = db.NewContext();
        var address = verification.MemberPaymentAddresses.Single();

        Assert.Equal("Kwiatowa", address.Street);
        Assert.Equal("Warszawa", address.City);
        Assert.Null(address.Label);
    }

    /// <summary>
    /// Duplikat musi być błędem walidacji, nie wyjątkiem z indeksu bazy - inaczej zamiast
    /// komunikatu administrator dostaje ekran błędu i traci wpisane dane.
    /// </summary>
    [Fact]
    public async Task Duplikat_adresu_jest_bledem_walidacji()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db);
        DodajAdres(db, memberId);

        var controller = NewController(db);

        var result = await controller.Create(Formularz(memberId), CancellationToken.None);

        Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);

        await using var verification = db.NewContext();
        Assert.Single(verification.MemberPaymentAddresses);
    }

    /// <summary>
    /// Inny zapis tego samego adresu też jest duplikatem - porównanie idzie po kluczu
    /// dopasowania, nie po treści pól.
    /// </summary>
    [Fact]
    public async Task Duplikat_rozpoznawany_jest_po_kluczu_a_nie_po_zapisie()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db);
        DodajAdres(db, memberId);

        var controller = NewController(db);
        var form = Formularz(memberId);
        form.Street = "ul. KWIATOWA";
        form.HouseNumber = "3";

        var result = await controller.Create(form, CancellationToken.None);

        Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);
    }

    [Fact]
    public async Task Adres_z_karty_czlonka_jest_odrzucany()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db);
        var controller = NewController(db);

        var form = Formularz(memberId);
        form.Street = "Morska";
        form.HouseNumber = "14";
        form.PostalCode = "81-001";
        form.City = "Gdynia";

        var result = await controller.Create(form, CancellationToken.None);

        Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);

        await using var verification = db.NewContext();
        Assert.Empty(verification.MemberPaymentAddresses);
    }

    [Fact]
    public async Task Dodawanie_dla_nieistniejacego_czlonka_daje_NotFound()
    {
        using var db = TestDb.Create();
        var controller = NewController(db);

        var result = await controller.Create(Formularz(memberId: 999), CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    // --- Edycja ---

    [Fact]
    public async Task Edycja_zmienia_adres_i_przelicza_klucz()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db);
        var addressId = DodajAdres(db, memberId);

        var controller = NewController(db);
        var form = Formularz(memberId);
        form.Id = addressId;
        form.Street = "Leśna";
        form.HouseNumber = "7";
        form.PostalCode = "80-180";
        form.City = "Gdańsk";

        var result = await controller.Edit(addressId, form, CancellationToken.None);

        Assert.IsType<RedirectToActionResult>(result);

        await using var verification = db.NewContext();
        var address = verification.MemberPaymentAddresses.Single();

        Assert.Equal("Leśna 7, 80-180 Gdańsk", address.AddressLine);
        Assert.Equal("80180|GDANSK|LESNA|7", address.MatchKey);
    }

    /// <summary>
    /// Przypisanie do członka pochodzi z bazy, nie z formularza: podmiana <c>MemberId</c>
    /// w żądaniu przeniosłaby adres pod innego członka bez żadnego śladu.
    /// </summary>
    [Fact]
    public async Task Edycja_nie_przenosi_adresu_pod_innego_czlonka()
    {
        using var db = TestDb.Create();
        var wlasciciel = DodajCzlonka(db);
        var obcy = DodajCzlonka(db, "002", "Leśna", "7", "80-180", "Gdańsk");
        var addressId = DodajAdres(db, wlasciciel);

        var controller = NewController(db);
        var form = Formularz(obcy);
        form.Id = addressId;
        form.Label = "próba przeniesienia";

        await controller.Edit(addressId, form, CancellationToken.None);

        await using var verification = db.NewContext();
        var address = verification.MemberPaymentAddresses.Single();

        Assert.Equal(wlasciciel, address.MemberId);
    }

    [Fact]
    public async Task Edycja_z_niezgodnym_id_daje_BadRequest()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db);
        var addressId = DodajAdres(db, memberId);

        var controller = NewController(db);
        var form = Formularz(memberId);
        form.Id = addressId;

        var result = await controller.Edit(addressId + 1, form, CancellationToken.None);

        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task Edycja_nieistniejacego_adresu_daje_NotFound()
    {
        using var db = TestDb.Create();
        var controller = NewController(db);

        var result = await controller.Edit(id: 999, ct: CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    // --- Usuwanie i przywracanie ---

    [Fact]
    public async Task Usuniety_adres_zostaje_w_bazie_z_autorem_usuniecia()
    {
        using var db = TestDb.Create("admin");
        var memberId = DodajCzlonka(db);
        var addressId = DodajAdres(db, memberId);

        var controller = NewController(db);

        var result = await controller.Delete(addressId, CancellationToken.None);

        Assert.IsType<RedirectToActionResult>(result);

        await using var verification = db.NewContext();

        Assert.Empty(verification.MemberPaymentAddresses);
        var address = verification.MemberPaymentAddresses.IgnoreQueryFilters().Single();
        Assert.NotNull(address.DeletedAt);
        Assert.Equal("admin", address.DeletedBy);
    }

    [Fact]
    public async Task Przywrocony_adres_wraca_na_liste()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db);
        var addressId = DodajAdres(db, memberId);

        var controller = NewController(db);
        await controller.Delete(addressId, CancellationToken.None);
        var result = await controller.Restore(addressId, CancellationToken.None);

        Assert.IsType<RedirectToActionResult>(result);

        await using var verification = db.NewContext();
        var address = verification.MemberPaymentAddresses.Single();

        Assert.Null(address.DeletedAt);
        Assert.Null(address.DeletedBy);
    }

    [Fact]
    public async Task Przywracanie_nieusunietego_adresu_daje_NotFound()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db);
        var addressId = DodajAdres(db, memberId);

        var controller = NewController(db);

        var result = await controller.Restore(addressId, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    /// <summary>
    /// Indeks unikalny liczy tylko wiersze nieusunięte, więc przywrócenie adresu wpisanego
    /// w tym czasie ponownie zderzyłoby się z nim błędem bazy. Zamiast wyjątku - komunikat.
    /// </summary>
    [Fact]
    public async Task Przywracanie_adresu_wpisanego_ponownie_nie_dubluje_wiersza()
    {
        using var db = TestDb.Create();
        var memberId = DodajCzlonka(db);
        var addressId = DodajAdres(db, memberId);

        var controller = NewController(db);
        await controller.Delete(addressId, CancellationToken.None);
        await controller.Create(Formularz(memberId), CancellationToken.None);

        var result = await controller.Restore(addressId, CancellationToken.None);

        Assert.IsType<RedirectToActionResult>(result);

        await using var verification = db.NewContext();

        Assert.Single(verification.MemberPaymentAddresses);
        Assert.Equal(2, verification.MemberPaymentAddresses.IgnoreQueryFilters().Count());
    }

    // --- Walidacja formularza ---

    [Fact]
    public void Kod_pocztowy_miejscowosc_i_numer_domu_sa_wymagane()
    {
        var bledy = Validate(new PaymentAddressFormViewModel { MemberId = 1, Street = "Kwiatowa" });

        Assert.Contains(nameof(PaymentAddressFormViewModel.HouseNumber), Pola(bledy));
        Assert.Contains(nameof(PaymentAddressFormViewModel.PostalCode), Pola(bledy));
        Assert.Contains(nameof(PaymentAddressFormViewModel.City), Pola(bledy));
    }

    /// <summary>Ulica zostaje opcjonalna - wsie bez nazw ulic mają adres „miejscowość numer".</summary>
    [Fact]
    public void Adres_bez_ulicy_przechodzi_walidacje()
    {
        var form = new PaymentAddressFormViewModel
        {
            MemberId = 1,
            HouseNumber = "12",
            PostalCode = "84-100",
            City = "Mieroszyno"
        };

        Assert.Empty(Validate(form));
    }

    [Fact]
    public void Kod_pocztowy_w_zlym_formacie_jest_odrzucany()
    {
        var form = Formularz(memberId: 1);
        form.PostalCode = "02495";

        Assert.Contains(nameof(PaymentAddressFormViewModel.PostalCode), Pola(Validate(form)));
    }

    // --- Straże na przyszłość ---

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

    // --- Pomocnicze ---

    private static IEnumerable<MethodInfo> Akcje() =>
        typeof(PaymentAddressesController).GetMethods(
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

    private static List<ValidationResult> Validate(PaymentAddressFormViewModel form)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(form, new ValidationContext(form), results,
            validateAllProperties: true);
        return results;
    }

    private static IEnumerable<string> Pola(List<ValidationResult> results) =>
        results.SelectMany(r => r.MemberNames);

    private static PaymentAddressFormViewModel Formularz(int memberId) => new()
    {
        MemberId = memberId,
        Street = "Kwiatowa",
        HouseNumber = "3",
        PostalCode = "02-495",
        City = "Warszawa"
    };

    private static int DodajCzlonka(TestDb db, string numer = "001", string? ulica = "Morska",
        string? numerDomu = "14", string? kod = "81-001", string? miejscowosc = "Gdynia")
    {
        var member = TestData.Member(numer);
        member.Street = ulica;
        member.HouseNumber = numerDomu;
        member.PostalCode = kod;
        member.City = miejscowosc;
        db.Context.Members.Add(member);
        db.Context.SaveChanges();
        return member.Id;
    }

    private static int DodajAdres(TestDb db, int memberId)
    {
        var address = new MemberPaymentAddress
        {
            MemberId = memberId,
            Street = "Kwiatowa",
            HouseNumber = "3",
            PostalCode = "02-495",
            City = "Warszawa"
        };

        db.Context.MemberPaymentAddresses.Add(address);
        db.Context.SaveChanges();
        return address.Id;
    }

    private static async Task<PaymentAddressListViewModel> IndexAsync(TestDb db, int memberId,
        bool showDeleted = false)
    {
        await using var context = db.NewContext();
        var controller = new PaymentAddressesController(context);

        var result = await controller.Index(memberId, showDeleted, CancellationToken.None);

        return Assert.IsType<PaymentAddressListViewModel>(
            Assert.IsType<ViewResult>(result).Model);
    }

    private static PaymentAddressesController NewController(TestDb db)
    {
        var controller = new PaymentAddressesController(db.Context)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        controller.TempData = new TempDataDictionary(controller.HttpContext,
            new FakeTempDataProvider());

        return controller;
    }
}
