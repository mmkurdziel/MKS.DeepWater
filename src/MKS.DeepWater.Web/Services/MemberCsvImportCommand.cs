using System.Text;
using MKS.DeepWater.Web.Data;
using MKS.DeepWater.Web.Models.Domain;
using Microsoft.EntityFrameworkCore;

namespace MKS.DeepWater.Web.Services;

/// <summary>
/// Jednorazowe wczytanie listy członków z arkusza. Uruchamiane z linii poleceń, bo listę
/// wczytuje się raz - ekran importu z podglądem i obsługą błędów to osobna, znacznie większa
/// praca, która obroni się dopiero przy cyklicznym imporcie wyciągów bankowych.
/// <para>
/// Domyślnie <b>nic nie zapisuje</b>: buduje plan, zapisuje raport do pliku i kończy.
/// Zapis dzieje się dopiero z <c>--apply</c>.
/// </para>
/// <para>
/// Pełne dane trafiają wyłącznie do pliku raportu. Na konsolę idą liczby i numery wierszy,
/// bo arkusz zawiera dane osobowe członków spółki i nie ma powodu, żeby wyświetlać je
/// w logu uruchomienia.
/// </para>
/// </summary>
public static class MemberCsvImportCommand
{
    public const string Verb = "import-members";

    private const string ApplyFlag = "--apply";
    private const string ForceFlag = "--force";
    private const string ReportFlag = "--report";

    public static bool IsRequested(string[] args) =>
        args.Length > 0 && string.Equals(args[0], Verb, StringComparison.OrdinalIgnoreCase);

    public static async Task<int> RunAsync(string[] args, IServiceProvider services,
        CancellationToken ct = default)
    {
        if (args.Length < 2 || args[1].StartsWith("--", StringComparison.Ordinal))
        {
            Console.Error.WriteLine(
                $"Użycie: dotnet run -- {Verb} <ścieżka-do-csv> [{ApplyFlag}] [{ForceFlag}] " +
                $"[{ReportFlag} <plik>]");
            return 2;
        }

        var path = args[1];

        if (!File.Exists(path))
        {
            Console.Error.WriteLine($"Nie znaleziono pliku: {path}");
            return 2;
        }

        var apply = args.Contains(ApplyFlag, StringComparer.OrdinalIgnoreCase);
        var force = args.Contains(ForceFlag, StringComparer.OrdinalIgnoreCase);
        var reportPath = ReportPath(args, path);

        var plan = MemberCsvImporter.Build(await ReadAsync(path, ct));
        await File.WriteAllTextAsync(reportPath, Report(plan, path), new UTF8Encoding(true), ct);

        WriteSummary(plan, reportPath, apply);

        if (plan.Errors.Count > 0)
        {
            Console.Error.WriteLine("Import przerwany - popraw błędy wypisane wyżej.");
            return 1;
        }

        if (!apply)
        {
            Console.WriteLine($"Tryb podglądu - nic nie zapisano. Przejrzyj raport, a potem " +
                              $"uruchom to samo polecenie z {ApplyFlag}.");
            return 0;
        }

        return await ApplyAsync(plan, services, force, ct);
    }

    private static async Task<int> ApplyAsync(MemberImportPlan plan, IServiceProvider services,
        bool force, CancellationToken ct)
    {
        // Opcje kontekstu są zarejestrowane jako scoped, więc nie wolno ich brać wprost
        // z korzenia kontenera - stąd własny zakres na czas importu.
        using var scope = services.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<ApplicationDbContext>>();

        // Osobny kontekst z jawnym aktorem audytu: import nie dzieje się w żadnym żądaniu HTTP,
        // więc bez tego rekordy nie miałyby autora.
        await using var db = new ApplicationDbContext(options,
            new FixedCurrentUser(FixedCurrentUser.MemberImportActor));

        await db.Database.MigrateAsync(ct);

        var existing = await db.Members.IgnoreQueryFilters().CountAsync(ct);

        if (existing > 0 && !force)
        {
            Console.Error.WriteLine(
                $"W bazie jest już {existing} członków. Powtórny import zdublowałby listę - " +
                $"wyczyść tabelę albo uruchom z {ForceFlag}, jeśli wiesz, co robisz.");
            return 1;
        }

        foreach (var item in plan.Items)
        {
            foreach (var address in item.PaymentAddresses)
            {
                item.Member.PaymentAddresses.Add(address);
            }

            db.Members.Add(item.Member);
        }

        // Klucze dopasowania adresów stempluje kontekst przy zapisie - import ich nie wylicza.
        await db.SaveChangesAsync(ct);

        Console.WriteLine($"Zapisano {plan.Items.Count} członków i {plan.AddressCount} adresów wpłat.");
        return 0;
    }

    private static void WriteSummary(MemberImportPlan plan, string reportPath, bool apply)
    {
        Console.WriteLine($"Wierszy do zapisania:  {plan.Items.Count}");
        Console.WriteLine($"Adresów wpłat:         {plan.AddressCount}");
        Console.WriteLine($"Ostrzeżeń:             {plan.WarningCount}");

        if (plan.IgnoredColumns.Count > 0)
        {
            Console.WriteLine($"Kolumny pominięte:     {string.Join(", ", plan.IgnoredColumns)}");
        }

        var rowsWithWarnings = plan.Items.Where(item => item.Warnings.Count > 0)
            .Select(item => item.RowNumber)
            .ToList();

        if (rowsWithWarnings.Count > 0)
        {
            Console.WriteLine($"Wiersze z ostrzeżeniami: {string.Join(", ", rowsWithWarnings)}");
        }

        foreach (var error in plan.Errors)
        {
            Console.Error.WriteLine($"BŁĄD: {error}");
        }

        Console.WriteLine($"Raport (pełne dane):   {reportPath}");
        Console.WriteLine(apply ? "Tryb zapisu." : "Tryb podglądu.");
    }

    /// <summary>Raport dla człowieka - jedyne miejsce, w którym pojawiają się dane z arkusza.</summary>
    private static string Report(MemberImportPlan plan, string source)
    {
        var report = new StringBuilder();
        report.AppendLine("Podgląd importu listy członków");
        report.AppendLine($"Plik źródłowy: {source}");
        report.AppendLine($"Data: {DateTimeOffset.Now:yyyy-MM-dd HH:mm}");
        report.AppendLine();
        report.AppendLine($"Członków: {plan.Items.Count}, adresów wpłat: {plan.AddressCount}, " +
                          $"ostrzeżeń: {plan.WarningCount}");

        if (plan.IgnoredColumns.Count > 0)
        {
            report.AppendLine($"Kolumny pominięte: {string.Join(", ", plan.IgnoredColumns)}");
        }

        report.AppendLine();

        foreach (var error in plan.Errors)
        {
            report.AppendLine($"BŁĄD: {error}");
        }

        foreach (var item in plan.Items)
        {
            report.AppendLine(new string('-', 78));
            report.AppendLine($"[wiersz {item.RowNumber}] {item.Member.LastName} {item.Member.FirstName}");
            report.AppendLine($"   adres:        {item.Member.AddressLine}");
            report.AppendLine($"   klucz:        {AddressMatchKey.Create(item.Member) ?? "— brak —"}");
            report.AppendLine($"   osób:         {item.Member.PersonCount:0.##}");

            if (!string.IsNullOrWhiteSpace(item.Member.Notes))
            {
                report.AppendLine($"   uwagi:        {item.Member.Notes}");
            }

            foreach (var address in item.PaymentAddresses)
            {
                report.AppendLine($"   adres wpłaty: {address.AddressLine}  [{address.Label}]");
                report.AppendLine($"                 klucz: {AddressMatchKey.Create(address) ?? "— brak —"}" +
                                  (string.IsNullOrWhiteSpace(address.PayerName)
                                      ? ""
                                      : $", wpłacający: {address.PayerName}"));
            }

            foreach (var warning in item.Warnings)
            {
                report.AppendLine($"   UWAGA:        {warning}");
            }
        }

        report.AppendLine(new string('-', 78));
        AppendDuplicateKeys(report, plan);

        return report.ToString();
    }

    /// <summary>
    /// Adresy, które po imporcie będą wskazywać na więcej niż jednego członka. To nie jest
    /// błąd - dwaj członkowie pod jednym adresem rozliczani osobno są w tych danych faktem -
    /// ale przelew spod takiego adresu nie przypisze się automatycznie i trzeba o tym wiedzieć
    /// przed pierwszym importem wyciągu.
    /// </summary>
    private static void AppendDuplicateKeys(StringBuilder report, MemberImportPlan plan)
    {
        var keys = plan.Items
            .SelectMany(item => new[] { AddressMatchKey.Create(item.Member) }
                .Concat(item.PaymentAddresses.Select(AddressMatchKey.Create))
                .Where(key => key is not null)
                .Select(key => (Key: key!, item.RowNumber)))
            .GroupBy(pair => pair.Key)
            .Where(group => group.Select(pair => pair.RowNumber).Distinct().Count() > 1)
            .ToList();

        if (keys.Count == 0)
        {
            report.AppendLine("Każdy adres wskazuje dokładnie jednego członka.");
            return;
        }

        report.AppendLine("Adresy wskazujące więcej niż jednego członka (wpłaty spod nich trafią");
        report.AppendLine("do ręcznego wiązania, nie przypiszą się same):");

        foreach (var group in keys)
        {
            report.AppendLine($"   {group.Key}  → wiersze " +
                              $"{string.Join(", ", group.Select(pair => pair.RowNumber).Distinct())}");
        }
    }

    private static string ReportPath(string[] args, string csvPath)
    {
        var index = Array.FindIndex(args,
            arg => string.Equals(arg, ReportFlag, StringComparison.OrdinalIgnoreCase));

        if (index >= 0 && index + 1 < args.Length)
        {
            return args[index + 1];
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(csvPath))!;
        return Path.Combine(directory,
            Path.GetFileNameWithoutExtension(csvPath) + "-podglad-importu.txt");
    }

    /// <summary>
    /// Odczyt współdzielony: arkusz bywa otwarty w Excelu, a to nie powód, żeby import
    /// odmawiał działania.
    /// </summary>
    private static async Task<string> ReadAsync(string path, CancellationToken ct)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return await reader.ReadToEndAsync(ct);
    }
}
