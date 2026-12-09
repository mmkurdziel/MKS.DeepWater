using MKS.DeepWater.Web.Models.Domain;

namespace MKS.DeepWater.Web.Models.ViewModels;

/// <summary>Lista adresów wpłat jednego członka.</summary>
public class PaymentAddressListViewModel
{
    public int MemberId { get; set; }
    public string MemberName { get; set; } = string.Empty;
    public string MembershipNumber { get; set; } = string.Empty;

    /// <summary>Adres z karty członka - dopasowuje się bez wpisywania go na tej liście.</summary>
    public string MemberAddressLine { get; set; } = string.Empty;

    /// <summary>
    /// Klucz adresu z karty. Pokazywany wprost, bo gdy jest pusty, adres z karty nie
    /// dopasuje żadnego przelewu - i lepiej, żeby było to widać tu niż przy imporcie.
    /// </summary>
    public string? MemberAddressMatchKey { get; set; }

    public bool ShowDeleted { get; set; }

    public IReadOnlyList<PaymentAddressListItem> Items { get; set; } =
        Array.Empty<PaymentAddressListItem>();

    public int TotalCount => Items.Count;
}

/// <summary>Jeden wiersz listy adresów wpłat.</summary>
public class PaymentAddressListItem
{
    public int Id { get; set; }

    public string? Street { get; set; }
    public string? HouseNumber { get; set; }
    public string? PostalCode { get; set; }
    public string City { get; set; } = string.Empty;

    public string? PayerName { get; set; }
    public string? Label { get; set; }
    public string? Notes { get; set; }
    public string? MatchKey { get; set; }
    public PaymentAddressSource Source { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }

    public bool IsDeleted => DeletedAt is not null;

    /// <summary>
    /// Adres składany po odczycie z bazy, nie w zapytaniu - konkatenacja w SQL-u z wartościami
    /// NULL dałaby pusty wynik dla adresu wpisanego częściowo. Tak samo jak na liście członków.
    /// </summary>
    public string AddressLine => Member.FormatAddress(Street, HouseNumber, PostalCode, City);
}
