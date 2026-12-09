namespace MKS.DeepWater.Web.Models.Domain;

/// <summary>Status członkostwa w spółce.</summary>
public enum MemberStatus
{
    Active = 0,      // Aktywny
    Suspended = 1,   // Zawieszony
    Former = 2       // Były członek
}

/// <summary>Forma wpłaty składki.</summary>
public enum PaymentMethod
{
    Transfer = 0,  // Przelew
    Cash = 1,      // Gotówka
    Card = 2,      // Karta
    Other = 3
}

/// <summary>Skąd wziął się rekord wpłaty.</summary>
public enum PaymentSource
{
    Manual = 0,   // Wpisana ręcznie
    BankCsv = 1   // Zaimportowana z wyciągu bankowego
}

/// <summary>Skąd wziął się adres wpłaty przypisany do członka.</summary>
public enum PaymentAddressSource
{
    Manual = 0,             // Wpisany ręcznie na karcie członka
    LearnedFromImport = 1   // Zapamiętany przy ręcznym powiązaniu wpłaty z importu
}
