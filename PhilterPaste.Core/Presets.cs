namespace PhilterPaste.Core;

/// <summary>A named starting point for which kinds of information to redact.</summary>
public sealed record Preset(string Name, IReadOnlySet<RedactionKind> Kinds);

/// <summary>The built-in presets offered in the "Redact for" list.</summary>
public static class Presets
{
    public static Preset Healthcare { get; } = new("Healthcare", new HashSet<RedactionKind>
    {
        RedactionKind.Names,
        RedactionKind.Dates,
        RedactionKind.Ages,
        RedactionKind.EmailAddresses,
        RedactionKind.PhoneNumbers,
        RedactionKind.ZipCodes,
        RedactionKind.Ssns,
        RedactionKind.IpAddresses,
    });

    public static Preset Legal { get; } = new("Legal", new HashSet<RedactionKind>
    {
        RedactionKind.Names,
        RedactionKind.Dates,
        RedactionKind.Ages,
        RedactionKind.EmailAddresses,
        RedactionKind.PhoneNumbers,
        RedactionKind.ZipCodes,
        RedactionKind.Ssns,
        RedactionKind.BankRoutingNumbers,
        RedactionKind.Ibans,
    });

    public static Preset General { get; } = new("General", new HashSet<RedactionKind>
    {
        RedactionKind.Names,
        RedactionKind.EmailAddresses,
        RedactionKind.PhoneNumbers,
        RedactionKind.Ssns,
        RedactionKind.CreditCardNumbers,
        RedactionKind.IpAddresses,
    });

    public static Preset Financial { get; } = new("Financial", new HashSet<RedactionKind>
    {
        RedactionKind.Names,
        RedactionKind.Dates,
        RedactionKind.EmailAddresses,
        RedactionKind.PhoneNumbers,
        RedactionKind.ZipCodes,
        RedactionKind.Ssns,
        RedactionKind.CreditCardNumbers,
        RedactionKind.BankRoutingNumbers,
        RedactionKind.Ibans,
    });

    public static IReadOnlyList<Preset> All { get; } = [Healthcare, Legal, Financial, General];

    /// <summary>The name shown when the switches match no preset.</summary>
    public const string CustomName = "Custom";

    public static Preset? Find(string name) =>
        All.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The preset whose kinds are exactly <paramref name="kinds"/>, or null.</summary>
    public static Preset? Matching(IEnumerable<RedactionKind> kinds)
    {
        var set = kinds.ToHashSet();
        return All.FirstOrDefault(p => p.Kinds.SetEquals(set));
    }
}
