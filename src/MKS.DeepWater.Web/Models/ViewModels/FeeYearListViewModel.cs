using MKS.DeepWater.Web.Models.Domain;

namespace MKS.DeepWater.Web.Models.ViewModels;

/// <summary>
/// Rozliczenie składek za jeden rok: płaska lista członków, a pod każdym wierszem
/// jego wpłaty.
/// </summary>
public class FeeYearListViewModel
{
    /// <summary>Rok pokazywany na ekranie.</summary>
    public int Year { get; init; }

    /// <summary>
    /// Lata do listy rozwijanej - liczone z <b>wymiarów</b>, nie z wpłat. Rok dopiero
    /// otwarty, w którym nikt jeszcze nie wpłacił, przy liczeniu z wpłat zniknąłby z filtra,
    /// a to jest rok, który interesuje najbardziej.
    /// </summary>
    public IReadOnlyList<int> AvailableYears { get; init; } = Array.Empty<int>();

    /// <summary>Czy pokazywać wyłącznie członków z zaległością.</summary>
    public bool OnlyOutstanding { get; init; }

    /// <summary>Czy w szczegółach wiersza pokazywać także wpłaty usunięte miękko.</summary>
    public bool ShowDeleted { get; init; }

    /// <summary>Wiersze po zastosowaniu filtra - to, co widać w tabeli.</summary>
    public IReadOnlyList<FeeYearRow> Rows { get; init; } = Array.Empty<FeeYearRow>();

    // --- Podsumowanie liczone z CAŁEGO roku, nie z przefiltrowanej listy ---

    public int MemberCount { get; init; }
    public decimal TotalTarget { get; init; }
    public decimal TotalPaid { get; init; }
    public decimal TotalOutstanding => TotalTarget - TotalPaid;

    /// <summary>Ilu członków nie wpłaciło ani złotówki.</summary>
    public int NothingPaidCount { get; init; }

    /// <summary>Ilu członków ma cokolwiek do dopłacenia (brak wpłaty też się liczy).</summary>
    public int OutstandingCount { get; init; }

    /// <summary>
    /// Ilu członków z obowiązkiem składkowym nie ma wymiaru na ten rok - np. dopisanych
    /// po otwarciu roku. To inny stan niż brak wpłaty i nie miesza się z nim w tabeli.
    /// </summary>
    public int MissingDimensionCount { get; init; }

    /// <summary>Czy na ten rok jest uchwalona stawka, czyli czy da się go otworzyć.</summary>
    public bool CanOpenYear { get; init; }

    public bool IsEmpty => MemberCount == 0;
}

/// <summary>Jeden członek w rozliczeniu roku.</summary>
public class FeeYearRow
{
    public int MemberId { get; init; }
    public string MembershipNumber { get; init; } = string.Empty;
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public MemberStatus Status { get; init; }

    /// <summary>Stawka za osobę z <b>wymiaru roku</b>, nie z dzisiejszego słownika stawek.</summary>
    public decimal BaseFeeAmount { get; init; }

    public decimal PersonCount { get; init; }

    /// <summary>
    /// Stawka razy liczba osób. Liczone przez bazę w tym samym zapytaniu co reszta wiersza -
    /// właściwości wyliczanej <see cref="MemberFeeYear.TargetAmount"/> nie da się
    /// przetłumaczyć na SQL, więc w zapytaniu stoi iloczyn kolumn.
    /// </summary>
    public decimal TargetAmount { get; init; }

    public decimal PaidAmount { get; init; }

    public List<FeePaymentRow> Payments { get; init; } = new();

    /// <summary>Liczba wpłat, które realnie się liczą - usunięte miękko nie.</summary>
    public int PaymentCount => Payments.Count(p => !p.IsDeleted);

    public bool HasNoPayments => PaymentCount == 0;

    /// <summary>
    /// Ile zostało do zapłaty; ujemne przy nadpłacie. Zaokrąglone do groszy, bo SQLite
    /// trzyma kwoty jako liczby zmiennoprzecinkowe i bez tego porównanie z zerem potrafi
    /// zapalić zaległość na ułamek grosza.
    /// </summary>
    public decimal Outstanding => decimal.Round(TargetAmount - PaidAmount, 2);

    public bool IsOutstanding => Outstanding > 0m;
    public bool IsUnderpaid => IsOutstanding && !HasNoPayments;
    public bool IsOverpaid => Outstanding < 0m;
    public bool IsSettled => Outstanding == 0m;

    public string FullName => $"{FirstName} {LastName}";

    /// <summary>
    /// Trzy stany, nie dwa: „nic nie wpłacił" i „nie dopłacił" to różne sprawy i w obu
    /// robi się co innego.
    /// </summary>
    public string RowCss => HasNoPayments ? "table-danger" : IsUnderpaid ? "table-warning" : string.Empty;

    public string StateLabel => HasNoPayments
        ? "Brak wpłat"
        : IsUnderpaid ? "Niedopłata"
        : IsOverpaid ? "Nadpłata"
        : "Opłacone";

    public string StateBadgeCss => HasNoPayments
        ? "text-bg-danger"
        : IsUnderpaid ? "text-bg-warning"
        : IsOverpaid ? "text-bg-info"
        : "text-bg-success";
}

/// <summary>Pojedyncza wpłata w rozwijanych szczegółach wiersza.</summary>
public class FeePaymentRow
{
    public int Id { get; init; }
    public DateOnly PaymentDate { get; init; }
    public decimal Amount { get; init; }
    public PaymentMethod Method { get; init; }
    public string? DocumentNumber { get; init; }
    public string? Notes { get; init; }
    public PaymentSource Source { get; init; }

    /// <summary>Liczba osób zadeklarowana przez wpłacającego - wypełniana przez import.</summary>
    public decimal? DeclaredPersonCount { get; init; }

    public string? CounterpartyName { get; init; }
    public string? BankTitle { get; init; }

    public DateTimeOffset? DeletedAt { get; init; }

    public bool IsDeleted => DeletedAt is not null;

    public bool FromBank => Source == PaymentSource.BankCsv;
}
