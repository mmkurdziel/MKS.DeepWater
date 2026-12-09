using MKS.DeepWater.Web.Models.Domain;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace MKS.DeepWater.Web.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    /// <summary>Limit długości pól audytowych - tyle, ile Identity daje na nazwę użytkownika.</summary>
    private const int ActorMaxLength = 256;

    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// <paramref name="currentUser"/> jest opcjonalny, bo kontekst bywa tworzony poza DI
    /// (testy, narzędzia migracji). Bez niego pola audytowe zostaną puste, ale zapis działa.
    /// </summary>
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options,
        ICurrentUser? currentUser = null) : base(options)
    {
        _currentUser = currentUser ?? new FixedCurrentUser(null);
    }

    public DbSet<Member> Members => Set<Member>();
    public DbSet<MemberFeeYear> MemberFeeYears => Set<MemberFeeYear>();
    public DbSet<FeePayment> FeePayments => Set<FeePayment>();
    public DbSet<FeeRate> FeeRates => Set<FeeRate>();
    public DbSet<MemberPaymentAddress> MemberPaymentAddresses => Set<MemberPaymentAddress>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Member>(e =>
        {
            e.HasIndex(m => m.MembershipNumber).IsUnique();
            e.HasIndex(m => new { m.LastName, m.FirstName });
            e.HasIndex(m => m.DeletedAt);
            // Klucz adresu z karty członka jest indeksowany tak samo jak klucze adresów
            // dodatkowych: dopasowanie importu ma być zapytaniem po indeksie, nie skanem.
            e.HasIndex(m => m.AddressMatchKey);
            // Miękkie usuwanie: domyślnie żadne zapytanie nie widzi usuniętych rekordów.
            // Archiwum i przywracanie sięgają po nie przez IgnoreQueryFilters().
            e.HasQueryFilter(m => m.DeletedAt == null);
            // SQLite nie ma typu decimal - mapowanie na double pozwala liczyć i sortować w SQL.
            e.Property(m => m.PersonCount).HasConversion<double>();
            // "Nigdy mniej niż zero" musi stać w bazie, nie tylko w formularzu: import
            // i skrypty naprawcze nie przechodzą przez walidację modelu.
            e.ToTable(t => t.HasCheckConstraint("CK_Members_PersonCount", @"""PersonCount"" >= 0"));

            e.HasMany(m => m.Payments)
                .WithOne(p => p.Member!)
                .HasForeignKey(p => p.MemberId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasMany(m => m.FeeYears)
                .WithOne(y => y.Member!)
                .HasForeignKey(y => y.MemberId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasMany(m => m.PaymentAddresses)
                .WithOne(a => a.Member!)
                .HasForeignKey(a => a.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<MemberFeeYear>(e =>
        {
            // Klucz alternatywny, nie zwykły indeks: para (członek, rok) jest celem klucza
            // obcego z wpłat, a do tego potrzebne jest ograniczenie unikalności.
            e.HasAlternateKey(y => new { y.MemberId, y.Year });
            e.HasIndex(y => y.Year);
            e.HasIndex(y => y.DeletedAt);
            e.HasQueryFilter(y => y.DeletedAt == null && y.Member!.DeletedAt == null);
            e.Property(y => y.PersonCount).HasConversion<double>();
            e.Property(y => y.BaseFeeAmount).HasConversion<double>();
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_MemberFeeYears_PersonCount", @"""PersonCount"" >= 0");
                t.HasCheckConstraint("CK_MemberFeeYears_BaseFeeAmount", @"""BaseFeeAmount"" >= 0");
            });
        });

        builder.Entity<FeePayment>(e =>
        {
            e.HasIndex(p => new { p.MemberId, p.FeeYear });
            e.HasIndex(p => p.DeletedAt);
            // Wyciąg bankowy nie ma identyfikatora operacji, więc deduplikacja powtórnego
            // importu opiera się na haszu wiersza. Indeks pomija NULL, bo wpłaty wpisane
            // ręcznie hasza nie mają i nie mogą się o siebie potykać.
            e.HasIndex(p => p.BankRowHash)
                .IsUnique()
                .HasFilter(@"""BankRowHash"" IS NOT NULL");
            e.HasQueryFilter(p => p.DeletedAt == null && p.Member!.DeletedAt == null);
            e.Property(p => p.Amount).HasConversion<double>();
            e.Property(p => p.DeclaredPersonCount).HasConversion<double>();

            // Wpłata wisi na wymiarze roku przez tę samą parę kolumn, która identyfikuje
            // członka i rok - bez kopii danych. Skutek uboczny jest pożądany: baza odmawia
            // zaksięgowania wpłaty na rok, którego nikt nie otworzył.
            e.HasOne(p => p.FeeYearDimension)
                .WithMany(y => y.Payments)
                .HasForeignKey(p => new { p.MemberId, p.FeeYear })
                .HasPrincipalKey(y => new { y.MemberId, y.Year })
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<MemberPaymentAddress>(e =>
        {
            // Ten sam adres dwa razy u jednego członka to pomyłka przy wpisywaniu.
            // Filtr po DeletedAt jest tu istotny: bez niego usunięty adres blokowałby
            // ponowne wpisanie tego samego adresu błędem bazy o duplikacie wiersza,
            // którego nikt nie widzi na żadnym ekranie.
            e.HasIndex(a => new { a.MemberId, a.MatchKey })
                .IsUnique()
                .HasFilter(@"""DeletedAt"" IS NULL");
            // Indeks dopasowania jest świadomie NIEunikalny: dwóch członków pod jednym
            // adresem (bracia, rozdzielone gospodarstwo) to rzeczywistość, nie błąd.
            // Rozstrzygnięcie 0 / 1 / wiele trafień należy do importu - automat wolno
            // puścić wyłącznie przy jednym trafieniu.
            e.HasIndex(a => a.MatchKey);
            e.HasIndex(a => a.DeletedAt);
            e.HasQueryFilter(a => a.DeletedAt == null && a.Member!.DeletedAt == null);
        });

        builder.Entity<FeeRate>(e =>
        {
            e.HasIndex(r => r.Year).IsUnique();
            e.Property(r => r.AmountPerPerson).HasConversion<double>();
        });

        // Długości pól audytowych w jednym miejscu - inaczej trzy encje powtarzałyby
        // ten sam atrybut przy sześciu właściwościach.
        foreach (var entity in builder.Model.GetEntityTypes())
        {
            var type = entity.ClrType;

            if (typeof(IAuditable).IsAssignableFrom(type))
            {
                builder.Entity(type).Property(nameof(IAuditable.CreatedBy)).HasMaxLength(ActorMaxLength);
                builder.Entity(type).Property(nameof(IAuditable.UpdatedBy)).HasMaxLength(ActorMaxLength);
            }

            if (typeof(ISoftDeletable).IsAssignableFrom(type))
            {
                builder.Entity(type).Property(nameof(ISoftDeletable.DeletedBy)).HasMaxLength(ActorMaxLength);
            }
        }
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        ChangeTracker.DetectChanges();
        var touchedFeeYears = ModifiedFeeYears();

        if (touchedFeeYears.Count > 0)
        {
            var openYear = await FeeRates
                .AsNoTracking()
                .OrderByDescending(r => r.Year)
                .Select(r => (int?)r.Year)
                .FirstOrDefaultAsync(cancellationToken);

            GuardClosedFeeYears(touchedFeeYears, openYear);
        }

        StampAddressMatchKeys();
        StampAudit();
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ChangeTracker.DetectChanges();
        var touchedFeeYears = ModifiedFeeYears();

        if (touchedFeeYears.Count > 0)
        {
            var openYear = FeeRates
                .AsNoTracking()
                .OrderByDescending(r => r.Year)
                .Select(r => (int?)r.Year)
                .FirstOrDefault();

            GuardClosedFeeYears(touchedFeeYears, openYear);
        }

        StampAddressMatchKeys();
        StampAudit();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <summary>
    /// Wymiary roku zmieniane lub usuwane w tym zapisie. Stan <see cref="EntityState.Added"/>
    /// jest świadomie pominięty: dołożenie brakującego wymiaru za rok archiwalny to korekta,
    /// bez której nie da się zaksięgować zaległości za rok, którego nigdy nie otwarto.
    /// </summary>
    private List<EntityEntry<MemberFeeYear>> ModifiedFeeYears() =>
        ChangeTracker.Entries<MemberFeeYear>()
            .Where(entry => entry.State is EntityState.Modified or EntityState.Deleted)
            .ToList();

    private static void GuardClosedFeeYears(List<EntityEntry<MemberFeeYear>> entries, int? openYear)
    {
        foreach (var entry in entries)
        {
            if (entry.Entity.Year != openYear)
            {
                throw new ClosedFeeYearException(entry.Entity.Year, openYear);
            }
        }
    }

    /// <summary>
    /// Przelicza klucze dopasowania adresów - członka i jego adresów wpłat. Robione tutaj,
    /// a nie w kontrolerach, bo klucz jest wartością pochodną: gdyby jego wyliczenie zależało
    /// od tego, czy ktoś o nim pamiętał przy zapisie, import przestałby widzieć część adresów
    /// i nie dałby o tym żadnego sygnału.
    /// </summary>
    private void StampAddressMatchKeys()
    {
        foreach (var entry in ChangeTracker.Entries<Member>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                entry.Entity.AddressMatchKey = AddressMatchKey.Create(entry.Entity);
            }
        }

        foreach (var entry in ChangeTracker.Entries<MemberPaymentAddress>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                entry.Entity.MatchKey = AddressMatchKey.Create(entry.Entity);
            }
        }
    }

    /// <summary>
    /// Wypełnia pola audytowe. Przy edycji pola "utworzono" są jawnie cofane do wartości
    /// z bazy - gdyby ktoś je nadpisał w formularzu albo w mapowaniu, ślad powstania rekordu
    /// zniknąłby bez żadnego sygnału.
    /// </summary>
    private void StampAudit()
    {
        var now = DateTimeOffset.UtcNow;
        var actor = Truncate(_currentUser.Name);

        foreach (var entry in ChangeTracker.Entries<IAuditable>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = now;
                    entry.Entity.CreatedBy = actor;
                    entry.Entity.UpdatedAt = null;
                    entry.Entity.UpdatedBy = null;
                    break;

                case EntityState.Modified:
                    entry.Entity.UpdatedAt = now;
                    entry.Entity.UpdatedBy = actor;
                    entry.Property(nameof(IAuditable.CreatedAt)).IsModified = false;
                    entry.Property(nameof(IAuditable.CreatedBy)).IsModified = false;
                    break;
            }
        }

        foreach (var entry in ChangeTracker.Entries<ISoftDeletable>())
        {
            if (entry.State != EntityState.Modified)
            {
                continue;
            }

            if (!entry.Property(nameof(ISoftDeletable.DeletedAt)).IsModified)
            {
                continue;
            }

            // Autora usunięcia i wyczyszczenie go przy przywróceniu ustawiamy tutaj, żeby
            // nie zależało to od tego, czy kontroler o tym pamiętał.
            entry.Entity.DeletedBy = entry.Entity.DeletedAt is null ? null : actor;
        }
    }

    private static string? Truncate(string? actor) =>
        actor is { Length: > ActorMaxLength } ? actor[..ActorMaxLength] : actor;
}
