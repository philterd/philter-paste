// Takes the place of PhilterDesktop/Data/LicenseRepository.cs: Philter Paste has no database, so the token
// is kept in a small JSON file beside license.json, with the same operations.

using System.Text.Json;

namespace PhilterPaste.Core.Licensing;

/// <summary>The stored work-use license token and when it was last obtained or refreshed.</summary>
public sealed record StoredLicense(string Token, DateTime LastRefreshUtc);

/// <summary>The machine-wide license file this user's copy last handled, by hash of its trimmed text.</summary>
/// <param name="KeptExisting">Skipped for the user's own longer license, so it's looked at again if that one goes.</param>
public sealed record HandledLicenseFile(string Hash, bool KeptExisting);

/// <summary>
/// Keeps the work license token in work-license.json, in the user's roaming app data folder like
/// license.json: per user, never per machine. The token is a signed license, not a secret. The handled
/// machine file is kept apart from the token, so removing the license doesn't forget it.
/// </summary>
public sealed class WorkLicenseStore
{
    private sealed record Data(StoredLicense? License, HandledLicenseFile? HandledFile);

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public WorkLicenseStore(string path)
    {
        Path = path;
    }

    /// <summary>work-license.json under the user's roaming app data folder.</summary>
    public static WorkLicenseStore Default { get; } = new(System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Philterd", "PhilterPaste", "work-license.json"));

    public string Path { get; }

    /// <summary>The stored license, or null if there is none or the file is unreadable.</summary>
    public StoredLicense? Get() => Load().License is { Token.Length: > 0 } license
        ? license with { LastRefreshUtc = DateTime.SpecifyKind(license.LastRefreshUtc, DateTimeKind.Utc) }
        : null;

    public void Save(string token, DateTime refreshedUtc) =>
        Write(Load() with { License = new StoredLicense(token, AsUtc(refreshedUtc)) });

    // Only a time marked local is converted; one with no kind is taken as UTC, as the parameter says.
    private static DateTime AsUtc(DateTime time) =>
        time.Kind == DateTimeKind.Local ? time.ToUniversalTime() : DateTime.SpecifyKind(time, DateTimeKind.Utc);

    /// <summary>Removes the license and keeps the handled machine file.</summary>
    public void Clear() => Write(Load() with { License = null });

    /// <summary>The machine-wide license file last handled, or null.</summary>
    public HandledLicenseFile? GetHandledFile() => Load().HandledFile;

    public void SetHandledFile(string hash, bool keptExisting) =>
        Write(Load() with { HandledFile = new HandledLicenseFile(hash, keptExisting) });

    private Data Load()
    {
        try
        {
            return File.Exists(Path) ? JsonSerializer.Deserialize<Data>(File.ReadAllText(Path)) ?? new Data(null, null) : new Data(null, null);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            // Unreadable counts as no license: Philter Paste keeps working and reminds about work use.
            return new Data(null, null);
        }
    }

    private void Write(Data data)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        var temp = Path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(data, JsonOptions));
        File.Move(temp, Path, overwrite: true);
    }
}
