using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using MKS.DeepWater.Web.Models.Domain;

namespace MKS.DeepWater.Web.Tests;

/// <summary>
/// Wytwórnie rekordów do testów. Dane są w całości wymyślone - nic nie pochodzi
/// z prawdziwego wyciągu bankowego ani z rejestru członków.
/// </summary>
public static class TestData
{
    public static Member Member(string membershipNumber, decimal personCount = 1m,
        MemberStatus status = MemberStatus.Active) => new()
        {
            MembershipNumber = membershipNumber,
            FirstName = "Jan",
            LastName = "Testowy " + membershipNumber,
            Status = status,
            PersonCount = personCount
        };

    public static FeeRate Rate(int year, decimal amountPerPerson = 180m) => new()
    {
        Year = year,
        AmountPerPerson = amountPerPerson,
        ResolutionReference = $"Uchwała testowa {year}"
    };

    public static MemberFeeYear FeeYear(int memberId, int year, decimal personCount,
        decimal baseFee = 180m) => new()
        {
            MemberId = memberId,
            Year = year,
            PersonCount = personCount,
            BaseFeeAmount = baseFee
        };

    public static FeePayment Payment(int memberId, int year, decimal amount,
        int month = 3, int day = 15) => new()
        {
            MemberId = memberId,
            FeeYear = year,
            PaymentDate = new DateOnly(year, month, day),
            Amount = amount,
            Method = PaymentMethod.Transfer
        };
}

/// <summary>
/// Minimalny dostawca TempData - kontroler poza żądaniem HTTP nie ma skąd go wziąć,
/// a bez niego nie da się sprawdzić ścieżki POST.
/// </summary>
public sealed class FakeTempDataProvider : ITempDataProvider
{
    public IDictionary<string, object?> LoadTempData(HttpContext context) =>
        new Dictionary<string, object?>();

    public void SaveTempData(HttpContext context, IDictionary<string, object?> values)
    {
    }
}
