using System.Text.Json;

namespace PhilterPaste.Core;

/// <summary>A user's agreement to a version of the Philterd Commercial License Agreement.</summary>
public sealed record LicenseAcceptance(string Version, DateTimeOffset AcceptedAt);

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
