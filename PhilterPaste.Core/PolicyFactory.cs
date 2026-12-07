using Phileas.Model;
using Phileas.Policy;
using Phileas.Policy.Filters;
using PhileasPolicy = Phileas.Policy.Policy;

namespace PhilterPaste.Core;

/// <summary>Builds the Phileas policy for a set of <see cref="RedactionKind"/>s, and maps spans back to kinds.</summary>
public static class PolicyFactory
{
    /// <summary>
    /// Builds a policy that detects <paramref name="kinds"/>. Names are detected by the on-device model
    /// in <paramref name="nameModelDirectory"/>; with no model, names are not detected.
    /// </summary>
    public static PhileasPolicy Create(IEnumerable<RedactionKind> kinds, string? nameModelDirectory)
    {
        var identifiers = new Identifiers();

        foreach (var kind in kinds.Distinct())
        {
            switch (kind)
            {
                case RedactionKind.Names:
                    if (NameModel.HasModelFiles(nameModelDirectory))
                    {
                        identifiers.PhEyes = new List<PhEye>
                        {
                            new()
                            {
                                PhEyeConfiguration = new PhEyeConfiguration
                                {
                                    ModelPath = nameModelDirectory,
                                    Labels = new List<string>(NameModel.Labels),
                                    Threshold = NameModel.Threshold,
                                },
                            },
                        };
                    }
                    break;
                case RedactionKind.Dates:
                    identifiers.Date = new Date { OnlyValidDates = true };
                    break;
                case RedactionKind.Ages:
                    identifiers.Age = new Age();
                    break;
                case RedactionKind.EmailAddresses:
                    identifiers.EmailAddress = new EmailAddress();
                    break;
                case RedactionKind.PhoneNumbers:
                    identifiers.PhoneNumber = new PhoneNumber();
                    break;
                case RedactionKind.ZipCodes:
                    // Only real US ZIP codes, checked against the list Phileas bundles, so numbers such as
                    // "Order 54321" are left alone. A real ZIP (e.g. "Invoice 48213") still matches.
                    identifiers.ZipCode = new ZipCode { Validate = true };
                    break;
                case RedactionKind.Ssns:
                    identifiers.Ssn = new Ssn();
                    identifiers.Itin = new Itin();
                    break;
                case RedactionKind.IpAddresses:
                    identifiers.IpAddress = new IpAddress();
                    break;
                case RedactionKind.CreditCardNumbers:
                    identifiers.CreditCard = new CreditCard();
                    break;
                case RedactionKind.BankRoutingNumbers:
                    // US ABA routing numbers: nine digits that pass the ABA checksum.
                    identifiers.BankRoutingNumber = new BankRoutingNumber();
                    break;
                case RedactionKind.Ibans:
                    // Only IBANs that pass the mod-97 checksum, written with or without the spaces.
                    identifiers.IbanCode = new IbanCode { OnlyValidIBANCodes = true, AllowSpaces = true };
                    break;
                case RedactionKind.Urls:
                    identifiers.Url = new Url();
                    break;
            }
        }

        return new PhileasPolicy { Name = "philter-paste", Identifiers = identifiers };
    }

    /// <summary>The kind a Phileas span belongs to, or null for a span this app did not ask for.</summary>
    public static RedactionKind? KindOf(Span span) => span.FilterType switch
    {
        FilterType.Person or FilterType.PhEye or FilterType.FirstName or FilterType.Surname
            or FilterType.PhysicianName => RedactionKind.Names,
        // The PhEye filter reports labels other than "person" (ours is "name") as Other.
        FilterType.Other => RedactionKind.Names,
        FilterType.Date => RedactionKind.Dates,
        FilterType.Age => RedactionKind.Ages,
        FilterType.EmailAddress => RedactionKind.EmailAddresses,
        FilterType.PhoneNumber or FilterType.PhoneNumberExtension => RedactionKind.PhoneNumbers,
        FilterType.ZipCode => RedactionKind.ZipCodes,
        FilterType.Ssn or FilterType.Itin => RedactionKind.Ssns,
        FilterType.IpAddress => RedactionKind.IpAddresses,
        FilterType.CreditCard => RedactionKind.CreditCardNumbers,
        FilterType.BankRoutingNumber => RedactionKind.BankRoutingNumbers,
        FilterType.IbanCode => RedactionKind.Ibans,
        FilterType.Url => RedactionKind.Urls,
        _ => null,
    };
}
