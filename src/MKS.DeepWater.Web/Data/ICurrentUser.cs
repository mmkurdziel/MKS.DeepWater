namespace MKS.DeepWater.Web.Data;

/// <summary>
/// Kto wykonuje bieżący zapis - źródło wartości dla pól audytowych.
/// <para>
/// Osobna abstrakcja, bo nie każdy zapis dzieje się w żądaniu HTTP: import wyciągu
/// bankowego i zadania startowe nie mają <c>User.Identity</c>, a rekord bez autora
/// jest bezużyteczny w audycie.
/// </para>
/// </summary>
public interface ICurrentUser
{
    /// <summary>Nazwa aktora zapisu; <c>null</c>, gdy nie da się jej ustalić.</summary>
    string? Name { get; }
}

/// <summary>Aktor ustalony z góry - dla importu, zadań startowych i testów.</summary>
public sealed class FixedCurrentUser : ICurrentUser
{
    /// <summary>Aktor zapisów robionych przez import wyciągu bankowego.</summary>
    public const string BankImportActor = "import:bank-csv";

    /// <summary>Aktor zapisów robionych przez jednorazowy import listy członków z arkusza.</summary>
    public const string MemberImportActor = "import:lista-czlonkow";

    /// <summary>Aktor zapisów robionych przy starcie aplikacji (migracje, dane startowe).</summary>
    public const string SeedActor = "system:seed";

    public FixedCurrentUser(string? name) => Name = name;

    public string? Name { get; }
}

/// <summary>Aktor odczytany z zalogowanego użytkownika bieżącego żądania.</summary>
public sealed class HttpContextCurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _accessor;

    public HttpContextCurrentUser(IHttpContextAccessor accessor) => _accessor = accessor;

    public string? Name => _accessor.HttpContext?.User.Identity?.Name;
}
