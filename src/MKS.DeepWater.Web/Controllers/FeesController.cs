using MKS.DeepWater.Web.Data;
using MKS.DeepWater.Web.Models.Domain;
using MKS.DeepWater.Web.Models.ViewModels;
using MKS.DeepWater.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MKS.DeepWater.Web.Controllers;

/// <summary>Rozliczenie składek za wybrany rok oraz ewidencja pojedynczych wpłat.</summary>
[Authorize]
public class FeesController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly MembershipFeeService _fees;

    public FeesController(ApplicationDbContext db, MembershipFeeService fees)
    {
        _db = db;
        _fees = fees;
    }

    public async Task<IActionResult> Index(int? year, bool onlyOutstanding = false,
        bool showDeleted = false, CancellationToken ct = default)
    {
        var years = await _fees.GetFeeYearsAsync(ct);
        var openYear = await _fees.GetOpenFeeYearAsync(ct);
        var selected = PickYear(year, years, openYear);

        // Cały ekran jednym zapytaniem: wiersze członków razem z ich wpłatami.
        // Iloczyn stawki i liczby osób liczy baza - właściwości wyliczanej
        // MemberFeeYear.TargetAmount nie da się przetłumaczyć na SQL.
        // Suma wpłat jest jedynym podzapytaniem; saldo i liczba rat biorą się
        // z danych, które i tak już mamy, więc nie powtarzamy go trzy razy.
        //
        // IgnoreQueryFilters() z jawnymi warunkami, a nie filtry globalne: tryb
        // „pokaż usunięte" musi odsłonić usunięte WPŁATY, nie usuniętych członków.
        // Filtry globalne działają na wszystko naraz i tego rozróżnienia nie dają.
        var rows = await _db.MemberFeeYears
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(y => y.Year == selected)
            .Where(y => y.DeletedAt == null && y.Member!.DeletedAt == null)
            .OrderBy(y => y.Member!.LastName)
            .ThenBy(y => y.Member!.FirstName)
            .Select(y => new FeeYearRow
            {
                MemberId = y.MemberId,
                MembershipNumber = y.Member!.MembershipNumber,
                FirstName = y.Member.FirstName,
                LastName = y.Member.LastName,
                Status = y.Member.Status,
                BaseFeeAmount = y.BaseFeeAmount,
                PersonCount = y.PersonCount,
                TargetAmount = y.PersonCount * y.BaseFeeAmount,
                // Suma zawsze bez usuniętych - niezależnie od tego, czy je pokazujemy.
                PaidAmount = y.Payments
                    .Where(p => p.DeletedAt == null)
                    .Sum(p => (decimal?)p.Amount) ?? 0m,
                Payments = y.Payments
                    .Where(p => showDeleted || p.DeletedAt == null)
                    .OrderBy(p => p.PaymentDate)
                    .ThenBy(p => p.Id)
                    .Select(p => new FeePaymentRow
                    {
                        Id = p.Id,
                        PaymentDate = p.PaymentDate,
                        Amount = p.Amount,
                        Method = p.Method,
                        DocumentNumber = p.DocumentNumber,
                        Notes = p.Notes,
                        Source = p.Source,
                        DeclaredPersonCount = p.DeclaredPersonCount,
                        CounterpartyName = p.CounterpartyName,
                        BankTitle = p.BankTitle,
                        DeletedAt = p.DeletedAt
                    })
                    .ToList()
            })
            .ToListAsync(ct);

        // Podsumowanie liczone z całego roku, nie z przefiltrowanej listy - inaczej
        // zaznaczenie „tylko zalegający" zmieniałoby sumy i nie dałoby się ich czytać.
        var model = new FeeYearListViewModel
        {
            Year = selected,
            AvailableYears = years,
            OnlyOutstanding = onlyOutstanding,
            ShowDeleted = showDeleted,
            MemberCount = rows.Count,
            TotalTarget = rows.Sum(r => r.TargetAmount),
            TotalPaid = rows.Sum(r => r.PaidAmount),
            NothingPaidCount = rows.Count(r => r.HasNoPayments),
            OutstandingCount = rows.Count(r => r.IsOutstanding),
            MissingDimensionCount = await _fees.CountMissingDimensionsAsync(selected, ct),
            CanOpenYear = await _fees.HasRateAsync(selected, ct),
            // Filtr po materializacji: lista liczy dziesiątki wierszy, a w SQL-u wymagałby
            // powtórzenia podzapytania o sumę wpłat.
            Rows = onlyOutstanding ? rows.Where(r => r.IsOutstanding).ToList() : rows
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> OpenYear(int year, bool onlyOutstanding = false,
        CancellationToken ct = default)
    {
        try
        {
            var result = await _fees.OpenFeeYearAsync(year, ct);

            TempData["Message"] = result.Created == 0
                ? $"Rok {year} był już otwarty dla wszystkich członków ({result.AlreadyOpen})."
                : $"Otwarto rok {year}: założono wymiar {result.Created} członkom " +
                  $"(było już {result.AlreadyOpen}).";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index), new { year, onlyOutstanding });
    }

    // --- Pojedyncza wpłata ---

    [HttpGet]
    public async Task<IActionResult> Create(int memberId, int year, CancellationToken ct)
    {
        var dimension = await LoadDimensionAsync(memberId, year, ct);
        if (dimension is null)
        {
            TempData["Error"] = $"Rok {year} nie jest otwarty dla tego członka - " +
                                "najpierw trzeba wymierzyć mu składkę za ten rok.";
            return RedirectToAction(nameof(Index), new { year });
        }

        var form = new FeePaymentFormViewModel
        {
            MemberId = memberId,
            FeeYear = year,
            PaymentDate = DateOnly.FromDateTime(DateTime.Today),
            Method = PaymentMethod.Transfer
        };

        await FillContextAsync(form, ct);
        return View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(FeePaymentFormViewModel form, CancellationToken ct)
    {
        // Rok i członek sprawdzane po stronie serwera, nie na podstawie tego, co przyszło
        // z formularza - inaczej klucz obcy wywaliłby się wyjątkiem zamiast walidacją.
        var dimension = await LoadDimensionAsync(form.MemberId, form.FeeYear, ct);
        ValidateRules(form, dimension);

        if (!ModelState.IsValid)
        {
            await FillContextAsync(form, ct);
            return View(form);
        }

        _db.FeePayments.Add(new FeePayment
        {
            MemberId = form.MemberId,
            FeeYear = form.FeeYear,
            PaymentDate = form.PaymentDate!.Value,
            Amount = form.Amount,
            Method = form.Method,
            DocumentNumber = Trimmed(form.DocumentNumber),
            DeclaredPersonCount = form.DeclaredPersonCount,
            Notes = Trimmed(form.Notes),
            Source = PaymentSource.Manual
        });

        await _db.SaveChangesAsync(ct);

        TempData["Message"] = $"Zapisano wpłatę {form.Amount:N2} zł za {form.FeeYear} " +
                              $"dla {dimension!.Member!.FullName}.";
        return RedirectToAction(nameof(Index), new { year = form.FeeYear });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var payment = await _db.FeePayments
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        if (payment is null)
        {
            return NotFound();
        }

        var form = ToForm(payment);
        await FillContextAsync(form, ct);
        return View(form);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, FeePaymentFormViewModel form,
        CancellationToken ct)
    {
        if (id != form.Id)
        {
            return BadRequest();
        }

        var payment = await _db.FeePayments.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (payment is null)
        {
            return NotFound();
        }

        // Rok wolno zmienić, ale tylko na taki, który ten członek ma otwarty.
        var dimension = await LoadDimensionAsync(payment.MemberId, form.FeeYear, ct);
        form.MemberId = payment.MemberId;
        ValidateRules(form, dimension);

        if (!ModelState.IsValid)
        {
            await FillContextAsync(form, ct);
            return View(form);
        }

        payment.FeeYear = form.FeeYear;
        payment.PaymentDate = form.PaymentDate!.Value;
        payment.Amount = form.Amount;
        payment.Method = form.Method;
        payment.DocumentNumber = Trimmed(form.DocumentNumber);
        payment.DeclaredPersonCount = form.DeclaredPersonCount;
        payment.Notes = Trimmed(form.Notes);

        await _db.SaveChangesAsync(ct);

        TempData["Message"] = $"Zapisano zmiany we wpłacie z " +
                              $"{payment.PaymentDate:yyyy-MM-dd} ({payment.Amount:N2} zł).";
        return RedirectToAction(nameof(Index), new { year = payment.FeeYear });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var payment = await _db.FeePayments.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (payment is null)
        {
            return NotFound();
        }

        // Autora usunięcia stempluje ApplicationDbContext - tutaj tylko znacznik.
        payment.DeletedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);

        TempData["Message"] = $"Usunięto wpłatę {payment.Amount:N2} zł z " +
                              $"{payment.PaymentDate:yyyy-MM-dd}. Dane zostały zachowane - " +
                              "rekord można przywrócić po zaznaczeniu „pokaż usunięte”.";
        return RedirectToAction(nameof(Index), new { year = payment.FeeYear, showDeleted = true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id, CancellationToken ct)
    {
        var payment = await _db.FeePayments
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == id && p.Member!.DeletedAt == null, ct);

        if (payment is null || payment.DeletedAt is null)
        {
            return NotFound();
        }

        payment.DeletedAt = null;
        await _db.SaveChangesAsync(ct);

        TempData["Message"] = $"Przywrócono wpłatę {payment.Amount:N2} zł z " +
                              $"{payment.PaymentDate:yyyy-MM-dd}.";
        return RedirectToAction(nameof(Index), new { year = payment.FeeYear, showDeleted = true });
    }

    /// <summary>
    /// Wymiar roku dla danego członka wraz z członkiem. Jego brak oznacza, że rok nie jest
    /// dla tego członka otwarty - i że wpłaty nie wolno zaksięgować.
    /// </summary>
    private Task<MemberFeeYear?> LoadDimensionAsync(int memberId, int year, CancellationToken ct) =>
        _db.MemberFeeYears
            .AsNoTracking()
            .Include(y => y.Member)
            .FirstOrDefaultAsync(y => y.MemberId == memberId && y.Year == year, ct)!;

    private void ValidateRules(FeePaymentFormViewModel form, MemberFeeYear? dimension)
    {
        foreach (var violation in form.GetRuleViolations(DateOnly.FromDateTime(DateTime.Today)))
        {
            foreach (var field in violation.MemberNames.DefaultIfEmpty(string.Empty))
            {
                ModelState.AddModelError(field, violation.ErrorMessage!);
            }
        }

        if (dimension is null)
        {
            ModelState.AddModelError(nameof(FeePaymentFormViewModel.FeeYear),
                $"Rok {form.FeeYear} nie jest otwarty dla tego członka - nie ma do czego " +
                "zaksięgować wpłaty.");
        }
    }

    /// <summary>
    /// Uzupełnia dane kontekstowe formularza: nazwisko, wymiar roku, sumę pozostałych wpłat
    /// i listę lat, które ten członek ma otwarte. Zawsze z bazy - nigdy z formularza.
    /// </summary>
    private async Task FillContextAsync(FeePaymentFormViewModel form, CancellationToken ct)
    {
        form.AvailableYears = await _db.MemberFeeYears
            .AsNoTracking()
            .Where(y => y.MemberId == form.MemberId)
            .Select(y => y.Year)
            .OrderByDescending(y => y)
            .ToListAsync(ct);

        var dimension = await LoadDimensionAsync(form.MemberId, form.FeeYear, ct);
        if (dimension?.Member is not null)
        {
            form.MemberName = dimension.Member.FullName;
            form.MembershipNumber = dimension.Member.MembershipNumber;
            form.PersonCount = dimension.PersonCount;
            form.BaseFeeAmount = dimension.BaseFeeAmount;
            form.TargetAmount = dimension.TargetAmount;
        }
        else
        {
            var member = await _db.Members
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == form.MemberId, ct);

            form.MemberName = member?.FullName ?? string.Empty;
            form.MembershipNumber = member?.MembershipNumber ?? string.Empty;
        }

        // Suma pozostałych wpłat - bez tej edytowanej, żeby „pozostało" miało sens.
        form.AlreadyPaid = await _db.FeePayments
            .AsNoTracking()
            .Where(p => p.MemberId == form.MemberId && p.FeeYear == form.FeeYear && p.Id != form.Id)
            .Select(p => (decimal?)p.Amount)
            .SumAsync(ct) ?? 0m;
    }

    private static FeePaymentFormViewModel ToForm(FeePayment payment) => new()
    {
        Id = payment.Id,
        MemberId = payment.MemberId,
        FeeYear = payment.FeeYear,
        PaymentDate = payment.PaymentDate,
        Amount = payment.Amount,
        Method = payment.Method,
        DocumentNumber = payment.DocumentNumber,
        DeclaredPersonCount = payment.DeclaredPersonCount,
        Notes = payment.Notes,
        FromBank = payment.Source == PaymentSource.BankCsv,
        BankTitle = payment.BankTitle
    };

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// Rok pokazywany domyślnie: otwarty rok składkowy, nie rok z kalendarza.
    /// <para>
    /// Zaległości za rok poprzedni spływają ratami jeszcze w połowie następnego roku, więc
    /// 1 stycznia rok kalendarzowy wskazywałby rok, dla którego nie ma ani stawki, ani
    /// jednej wpłaty - i ekran otwierałby się pusty.
    /// </para>
    /// </summary>
    private static int PickYear(int? requested, IReadOnlyList<int> years, int? openYear)
    {
        if (requested is not null)
        {
            return requested.Value;
        }

        if (openYear is not null)
        {
            return openYear.Value;
        }

        return years.Count > 0 ? years[0] : DateTime.Today.Year;
    }
}
