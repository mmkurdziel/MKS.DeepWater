using System.ComponentModel.DataAnnotations;
using MKS.DeepWater.Web.Models.Domain;

namespace MKS.DeepWater.Web.Models.ViewModels;

/// <summary>Formularz dodawania i edycji pojedynczej wpłaty składki.</summary>
public class FeePaymentFormViewModel
{
    public int Id { get; set; }

    public bool IsNew => Id == 0;

    public int MemberId { get; set; }

    [Display(Name = "Rok składkowy")]
    public int FeeYear { get; set; }

    [Required(ErrorMessage = "Podaj datę wpłaty.")]
    [DataType(DataType.Date)]
    [Display(Name = "Data wpłaty")]
    public DateOnly? PaymentDate { get; set; }

    /// <summary>
    /// Kwota świadomie bez powiązania z kwotą docelową: wpłaty częściowe, raty, zaległości
    /// i dopłaty nie są wielokrotnością stawki i muszą wchodzić bez protestu.
    /// </summary>
    [Required(ErrorMessage = "Podaj kwotę wpłaty.")]
    [Range(0.01, 1_000_000, ErrorMessage = "Kwota musi być większa od zera.")]
    [Display(Name = "Kwota")]
    public decimal Amount { get; set; }

    [Display(Name = "Forma wpłaty")]
    public PaymentMethod Method { get; set; } = PaymentMethod.Transfer;

    [StringLength(50, ErrorMessage = "Numer dokumentu może mieć maksymalnie 50 znaków.")]
    [Display(Name = "Nr dokumentu")]
    public string? DocumentNumber { get; set; }

    [Range(0, 999.99, ErrorMessage = "Liczba osób musi być z zakresu 0-999,99.")]
    [Display(Name = "Osób wg wpłacającego")]
    public decimal? DeclaredPersonCount { get; set; }

    [StringLength(500, ErrorMessage = "Uwagi mogą mieć maksymalnie 500 znaków.")]
    [Display(Name = "Uwagi")]
    public string? Notes { get; set; }

    // --- Kontekst do wyświetlenia; ustawiany zawsze po stronie serwera ---

    public string MemberName { get; set; } = string.Empty;
    public string MembershipNumber { get; set; } = string.Empty;
    public decimal PersonCount { get; set; }
    public decimal BaseFeeAmount { get; set; }
    public decimal TargetAmount { get; set; }

    /// <summary>Suma pozostałych wpłat za ten rok - bez tej edytowanej.</summary>
    public decimal AlreadyPaid { get; set; }

    /// <summary>Lata, które ten członek ma otwarte - tylko do nich można księgować.</summary>
    public IReadOnlyList<int> AvailableYears { get; set; } = Array.Empty<int>();

    /// <summary>Czy wpłata pochodzi z importu wyciągu - wtedy ostrzegamy przed edycją.</summary>
    public bool FromBank { get; set; }

    public string? BankTitle { get; set; }

    public decimal OutstandingBefore => decimal.Round(TargetAmount - AlreadyPaid, 2);

    /// <summary>
    /// Reguły obejmujące kilka pól. Wywoływane jawnie z kontrolera - IValidatableObject
    /// jest przez walidator pomijany, gdy któreś pojedyncze pole jest już niepoprawne.
    /// </summary>
    public IEnumerable<ValidationResult> GetRuleViolations(DateOnly today)
    {
        if (PaymentDate is { } date && date > today)
        {
            yield return new ValidationResult(
                "Data wpłaty nie może być z przyszłości.", new[] { nameof(PaymentDate) });
        }
    }
}
