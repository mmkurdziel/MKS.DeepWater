using MKS.DeepWater.Web.Data;
using MKS.DeepWater.Web.Models.Domain;
using Microsoft.EntityFrameworkCore;

namespace MKS.DeepWater.Web.Services;

/// <summary>Skutek otwarcia roku składkowego.</summary>
/// <param name="Year">Rok, który otwierano.</param>
/// <param name="Created">Ile wymiarów faktycznie założono.</param>
/// <param name="AlreadyOpen">Ile członków miało wymiar już wcześniej.</param>
public sealed record OpenFeeYearResult(int Year, int Created, int AlreadyOpen);

/// <summary>
/// Skutek przepisania liczby osób z karty członka do wymiaru otwartego roku.
/// Służy do pokazania człowiekowi, co dokładnie zmieniła jego edycja.
/// </summary>
public sealed record FeeYearSyncResult(
    int Year,
    decimal PersonCountBefore,
    decimal PersonCountAfter,
    decimal TargetBefore,
    decimal TargetAfter);

/// <summary>
/// Reguły składkowe w jednym miejscu: który rok jest otwarty, jak się rok otwiera i co się
/// dzieje z wymiarem, gdy na karcie członka zmieni się liczba osób.
/// <para>
/// Osobna klasa, a nie kod w kontrolerze, bo tych samych reguł będzie potrzebował import
/// wyciągu bankowego, który nie przechodzi przez żaden kontroler.
/// </para>
/// </summary>
public class MembershipFeeService
{
    private readonly ApplicationDbContext _db;

    public MembershipFeeService(ApplicationDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Otwarty rok składkowy = najwyższy rok, dla którego uchwalono stawkę.
    /// <para>
    /// Świadomie <b>nie</b> <see cref="DateTime.Today"/>: zaległości za rok poprzedni spływają
    /// ratami jeszcze w połowie następnego roku, więc rok z kalendarza potrafi wskazywać rok,
    /// dla którego nie ma ani stawki, ani jednej wpłaty. Kaskada liczby osób trafiłaby wtedy
    /// w pustkę, a użytkownik zobaczyłby "zapisano" i uznał, że zadziałało.
    /// </para>
    /// </summary>
    public async Task<int?> GetOpenFeeYearAsync(CancellationToken ct) =>
        await _db.FeeRates
            .AsNoTracking()
            .OrderByDescending(rate => rate.Year)
            .Select(rate => (int?)rate.Year)
            .FirstOrDefaultAsync(ct);

    /// <summary>
    /// Lata, dla których istnieje rozliczenie - do listy rozwijanej filtra, malejąco.
    /// <para>
    /// Liczone z <b>wymiarów</b>, a nie z wpłat. Rok dopiero otwarty, w którym nikt jeszcze
    /// nie wpłacił, przy liczeniu z wpłat zniknąłby z filtra - a to jest ten rok, który
    /// w styczniu interesuje najbardziej. Klucz obcy gwarantuje, że każda wpłata ma wymiar,
    /// więc lata z wymiarów zawsze obejmują lata z wpłatami.
    /// </para>
    /// <para>
    /// Otwarty rok jest dokładany nawet bez wymiarów - inaczej nie dałoby się wejść na ekran
    /// roku, którego jeszcze nikt nie otworzył, i nacisnąć tam „otwórz rok".
    /// </para>
    /// </summary>
    public async Task<IReadOnlyList<int>> GetFeeYearsAsync(CancellationToken ct)
    {
        var years = await _db.MemberFeeYears
            .AsNoTracking()
            .Select(y => y.Year)
            .Distinct()
            .ToListAsync(ct);

        var openYear = await GetOpenFeeYearAsync(ct);
        if (openYear is not null && !years.Contains(openYear.Value))
        {
            years.Add(openYear.Value);
        }

        years.Sort((a, b) => b.CompareTo(a));
        return years;
    }

    /// <summary>
    /// Ilu członków z obowiązkiem składkowym nie ma wymiaru na wskazany rok - np. dopisanych
    /// po jego otwarciu. Bez tej liczby taki członek znikałby z rozliczenia bez śladu.
    /// </summary>
    public Task<int> CountMissingDimensionsAsync(int year, CancellationToken ct) =>
        _db.Members
            .AsNoTracking()
            .Where(m => MemberStatusExtensions.FeeOwing.Contains(m.Status))
            .CountAsync(m => !_db.MemberFeeYears
                .IgnoreQueryFilters()
                .Any(y => y.MemberId == m.Id && y.Year == year), ct);

    /// <summary>Czy na wskazany rok jest uchwalona stawka, czyli czy da się go otworzyć.</summary>
    public Task<bool> HasRateAsync(int year, CancellationToken ct) =>
        _db.FeeRates.AsNoTracking().AnyAsync(r => r.Year == year, ct);

    /// <summary>
    /// Zakłada wymiar składki na wskazany rok każdemu członkowi, który jeszcze go nie ma:
    /// liczba osób przepisana z karty, stawka ze stawki rocznej. To jest moment, w którym
    /// liczba osób "wpisuje się pierwszy raz z karty członka".
    /// <para>
    /// Idempotentna - uruchomiona dwa razy nie zdubluje niczego. Zapis bez pętli z zapytaniem:
    /// jedno zapytanie po członków bez wymiaru, jeden <c>AddRange</c>, jeden <c>SaveChanges</c>.
    /// </para>
    /// </summary>
    /// <exception cref="InvalidOperationException">Gdy na ten rok nie ma uchwalonej stawki.</exception>
    public async Task<OpenFeeYearResult> OpenFeeYearAsync(int year, CancellationToken ct)
    {
        var rate = await _db.FeeRates
            .AsNoTracking()
            .Where(r => r.Year == year)
            .Select(r => (decimal?)r.AmountPerPerson)
            .FirstOrDefaultAsync(ct);

        if (rate is null)
        {
            throw new InvalidOperationException(
                $"Nie można otworzyć roku {year}: brak uchwalonej stawki za osobę na ten rok.");
        }

        // Wymiary usuniętych członków też się liczą - inaczej próba założenia drugiego
        // wpadłaby na ograniczenie unikalności pary (członek, rok).
        var toOpen = await _db.Members
            .AsNoTracking()
            .Where(m => MemberStatusExtensions.FeeOwing.Contains(m.Status))
            .Where(m => !_db.MemberFeeYears
                .IgnoreQueryFilters()
                .Any(y => y.MemberId == m.Id && y.Year == year))
            .Select(m => new { m.Id, m.PersonCount })
            .ToListAsync(ct);

        var owing = await _db.Members
            .AsNoTracking()
            .CountAsync(m => MemberStatusExtensions.FeeOwing.Contains(m.Status), ct);

        if (toOpen.Count == 0)
        {
            return new OpenFeeYearResult(year, Created: 0, AlreadyOpen: owing);
        }

        _db.MemberFeeYears.AddRange(toOpen.Select(m => new MemberFeeYear
        {
            MemberId = m.Id,
            Year = year,
            PersonCount = m.PersonCount,
            BaseFeeAmount = rate.Value
        }));

        await _db.SaveChangesAsync(ct);

        return new OpenFeeYearResult(year, Created: toOpen.Count,
            AlreadyOpen: owing - toOpen.Count);
    }

    /// <summary>
    /// Przepisuje liczbę osób z karty członka do wymiaru <b>otwartego</b> roku.
    /// Zwraca <c>null</c>, gdy nie ma czego zmieniać: brak otwartego roku, członek nie ma
    /// wymiaru na ten rok albo wartość już się zgadza.
    /// <para>
    /// Lata wcześniejsze nie są tu nawet czytane - ich nietykalność wynika z tego, że są
    /// osobnymi rekordami, a dodatkowo pilnuje jej
    /// <see cref="ClosedFeeYearException"/> w <see cref="ApplicationDbContext"/>.
    /// </para>
    /// <para>
    /// Zmiana jest tylko nanoszona na kontekst - zapisuje ją wywołujący, w tej samej
    /// transakcji co edycję członka.
    /// </para>
    /// </summary>
    public async Task<FeeYearSyncResult?> SyncOpenYearPersonCountAsync(Member member,
        CancellationToken ct)
    {
        var openYear = await GetOpenFeeYearAsync(ct);
        if (openYear is null)
        {
            return null;
        }

        var dimension = await _db.MemberFeeYears
            .FirstOrDefaultAsync(y => y.MemberId == member.Id && y.Year == openYear.Value, ct);

        if (dimension is null || dimension.PersonCount == member.PersonCount)
        {
            return null;
        }

        var before = dimension.PersonCount;
        var targetBefore = dimension.TargetAmount;

        dimension.PersonCount = member.PersonCount;

        return new FeeYearSyncResult(dimension.Year, before, dimension.PersonCount,
            targetBefore, dimension.TargetAmount);
    }
}
