using MKS.DeepWater.Web.Data;
using MKS.DeepWater.Web.Models.ViewModels;
using MKS.DeepWater.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MKS.DeepWater.Web.Controllers;

/// <summary>Rozliczenie składek za wybrany rok.</summary>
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
        CancellationToken ct = default)
    {
        var years = await _fees.GetFeeYearsAsync(ct);
        var openYear = await _fees.GetOpenFeeYearAsync(ct);
        var selected = PickYear(year, years, openYear);

        // Cały ekran jednym zapytaniem: wiersze członków razem z ich wpłatami.
        // Iloczyn stawki i liczby osób liczy baza - właściwości wyliczanej
        // MemberFeeYear.TargetAmount nie da się przetłumaczyć na SQL.
        // Suma wpłat jest jedynym podzapytaniem; saldo i liczba rat biorą się
        // z danych, które i tak już mamy, więc nie powtarzamy go trzy razy.
        var rows = await _db.MemberFeeYears
            .AsNoTracking()
            .Where(y => y.Year == selected)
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
                PaidAmount = y.Payments.Sum(p => (decimal?)p.Amount) ?? 0m,
                Payments = y.Payments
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
                        BankTitle = p.BankTitle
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
