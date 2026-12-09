using System.ComponentModel.DataAnnotations;

namespace MKS.DeepWater.Web.Models.ViewModels;

/// <summary>Formularz dodawania i edycji jednego adresu wpłaty członka.</summary>
public class PaymentAddressFormViewModel
{
    public int Id { get; set; }

    public bool IsNew => Id == 0;

    public int MemberId { get; set; }

    /// <summary>
    /// Ulica jest opcjonalna, w odróżnieniu od numeru domu i miejscowości: we wsiach bez
    /// nazw ulic adres to sama miejscowość i numer („Mieroszyno 12").
    /// </summary>
    [StringLength(150, ErrorMessage = "Ulica może mieć maksymalnie 150 znaków.")]
    [Display(Name = "Ulica")]
    public string? Street { get; set; }

    [Required(ErrorMessage = "Podaj numer domu.")]
    [StringLength(20, ErrorMessage = "Numer domu może mieć maksymalnie 20 znaków.")]
    [Display(Name = "Nr domu")]
    public string? HouseNumber { get; set; }

    /// <summary>
    /// Wymagany, choć na karcie członka adres wolno zostawić pusty. Klucz dopasowania
    /// składa się z kodu, miejscowości, ulicy i numeru - adres bez kodu nie zgodzi się
    /// z adresem z wyciągu, który kod podaje, i przelew przepadnie do ręcznego powiązania.
    /// </summary>
    [Required(ErrorMessage = "Podaj kod pocztowy.")]
    [StringLength(10, ErrorMessage = "Kod pocztowy może mieć maksymalnie 10 znaków.")]
    [RegularExpression(@"^\d{2}-\d{3}$", ErrorMessage = "Kod pocztowy ma format 00-000.")]
    [Display(Name = "Kod pocztowy")]
    public string? PostalCode { get; set; }

    [Required(ErrorMessage = "Podaj miejscowość.")]
    [StringLength(100, ErrorMessage = "Miejscowość może mieć maksymalnie 100 znaków.")]
    [Display(Name = "Miejscowość")]
    public string? City { get; set; }

    [StringLength(200, ErrorMessage = "Wpłacający może mieć maksymalnie 200 znaków.")]
    [Display(Name = "Wpłacający")]
    public string? PayerName { get; set; }

    [StringLength(100, ErrorMessage = "Opis może mieć maksymalnie 100 znaków.")]
    [Display(Name = "Opis")]
    public string? Label { get; set; }

    [StringLength(500, ErrorMessage = "Uwagi mogą mieć maksymalnie 500 znaków.")]
    [Display(Name = "Uwagi")]
    public string? Notes { get; set; }

    // --- Kontekst do wyświetlenia; ustawiany zawsze po stronie serwera ---

    public string MemberName { get; set; } = string.Empty;
    public string MembershipNumber { get; set; } = string.Empty;

    /// <summary>Adres z karty członka - ten dopasowuje się sam, bez wpisywania go tutaj.</summary>
    public string MemberAddressLine { get; set; } = string.Empty;
}
