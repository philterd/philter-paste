// Copied from PhilterDesktop.Tests/WorkLicenseTests.cs. Differences: the license is stored in a
// WorkLicenseStore file, with tests of that file in place of Desktop's database ones.

using System.Net;
using PhilterPaste.Core.Licensing;
using Stub = PhilterPaste.Core.Tests.Licensing.TestLicenses.StubHandler;

namespace PhilterPaste.Core.Tests.Licensing;

public sealed class WorkLicenseTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

    private readonly string _dir;
    private readonly WorkLicenseStore _store;
    private readonly WorkLicense _license;

    public WorkLicenseTests()
    {
        _store = TestLicenses.TempStore(out _dir);
        _license = new WorkLicense(_store, TestLicenses.Keys);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* best effort */ }
    }

    private static LicenseClient Answering(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        TestLicenses.Client(Stub.Json(status, json));

    private static string Tampered()
    {
        string[] parts = TestLicenses.Valid.Split('.');
        return parts[0] + "." + TestLicenses.Make(seats: 300).Split('.')[1] + "." + parts[2];
    }

    // --- Nothing stored ---

    [Fact]
    public async Task NoLicense_IsNotCurrent_AndNeverCallsTheServer()
    {
        Assert.Null(_license.Stored());
        Assert.Null(_license.Current(Now));
        Assert.False(_license.IsRefreshDue(Now));
        Stub stub = Stub.Throws(new InvalidOperationException("must not be called"));
        Assert.Null(await _license.RefreshIfDueAsync(TestLicenses.Client(stub), Now));
        Assert.Empty(stub.Requests);
    }

    // --- Accepting a token ---

    [Fact]
    public void Accept_StoresAVerifiedToken()
    {
        LicenseInfo? info = _license.Accept(TestLicenses.Valid + "\n", Now);
        Assert.Equal("jane@example.com", info?.Email);
        Assert.Equal(TestLicenses.Valid, _store.Get()!.Token); // stored trimmed
        Assert.Equal(Now, _store.Get()!.LastRefreshUtc);
        Assert.NotNull(_license.Current(Now));
    }

    [Theory]
    [InlineData("garbage")]
    [InlineData("")]
    [InlineData(TestLicenses.DesktopVector)]
    public void Accept_RefusesABadToken_AndStoresNothing(string token)
    {
        Assert.Null(_license.Accept(token, Now));
        Assert.Null(_store.Get());
        Assert.False(File.Exists(_store.Path));
    }

    [Fact]
    public void Accept_ATamperedToken_KeepsTheExistingLicense()
    {
        _license.Accept(TestLicenses.Valid, Now);
        Assert.Null(_license.Accept(Tampered(), Now));
        Assert.Equal(TestLicenses.Valid, _store.Get()!.Token);
    }

    // A license signed with a key this build doesn't trust is stored nowhere and counts for nothing.
    [Fact]
    public void ProductionBuild_RefusesTestKeyTokens()
    {
        var production = new WorkLicense(_store);
        Assert.Null(production.Accept(TestLicenses.Valid, Now));
        Assert.Null(_store.Get());
    }

    [Fact]
    public void Current_EndsAfterTheGracePeriod_ButTheLicenseStaysStored()
    {
        _license.Accept(TestLicenses.Valid, Now); // expires 2027-11-15
        Assert.NotNull(_license.Current(new DateTime(2027, 12, 15, 0, 0, 0, DateTimeKind.Utc)));
        Assert.Null(_license.Current(new DateTime(2027, 12, 16, 0, 0, 0, DateTimeKind.Utc)));
        Assert.NotNull(_license.Stored()); // kept so a renewal can still refresh it
    }

    [Fact]
    public void Remove_ClearsTheLicense()
    {
        _license.Accept(TestLicenses.Valid, Now);
        _license.Remove();
        Assert.Null(_license.Stored());
        Assert.Null(_store.Get());
    }

    [Fact]
    public void License_PersistsAcrossInstances()
    {
        _license.Accept(TestLicenses.Valid, Now);
        var again = new WorkLicense(new WorkLicenseStore(_store.Path), TestLicenses.Keys);
        Assert.Equal("jane@example.com", again.Current(Now)?.Email);
        Assert.Equal(DateTimeKind.Utc, new WorkLicenseStore(_store.Path).Get()!.LastRefreshUtc.Kind);
    }

    // A refresh time with no kind is taken as UTC, not shifted by the computer's time zone.
    [Fact]
    public void RefreshTime_WithNoKind_IsKeptAsUtc()
    {
        var unspecified = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Unspecified);
        _store.Save(TestLicenses.Valid, unspecified);
        Assert.Equal(new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc), new WorkLicenseStore(_store.Path).Get()!.LastRefreshUtc);
    }

    // An unreadable file counts as no license: Philter Paste keeps working and only reminds.
    [Fact]
    public void UnreadableFile_IsNoLicense()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(_store.Path, "{ not json");
        Assert.Null(_license.Stored());
        Assert.Null(_store.GetHandledFile());
        Assert.NotNull(_license.Accept(TestLicenses.Valid, Now)); // and a new license replaces it
    }

    // Removing the license keeps the machine file it may have come from marked as handled.
    [Fact]
    public void Remove_KeepsTheHandledMachineFile()
    {
        _store.SetHandledFile("ABC", keptExisting: false);
        _license.Accept(TestLicenses.Valid, Now);
        _license.Remove();
        Assert.Equal(new HandledLicenseFile("ABC", false), _store.GetHandledFile());
    }

    // --- When a refresh is due ---

    [Theory]
    [InlineData(0, false)]
    [InlineData(29, false)]
    [InlineData(30, true)]
    [InlineData(90, true)]
    public void Refresh_IsMonthly(int daysLater, bool expected)
    {
        _license.Accept(TestLicenses.Valid, Now);
        Assert.Equal(expected, _license.IsRefreshDue(Now.AddDays(daysLater)));
    }

    [Fact]
    public void Refresh_IsDue_WhenTheClockMovedBack()
    {
        _license.Accept(TestLicenses.Valid, Now);
        Assert.True(_license.IsRefreshDue(Now.AddDays(-1)));
    }

    // Past its expiry date a license may have renewed, so it's checked without waiting a month.
    [Fact]
    public void Refresh_IsDue_OnceTheLicenseHasExpired()
    {
        DateTime justBefore = new(2027, 11, 14, 0, 0, 0, DateTimeKind.Utc);
        _license.Accept(TestLicenses.Valid, justBefore);
        Assert.False(_license.IsRefreshDue(justBefore.AddDays(1))); // the expiry date itself
        Assert.True(_license.IsRefreshDue(justBefore.AddDays(2)));  // the day after
    }

    // --- Refresh outcomes ---

    [Fact]
    public async Task Refresh_ReplacesTheTokenWithTheNewOne()
    {
        _license.Accept(TestLicenses.Valid, Now);
        string renewed = TestLicenses.Make(expires: "2028-11-15");
        DateTime later = Now.AddDays(31);

        Assert.Equal(LicenseOutcome.Licensed, await _license.RefreshIfDueAsync(Answering($"{{\"licensed\":true,\"token\":\"{renewed}\"}}"), later));
        Assert.Equal(new DateTime(2028, 11, 15, 0, 0, 0, DateTimeKind.Utc), _license.Stored()!.Expires);
        Assert.Equal(later, _store.Get()!.LastRefreshUtc);
        Assert.False(_license.IsRefreshDue(later));
    }

    // A changed purchaser email from the server is taken as given (the server decides).
    [Fact]
    public async Task Refresh_AdoptsTheTokensEmail()
    {
        _license.Accept(TestLicenses.Valid, Now);
        string moved = TestLicenses.Make(email: "new.owner@example.com");
        await _license.RefreshIfDueAsync(Answering($"{{\"licensed\":true,\"token\":\"{moved}\"}}"), Now.AddDays(31));
        Assert.Equal("new.owner@example.com", _license.Stored()!.Email);
    }

    [Fact]
    public async Task Refresh_KeepsTheOldToken_WhenTheNewOneDoesntVerify()
    {
        _license.Accept(TestLicenses.Valid, Now);
        DateTime later = Now.AddDays(31);
        Assert.Equal(LicenseOutcome.Unavailable,
            await _license.RefreshIfDueAsync(Answering($"{{\"licensed\":true,\"token\":\"{Tampered()}\"}}"), later));
        Assert.Equal(TestLicenses.Valid, _store.Get()!.Token);
        Assert.True(_license.IsRefreshDue(later)); // tried again later
    }

    // A Philter Desktop token sent back by mistake is not taken as a Philter Paste license.
    [Fact]
    public async Task Refresh_KeepsTheOldToken_WhenTheServerSendsADesktopToken()
    {
        _license.Accept(TestLicenses.Valid, Now);
        Assert.Equal(LicenseOutcome.Unavailable,
            await _license.RefreshIfDueAsync(Answering($"{{\"licensed\":true,\"token\":\"{TestLicenses.DesktopVector}\"}}"), Now.AddDays(31)));
        Assert.Equal(TestLicenses.Valid, _store.Get()!.Token);
    }

    [Theory]
    [InlineData("{\"licensed\":false}", HttpStatusCode.OK, LicenseOutcome.NotLicensed)]
    [InlineData("{\"error\":\"invalid_token\"}", HttpStatusCode.BadRequest, LicenseOutcome.InvalidToken)]
    public async Task Refresh_RemovesTheLicense_OnADefiniteNo(string json, HttpStatusCode status, LicenseOutcome expected)
    {
        _license.Accept(TestLicenses.Valid, Now);
        Assert.Equal(expected, await _license.RefreshIfDueAsync(Answering(json, status), Now.AddDays(31)));
        Assert.Null(_license.Stored());
    }

    [Theory]
    [InlineData("{\"error\":\"unavailable\"}", HttpStatusCode.ServiceUnavailable, LicenseOutcome.Unavailable)]
    [InlineData("{\"error\":\"rate_limited\"}", HttpStatusCode.TooManyRequests, LicenseOutcome.RateLimited)]
    [InlineData("<html>portal</html>", HttpStatusCode.OK, LicenseOutcome.Unavailable)]
    public async Task Refresh_KeepsTheLicense_WhenThereIsNoAnswer(string json, HttpStatusCode status, LicenseOutcome expected)
    {
        _license.Accept(TestLicenses.Valid, Now);
        DateTime later = Now.AddDays(31);
        Assert.Equal(expected, await _license.RefreshIfDueAsync(Answering(json, status), later));
        Assert.Equal(TestLicenses.Valid, _store.Get()!.Token);
        Assert.Equal(Now, _store.Get()!.LastRefreshUtc); // not counted as a refresh
    }

    [Fact]
    public async Task Refresh_Offline_KeepsTheLicense()
    {
        _license.Accept(TestLicenses.Valid, Now);
        Assert.Equal(LicenseOutcome.Unavailable,
            await _license.RefreshIfDueAsync(TestLicenses.Client(Stub.Throws(new HttpRequestException("offline"))), Now.AddDays(31)));
        Assert.NotNull(_license.Stored());
    }

    [Fact]
    public async Task Refresh_NotDue_SendsNothing()
    {
        _license.Accept(TestLicenses.Valid, Now);
        Stub stub = Stub.Json(HttpStatusCode.OK, "{\"licensed\":false}");
        Assert.Null(await _license.RefreshIfDueAsync(TestLicenses.Client(stub), Now.AddDays(5)));
        Assert.Empty(stub.Requests);
        Assert.NotNull(_license.Stored());
    }

    [Fact]
    public void RefreshInterval_IsThirtyDays() => Assert.Equal(TimeSpan.FromDays(30), WorkLicense.RefreshInterval);
}
