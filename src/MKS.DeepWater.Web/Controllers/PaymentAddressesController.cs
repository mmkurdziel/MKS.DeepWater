using MKS.DeepWater.Web.Data;
using MKS.DeepWater.Web.Models.Domain;
using MKS.DeepWater.Web.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MKS.DeepWater.Web.Controllers;

/// <summary>
/// Adresy, z których mogą przychodzić wpłaty za członka. Ekran jest zawsze w kontekście
/// jednego członka - adres wpłaty bez członka nie znaczy nic.
/// </summary>
[Authorize]
public class PaymentAddressesController : Controller
{
    private readonly ApplicationDbContext _db;

    public PaymentAddressesController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index(int memberId, bool showDeleted = false,
        CancellationToken ct = default)
    {
        var member = await LoadMemberAsync(memberId, ct);

        if (member is null)
        {
            return NotFound();
        }

        // Usunięte adresy są odfiltrowane globalnie - archiwum wymaga ich jawnego włączenia.
        var query = showDeleted
            ? _db.MemberPaymentAddresses.IgnoreQueryFilters().AsNoTracking()
            : _db.MemberPaymentAddresses.AsNoTracking();

        var items = await query
            .Where(a => a.MemberId == memberId)
            .OrderBy(a => a.City).ThenBy(a => a.Street).ThenBy(a => a.HouseNumber)
            .Select(a => new PaymentAddressListItem
            {
                Id = a.Id,
                Street = a.Street,
                HouseNumber = a.HouseNumber,
                PostalCode = a.PostalCode,
                City = a.City,
                PayerName = a.PayerName,
                Label = a.Label,
                Notes = a.Notes,
                MatchKey = a.MatchKey,
                Source = a.Source,
                DeletedAt = a.DeletedAt
            })
            .ToListAsync(ct);

        return View(new PaymentAddressListViewModel
        {
            MemberId = member.Id,
            MemberName = member.FullName,
            MembershipNumber = member.MembershipNumber,
            MemberAddressLine = member.AddressLine,
            MemberAddressMatchKey = member.AddressMatchKey,
            ShowDeleted = showDeleted,
            Items = items
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(int memberId, CancellationToken ct)
    {
        var member = await LoadMemberAsync(memberId, ct);

        if (member is null)
        {
            return NotFound();
        }

        var form = new PaymentAddressFormViewModel { MemberId = memberId };
        Describe(form, member);

        return View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PaymentAddressFormViewModel form, CancellationToken ct)
    {
        var member = await LoadMemberAsync(form.MemberId, ct);

        if (member is null)
        {
            return NotFound();
        }

        Describe(form, member);
        // Nowy rekord nie wyklucza z kontroli duplikatu żadnego Id - Id z formularza przychodzi
        // od klienta i wskazanie nim istniejącego adresu obeszłoby sprawdzenie.
        await ValidateAddressAsync(form, member, excludeId: 0, ct);

        if (!ModelState.IsValid)
        {
            return View(form);
        }

        var address = new MemberPaymentAddress { MemberId = form.MemberId };
        Apply(form, address);
        _db.MemberPaymentAddresses.Add(address);

        if (!await TrySaveAsync(ct))
        {
            return View(form);
        }

        TempData["Message"] = $"Dodano adres wpłaty {address.AddressLine} dla {member.FullName}.";
        return RedirectToAction(nameof(Index), new { memberId = form.MemberId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var address = await _db.MemberPaymentAddresses.FirstOrDefaultAsync(a => a.Id == id, ct);

        if (address is null)
        {
            return NotFound();
        }

        var member = await LoadMemberAsync(address.MemberId, ct);

        if (member is null)
        {
            return NotFound();
        }

        var form = ToForm(address);
        Describe(form, member);

        return View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, PaymentAddressFormViewModel form,
        CancellationToken ct)
    {
        if (id != form.Id)
        {
            return BadRequest();
        }

        var address = await _db.MemberPaymentAddresses.FirstOrDefaultAsync(a => a.Id == id, ct);

        if (address is null)
        {
            return NotFound();
        }

        // Przypisanie adresu do członka bierzemy z bazy, nie z formularza: podmiana MemberId
        // w żądaniu przeniosłaby adres pod innego członka bez żadnego śladu.
        form.MemberId = address.MemberId;
        var member = await LoadMemberAsync(address.MemberId, ct);

        if (member is null)
        {
            return NotFound();
        }

        Describe(form, member);
        await ValidateAddressAsync(form, member, excludeId: id, ct);

        if (!ModelState.IsValid)
        {
            return View(form);
        }

        Apply(form, address);

        if (!await TrySaveAsync(ct))
        {
            return View(form);
        }

        TempData["Message"] = $"Zapisano adres wpłaty {address.AddressLine} dla {member.FullName}.";
        return RedirectToAction(nameof(Index), new { memberId = address.MemberId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var address = await _db.MemberPaymentAddresses.FirstOrDefaultAsync(a => a.Id == id, ct);

        if (address is null)
        {
            return NotFound();
        }

        // Autora usunięcia stempluje ApplicationDbContext - tutaj tylko znacznik.
        address.DeletedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);

        TempData["Message"] = $"Usunięto adres wpłaty {address.AddressLine}. Dane zostały " +
                              "zachowane - rekord można przywrócić po zaznaczeniu „pokaż usunięte”.";
        return RedirectToAction(nameof(Index),
            new { memberId = address.MemberId, showDeleted = true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id, CancellationToken ct)
    {
        var address = await _db.MemberPaymentAddresses
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.Id == id && a.Member!.DeletedAt == null, ct);

        if (address is null || address.DeletedAt is null)
        {
            return NotFound();
        }

        // Ten sam adres mógł w tym czasie zostać wpisany ponownie - indeks unikalny liczy
        // tylko wiersze nieusunięte, więc przywrócenie zderzyłoby się z nim błędem bazy.
        var taken = await _db.MemberPaymentAddresses
            .AnyAsync(a => a.MemberId == address.MemberId && a.MatchKey == address.MatchKey, ct);

        if (taken)
        {
            TempData["Message"] = $"Nie przywrócono adresu {address.AddressLine}: ten sam adres " +
                                  "jest już na liście.";
            return RedirectToAction(nameof(Index),
                new { memberId = address.MemberId, showDeleted = true });
        }

        address.DeletedAt = null;
        await _db.SaveChangesAsync(ct);

        TempData["Message"] = $"Przywrócono adres wpłaty {address.AddressLine}.";
        return RedirectToAction(nameof(Index),
            new { memberId = address.MemberId, showDeleted = true });
    }

    /// <summary>
    /// Członek wraz z adresem z karty. Usunięty członek nie wchodzi - jego adresów nie ma
    /// czym zarządzać, dopóki nie zostanie przywrócony.
    /// </summary>
    private async Task<MemberContext?> LoadMemberAsync(int memberId, CancellationToken ct) =>
        await _db.Members
            .AsNoTracking()
            .Where(m => m.Id == memberId)
            .Select(m => new MemberContext(m.Id, m.FirstName + " " + m.LastName,
                m.MembershipNumber, m.Street, m.HouseNumber, m.PostalCode, m.City,
                m.AddressMatchKey))
            .FirstOrDefaultAsync(ct);

    /// <summary>
    /// Reguły, których nie wyrażają atrybuty: duplikat adresu u tego członka i adres
    /// przepisany z karty. Oba kończą się błędem walidacji, nie wyjątkiem z bazy.
    /// </summary>
    private async Task ValidateAddressAsync(PaymentAddressFormViewModel form, MemberContext member,
        int excludeId, CancellationToken ct)
    {
        var key = AddressMatchKey.Create(form.Street, form.HouseNumber, form.PostalCode, form.City);

        if (key is null)
        {
            return;
        }

        if (key == member.AddressMatchKey)
        {
            ModelState.AddModelError(string.Empty,
                "To jest adres z karty członka - import dopasuje go sam, bez wpisywania go tutaj.");
            return;
        }

        var duplicate = await _db.MemberPaymentAddresses
            .AnyAsync(a => a.MemberId == form.MemberId && a.MatchKey == key && a.Id != excludeId, ct);

        if (duplicate)
        {
            AddDuplicateError();
        }
    }

    /// <summary>
    /// Zapis z obsługą kolizji indeksu unikalnego - wyścig dwóch osób wpisujących ten sam
    /// adres kończy się błędem walidacji, a nie wyjątkiem z bazy.
    /// </summary>
    private async Task<bool> TrySaveAsync(CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (IsDuplicateAddressConflict(ex))
        {
            AddDuplicateError();
            return false;
        }
    }

    private static bool IsDuplicateAddressConflict(DbUpdateException ex) =>
        ex.InnerException is SqliteException { SqliteErrorCode: 19 } sqlite &&
        sqlite.Message.Contains("MemberPaymentAddresses.MatchKey", StringComparison.OrdinalIgnoreCase);

    private void AddDuplicateError() =>
        ModelState.AddModelError(string.Empty,
            "Ten adres jest już na liście adresów wpłat tego członka " +
            "(sprawdź także usunięte wpisy).");

    private static void Describe(PaymentAddressFormViewModel form, MemberContext member)
    {
        form.MemberName = member.FullName;
        form.MembershipNumber = member.MembershipNumber;
        form.MemberAddressLine = member.AddressLine;
    }

    private static PaymentAddressFormViewModel ToForm(MemberPaymentAddress address) => new()
    {
        Id = address.Id,
        MemberId = address.MemberId,
        Street = address.Street,
        HouseNumber = address.HouseNumber,
        PostalCode = address.PostalCode,
        City = address.City,
        PayerName = address.PayerName,
        Label = address.Label,
        Notes = address.Notes
    };

    /// <summary>Klucz dopasowania nie jest przepisywany z formularza - stempluje go kontekst.</summary>
    private static void Apply(PaymentAddressFormViewModel form, MemberPaymentAddress address)
    {
        address.Street = Trimmed(form.Street);
        address.HouseNumber = Trimmed(form.HouseNumber);
        address.PostalCode = Trimmed(form.PostalCode);
        address.City = form.City?.Trim() ?? string.Empty;
        address.PayerName = Trimmed(form.PayerName);
        address.Label = Trimmed(form.Label);
        address.Notes = Trimmed(form.Notes);
    }

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Dane członka potrzebne na tym ekranie - bez wczytywania całej encji.</summary>
    private sealed record MemberContext(int Id, string FullName, string MembershipNumber,
        string? Street, string? HouseNumber, string? PostalCode, string? City,
        string? AddressMatchKey)
    {
        public string AddressLine => Member.FormatAddress(Street, HouseNumber, PostalCode, City);
    }
}
