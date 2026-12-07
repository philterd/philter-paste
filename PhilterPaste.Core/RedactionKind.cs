namespace PhilterPaste.Core;

/// <summary>A kind of information Philter Paste can redact, as the user sees it in Settings.</summary>
public enum RedactionKind
{
    Names,
    Dates,
    Ages,
    EmailAddresses,
    PhoneNumbers,
    ZipCodes,
    Ssns,
    IpAddresses,
    CreditCardNumbers,
    BankRoutingNumbers,
    Ibans,
    Urls,
}

/// <summary>Display text and placeholder labels for each <see cref="RedactionKind"/>.</summary>
public static class RedactionKindInfo
{
    /// <summary>Every kind, in the order Settings lists them.</summary>
    public static IReadOnlyList<RedactionKind> All { get; } = Enum.GetValues<RedactionKind>();

    /// <summary>The label used in placeholders, e.g. <c>PERSON</c> in <c>[PERSON-1]</c>.</summary>
    public static string PlaceholderLabel(this RedactionKind kind) => kind switch
    {
        RedactionKind.Names => "PERSON",
        RedactionKind.Dates => "DATE",
        RedactionKind.Ages => "AGE",
        RedactionKind.EmailAddresses => "EMAIL",
        RedactionKind.PhoneNumbers => "PHONE",
        RedactionKind.ZipCodes => "ZIP",
        RedactionKind.Ssns => "SSN",
        RedactionKind.IpAddresses => "IP",
        RedactionKind.CreditCardNumbers => "CARD",
        RedactionKind.BankRoutingNumbers => "ROUTING",
        RedactionKind.Ibans => "IBAN",
        RedactionKind.Urls => "URL",
        _ => "REDACTED",
    };

    /// <summary>The name shown next to the kind's switch in Settings.</summary>
    public static string DisplayName(this RedactionKind kind) => kind switch
    {
        RedactionKind.Names => "Names",
        RedactionKind.Dates => "Dates",
        RedactionKind.Ages => "Ages",
        RedactionKind.EmailAddresses => "Email addresses",
        RedactionKind.PhoneNumbers => "Phone numbers",
        RedactionKind.ZipCodes => "Zip codes",
        RedactionKind.Ssns => "SSNs",
        RedactionKind.IpAddresses => "IP addresses",
        RedactionKind.CreditCardNumbers => "Credit card numbers",
        RedactionKind.BankRoutingNumbers => "Bank routing numbers",
        RedactionKind.Ibans => "IBANs",
        RedactionKind.Urls => "URLs",
        _ => kind.ToString(),
    };

    /// <summary>A count with the kind's noun, e.g. "1 phone number" or "2 names".</summary>
    public static string CountText(this RedactionKind kind, int count)
    {
        var (singular, plural) = kind switch
        {
            RedactionKind.Names => ("name", "names"),
            RedactionKind.Dates => ("date", "dates"),
            RedactionKind.Ages => ("age", "ages"),
            RedactionKind.EmailAddresses => ("email address", "email addresses"),
            RedactionKind.PhoneNumbers => ("phone number", "phone numbers"),
            RedactionKind.ZipCodes => ("zip code", "zip codes"),
            RedactionKind.Ssns => ("SSN", "SSNs"),
            RedactionKind.IpAddresses => ("IP address", "IP addresses"),
            RedactionKind.CreditCardNumbers => ("credit card number", "credit card numbers"),
            RedactionKind.BankRoutingNumbers => ("routing number", "routing numbers"),
            RedactionKind.Ibans => ("IBAN", "IBANs"),
            RedactionKind.Urls => ("URL", "URLs"),
            _ => ("item", "items"),
        };
        return $"{count} {(count == 1 ? singular : plural)}";
    }
}
