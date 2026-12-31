using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhilterPaste.Core;

/// <summary>When the session's placeholders are forgotten.</summary>
public enum SessionClearMode
{
    /// <summary>After an hour with no redactions, or when the app exits.</summary>
    AfterOneHourIdle,

    /// <summary>Only when the app exits (or the user clears it).</summary>
    OnExit,
}

/// <summary>The user's settings. Nothing here is sensitive: no text or placeholders are stored.</summary>
public sealed class AppSettings
{
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromHours(1);

    /// <summary>The kinds of information to redact.</summary>
    [JsonConverter(typeof(KindSetConverter))]
    public HashSet<RedactionKind> Kinds { get; set; } = new(Presets.Healthcare.Kinds);

    public SessionClearMode SessionClear { get; set; } = SessionClearMode.AfterOneHourIdle;

    /// <summary>Copy redacted text with Windows clipboard history and cloud sync turned off for it.</summary>
    public bool KeepRedactedOutOfHistory { get; set; } = true;

    /// <summary>The shortcut that redacts the clipboard from anywhere, or null for none.</summary>
    public Hotkey? Hotkey { get; set; } = Hotkey.Default;

    /// <summary>Show a notification after the hotkey redacts the clipboard.</summary>
    public bool ShowNotificationAfterRedacting { get; set; } = true;

    /// <summary>True once the user has been told that closing the window leaves the app in the tray.</summary>
    public bool TrayHintShown { get; set; }

    /// <summary>Check philterd.ai about once a day for a new version and a new license agreement.</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>The newest license agreement version an update check has seen, or null if none has.</summary>
    public string? PublishedLicenseVersion { get; set; }

    /// <summary>The newest version of Philter Paste the user was told about, so it isn't announced twice.</summary>
    public string? LastNotifiedUpdateVersion { get; set; }

    /// <summary>The preset the switches match, or "Custom".</summary>
    [JsonIgnore]
    public string PresetName => Presets.Matching(Kinds)?.Name ?? Presets.CustomName;

    public void ApplyPreset(Preset preset) => Kinds = new HashSet<RedactionKind>(preset.Kinds);
}

/// <summary>
/// Reads and writes <see cref="AppSettings.Kinds"/> by name, skipping names this version doesn't know (such
/// as "StreetAddresses", "MedicalRecordNumbers" and "DriversLicenseNumbers", which earlier versions
/// offered), so a removed kind doesn't reset all the settings.
/// </summary>
internal sealed class KindSetConverter : JsonConverter<HashSet<RedactionKind>>
{
    // Kinds split since earlier versions. "BankAccountNumbers" covered routing numbers and IBANs, which are
    // now a kind each.
    private static readonly Dictionary<string, RedactionKind[]> Renamed = new(StringComparer.OrdinalIgnoreCase)
    {
        ["BankAccountNumbers"] = [RedactionKind.BankRoutingNumbers, RedactionKind.Ibans],
    };

    public override HashSet<RedactionKind> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("Expected an array of kinds.");
        }

        var kinds = new HashSet<RedactionKind>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (reader.TokenType == JsonTokenType.String && reader.GetString() is { } name
                && Renamed.TryGetValue(name, out var renamed))
            {
                kinds.UnionWith(renamed);
            }
            else if (reader.TokenType == JsonTokenType.String
                && Enum.TryParse<RedactionKind>(reader.GetString(), ignoreCase: true, out var kind)
                && Enum.IsDefined(kind))
            {
                kinds.Add(kind);
            }
            else
            {
                reader.Skip();
            }
        }
        return kinds;
    }

    public override void Write(Utf8JsonWriter writer, HashSet<RedactionKind> value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var kind in value.Order())
        {
            writer.WriteStringValue(kind.ToString());
        }
        writer.WriteEndArray();
    }
}

/// <summary>Loads and saves <see cref="AppSettings"/> as JSON.</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <param name="path">Where settings are read and saved.</param>
    /// <param name="legacyPath">An older location, read only while <paramref name="path"/> doesn't exist yet.</param>
    public SettingsStore(string path, string? legacyPath = null)
    {
        Path = path;
        LegacyPath = legacyPath;
    }

    /// <summary>
    /// The settings file in the user's roaming app data folder, next to the license agreement and work license,
    /// so roaming profiles (Citrix and other VDI) keep all of Philter Paste's choices together. Earlier versions
    /// kept it in local app data; that file is still read until settings are first saved here.
    /// </summary>
    public static SettingsStore Default { get; } = new(
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Philterd", "PhilterPaste", "settings.json"),
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Philterd", "PhilterPaste", "settings.json"));

    public string Path { get; }

    public string? LegacyPath { get; }

    /// <summary>Reads the settings (or, before the first save, the legacy file), or the defaults if missing or unreadable.</summary>
    public AppSettings Load()
    {
        try
        {
            var path = File.Exists(Path) ? Path : LegacyPath is not null && File.Exists(LegacyPath) ? LegacyPath : null;
            if (path is not null)
            {
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options) ?? new AppSettings();
            }
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            // A damaged file shouldn't stop the app: start from the defaults and overwrite it on next save.
        }
        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        var temp = Path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, Options));
        File.Move(temp, Path, overwrite: true);
    }
}
