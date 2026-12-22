using PhilterPaste.Core;

namespace PhilterPaste.Core.Tests;

public class SessionAndSettingsTests
{
    private sealed class FakeTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static RedactionResult OneEmail(string value, string placeholder) =>
        new(value, placeholder, [new Redaction(RedactionKind.EmailAddresses, value, placeholder, 0, 0)]);

    [Fact]
    public void ClearsOnlyAfterIdleTimeout()
    {
        var time = new FakeTime();
        var session = new RedactionSession(time);
        session.Commit(OneEmail("a@example.com", "[EMAIL-1]"));

        time.Now += TimeSpan.FromMinutes(59);
        Assert.False(session.ClearIfIdle(AppSettings.IdleTimeout));
        Assert.Equal(1, session.PlaceholderCount);

        time.Now += TimeSpan.FromMinutes(2);
        Assert.True(session.ClearIfIdle(AppSettings.IdleTimeout));
        Assert.Equal(0, session.PlaceholderCount);
    }

    [Fact]
    public void CommitContinuesNumberingAfterHighestPlaceholder()
    {
        var session = new RedactionSession();
        session.Commit(OneEmail("a@example.com", "[EMAIL-12]"));

        var draft = session.BeginDraft();
        Assert.Equal("[EMAIL-13]", draft.PlaceholderFor(RedactionKind.EmailAddresses, "b@example.com"));
        Assert.Equal("[EMAIL-12]", draft.PlaceholderFor(RedactionKind.EmailAddresses, "A@EXAMPLE.COM"));
    }

    [Fact]
    public void PresetNameFollowsSwitches()
    {
        var settings = new AppSettings();
        Assert.Equal("Healthcare", settings.PresetName);

        settings.Kinds.Add(RedactionKind.Urls);
        Assert.Equal(Presets.CustomName, settings.PresetName);

        settings.ApplyPreset(Presets.Financial);
        Assert.Equal("Financial", settings.PresetName);
    }

    [Fact]
    public void SettingsRoundTrip()
    {
        var path = Path.Combine(Path.GetTempPath(), $"philter-paste-{Guid.NewGuid():N}", "settings.json");
        try
        {
            var store = new SettingsStore(path);
            var settings = new AppSettings { SessionClear = SessionClearMode.OnExit, KeepRedactedOutOfHistory = false };
            settings.ApplyPreset(Presets.General);
            store.Save(settings);

            var loaded = store.Load();
            Assert.Equal(SessionClearMode.OnExit, loaded.SessionClear);
            Assert.False(loaded.KeepRedactedOutOfHistory);
            Assert.True(loaded.Kinds.SetEquals(Presets.General.Kinds));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
        }
    }

    // Settings moved from local to roaming app data: the old file is used until settings are saved in the new place.
    [Fact]
    public void LegacySettingsAreReadUntilSavedInTheNewPlace()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"philter-paste-{Guid.NewGuid():N}");
        var legacy = Path.Combine(dir, "local", "settings.json");
        var roaming = Path.Combine(dir, "roaming", "settings.json");
        try
        {
            var old = new AppSettings { SessionClear = SessionClearMode.OnExit };
            new SettingsStore(legacy).Save(old);

            var store = new SettingsStore(roaming, legacy);
            var loaded = store.Load();
            Assert.Equal(SessionClearMode.OnExit, loaded.SessionClear);

            loaded.KeepRedactedOutOfHistory = false;
            store.Save(loaded);
            Assert.True(File.Exists(roaming));

            // From now on the new file wins, even though the old one is still there.
            var reloaded = new SettingsStore(roaming, legacy).Load();
            Assert.Equal(SessionClearMode.OnExit, reloaded.SessionClear);
            Assert.False(reloaded.KeepRedactedOutOfHistory);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void NoSettingsFileAnywhereGivesDefaults()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"philter-paste-{Guid.NewGuid():N}");
        Assert.Equal("Healthcare", new SettingsStore(Path.Combine(dir, "a.json"), Path.Combine(dir, "b.json")).Load().PresetName);
    }

    [Fact]
    public void DamagedSettingsFileGivesDefaults()
    {
        var path = Path.Combine(Path.GetTempPath(), $"philter-paste-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, "{ not json");
        try
        {
            Assert.Equal("Healthcare", new SettingsStore(path).Load().PresetName);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void OldBankAccountKindLoadsAsRoutingNumbersAndIbans()
    {
        // Earlier versions' Financial preset, with bank account numbers and street addresses.
        var path = Path.Combine(Path.GetTempPath(), $"philter-paste-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """
            { "Kinds": [ "Names", "Dates", "EmailAddresses", "PhoneNumbers", "StreetAddresses", "ZipCodes", "Ssns",
                         "CreditCardNumbers", "BankAccountNumbers" ] }
            """);
        try
        {
            var loaded = new SettingsStore(path).Load();
            Assert.Contains(RedactionKind.BankRoutingNumbers, loaded.Kinds);
            Assert.Contains(RedactionKind.Ibans, loaded.Kinds);
            Assert.Equal("Financial", loaded.PresetName);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void RemovedKindIsDroppedWithoutLosingOtherSettings()
    {
        // Earlier versions offered street addresses and medical record numbers; settings files may still list them.
        var path = Path.Combine(Path.GetTempPath(), $"philter-paste-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """
            {
              "Kinds": [ "Names", "Dates", "Ages", "EmailAddresses", "PhoneNumbers", "StreetAddresses", "ZipCodes",
                         "Ssns", "MedicalRecordNumbers", "DriversLicenseNumbers", "IpAddresses" ],
              "SessionClear": "OnExit"
            }
            """);
        try
        {
            var loaded = new SettingsStore(path).Load();
            Assert.Equal(SessionClearMode.OnExit, loaded.SessionClear);
            Assert.Equal("Healthcare", loaded.PresetName);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void LicenseAcceptanceIsPerVersion()
    {
        var path = Path.Combine(Path.GetTempPath(), $"philter-paste-{Guid.NewGuid():N}", "license.json");
        try
        {
            var store = new LicenseAcceptanceStore(path);
            Assert.False(store.HasAccepted("2.0"));

            store.Save(new LicenseAcceptance("2.0", DateTimeOffset.UtcNow));
            Assert.True(store.HasAccepted("2.0"));
            // New terms: the user is asked again.
            Assert.False(store.HasAccepted("2.1"));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
        }
    }

    [Fact]
    public void DamagedLicenseFileMeansNotAccepted()
    {
        var path = Path.Combine(Path.GetTempPath(), $"philter-paste-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, "{ not json");
        try
        {
            Assert.False(new LicenseAcceptanceStore(path).HasAccepted("2.0"));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
