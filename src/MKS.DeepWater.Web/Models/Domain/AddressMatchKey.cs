using System.Globalization;
using System.Text;

namespace MKS.DeepWater.Web.Models.Domain;

/// <summary>
/// Znormalizowana postać adresu, po której import wyciągu bankowego szuka członka.
/// <para>
/// Surowych napisów porównywać nie można: wyciąg podaje adres wielkimi literami, zwykle bez
/// polskich znaków, raz z „UL." raz bez, kod pocztowy raz z myślnikiem. Klucz zdejmuje
/// te różnice i daje postać <c>kod|miejscowość|ulica|numer</c>, np. <c>81001|GDYNIA|MORSKA|14A</c>.
/// </para>
/// <para>
/// Czysta logika, bez bazy. Wynik trafia do kolumny, żeby dopasowanie importu było jednym
/// zapytaniem po indeksie, a nie wczytaniem wszystkich członków i pętlą.
/// </para>
/// </summary>
public static class AddressMatchKey
{
    /// <summary>Rozdzielnik segmentów. Układ jest pozycyjny, więc puste segmenty zostają puste.</summary>
    public const char SegmentSeparator = '|';

    /// <summary>Długość kodu pocztowego po odsianiu wszystkiego poza cyframi.</summary>
    private const int PostalCodeDigits = 5;

    /// <summary>
    /// Prefiksy ścinane z początku nazwy ulicy. Ścinane wyłącznie jako cały wyraz,
    /// inaczej „Placowa" straciłaby głowę.
    /// </summary>
    private static readonly string[] StreetPrefixes =
        ["UL", "ULICA", "AL", "ALEJA", "ALEJE", "OS", "OSIEDLE", "PL", "PLAC"];

    /// <summary>
    /// Klucz dopasowania albo <c>null</c>, gdy adres nie ma miejscowości. Adres bez
    /// miejscowości nie jest przesłanką, po której wolno cokolwiek przypisać automatem -
    /// taka wpłata ma trafić do ręcznego powiązania, nie do przypadkowego członka.
    /// </summary>
    public static string? Create(string? street, string? houseNumber, string? postalCode, string? city)
    {
        var miejscowosc = NormalizeText(city);

        if (miejscowosc.Length == 0)
        {
            return null;
        }

        var ulica = StripStreetPrefix(NormalizeText(street));
        var numer = NormalizeHouseNumber(houseNumber);
        var kod = NormalizePostalCode(postalCode);

        return string.Join(SegmentSeparator, kod, miejscowosc, ulica, numer);
    }

    /// <summary>Klucz dopasowania dla adresu zapisanego na karcie członka.</summary>
    public static string? Create(Member member) =>
        Create(member.Street, member.HouseNumber, member.PostalCode, member.City);

    /// <summary>Klucz dopasowania dla dodatkowego adresu wpłaty.</summary>
    public static string? Create(MemberPaymentAddress address) =>
        Create(address.Street, address.HouseNumber, address.PostalCode, address.City);

    /// <summary>
    /// Wielkie litery, bez diakrytyków, interpunkcja na spację, ciągi spacji zwinięte.
    /// Cyfry zostają - „3 Maja" jest nazwą ulicy.
    /// </summary>
    private static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        var pendingSeparator = false;

        foreach (var character in Decompose(value))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(character))
            {
                if (pendingSeparator && builder.Length > 0)
                {
                    builder.Append(' ');
                }

                builder.Append(character);
                pendingSeparator = false;
            }
            else
            {
                pendingSeparator = true;
            }
        }

        return builder.ToString();
    }

    private static string StripStreetPrefix(string street)
    {
        foreach (var prefix in StreetPrefixes)
        {
            if (street.Length > prefix.Length + 1
                && street.StartsWith(prefix, StringComparison.Ordinal)
                && street[prefix.Length] == ' ')
            {
                return street[(prefix.Length + 1)..];
            }
        }

        return street;
    }

    /// <summary>
    /// Numer domu bez spacji i kropek: „14 a" i „14A" to ten sam numer. Ukośnik, myślnik
    /// i ukośnik odwrotny sprowadzone do jednego znaku, bo „14/2" i „14-2" znaczą to samo
    /// mieszkanie, a różny zapis dałby dwa różne klucze.
    /// </summary>
    private static string NormalizeHouseNumber(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);

        foreach (var character in Decompose(value))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(character))
            {
                builder.Append(character);
            }
            else if (character is '/' or '-' or '\\')
            {
                builder.Append('/');
            }
        }

        return builder.ToString().Trim('/');
    }

    /// <summary>
    /// Kod pocztowy do samych cyfr i tylko wtedy, gdy wyjdzie ich dokładnie pięć.
    /// Ucięty albo zepsuty kod lepiej pominąć niż dopasowywać po nim członka.
    /// </summary>
    private static string NormalizePostalCode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var digits = new string(value.Where(char.IsAsciiDigit).ToArray());
        return digits.Length == PostalCodeDigits ? digits : string.Empty;
    }

    /// <summary>
    /// Wielkie litery i rozkład Unicode, który odczepia znaki diakrytyczne od liter.
    /// „Ł" tą drogą się nie rozkłada, więc ma jawną podmianę.
    /// </summary>
    private static string Decompose(string value) =>
        value.ToUpperInvariant().Replace('Ł', 'L').Normalize(NormalizationForm.FormD);
}
