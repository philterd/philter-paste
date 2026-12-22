// Copied from PhilterDesktop.Tests/MachineLicenseFileTests.cs. Differences: a WorkLicenseStore file per
// user, Philter Paste's path and policy key, Philter Desktop license files refused, and no retry or
// logging tests (Philter Paste has neither).

using System.Diagnostics;
using System.Net;
using System.Text;
using PhilterPaste.Core.Licensing;
using Stub = PhilterPaste.Core.Tests.Licensing.TestLicenses.StubHandler;

namespace PhilterPaste.Core.Tests.Licensing;

public sealed class MachineLicenseFileTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly string _dir;
    private readonly WorkLicenseStore _store;
    private readonly WorkLicense _license;

    public MachineLicenseFileTests()
    {
        _dir = Directory.CreateTempSubdirectory("philter-paste-machine-").FullName;
        _store = new WorkLicenseStore(Path.Combine(_dir, "user", "work-license.json"));
        _license = new WorkLicense(_store, TestLicenses.Keys);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* best effort */ }
    }

    private string LicenseFile(string text)
    {
        string path = Path.Combine(_dir, "license.txt");
        File.WriteAllText(path, text);
        return path;
    }

    private MachineLicenseImport ImportFile(string path, DateTime? now = null) =>
        MachineLicenseFile.ImportAtStartup(_license, path, Timeout, now ?? Now);

    private static string BadSignature()
    {
        string[] parts = TestLicenses.Valid.Split('.');
        char[] signature = parts[2].ToCharArray();
        signature[10] = signature[10] == 'A' ? 'B' : 'A';
        return parts[0] + "." + parts[1] + "." + new string(signature);
    }

    // --- Importing ---

    [Fact]
    public void AValidCurrentFile_IsImported()
    {
        Assert.Equal(MachineLicenseImport.Imported, ImportFile(LicenseFile(TestLicenses.Valid + "\r\n")));
        Assert.Equal("jane@example.com", _license.Current(Now)?.Email);
        Assert.Equal(TestLicenses.Valid, _store.Get()!.Token);
        Assert.Equal(Now, _store.Get()!.LastRefreshUtc);
    }

    [Fact]
    public void AnImportedLicense_IsRefreshedLikeAnyOther()
    {
        ImportFile(LicenseFile(TestLicenses.Valid));
        Assert.False(_license.IsRefreshDue(Now));
        Assert.True(_license.IsRefreshDue(Now + WorkLicense.RefreshInterval));
    }

    // Each Windows user has their own license file, so each imports the same machine file once.
    [Fact]
    public void EachUser_ImportsTheSameFile()
    {
        string path = LicenseFile(TestLicenses.Valid);
        Assert.Equal(MachineLicenseImport.Imported, ImportFile(path));

        var other = new WorkLicense(new WorkLicenseStore(Path.Combine(_dir, "other-user", "work-license.json")), TestLicenses.Keys);
        Assert.Equal(MachineLicenseImport.Imported, MachineLicenseFile.ImportAtStartup(other, path, Timeout, Now));
        Assert.NotNull(other.Current(Now));
    }

    // --- Handled once ---

    [Fact]
    public void TheSameFile_IsHandledOnlyOnce()
    {
        string path = LicenseFile(TestLicenses.Valid);
        ImportFile(path);
        Assert.Equal(MachineLicenseImport.AlreadyHandled, ImportFile(path));
    }

    [Fact]
    public void WhitespaceDifferences_AreTheSameFile()
    {
        ImportFile(LicenseFile(TestLicenses.Valid));
        Assert.Equal(MachineLicenseImport.AlreadyHandled, ImportFile(LicenseFile("  " + TestLicenses.Valid + "\n\n")));
    }

    [Fact]
    public async Task ALicenseTheServerRemoved_IsNotReimportedFromTheSameFile()
    {
        string path = LicenseFile(TestLicenses.Valid);
        ImportFile(path);
        DateTime later = Now + WorkLicense.RefreshInterval;
        LicenseOutcome? outcome = await _license.RefreshIfDueAsync(
            TestLicenses.Client(Stub.Json(HttpStatusCode.OK, "{\"licensed\":false}")), later);

        Assert.Equal(LicenseOutcome.NotLicensed, outcome);
        Assert.Null(_license.Stored());
        Assert.Equal(MachineLicenseImport.AlreadyHandled, ImportFile(path, later));
        Assert.Null(_license.Stored());
    }

    [Fact]
    public void ALicenseRemovedByHand_IsNotReimportedFromTheSameFile()
    {
        string path = LicenseFile(TestLicenses.Valid);
        ImportFile(path);
        _license.Remove();
        Assert.Equal(MachineLicenseImport.AlreadyHandled, ImportFile(path));
        Assert.Null(_license.Stored());
    }

    [Fact]
    public void ADifferentFile_IsImported_AfterTheFirstWasRemoved()
    {
        ImportFile(LicenseFile(TestLicenses.Valid));
        _license.Remove();
        string renewal = TestLicenses.Make(expires: "2028-11-15");
        Assert.Equal(MachineLicenseImport.Imported, ImportFile(LicenseFile(renewal)));
        Assert.Equal(renewal, _store.Get()!.Token);
    }

    [Fact]
    public void ARenewalFile_ReplacesTheEarlierImport()
    {
        ImportFile(LicenseFile(TestLicenses.Valid)); // expires 2027-11-15
        string renewal = TestLicenses.Make(expires: "2028-11-15");
        Assert.Equal(MachineLicenseImport.Imported, ImportFile(LicenseFile(renewal)));
        Assert.Equal(new DateTime(2028, 11, 15), _license.Current(Now)!.Expires);
    }

    [Fact]
    public void TheHandledFile_SurvivesANewInstance()
    {
        string path = LicenseFile(TestLicenses.Valid);
        ImportFile(path);
        var again = new WorkLicense(new WorkLicenseStore(_store.Path), TestLicenses.Keys);
        Assert.Equal(MachineLicenseImport.AlreadyHandled, MachineLicenseFile.ImportAtStartup(again, path, Timeout, Now));
    }

    // --- The user's own license ---

    [Fact]
    public void AUsersLongerLicense_IsKept()
    {
        string own = TestLicenses.Make(email: "own@example.com", expires: "2028-01-01");
        _license.Accept(own, Now);
        Assert.Equal(MachineLicenseImport.KeptExisting, ImportFile(LicenseFile(TestLicenses.Valid)));
        Assert.Equal(own, _store.Get()!.Token);
    }

    [Fact]
    public void AKeptFile_IsQuietOnLaterStarts()
    {
        _license.Accept(TestLicenses.Make(email: "own@example.com", expires: "2028-01-01"), Now);
        string path = LicenseFile(TestLicenses.Valid);
        Assert.Equal(MachineLicenseImport.KeptExisting, ImportFile(path));
        Assert.Equal(MachineLicenseImport.AlreadyHandled, ImportFile(path));
        Assert.Equal("own@example.com", _license.Current(Now)?.Email);
    }

    // The user's own license is refunded or removed: the deployed file takes over.
    [Fact]
    public void AKeptFile_IsImported_OnceTheUsersOwnLicenseIsGone()
    {
        _license.Accept(TestLicenses.Make(email: "own@example.com", expires: "2028-01-01"), Now);
        string path = LicenseFile(TestLicenses.Valid);
        ImportFile(path);
        _license.Remove();

        Assert.Equal(MachineLicenseImport.Imported, ImportFile(path));
        Assert.Equal("jane@example.com", _license.Current(Now)?.Email);
        // Handled for good now: if the server removes it, it isn't imported again.
        _license.Remove();
        Assert.Equal(MachineLicenseImport.AlreadyHandled, ImportFile(path));
    }

    [Fact]
    public async Task AKeptFile_IsImported_WhenTheServerRemovesTheUsersOwnLicense()
    {
        _license.Accept(TestLicenses.Make(email: "own@example.com", expires: "2028-01-01"), Now);
        string path = LicenseFile(TestLicenses.Valid);
        ImportFile(path);
        DateTime later = Now + WorkLicense.RefreshInterval;
        await _license.RefreshIfDueAsync(TestLicenses.Client(Stub.Json(HttpStatusCode.OK, "{\"licensed\":false}")), later);
        Assert.Null(_license.Stored());

        Assert.Equal(MachineLicenseImport.Imported, ImportFile(path, later));
        Assert.Equal("jane@example.com", _license.Current(later)?.Email);
    }

    [Fact]
    public void AKeptFile_ThatHasSinceExpired_IsNotImported()
    {
        _license.Accept(TestLicenses.Make(email: "own@example.com", expires: "2028-01-01"), Now);
        string path = LicenseFile(TestLicenses.Valid); // expires 2027-11-15, grace to 2027-12-15
        ImportFile(path);
        _license.Remove();
        DateTime later = new(2027, 12, 20, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(MachineLicenseImport.Expired, ImportFile(path, later));
        Assert.Null(_license.Stored());
        Assert.Equal(MachineLicenseImport.AlreadyHandled, ImportFile(path, later));
    }

    [Fact]
    public void AUsersLicenseExpiringTheSameDay_IsKept()
    {
        string own = TestLicenses.Make(email: "own@example.com", expires: "2027-11-15");
        _license.Accept(own, Now);
        Assert.Equal(MachineLicenseImport.KeptExisting, ImportFile(LicenseFile(TestLicenses.Valid)));
        Assert.Equal(own, _store.Get()!.Token);
    }

    [Fact]
    public void AUsersShorterLicense_IsReplaced()
    {
        _license.Accept(TestLicenses.Make(email: "own@example.com", expires: "2027-01-01"), Now);
        Assert.Equal(MachineLicenseImport.Imported, ImportFile(LicenseFile(TestLicenses.Valid)));
        Assert.Equal("jane@example.com", _license.Current(Now)?.Email);
    }

    [Fact]
    public void AUsersLapsedLicense_IsReplaced()
    {
        DateTime now = new(2027, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        _license.Accept(TestLicenses.Make(email: "own@example.com", expires: "2027-01-01"), now); // past grace
        Assert.Equal(MachineLicenseImport.Imported, ImportFile(LicenseFile(TestLicenses.Valid), now));
        Assert.Equal("jane@example.com", _license.Current(now)?.Email);
    }

    [Fact]
    public void AUsersUnverifiableStoredToken_IsReplaced()
    {
        _store.Save(BadSignature(), Now);
        Assert.Equal(MachineLicenseImport.Imported, ImportFile(LicenseFile(TestLicenses.Valid)));
        Assert.Equal(TestLicenses.Valid, _store.Get()!.Token);
    }

    // --- Files that are ignored ---

    [Fact]
    public void NoFile_IsIgnored()
    {
        Assert.Equal(MachineLicenseImport.NoFile, ImportFile(Path.Combine(_dir, "missing.txt")));
        Assert.Equal(MachineLicenseImport.NoFile, ImportFile(Path.Combine(_dir, "no-such-dir", "license.txt")));
        Assert.Null(_store.Get());
        Assert.Null(_store.GetHandledFile());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \r\n")]
    public void AnEmptyFile_IsIgnored(string text)
    {
        Assert.Equal(MachineLicenseImport.Empty, ImportFile(LicenseFile(text)));
        Assert.Null(_store.Get());
    }

    [Fact]
    public void AnOversizedFile_IsIgnored()
    {
        string text = TestLicenses.Valid + new string(' ', LicenseActivation.MaxLicenseFileBytes);
        Assert.Equal(MachineLicenseImport.Unreadable, ImportFile(LicenseFile(text)));
        Assert.Null(_store.Get());
    }

    [Theory]
    [InlineData("not a license")]
    [InlineData(TestLicenses.DesktopVector)] // a Philter Desktop license file put in Philter Paste's place
    public void AnInvalidFile_IsIgnored(string text)
    {
        Assert.Equal(MachineLicenseImport.Invalid, ImportFile(LicenseFile(text)));
        Assert.Null(_store.Get());
    }

    [Fact]
    public void ABadlySignedFile_IsIgnored()
    {
        Assert.Equal(MachineLicenseImport.Invalid, ImportFile(LicenseFile(BadSignature())));
        Assert.Null(_store.Get());
    }

    [Fact]
    public void AnInvalidFile_DoesNotDisturbTheUsersLicense()
    {
        _license.Accept(TestLicenses.Valid, Now);
        Assert.Equal(MachineLicenseImport.Invalid, ImportFile(LicenseFile(BadSignature())));
        Assert.Equal(TestLicenses.Valid, _store.Get()!.Token);
    }

    [Fact]
    public void AFileSignedWithAnUntrustedKey_IsIgnored()
    {
        var production = new WorkLicense(_store);
        Assert.Equal(MachineLicenseImport.Invalid,
            MachineLicenseFile.ImportAtStartup(production, LicenseFile(TestLicenses.Valid), Timeout, Now));
        Assert.Null(_store.Get());
    }

    [Fact]
    public void AnExpiredFile_IsIgnored()
    {
        Assert.Equal(MachineLicenseImport.Expired, ImportFile(LicenseFile(TestLicenses.Make(expires: "2026-01-01"))));
        Assert.Null(_store.Get());
    }

    [Fact]
    public void AFileWithinItsGracePeriod_IsImported()
    {
        // Expired 2026-11-01; grace runs 30 days past that.
        Assert.Equal(MachineLicenseImport.Imported, ImportFile(LicenseFile(TestLicenses.Make(expires: "2026-11-01"))));
    }

    // A bad file is handled once, but replacing it with a good one imports that.
    [Fact]
    public void ABadFileReplacedWithAGoodOne_IsImported()
    {
        ImportFile(LicenseFile(TestLicenses.Make(expires: "2026-01-01")));
        Assert.Equal(MachineLicenseImport.AlreadyHandled, ImportFile(Path.Combine(_dir, "license.txt")));
        Assert.Equal(MachineLicenseImport.Imported, ImportFile(LicenseFile(TestLicenses.Valid)));
    }

    // A user profile that can't be written is skipped, not thrown, so Philter Paste still starts.
    [Fact]
    public void AProfileThatCantBeWritten_DoesNotStopStartup()
    {
        Directory.CreateDirectory(_store.Path); // a folder where the file should go: writing it fails
        Assert.Equal(MachineLicenseImport.Unreadable, ImportFile(LicenseFile(TestLicenses.Valid)));
    }

    // --- Reading ---

    // Admins may save the file in Notepad, which can write a byte-order mark or UTF-16.
    [Theory]
    [InlineData("utf-8-bom")]
    [InlineData("utf-16")]
    [InlineData("utf-16BE")]
    public void AFileWithAByteOrderMark_IsImported(string encoding)
    {
        Encoding e = encoding == "utf-8-bom" ? new UTF8Encoding(true) : Encoding.GetEncoding(encoding);
        string path = Path.Combine(_dir, "license.txt");
        File.WriteAllText(path, TestLicenses.Valid + "\r\n", e);
        Assert.Equal(MachineLicenseImport.Imported, ImportFile(path));
    }

    [Fact]
    public void Read_GivesUpAfterTheTimeout()
    {
        using var release = new ManualResetEventSlim();
        var watch = Stopwatch.StartNew();
        (bool found, string? text) = MachineLicenseFile.Read("\\\\unreachable\\share\\license.txt", TimeSpan.FromMilliseconds(200),
            _ => { release.Wait(TimeSpan.FromSeconds(30)); return (true, "late"); });
        watch.Stop();
        release.Set();

        Assert.True(found);
        Assert.Null(text);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"took {watch.Elapsed}");
    }

    [Fact]
    public void Read_AFailingRead_IsUnreadable()
    {
        (bool found, string? text) = MachineLicenseFile.Read("x", Timeout, _ => throw new IOException("boom"));
        Assert.True(found);
        Assert.Null(text);
    }

    [Fact]
    public void Read_AFolderAtThePath_IsNoFile() =>
        Assert.Equal((false, (string?)null), MachineLicenseFile.Read(_dir, Timeout));

    [Fact]
    public void TheStartupTimeout_IsAFewSeconds() =>
        Assert.InRange(MachineLicenseFile.ReadTimeout, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));

    // --- Where the file is ---

    [Fact]
    public void DefaultPath_IsUnderProgramData()
    {
        string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        Assert.Equal(Path.Combine(programData, "Philterd", "PhilterPaste", "license.txt"), MachineLicenseFile.DefaultPath);
    }

    // The account site downloads the file as philter-paste-license.txt: it works in the default folder
    // without being renamed. With both names there, the license that runs longer wins, so a renewal dropped
    // in as downloaded isn't hidden by last year's file renamed to license.txt. Null means no file.
    [Theory]
    [InlineData(null, null, "license.txt")]
    [InlineData("2027-11-15", null, "license.txt")]
    [InlineData(null, "2027-11-15", "philter-paste-license.txt")]
    [InlineData("2027-11-15", "2027-11-15", "license.txt")]
    [InlineData("2026-11-15", "2027-11-15", "philter-paste-license.txt")]
    [InlineData("2027-11-15", "2026-11-15", "license.txt")]
    [InlineData("not a license", "2027-11-15", "philter-paste-license.txt")]
    [InlineData("2027-11-15", "not a license", "license.txt")]
    [InlineData("not a license", "not a license", "license.txt")]
    public void FindDefaultPath_AcceptsTheDownloadedName_AndPrefersTheLongerLicense(string? named, string? downloaded, string expected)
    {
        string folder = Path.Combine(Path.GetTempPath(), $"philter-paste-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            Write(MachineLicenseFile.DefaultName, named);
            Write(MachineLicenseFile.DownloadedName, downloaded);
            Assert.Equal(Path.Combine(folder, expected), MachineLicenseFile.FindDefaultPath(folder, TestLicenses.Keys));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        void Write(string name, string? expires)
        {
            if (expires is not null)
            {
                File.WriteAllText(Path.Combine(folder, name), expires == "not a license" ? expires : TestLicenses.Make(expires: expires));
            }
        }
    }

    [Fact]
    public void DownloadedName_MatchesTheAccountSite() =>
        // account.philterd.ai serves the file as "<product>-license.txt" (philterd-account, api.go).
        Assert.Equal($"{LicenseToken.Product}-license.txt", MachineLicenseFile.DownloadedName);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\"\"")]
    public void ResolvePath_WithoutAPolicy_UsesTheDefault(string? policy) =>
        Assert.Equal(@"C:\default\license.txt", MachineLicenseFile.ResolvePath(policy, @"C:\default\license.txt"));

    [Theory]
    [InlineData(@"\\server\share\license.txt", @"\\server\share\license.txt")]
    [InlineData(@" ""D:\licenses\philter.txt"" ", @"D:\licenses\philter.txt")]
    public void ResolvePath_UsesThePolicyPath(string policy, string expected) =>
        Assert.Equal(expected, MachineLicenseFile.ResolvePath(policy, @"C:\default\license.txt"));

    [Fact]
    public void ResolvePath_ExpandsEnvironmentVariables()
    {
        string expected = Path.Combine(Environment.GetEnvironmentVariable("SystemRoot")!, "license.txt");
        Assert.Equal(expected, MachineLicenseFile.ResolvePath(@"%SystemRoot%\license.txt", @"C:\default\license.txt"));
    }

    [Fact]
    public void ThePolicy_IsTheMachineValue()
    {
        Assert.Equal(@"SOFTWARE\Policies\PhilterPaste", MachineLicenseFile.PolicyKeyPath);
        Assert.Equal("LicenseFile", MachineLicenseFile.PolicyValueName);
    }
}
