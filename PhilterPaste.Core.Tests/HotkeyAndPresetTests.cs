using PhilterPaste.Core;

namespace PhilterPaste.Core.Tests;

public class HotkeyAndPresetTests
{
    [Fact]
    public void DefaultHotkeyIsCtrlShiftR()
    {
        Assert.Equal("Ctrl+Shift+R", Hotkey.Default.ToString());
        Assert.True(Hotkey.Default.IsValid);
    }

    [Theory]
    [InlineData(HotkeyModifiers.Shift, 0x52, false)] // Shift+R would take over typing
    [InlineData(HotkeyModifiers.None, 0x70, false)]
    [InlineData(HotkeyModifiers.Control, 0x11, false)] // a modifier alone
    [InlineData(HotkeyModifiers.Alt, 0x70, true)]
    [InlineData(HotkeyModifiers.Windows | HotkeyModifiers.Shift, 0x56, true)]
    public void ValidHotkeysNeedCtrlAltOrWinAndOneKey(HotkeyModifiers modifiers, int key, bool valid)
    {
        Assert.Equal(valid, new Hotkey(modifiers, key).IsValid);
    }

    [Fact]
    public void HotkeyNamesKeys()
    {
        Assert.Equal("Ctrl+Alt+F5", new Hotkey(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x74).ToString());
        Assert.Equal("Win+Space", new Hotkey(HotkeyModifiers.Windows, 0x20).ToString());
    }

    [Fact]
    public void HotkeySettingRoundTripsIncludingOff()
    {
        var path = Path.Combine(Path.GetTempPath(), $"philter-paste-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SettingsStore(path);
            store.Save(new AppSettings { Hotkey = new Hotkey(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x56) });
            Assert.Equal(new Hotkey(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x56), store.Load().Hotkey);

            store.Save(new AppSettings { Hotkey = null });
            Assert.Null(store.Load().Hotkey);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void PresetsAreDistinctAndLegalIsOffered()
    {
        Assert.Equal(["Healthcare", "Legal", "Financial", "General"], Presets.All.Select(p => p.Name));
        foreach (var preset in Presets.All)
        {
            // Each preset's switches must name that preset, not another one with the same switches.
            Assert.Equal(preset.Name, Presets.Matching(preset.Kinds)?.Name);
        }
    }

    [Fact]
    public void RedactingRedactedTextLeavesPlaceholdersAlone()
    {
        var redactor = new Redactor(nameModelDirectory: "does-not-exist");
        var session = new RedactionSession();
        var first = redactor.Redact("Email a@example.com or call 555-867-5309.", Presets.Healthcare.Kinds, session);
        session.Commit(first);

        var second = redactor.Redact(first.Text, Presets.Healthcare.Kinds, session);
        Assert.Equal(first.Text, second.Text);
        Assert.Empty(second.Redactions);
    }
}
