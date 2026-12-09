using System.ComponentModel.DataAnnotations;

namespace MKS.DeepWater.Web.Models.Domain;

/// <summary>
/// Członek spółki. Spółka nie zbiera PESEL-u, e-maila, daty urodzenia ani dat
/// przyjęcia i ustania członkostwa - tych pól świadomie nie ma w modelu.
/// </summary>
public class Member : IAuditable, ISoftDeletable
{
    public int Id { get; set; }

    [Required, StringLength(20)]
    [Display(Name = "Numer członkowski")]
    public string MembershipNumber { get; set; } = string.Empty;

    [Required, StringLength(100)]
    [Display(Name = "Imię")]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(100)]
    [Display(Name = "Nazwisko")]
    public string LastName { get; set; } = string.Empty;

    [StringLength(30), Phone]
    [Display(Name = "Telefon")]
    public string? PhoneNumber { get; set; }

    // --- Adres: jeden na członka, wprost na rekordzie (bez osobnej tabeli) ---

    [StringLength(150)]
    [Display(Name = "Ulica")]
    public string? Street { get; set; }

    [StringLength(20)]
    [Display(Name = "Nr domu")]
    public string? HouseNumber { get; set; }

    [StringLength(10)]
    [Display(Name = "Kod pocztowy")]
    public string? PostalCode { get; set; }

    [StringLength(100)]
    [Display(Name = "Miejscowość")]
    public string? City { get; set; }

    /// <summary>
    /// Znormalizowany adres z pól wyżej - klucz, po którym import wyciągu bankowego szuka
    /// członka. Wyliczany przy każdym zapisie w <c>SaveChanges</c>, nie wpisywany z formularza.
    /// <para>
    /// Adresy inne niż ten - np. adres dziecka, które płaci za rodzica - leżą w
    /// <see cref="PaymentAddresses"/>. Tutaj jest wyłącznie klucz adresu z karty, żeby
    /// dopasowanie importu było jednym zapytaniem po indeksie, a nie wczytaniem wszystkich
    /// członków i pętlą.
    /// </para>
    /// </summary>
    [StringLength(MemberPaymentAddress.MatchKeyMaxLength)]
    public string? AddressMatchKey { get; set; }

    [Display(Name = "Status")]
    public MemberStatus Status { get; set; } = MemberStatus.Active;

    /// <summary>
    /// Liczba osób w gospodarstwie - członek reprezentuje gospodarstwo, a składka to stawka
    /// za osobę pomnożona przez tę wartość. Ułamkowa, bo spółka realnie rozlicza gospodarstwa
    /// po pół osoby (np. 2,5).
    /// <para>
    /// Wartość <b>na dziś</b>. Przy otwarciu roku składkowego jest przepisywana do
    /// <see cref="MemberFeeYear"/> i od tej chwili rozliczenie roku opiera się na kopii -
    /// dlatego późniejsza zmiana tego pola nie rusza lat archiwalnych.
    /// </para>
    /// </summary>
    [Display(Name = "Liczba osób")]
    [Range(0, 999.99)]
    public decimal PersonCount { get; set; } = 1m;

    [StringLength(1000)]
    [Display(Name = "Uwagi")]
    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    /// <summary>Znacznik miękkiego usunięcia - rekord zostaje w bazie i można go przywrócić.</summary>
    public DateTimeOffset? DeletedAt { get; set; }

    public string? DeletedBy { get; set; }

    public bool IsDeleted => DeletedAt is not null;

    public ICollection<FeePayment> Payments { get; set; } = new List<FeePayment>();

    /// <summary>Wymiar składki po latach - jeden rekord na rok, z liczbą osób i stawką.</summary>
    public ICollection<MemberFeeYear> FeeYears { get; set; } = new List<MemberFeeYear>();

    /// <summary>
    /// Dodatkowe adresy, z których mogą przychodzić wpłaty za tego członka - adresu z karty
    /// tu nie ma, jego klucz siedzi w <see cref="AddressMatchKey"/>.
    /// </summary>
    public ICollection<MemberPaymentAddress> PaymentAddresses { get; set; } =
        new List<MemberPaymentAddress>();

    [Display(Name = "Imię i nazwisko")]
    public string FullName => $"{FirstName} {LastName}";

    /// <summary>Adres w jednej linii - pusty string, gdy adresu nie podano.</summary>
    [Display(Name = "Adres")]
    public string AddressLine => FormatAddress(Street, HouseNumber, PostalCode, City);

    /// <summary>
    /// Składanie adresu w jednym miejscu, żeby lista członków i karta członka nie
    /// rozjechały się w formatowaniu. Pomija części, których nie podano.
    /// Układ polski: "Morska 14, 81-001 Gdynia".
    /// </summary>
    public static string FormatAddress(string? street, string? houseNumber,
        string? postalCode, string? city)
    {
        var ulica = Join(" ", street, houseNumber);
        var miejscowosc = Join(" ", postalCode, city);
        return Join(", ", ulica, miejscowosc);
    }

    private static string Join(string separator, params string?[] parts) =>
        string.Join(separator, parts.Where(part => !string.IsNullOrWhiteSpace(part)));
}
