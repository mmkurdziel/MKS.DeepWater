namespace MKS.DeepWater.Web.Data;

/// <summary>
/// Próba zmiany wymiaru składki za rok, który nie jest otwarty.
/// <para>
/// Reguła „zmiana liczby osób nigdy nie rusza lat wcześniejszych" jest pilnowana w warstwie
/// danych, a nie w kontrolerze - dzięki temu żadna przyszła ścieżka zapisu, import wyciągu
/// włącznie, nie obejdzie jej przez przeoczenie.
/// </para>
/// </summary>
public class ClosedFeeYearException : InvalidOperationException
{
    public ClosedFeeYearException(int year, int? openYear)
        : base(openYear is null
            ? $"Nie można zmienić wymiaru składki za rok {year}: żaden rok nie jest otwarty " +
              "(brak stawki w tabeli stawek)."
            : $"Nie można zmienić wymiaru składki za rok {year} - otwarty rok składkowy to " +
              $"{openYear}. Lata wcześniejsze są archiwalne i pozostają bez zmian.")
    {
        Year = year;
        OpenYear = openYear;
    }

    public int Year { get; }
    public int? OpenYear { get; }
}
