using System.ComponentModel.DataAnnotations;

namespace MKS.DeepWater.Web.Models.Domain;

/// <summary>
/// Stawka składki członkowskiej obowiązująca w danym roku, <b>za osobę</b>.
/// <para>
/// Istnienie stawki na dany rok jest warunkiem otwarcia roku składkowego, a najwyższy rok
/// w tej tabeli wyznacza <b>otwarty rok składkowy</b>. Świadomie nie bierzemy do tego
/// bieżącego roku kalendarzowego: zaległości za rok poprzedni spływają ratami jeszcze
/// w połowie następnego roku, więc data z zegarka nie mówi, który rok jest w robocie.
/// </para>
/// </summary>
public class FeeRate
{
    public int Id { get; set; }

    [Display(Name = "Rok")]
    public int Year { get; set; }

    [Display(Name = "Stawka za osobę")]
    [Range(0.01, 1_000_000)]
    public decimal AmountPerPerson { get; set; }

    [StringLength(300)]
    [Display(Name = "Podstawa (uchwała)")]
    public string? ResolutionReference { get; set; }
}
