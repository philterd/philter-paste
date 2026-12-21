using PhilterPaste.Core;

namespace PhilterPaste.Core.Tests.Licensing;

/// <summary>The personal-or-work answer, recorded with the license agreement.</summary>
public sealed class UsageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"philter-paste-usage-{Guid.NewGuid():N}");

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* best effort */ }
    }

    [Theory]
    [InlineData(UsageKind.Work, false, true)]
    [InlineData(UsageKind.Work, true, false)]
    [InlineData(UsageKind.Personal, false, false)]
    [InlineData(UsageKind.Personal, true, false)]
    [InlineData(null, false, false)]
    public void OnlyUnlicensedWorkUse_IsReminded(UsageKind? usage, bool licensed, bool remind) =>
        Assert.Equal(remind, LicenseAcceptance.ShouldRemind(usage, licensed));

    [Fact]
    public void Usage_RoundTripsByName()
    {
        var store = new LicenseAcceptanceStore(Path.Combine(_dir, "license.json"));
        var accepted = new LicenseAcceptance("2.1", new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.Zero), UsageKind.Work);
        store.Save(accepted);

        Assert.Equal(accepted, store.Load());
        Assert.Contains("\"Work\"", File.ReadAllText(store.Path)); // readable by people, not an enum number
    }

    // Records written before the question was asked have no usage, and still count as agreed.
    [Fact]
    public void AnOlderRecord_HasNoUsage()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "license.json");
        File.WriteAllText(path, "{\"Version\":\"2.0\",\"AcceptedAt\":\"2026-12-01T10:00:00+00:00\"}");
        LicenseAcceptance? loaded = new LicenseAcceptanceStore(path).Load();

        Assert.NotNull(loaded);
        Assert.Null(loaded.Usage);
        Assert.True(new LicenseAcceptanceStore(path).HasAccepted("2.0"));
    }
}
