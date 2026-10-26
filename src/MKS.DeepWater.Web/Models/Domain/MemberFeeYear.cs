using System.ComponentModel.DataAnnotations;

namespace MKS.DeepWater.Web.Models.Domain;

/// <summary>
/// Wymiar składki dla jednego członka na jeden rok: ile osób liczyło gospodarstwo i jaka
/// stawka obowiązywała.
/// <para>
/// Istnieje osobno od wpłat, bo liczba osób jest własnością <b>członka i roku</b>, nie
/// pojedynczej wpłaty. Gdyby siedziała tylko we wpłatach, członek który w danym roku nie
/// zapłacił nic nie miałby ani zapisu wymiaru, ani kwoty docelowej - czyli nie wyszedłby
/// w zaległościach, a to jest dokładnie ten członek, dla którego zaległości się liczy.
/// </para>
/// <para>
/// <see cref="PersonCount"/> i <see cref="BaseFeeAmount"/> to <b>snapshot</b> z chwili
/// otwarcia roku. Lata zamknięte są nietykalne - pilnuje tego
/// <see cref="Data.ApplicationDbContext"/>, nie konwencja w kontrolerze.
/// </para>
/// </summary>
public class MemberFeeYear : IAuditable, ISoftDeletable
{
    public int Id { get; set; }

    public int MemberId { get; set; }
    public Member? Member { get; set; }

    [Display(Name = "Rok składkowy")]
    public int Year { get; set; }

    /// <summary>
    /// Liczba osób, za które zbierano składkę w tym roku. Ułamkowa, bo spółka realnie
    /// rozlicza gospodarstwa po pół osoby (np. 2,5).
    /// </summary>
    [Display(Name = "Liczba osób")]
    [Range(0, 999.99)]
    public decimal PersonCount { get; set; }

    /// <summary>Stawka za osobę obowiązująca w tym roku - skopiowana z <see cref="FeeRate"/>.</summary>
    [Display(Name = "Stawka za osobę")]
    [Range(0, 1_000_000)]
    public decimal BaseFeeAmount { get; set; }

    /// <summary>
    /// Kwota, jaką członek powinien wpłacić za ten rok. Wyliczana, nie przechowywana -
    /// oba czynniki są kolumnami, więc baza nadal potrafi to sumować i sortować.
    /// </summary>
    [Display(Name = "Kwota docelowa")]
    public decimal TargetAmount => PersonCount * BaseFeeAmount;

    public ICollection<FeePayment> Payments { get; set; } = new List<FeePayment>();

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }

    public bool IsDeleted => DeletedAt is not null;
}
