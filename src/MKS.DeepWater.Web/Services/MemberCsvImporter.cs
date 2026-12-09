using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MKS.DeepWater.Web.Models.Domain;

namespace MKS.DeepWater.Web.Services;

/// <summary>
/// Zamienia arkusz z listą członków na rekordy, które mają trafić do bazy. Czysta logika,
/// bez bazy i bez plików - dzięki temu całe mapowanie da się przetestować na wymyślonych
/// wierszach, a prawdziwy arkusz nigdy nie trafia do repozytorium.
/// </summary>
public static partial class MemberCsvImporter
{
    private const char Delimiter = ';';

    /// <summary>Znacznik w kolumnie adresu płatności: wpłata idzie z adresu z karty członka.</summary>
    private const string MainAddressMarker = "główny";

    private static readonly string[] RequiredColumns =
        ["Nazwisko", "Imię", "Ulica", "Nr domu", "Kod pocztowy", "Miejscowość"];

    /// <summary>
    /// Kolumny świadomie pomijane: numer porządkowy arkusza nie jest identyfikatorem,
    /// „Pewność" to robocza notatka autora arkusza, a telefonów w pliku nie ma.
    /// </summary>
    private static readonly string[] IgnoredColumns = ["Nr", "Lp", "Pewność", "Telefon"];

    public static MemberImportPlan Build(string csvText)
    {
        var plan = new MemberImportPlan();
        var lines = SplitLines(csvText);

        if (lines.Count == 0)
        {
            plan.Errors.Add("Plik jest pusty.");
            return plan;
        }

        var header = ParseRow(lines[0]).Select(h => h.Trim()).ToList();
        var missing = RequiredColumns
            .Where(column => IndexOf(header, column) < 0)
            .ToList();

        if (missing.Count > 0)
        {
            plan.Errors.Add($"Brak wymaganych kolumn: {string.Join(", ", missing)}.");
            return plan;
        }

        plan.IgnoredColumns.AddRange(header.Where(h => IgnoredColumns.Contains(h, StringComparer.OrdinalIgnoreCase)));

        // Numer wiersza liczony tak, jak widzi go człowiek w arkuszu: nagłówek to wiersz 1.
        for (var i = 1; i < lines.Count; i++)
        {
            var cells = ParseRow(lines[i]);

            if (cells.All(cell => string.IsNullOrWhiteSpace(cell)))
            {
                continue;
            }

            BuildItem(plan, header, cells, rowNumber: i + 1);
        }

        return plan;
    }

    private static void BuildItem(MemberImportPlan plan, List<string> header, List<string> cells,
        int rowNumber)
    {
        var lastName = Cell(header, cells, "Nazwisko");
        var firstName = Cell(header, cells, "Imię");

        if (string.IsNullOrWhiteSpace(lastName) || string.IsNullOrWhiteSpace(firstName))
        {
            plan.Errors.Add($"Wiersz {rowNumber}: brak imienia lub nazwiska - wiersz pominięty.");
            return;
        }

        var item = new MemberImportItem(rowNumber);
        var city = Cell(header, cells, "Miejscowość");
        var postalCode = Cell(header, cells, "Kod pocztowy");
        var houseNumber = Cell(header, cells, "Nr domu");

        item.Member.LastName = lastName!;
        item.Member.FirstName = firstName!;
        item.Member.Street = Cell(header, cells, "Ulica");
        item.Member.HouseNumber = houseNumber;
        item.Member.PostalCode = postalCode;
        item.Member.City = city;
        item.Member.PersonCount = ReadPersonCount(plan, item, Cell(header, cells, "Udziały"));
        item.Member.Notes = Cell(header, cells, "Uwagi");

        if (string.IsNullOrWhiteSpace(city))
        {
            item.Warnings.Add("brak miejscowości - adres z karty nie dopasuje żadnej wpłaty");
        }

        if (!string.IsNullOrWhiteSpace(postalCode) && !PostalCodePattern().IsMatch(postalCode!))
        {
            item.Warnings.Add($"kod pocztowy „{postalCode}\" nie ma formatu 00-000 - " +
                              "nie wejdzie do klucza dopasowania");
        }

        var payer = Cell(header, cells, "Osoby powiązane");
        AddFormerAddress(item, Cell(header, cells, "Dawny adres"), postalCode, city, houseNumber);
        var hasOwnAddress = AddPaymentAddress(item, Cell(header, cells, "Adres płatności"), payer);

        // Nazwisko wpłacającego bez własnego adresu nie ma gdzie usiąść jako rekord, a jest
        // jedyną przesłanką przy ręcznym wiązaniu przelewu od syna czy siostry - zostaje w uwagach.
        if (!string.IsNullOrWhiteSpace(payer) && !hasOwnAddress)
        {
            item.Member.Notes = Join(item.Member.Notes, $"Płaci: {payer}");
        }

        RemoveRedundantAddresses(item);
        plan.Items.Add(item);
    }

    /// <summary>
    /// Dawny numer domu sprzed nadania nazw ulicom. Zlecenia stałe i szablony przelewów
    /// w bankowości członków niosą właśnie ten adres, więc bez niego wpłaty z 2025 roku
    /// nie dopasują się do nikogo. Miejscowość i kod są te same co dziś - zmieniło się
    /// nazewnictwo ulic, nie kod pocztowy.
    /// </summary>
    private static void AddFormerAddress(MemberImportItem item, string? formerNumber,
        string? postalCode, string? city, string? currentNumber)
    {
        if (string.IsNullOrWhiteSpace(formerNumber))
        {
            return;
        }

        if (string.Equals(formerNumber, currentNumber, StringComparison.OrdinalIgnoreCase))
        {
            item.Warnings.Add("dawny numer domu jest taki sam jak obecny - pominięty");
            return;
        }

        item.PaymentAddresses.Add(new MemberPaymentAddress
        {
            HouseNumber = formerNumber,
            PostalCode = postalCode,
            City = city ?? string.Empty,
            Label = "dawny numer domu"
        });
    }

    /// <summary>
    /// Kolumna „Adres płatności" miesza trzy rzeczy: znacznik „główny" (wpłata z adresu
    /// z karty - nie ma czego zapisywać), pełny adres i samą nazwę miejscowości.
    /// </summary>
    /// <returns>Czy powstał rekord adresu z tej kolumny.</returns>
    private static bool AddPaymentAddress(MemberImportItem item, string? value, string? payer)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            string.Equals(value.Trim(), MainAddressMarker, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var text = value.Trim();

        if (text.Contains(','))
        {
            var parsed = FullAddressPattern().Match(text);

            if (!parsed.Success)
            {
                item.Warnings.Add($"nie udało się rozbić adresu płatności „{text}\" - " +
                                  "wpisz go ręcznie na karcie członka");
                return false;
            }

            item.PaymentAddresses.Add(new MemberPaymentAddress
            {
                Street = parsed.Groups["street"].Value.Trim(),
                HouseNumber = parsed.Groups["house"].Value.Trim(),
                PostalCode = parsed.Groups["postal"].Value,
                City = parsed.Groups["city"].Value.Trim(),
                PayerName = payer,
                Label = "adres płatności z arkusza"
            });

            return true;
        }

        // Sama miejscowość nie dopasuje przelewu: wyciąg podaje pełny adres nadawcy, więc
        // klucze się nie zrównają. Rekord i tak powstaje - widać go na karcie przy ręcznym
        // wiązaniu, a ulicę i numer da się dopisać w formularzu, gdy będą znane.
        item.PaymentAddresses.Add(new MemberPaymentAddress
        {
            City = text,
            PayerName = payer,
            Label = "tylko miejscowość - adres niepełny"
        });

        item.Warnings.Add($"adres płatności to sama miejscowość („{text}\") - " +
                          "nie dopasuje wpłaty automatycznie, uzupełnij ulicę i numer");

        return true;
    }

    /// <summary>
    /// Zdejmuje adresy, których nie ma po co trzymać: powtórzony klucz u tego samego członka
    /// odbiłby się o indeks unikalny, a adres równy adresowi z karty i tak dopasowuje się sam.
    /// </summary>
    private static void RemoveRedundantAddresses(MemberImportItem item)
    {
        var memberKey = AddressMatchKey.Create(item.Member);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (var i = item.PaymentAddresses.Count - 1; i >= 0; i--)
        {
            var address = item.PaymentAddresses[i];
            var key = AddressMatchKey.Create(address);

            if (key is null)
            {
                continue;
            }

            if (key == memberKey)
            {
                item.Warnings.Add($"adres wpłaty „{address.AddressLine}\" jest taki sam jak " +
                                  "adres z karty - pominięty");
                item.PaymentAddresses.RemoveAt(i);
                continue;
            }

            if (!seen.Add(key))
            {
                item.Warnings.Add($"adres wpłaty „{address.AddressLine}\" powtarza się " +
                                  "w tym wierszu - pominięty");
                item.PaymentAddresses.RemoveAt(i);
            }
        }
    }

    private static decimal ReadPersonCount(MemberImportPlan plan, MemberImportItem item, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            item.Warnings.Add("brak liczby osób w gospodarstwie - wpisane 0, uzupełnij na karcie " +
                              "(inaczej składka za ten rok wyjdzie zerowa)");
            return 0m;
        }

        var text = value.Trim().Replace(',', '.');

        if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            || parsed < 0)
        {
            item.Warnings.Add($"liczba osób „{value}\" nie jest liczbą - wpisane 0");
            return 0m;
        }

        return parsed;
    }

    private static string? Join(string? existing, string addition) =>
        string.IsNullOrWhiteSpace(existing) ? addition : $"{existing.Trim()} {addition}";

    private static string? Cell(List<string> header, List<string> cells, string column)
    {
        var index = IndexOf(header, column);

        if (index < 0 || index >= cells.Count)
        {
            return null;
        }

        var value = cells[index].Trim();
        return value.Length == 0 ? null : value;
    }

    private static int IndexOf(List<string> header, string column) =>
        header.FindIndex(h => h.Equals(column, StringComparison.OrdinalIgnoreCase));

    private static List<string> SplitLines(string text) =>
        text.TrimStart('﻿')
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n')
            .Where(line => line.Length > 0)
            .ToList();

    /// <summary>Parsowanie wiersza z obsługą cudzysłowów - uwagi bywają z przecinkami.</summary>
    private static List<string> ParseRow(string line)
    {
        var cells = new List<string>();
        var builder = new StringBuilder();
        var quoted = false;

        for (var i = 0; i < line.Length; i++)
        {
            var character = line[i];

            if (character == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                {
                    builder.Append('"');
                    i++;
                }
                else
                {
                    quoted = !quoted;
                }
            }
            else if (character == Delimiter && !quoted)
            {
                cells.Add(builder.ToString());
                builder.Clear();
            }
            else
            {
                builder.Append(character);
            }
        }

        cells.Add(builder.ToString());
        return cells;
    }

    [GeneratedRegex(@"^\d{2}-\d{3}$")]
    private static partial Regex PostalCodePattern();

    /// <summary>
    /// „ul. Kwiatowa 3, 02-495 Warszawa" i warianty: bez spacji po skrócie, numer z literą
    /// lub ukośnikiem, miejscowość dwuwyrazowa. Nazwa ulicy z cyfrą („3 Maja") się tu nie
    /// zmieści - taki wiersz trafia do ostrzeżeń zamiast do zgadywania.
    /// </summary>
    [GeneratedRegex(@"^(?:(?:ul|ulica|al|aleja|os|osiedle|pl|plac)\.?\s*)?" +
                    @"(?<street>[^,\d]+?)\s*" +
                    @"(?<house>\d+[A-Za-zĄĆĘŁŃÓŚŹŻąćęłńóśźż]?(?:[/\\-]\d+[A-Za-zĄĆĘŁŃÓŚŹŻąćęłńóśźż]?)?)" +
                    @"\s*,\s*(?<postal>\d{2}-\d{3})\s+(?<city>.+)$",
        RegexOptions.IgnoreCase)]
    private static partial Regex FullAddressPattern();
}

/// <summary>Plan importu: co powstanie, czego nie dało się wczytać i na co uważać.</summary>
public sealed class MemberImportPlan
{
    public List<MemberImportItem> Items { get; } = [];

    /// <summary>Problemy, przez które wiersz w ogóle nie wszedł do planu.</summary>
    public List<string> Errors { get; } = [];

    /// <summary>Kolumny arkusza, których import świadomie nie czyta.</summary>
    public List<string> IgnoredColumns { get; } = [];

    public int AddressCount => Items.Sum(item => item.PaymentAddresses.Count);

    public int WarningCount => Items.Sum(item => item.Warnings.Count);
}

/// <summary>Jeden wiersz arkusza przełożony na rekordy.</summary>
public sealed class MemberImportItem
{
    public MemberImportItem(int rowNumber) => RowNumber = rowNumber;

    /// <summary>Numer wiersza tak, jak widzi go człowiek w arkuszu - nagłówek to wiersz 1.</summary>
    public int RowNumber { get; }

    public Member Member { get; } = new();

    public List<MemberPaymentAddress> PaymentAddresses { get; } = [];

    /// <summary>Co wymaga uwagi człowieka, ale nie blokuje zapisu wiersza.</summary>
    public List<string> Warnings { get; } = [];
}
