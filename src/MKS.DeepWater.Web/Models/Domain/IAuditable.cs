namespace MKS.DeepWater.Web.Models.Domain;

/// <summary>
/// Rekord ze śladem audytowym. Pola wypełnia
/// <see cref="Data.ApplicationDbContext.SaveChangesAsync(CancellationToken)"/>, a nie kod
/// wywołujący - inaczej każda nowa ścieżka zapisu (import, zadanie w tle) musiałaby pamiętać
/// o stemplowaniu i pierwsze przeoczenie zostawiłoby rekord bez autora.
/// </summary>
public interface IAuditable
{
    DateTimeOffset CreatedAt { get; set; }
    string? CreatedBy { get; set; }
    DateTimeOffset? UpdatedAt { get; set; }
    string? UpdatedBy { get; set; }
}

/// <summary>
/// Rekord usuwany miękko - dane zostają w bazie i można je przywrócić.
/// Zapytania odfiltrowują go globalnie; archiwum sięga po niego przez
/// <c>IgnoreQueryFilters()</c>.
/// </summary>
public interface ISoftDeletable
{
    DateTimeOffset? DeletedAt { get; set; }
    string? DeletedBy { get; set; }
}
