using System.ComponentModel.DataAnnotations;
using MKS.DeepWater.Web.Models.Domain;

namespace MKS.DeepWater.Web.Models.ViewModels;

/// <summary>Dane członka wraz z adresem - formularz dodawania i edycji.</summary>
public class MemberFormViewModel
{
    public int Id { get; set; }

    public bool IsNew => Id == 0;

    [Required(ErrorMessage = "Podaj numer członkowski.")]
    [StringLength(20, ErrorMessage = "Numer członkowski może mieć maksymalnie 20 znaków.")]
    [Display(Name = "Numer członkowski")]
    public string MembershipNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "Podaj imię.")]
    [StringLength(100, ErrorMessage = "Imię może mieć maksymalnie 100 znaków.")]
    [Display(Name = "Imię")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Podaj nazwisko.")]
    [StringLength(100, ErrorMessage = "Nazwisko może mieć maksymalnie 100 znaków.")]
    [Display(Name = "Nazwisko")]
    public string LastName { get; set; } = string.Empty;

    [StringLength(30, ErrorMessage = "Telefon może mieć maksymalnie 30 znaków.")]
    [Phone(ErrorMessage = "Nieprawidłowy numer telefonu.")]
    [Display(Name = "Telefon")]
    public string? PhoneNumber { get; set; }

    [Required(ErrorMessage = "Wybierz status członkostwa.")]
    [Display(Name = "Status")]
    public MemberStatus Status { get; set; } = MemberStatus.Active;

    /// <summary>
    /// Liczba osób w gospodarstwie. Ułamkowa, bo spółka realnie rozlicza gospodarstwa
    /// po pół osoby. Zero jest dopuszczalne, wartość ujemna nie.
    /// </summary>
    [Required(ErrorMessage = "Podaj liczbę osób.")]
    [Range(0, 999.99, ErrorMessage = "Liczba osób musi być z zakresu 0-999,99.")]
    [Display(Name = "Liczba osób")]
    public decimal PersonCount { get; set; } = 1m;

    [StringLength(1000, ErrorMessage = "Uwagi mogą mieć maksymalnie 1000 znaków.")]
    [Display(Name = "Uwagi")]
    public string? Notes { get; set; }

    // --- Adres (opcjonalny jako całość) ---

    [StringLength(150, ErrorMessage = "Ulica może mieć maksymalnie 150 znaków.")]
    [Display(Name = "Ulica")]
    public string? Street { get; set; }

    [StringLength(20, ErrorMessage = "Numer domu może mieć maksymalnie 20 znaków.")]
    [Display(Name = "Nr domu")]
    public string? HouseNumber { get; set; }

    [StringLength(10, ErrorMessage = "Kod pocztowy może mieć maksymalnie 10 znaków.")]
    [RegularExpression(@"^\d{2}-\d{3}$", ErrorMessage = "Kod pocztowy ma format 00-000.")]
    [Display(Name = "Kod pocztowy")]
    public string? PostalCode { get; set; }

    [StringLength(100, ErrorMessage = "Miejscowość może mieć maksymalnie 100 znaków.")]
    [Display(Name = "Miejscowość")]
    public string? City { get; set; }

    /// <summary>Czy w bloku adresowym cokolwiek wpisano.</summary>
    public bool HasAddress =>
        !string.IsNullOrWhiteSpace(Street) ||
        !string.IsNullOrWhiteSpace(HouseNumber) ||
        !string.IsNullOrWhiteSpace(PostalCode) ||
        !string.IsNullOrWhiteSpace(City);

    /// <summary>
    /// Reguły obejmujące kilka pól. Wywoływane jawnie z kontrolera - IValidatableObject
    /// jest przez walidator pomijany, gdy któreś pojedyncze pole jest już niepoprawne.
    /// </summary>
    public IEnumerable<ValidationResult> GetRuleViolations()
    {
        // Adresu można nie podawać, ale podany musi być kompletny.
        if (!HasAddress)
        {
            yield break;
        }

        if (string.IsNullOrWhiteSpace(Street))
        {
            yield return new ValidationResult("Podaj ulicę.", new[] { nameof(Street) });
        }

        if (string.IsNullOrWhiteSpace(HouseNumber))
        {
            yield return new ValidationResult("Podaj numer domu.", new[] { nameof(HouseNumber) });
        }

        if (string.IsNullOrWhiteSpace(PostalCode))
        {
            yield return new ValidationResult("Podaj kod pocztowy.", new[] { nameof(PostalCode) });
        }

        if (string.IsNullOrWhiteSpace(City))
        {
            yield return new ValidationResult("Podaj miejscowość.", new[] { nameof(City) });
        }
    }
}
