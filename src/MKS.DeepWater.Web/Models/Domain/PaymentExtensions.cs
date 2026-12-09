namespace MKS.DeepWater.Web.Models.Domain;

/// <summary>Opisy form wpłaty i źródeł rekordu używane w widokach.</summary>
public static class PaymentExtensions
{
    public static string Label(this PaymentMethod method) => method switch
    {
        PaymentMethod.Transfer => "Przelew",
        PaymentMethod.Cash => "Gotówka",
        PaymentMethod.Card => "Karta",
        PaymentMethod.Other => "Inna",
        _ => method.ToString()
    };

    public static string Label(this PaymentSource source) => source switch
    {
        PaymentSource.Manual => "Wpisana ręcznie",
        PaymentSource.BankCsv => "Import z wyciągu",
        _ => source.ToString()
    };

    public static string Label(this PaymentAddressSource source) => source switch
    {
        PaymentAddressSource.Manual => "Wpisany ręcznie",
        PaymentAddressSource.LearnedFromImport => "Zapamiętany z importu",
        _ => source.ToString()
    };
}
