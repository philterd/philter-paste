using System.Runtime.Versioning;

namespace PhilterPaste.Core.Licensing;

/// <summary>
/// A license an administrator sets for everyone on a computer, for managed deployments such as Citrix,
/// Azure Virtual Desktop, Remote Desktop Services, or a managed fleet: the text of the Philter Paste license
/// file, in the machine policy value <c>HKLM\SOFTWARE\Policies\PhilterPaste\License</c>.
/// <para>
/// When it holds a genuine Philter Paste license, Philter Paste is licensed for every user of the computer.
/// The organization accepted the license agreement when it subscribed, so users aren't asked to agree, or
/// whether they use Philter Paste for personal use or work. Nothing is kept in users' profiles and nothing is
/// renewed: the license's end date is deliberately ignored, and account.philterd.ai is never contacted. Like
/// every Philter Paste license, it only stops the work-use reminder; nothing is ever locked.
/// </para>
/// </summary>
public static class ManagedLicense
{
    /// <summary>The value's name under <see cref="MachineLicenseFile.PolicyKeyPath"/>.</summary>
    public const string PolicyValueName = "License";

    /// <summary>
    /// The license in <paramref name="policyValue"/> if it's a genuine Philter Paste license, whatever its end
    /// date; otherwise null. Spaces, line breaks and surrounding quotes from pasting are ignored.
    /// </summary>
    public static LicenseInfo? Read(string? policyValue, IReadOnlyDictionary<string, string> keys)
    {
        string text = string.Concat((policyValue ?? string.Empty).Where(c => !char.IsWhiteSpace(c))).Trim('"');
        if (text.Length == 0 || text.Length > LicenseActivation.MaxLicenseFileBytes)
        {
            return null;
        }
        return LicenseToken.Verify(text, keys);
    }

    /// <summary>The machine policy value, as an administrator set it, or null.</summary>
    [SupportedOSPlatform("windows")]
    public static string? ReadPolicyValue() => MachineLicenseFile.ReadPolicyValue(PolicyValueName);

    /// <summary>"Licensed for work use by your organization, to it@acme.com (500 seats). Set by your IT department."</summary>
    public static string Describe(LicenseInfo info)
    {
        string seats = info.Seats > 1 ? $" ({info.Seats} seats)" : string.Empty;
        return $"Licensed for work use by your organization, to {info.Email}{seats}. Set by your IT department.";
    }
}
