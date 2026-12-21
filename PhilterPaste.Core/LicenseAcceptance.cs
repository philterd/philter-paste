using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhilterPaste.Core;

/// <summary>How the person said they use Philter Paste, when they agreed to the license or later in Settings.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<UsageKind>))]
public enum UsageKind
{
    /// <summary>Personal use: free.</summary>
    Personal,

    /// <summary>Work use: free while trying it out, then it needs a subscription.</summary>
    Work,
}

/// <summary>A user's agreement to a version of the Philterd Commercial License Agreement.</summary>
/// <param name="Usage">Personal or work use, chosen with the agreement. Null in records from before the question was asked.</param>
public sealed record LicenseAcceptance(string Version, DateTimeOffset AcceptedAt, UsageKind? Usage = null)
{
    /// <summary>
    /// Whether to remind that work use needs a subscription: the user said work use and has no current
    /// work license. Personal use, and users who haven't answered, are never reminded. Nothing is locked.
    /// </summary>
    public static bool ShouldRemind(UsageKind? usage, bool licensed) => usage == UsageKind.Work && !licensed;
}

/// <summary>
/// Remembers which version of the license agreement the user agreed to. It is per user, never per machine:
/// the file lives in the user's roaming AppData, which roaming profiles, Citrix profile management and
/// FSLogix carry between sessions and machines, so each person agrees once and a shared or
/// non-persistent machine still asks every new user.
/// </summary>
public sealed class LicenseAcceptanceStore
{
    public LicenseAcceptanceStore(string path)
    {
        Path = path;
    }

    /// <summary>license.json under the user's roaming app data folder.</summary>
    public static LicenseAcceptanceStore Default { get; } = new(System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Philterd", "PhilterPaste", "license.json"));

    public string Path { get; }

    /// <summary>The recorded agreement, or null if there is none or the file is unreadable.</summary>
    public LicenseAcceptance? Load()
    {
        try
        {
            return File.Exists(Path) ? JsonSerializer.Deserialize<LicenseAcceptance>(File.ReadAllText(Path)) : null;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            // Unreadable counts as not agreed: the user is asked again, which is safe.
            return null;
        }
    }

    /// <summary>True if the user has agreed to exactly <paramref name="version"/>.</summary>
    public bool HasAccepted(string version) => Load()?.Version == version;

    public void Save(LicenseAcceptance acceptance)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        var temp = Path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(acceptance, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, Path, overwrite: true);
    }
}
