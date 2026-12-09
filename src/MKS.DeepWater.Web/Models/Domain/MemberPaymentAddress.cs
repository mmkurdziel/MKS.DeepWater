using System.ComponentModel.DataAnnotations;

namespace MKS.DeepWater.Web.Models.Domain;

/// <summary>
/// Adres, z którego może przyjść wpłata za członka - inny niż adres na karcie członka.
/// <para>
/// Część członków mieszka poza obszarem spółki, a za część - głównie starszych - płacą
/// dzieci z zupełnie innego miejsca. Import wyciągu bankowego widzi wtedy adres nadawcy,
/// który z adresem członka nie ma nic wspólnego, i bez tej tabeli nie miałby po czym
/// przypisać wpłaty.
/// </para>
/// <para>
/// To <b>nie</b> jest powrót skasowanej w zadaniu 2 tabeli adresów korespondencyjnych:
/// tamta służyła wysyłce listów, ta jest wyłącznie kluczem dopasowania importu.
/// Adres główny członka nie jest tu duplikowany - ma własny klucz na
/// <see cref="Member.AddressMatchKey"/>.
/// </para>
/// </summary>
public class MemberPaymentAddress : IAuditable, ISoftDeletable
{
    /// <summary>Zapas nad sumą długości segmentów adresu wraz z rozdzielnikami.</summary>
    public const int MatchKeyMaxLength = 300;

    public int Id { get; set; }

    public int MemberId { get; set; }
    public Member? Member { get; set; }

    // --- Adres: długości identyczne jak na karcie członka, żeby adres przepisany
    //     z karty nigdy się nie uciął ---

    [StringLength(150)]
    [Display(Name = "Ulica")]
    public string? Street { get; set; }

    [StringLength(20)]
    [Display(Name = "Nr domu")]
    public string? HouseNumber { get; set; }

    [StringLength(10)]
    [Display(Name = "Kod pocztowy")]
    public string? PostalCode { get; set; }

    /// <summary>
    /// Wymagana, w odróżnieniu od karty członka: adres bez miejscowości nie daje klucza
    /// dopasowania, więc rekord bez niej nie dopasowałby nigdy żadnej wpłaty i byłby
    /// wyłącznie śmieciem w tabeli.
    /// </summary>
    [Required, StringLength(100)]
    [Display(Name = "Miejscowość")]
    public string City { get; set; } = string.Empty;

    /// <summary>
    /// Kto płaci, np. „Anna Kowalska, córka". Opcjonalne, ale w scenariuszu „płaci dziecko"
    /// nazwisko na przelewie <b>nie</b> jest nazwiskiem członka - i to ono, nie adres, bywa
    /// jedyną przesłanką, po której człowiek rozstrzyga przypisanie.
    /// </summary>
    [StringLength(200)]
    [Display(Name = "Wpłacający")]
    public string? PayerName { get; set; }

    [StringLength(100)]
    [Display(Name = "Opis")]
    public string? Label { get; set; }

    [StringLength(500)]
    [Display(Name = "Uwagi")]
    public string? Notes { get; set; }

    /// <summary>
    /// Znormalizowany adres, po którym import szuka członka. Wyliczany przy każdym zapisie
    /// przez <see cref="AddressMatchKey"/> - nie wpisuje się go z formularza.
    /// <c>NULL</c> oznacza adres, po którym dopasować się nie da.
    /// </summary>
    [StringLength(MatchKeyMaxLength)]
    public string? MatchKey { get; set; }

    [Display(Name = "Źródło")]
    public PaymentAddressSource Source { get; set; } = PaymentAddressSource.Manual;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }

    public bool IsDeleted => DeletedAt is not null;

    /// <summary>
    /// Adres w jednej linii, składany tak samo jak na karcie członka. Typ jest w pełni
    /// kwalifikowany, bo w tej klasie „Member" jest nazwą właściwości nawigacyjnej -
    /// samo „Member.FormatAddress" celowałoby w instancję, nie w metodę statyczną.
    /// </summary>
    [Display(Name = "Adres")]
    public string AddressLine =>
        MKS.DeepWater.Web.Models.Domain.Member.FormatAddress(Street, HouseNumber, PostalCode, City);
}
