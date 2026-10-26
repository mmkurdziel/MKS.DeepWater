using System.ComponentModel.DataAnnotations;

namespace MKS.DeepWater.Web.Models.Domain;

/// <summary>Wpłata składki członkowskiej.</summary>
public class FeePayment : IAuditable, ISoftDeletable
{
    public int Id { get; set; }

    public int MemberId { get; set; }
    public Member? Member { get; set; }

    [Display(Name = "Rok składkowy")]
    public int FeeYear { get; set; }

    /// <summary>
    /// Wymiar roku, do którego wpłata należy. Adresowany parą
    /// (<see cref="MemberId"/>, <see cref="FeeYear"/>) - te same kolumny są kluczem obcym,
    /// więc nie ma tu kopii danych, a baza odmawia zaksięgowania wpłaty na rok,
    /// którego nikt nie otworzył.
    /// </summary>
    public MemberFeeYear? FeeYearDimension { get; set; }

    [Display(Name = "Data wpłaty")]
    public DateOnly PaymentDate { get; set; }

    /// <summary>
    /// Kwota faktycznie wpłacona. Świadomie <b>bez</b> powiązania walidacyjnego z
    /// <see cref="MemberFeeYear.TargetAmount"/>: wpłaty częściowe, raty, zaległości i dopłaty
    /// nie są wielokrotnością stawki i muszą wchodzić bez protestu.
    /// </summary>
    [Display(Name = "Kwota")]
    [Range(0.01, 1_000_000)]
    public decimal Amount { get; set; }

    [Display(Name = "Forma wpłaty")]
    public PaymentMethod Method { get; set; } = PaymentMethod.Transfer;

    /// <summary>
    /// Liczba osób, którą zadeklarował <b>wpłacający</b> - zwykle odczytana z tytułu przelewu.
    /// Celowo odrębna od <see cref="MemberFeeYear.PersonCount"/> i <b>nigdy</b> nie nadpisywana
    /// zmianą liczby osób na karcie członka: nadpisanie zatarłoby to, co napisał wpłacający,
    /// a przy rozbieżności właśnie ta wartość rozstrzyga, co poszło nie tak.
    /// </summary>
    [Display(Name = "Osób wg wpłacającego")]
    [Range(0, 999.99)]
    public decimal? DeclaredPersonCount { get; set; }

    [StringLength(50)]
    [Display(Name = "Nr dokumentu")]
    public string? DocumentNumber { get; set; }

    [StringLength(500)]
    [Display(Name = "Uwagi")]
    public string? Notes { get; set; }

    // --- Pochodzenie rekordu: ręczne wpisanie albo import wyciągu bankowego ---

    [Display(Name = "Źródło")]
    public PaymentSource Source { get; set; } = PaymentSource.Manual;

    [Display(Name = "Zaimportowano")]
    public DateTimeOffset? ImportedAt { get; set; }

    /// <summary>Data operacji z wyciągu - dzień, w którym wpłacający wykonał przelew.</summary>
    public DateOnly? BankOperationDate { get; set; }

    /// <summary>Data księgowania z wyciągu - bywa późniejsza od daty operacji.</summary>
    public DateOnly? BankBookingDate { get; set; }

    [StringLength(200)]
    [Display(Name = "Wpłacający")]
    public string? CounterpartyName { get; set; }

    [StringLength(34)]
    [Display(Name = "Rachunek wpłacającego")]
    public string? CounterpartyAccount { get; set; }

    /// <summary>
    /// Tytuł przelewu, już sklejony z czterech pól wyciągu po 35 znaków.
    /// Zachowany w oryginale, bo przy wpłacie wniesionej przez inną osobę niż członek
    /// to jedyna przesłanka, po której człowiek może rozstrzygnąć przypisanie.
    /// </summary>
    [StringLength(160)]
    [Display(Name = "Tytuł przelewu")]
    public string? BankTitle { get; set; }

    /// <summary>
    /// SHA-256 wiersza wyciągu, szesnastkowo. Wyciąg nie ma własnego identyfikatora operacji,
    /// więc to jedyny sposób, żeby powtórny import tego samego pliku nie zdublował wpłat.
    /// Wpłaty wpisane ręcznie hasza nie mają - indeks unikalny pomija <c>NULL</c>.
    /// </summary>
    [StringLength(64)]
    public string? BankRowHash { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }

    public bool IsDeleted => DeletedAt is not null;
}
