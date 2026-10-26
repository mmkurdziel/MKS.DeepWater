namespace MKS.DeepWater.Web.Models.Domain;

/// <summary>Opisy statusu członkostwa używane w widokach.</summary>
public static class MemberStatusExtensions
{
    public static string Label(this MemberStatus status) => status switch
    {
        MemberStatus.Active => "Aktywny",
        MemberStatus.Suspended => "Zawieszony",
        MemberStatus.Former => "Były członek",
        _ => status.ToString()
    };

    /// <summary>
    /// Statusy, przy których przy otwarciu roku wymierza się składkę. Zawieszenie wstrzymuje
    /// prawa, nie obowiązek składkowy - zawieszony ma wyjść w zaległościach. Byłemu członkowi
    /// składki się już nie wymierza.
    /// <para>
    /// Tablica, a nie wyrażenie w <see cref="OwesFees"/>, bo ta sama reguła musi dać się
    /// przetłumaczyć na <c>IN (...)</c> w zapytaniu - inaczej żyłaby w dwóch miejscach
    /// i rozjechała się przy pierwszej zmianie.
    /// </para>
    /// </summary>
    public static readonly MemberStatus[] FeeOwing =
        { MemberStatus.Active, MemberStatus.Suspended };

    /// <summary>Czy przy otwarciu roku składkowego temu członkowi wymierza się składkę.</summary>
    public static bool OwesFees(this MemberStatus status) => FeeOwing.Contains(status);

    public static string BadgeCss(this MemberStatus status) => status switch
    {
        MemberStatus.Active => "text-bg-success",
        MemberStatus.Suspended => "text-bg-warning",
        MemberStatus.Former => "text-bg-secondary",
        _ => "text-bg-light"
    };
}
