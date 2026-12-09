using System.Text;
using MKS.DeepWater.Web.Models.Domain;
using MKS.DeepWater.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MKS.DeepWater.Web.Data;

/// <summary>
/// Tworzy/aktualizuje plikową bazę SQLite i zakłada konto startowe administratora.
/// </summary>
public static class DbInitializer
{
    public const string AdminRole = "Administrator";
    public const string ClerkRole = "Pracownik";

    /// <summary>
    /// Klucz konfiguracji sterujący danymi demonstracyjnymi. Domyślnie włączone - świeża baza
    /// na nowej maszynie ma mieć czym pokazać ekrany; wyłączane tam, gdzie wchodzą dane realne.
    /// </summary>
    public const string SeedDemoKey = "SeedDemo:Enabled";

    /// <summary>Ile wierszy dopełnia jedno zapytanie - z zapasem pod limit parametrów SQLite.</summary>
    private const int BackfillChunkSize = 200;

    public static async Task InitializeAsync(IServiceProvider services, IConfiguration configuration)
    {
        // Osobny kontekst z jawnym aktorem audytu: zapisy startowe nie dzieją się w żadnym
        // żądaniu HTTP, więc bez tego rekordy demonstracyjne nie miałyby autora.
        var options = services.GetRequiredService<DbContextOptions<ApplicationDbContext>>();
        await using var db = new ApplicationDbContext(options,
            new FixedCurrentUser(FixedCurrentUser.SeedActor));

        await db.Database.MigrateAsync();

        // Kolumna klucza dopasowania adresu doszła później niż rekordy członków - zaraz
        // po migracji dopełniamy ją tym, czego migracja policzyć nie mogła.
        await BackfillAddressMatchKeysAsync(db);

        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { AdminRole, ClerkRole })
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var login = Value(configuration["SeedAdmin:UserName"], "admin");

        var admin = await userManager.FindByNameAsync(login);
        if (admin is null)
        {
            // Hasło jest wymagane tylko wtedy, gdy konto trzeba utworzyć - kolejne starty
            // działają bez niego, więc usunięcie sekretu nie wywraca uruchomionej instancji.
            var password = configuration["SeedAdmin:Password"];
            if (string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException(
                    $"Brak hasła dla zakładanego konta startowego \"{login}\". " +
                    "Ustaw SeedAdmin:Password poza repozytorium - lokalnie: " +
                    "dotnet user-secrets set \"SeedAdmin:Password\" \"<haslo>\" " +
                    "(projekt src/MKS.DeepWater.Web), na serwerze: zmienna środowiskowa " +
                    "SeedAdmin__Password.");
            }

            admin = new ApplicationUser
            {
                UserName = login,
                Email = Value(configuration["SeedAdmin:Email"], "admin@localhost"),
                EmailConfirmed = true,
                FullName = "Administrator systemu"
            };
            var result = await userManager.CreateAsync(admin, password);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    "Nie udało się utworzyć konta administratora: " +
                    string.Join("; ", result.Errors.Select(x => x.Description)));
            }
        }

        if (!await userManager.IsInRoleAsync(admin, AdminRole))
        {
            await userManager.AddToRoleAsync(admin, AdminRole);
        }

        // Dane demonstracyjne powstają tylko wtedy, gdy są chciane. Na instancji wyczyszczonej
        // pod import prawdziwej listy członków odtworzyłyby się przy najbliższym starcie -
        // wystarczy, że tabela członków jest chwilowo pusta.
        if (configuration.GetValue(SeedDemoKey, defaultValue: true))
        {
            await SeedDemoMembersAsync(db);
        }
    }

    /// <summary>
    /// Dopełnia klucze dopasowania adresu dla członków zapisanych przed wprowadzeniem kolumny.
    /// Normalizacja (diakrytyki, prefiksy ulicy) siedzi w C#, więc SQL migracji musiałby ją
    /// powtórzyć w uboższej wersji - i oba warianty rozjechałyby się przy pierwszej poprawce.
    /// <para>
    /// Zapis idzie jednym UPDATE-em na porcję, a nie przez change tracker: dopełnienie kolumny
    /// pochodnej nie ma prawa nadpisać pól audytowych i zatrzeć tego, kto ostatni realnie
    /// zmienił kartę członka. Z tego samego powodu nie ma tu pętli z zapisem na rekord.
    /// </para>
    /// </summary>
    private static async Task BackfillAddressMatchKeysAsync(ApplicationDbContext db)
    {
        // IgnoreQueryFilters, bo członek miękko usunięty też ma adres, po którym import
        // może trafić wpłatę - i wtedy ma być widać, czyja ona jest.
        var withoutKey = await db.Members
            .IgnoreQueryFilters()
            .Where(m => m.AddressMatchKey == null && m.City != null)
            .Select(m => new { m.Id, m.Street, m.HouseNumber, m.PostalCode, m.City })
            .ToListAsync();

        var keys = withoutKey
            .Select(m => (m.Id,
                Key: AddressMatchKey.Create(m.Street, m.HouseNumber, m.PostalCode, m.City)))
            .Where(pair => pair.Key is not null)
            .ToList();

        foreach (var chunk in keys.Chunk(BackfillChunkSize))
        {
            var sql = new StringBuilder(@"UPDATE ""Members"" SET ""AddressMatchKey"" = CASE ""Id"" ");
            var parameters = new object[chunk.Length];

            for (var i = 0; i < chunk.Length; i++)
            {
                // Id jest liczbą pochodzącą z bazy, więc wchodzi wprost w treść zapytania;
                // klucz jest tekstem i idzie parametrem.
                sql.Append($@"WHEN {chunk[i].Id} THEN {{{i}}} ");
                parameters[i] = chunk[i].Key!;
            }

            sql.Append($@"END WHERE ""Id"" IN ({string.Join(", ", chunk.Select(pair => pair.Id))})");

            await db.Database.ExecuteSqlRawAsync(sql.ToString(), parameters);
        }
    }

    /// <summary>Wartość z konfiguracji albo domyślna - puste ustawienie traktujemy jak brak.</summary>
    private static string Value(string? configured, string fallback) =>
        string.IsNullOrWhiteSpace(configured) ? fallback : configured;

    /// <summary>
    /// Dane demonstracyjne. Dobrane tak, żeby ekran rozliczenia składek pokazywał wszystkie
    /// stany, na które trzeba umieć zareagować: brak wpłat, niedopłatę, wpłatę w ratach,
    /// rozliczenie opłacone oraz rok archiwalny o innej stawce i innej liczbie osób.
    /// Dane są w całości wymyślone.
    /// </summary>
    private static async Task SeedDemoMembersAsync(ApplicationDbContext db)
    {
        if (await db.Members.AnyAsync())
        {
            return;
        }

        var year = DateTime.Today.Year;
        var previous = year - 1;

        db.FeeRates.AddRange(
            new FeeRate
            {
                Year = previous,
                AmountPerPerson = 150m,
                ResolutionReference = $"Uchwała nr 1/{previous} Zgromadzenia Członków"
            },
            new FeeRate
            {
                Year = year,
                AmountPerPerson = 180m,
                ResolutionReference = $"Uchwała nr 1/{year} Zgromadzenia Członków"
            });

        db.Members.AddRange(
            new Member
            {
                MembershipNumber = "001",
                FirstName = "Anna",
                LastName = "Kowalska",
                PhoneNumber = "600100200",
                Status = MemberStatus.Active,
                PersonCount = 2m,
                Street = "Morska",
                HouseNumber = "14",
                PostalCode = "81-001",
                City = "Gdynia"
            },
            new Member
            {
                MembershipNumber = "002",
                FirstName = "Marek",
                LastName = "Nowak",
                PhoneNumber = "601300400",
                Status = MemberStatus.Active,
                PersonCount = 4.5m,
                Street = "Leśna",
                HouseNumber = "7",
                PostalCode = "80-180",
                City = "Gdańsk"
            },
            new Member
            {
                MembershipNumber = "003",
                FirstName = "Ewa",
                LastName = "Wiśniewska",
                PhoneNumber = "602500600",
                Status = MemberStatus.Former,
                PersonCount = 1m,
                Street = "Polna",
                HouseNumber = "22",
                PostalCode = "84-200",
                City = "Wejherowo"
            },
            new Member
            {
                MembershipNumber = "004",
                FirstName = "Piotr",
                LastName = "Zając",
                PhoneNumber = "603700800",
                Status = MemberStatus.Suspended,
                PersonCount = 3m,
                Street = "Sosnowa",
                HouseNumber = "3",
                PostalCode = "84-100",
                City = "Puck"
            });

        await db.SaveChangesAsync();

        // Rok bieżący otwieramy tą samą metodą, której używa aplikacja - dane startowe nie
        // mogą powstawać inną ścieżką niż produkcyjna, bo wtedy niczego o niej nie dowodzą.
        // Była członkini wymiaru nie dostaje, zawieszony dostaje: zawieszenie wstrzymuje
        // prawa, nie obowiązek składkowy.
        await new MembershipFeeService(db).OpenFeeYearAsync(year, CancellationToken.None);

        var anna = await db.Members.FirstAsync(m => m.MembershipNumber == "001");
        var piotr = await db.Members.FirstAsync(m => m.MembershipNumber == "004");

        // Rok archiwalny zakładany wprost, z mniejszym gospodarstwem i niższą stawką -
        // pokazuje, że zmiana liczby osób na karcie nie przepisuje historii. Przez serwis
        // nie da się tego odtworzyć, bo on bierze dzisiejszą liczbę osób z karty.
        db.MemberFeeYears.Add(new MemberFeeYear
        {
            MemberId = anna.Id,
            Year = previous,
            PersonCount = 1m,
            BaseFeeAmount = 150m
        });

        await db.SaveChangesAsync();

        db.FeePayments.AddRange(
            // Anna, rok archiwalny: opłacone w całości (1 osoba x 150 zł).
            new FeePayment
            {
                MemberId = anna.Id,
                FeeYear = previous,
                PaymentDate = new DateOnly(previous, 3, 12),
                Amount = 150m,
                Method = PaymentMethod.Transfer,
                DocumentNumber = $"WB/7/{previous}"
            },
            // Anna, rok bieżący: trzy raty po 90 zł z 360 zł - niedopłata 90 zł.
            new FeePayment
            {
                MemberId = anna.Id,
                FeeYear = year,
                PaymentDate = new DateOnly(year, 1, 20),
                Amount = 90m,
                Method = PaymentMethod.Transfer,
                DocumentNumber = $"WB/1/{year}",
                Notes = "Rata I"
            },
            new FeePayment
            {
                MemberId = anna.Id,
                FeeYear = year,
                PaymentDate = new DateOnly(year, 4, 18),
                Amount = 90m,
                Method = PaymentMethod.Transfer,
                DocumentNumber = $"WB/12/{year}",
                Notes = "Rata II"
            },
            new FeePayment
            {
                MemberId = anna.Id,
                FeeYear = year,
                PaymentDate = new DateOnly(year, 7, 9),
                Amount = 90m,
                Method = PaymentMethod.Cash,
                DocumentNumber = $"KP/4/{year}",
                Notes = "Rata III"
            },
            // Piotr: opłacone w całości jednym przelewem (3 osoby x 180 zł).
            new FeePayment
            {
                MemberId = piotr.Id,
                FeeYear = year,
                PaymentDate = new DateOnly(year, 2, 3),
                Amount = 540m,
                Method = PaymentMethod.Transfer,
                DocumentNumber = $"WB/5/{year}",
                DeclaredPersonCount = 3m
            });

        // Marek świadomie bez ani jednej wpłaty - to jest ten wiersz, który ma się
        // rzucać w oczy na ekranie rozliczenia.
        await db.SaveChangesAsync();
    }
}
