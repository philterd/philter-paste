using System.Net;
using PhilterPaste.Core;
using Stub = PhilterPaste.Core.Tests.Licensing.TestLicenses.StubHandler;

namespace PhilterPaste.Core.Tests;

/// <summary>The update check against a stubbed philterd.ai, and the license agreement version it can raise.</summary>
public sealed class UpdateCheckerTests
{
    private static UpdateChecker Checker(HttpMessageHandler handler, string url = UpdateChecker.ManifestUrl) =>
        new(handler, TimeSpan.FromMilliseconds(500), "1.2.3.0", url);

    [Fact]
    public void ManifestUrl_IsPhilterPastesFileOnPhilterdAi() =>
        Assert.Equal("https://philterd.ai/philterpaste.json", UpdateChecker.ManifestUrl);

    [Fact]
    public async Task Fetch_ReadsTheManifest_WithAGetThatSendsOnlyTheUserAgent()
    {
        var stub = Stub.Json(HttpStatusCode.OK, "{\"version\":\"1.1.0\",\"releaseDate\":\"2027-01-15\",\"eulaVersion\":\"2.3\",\"extra\":1}");
        var manifest = await Checker(stub).FetchAsync();

        Assert.NotNull(manifest);
        Assert.Equal("1.1.0", manifest.Version);
        Assert.Equal("2027-01-15", manifest.ReleaseDate);
        Assert.Equal("2.3", manifest.EulaVersion);
        var (request, body) = Assert.Single(stub.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(UpdateChecker.ManifestUrl, request.RequestUri!.ToString());
        Assert.Equal("PhilterPaste/1.2.3.0", request.Headers.UserAgent.ToString());
        Assert.Empty(body);
    }

    [Fact]
    public async Task Fetch_TheLiveFileWithOnlyAVersion_HasNoAgreementVersion()
    {
        var manifest = await Checker(Stub.Json(HttpStatusCode.OK, "{\n  \"version\": \"1.0.0\"\n}")).FetchAsync();
        Assert.Equal("1.0.0", manifest!.Version);
        Assert.Null(manifest.EulaVersion);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "{\"version\":\"9.0.0\"}")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "")]
    [InlineData(HttpStatusCode.OK, "<html>captive portal</html>")]
    [InlineData(HttpStatusCode.OK, "")]
    public async Task Fetch_AnythingButAJsonManifest_IsNull(HttpStatusCode status, string body) =>
        Assert.Null(await Checker(Stub.Json(status, body)).FetchAsync());

    [Fact]
    public async Task Fetch_Offline_IsNull() =>
        Assert.Null(await Checker(Stub.Throws(new HttpRequestException("offline"))).FetchAsync());

    [Fact]
    public async Task Fetch_TimedOut_IsNull() =>
        Assert.Null(await Checker(new Stub(async (_, _, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        })).FetchAsync());

    [Fact]
    public async Task Fetch_AHugeReply_IsNull()
    {
        var huge = "{\"version\":\"1.1.0\",\"pad\":\"" + new string('x', UpdateChecker.MaxManifestBytes) + "\"}";
        Assert.Null(await Checker(Stub.Json(HttpStatusCode.OK, huge)).FetchAsync());
    }

    [Theory]
    [InlineData("http://philterd.ai/philterpaste.json")]
    [InlineData("ftp://philterd.ai/philterpaste.json")]
    [InlineData("philterd.ai/philterpaste.json")]
    [InlineData("")]
    public async Task Fetch_FromAnAddressThatIsntHttps_SendsNothing(string url)
    {
        var stub = Stub.Json(HttpStatusCode.OK, "{\"version\":\"1.1.0\"}");
        Assert.Null(await Checker(stub, url).FetchAsync());
        Assert.Empty(stub.Requests);
    }

    [Theory]
    [InlineData("1.1.0", "1.0.0.0", true)]
    [InlineData("1.0.0", "1.0.0.0", false)] // the revision isn't compared
    [InlineData("1.0", "1.0.0.0", false)]
    [InlineData("0.9.5", "1.0.0.0", false)]
    [InlineData("1.0.1", "1.0.0.7", true)]
    [InlineData("soon", "1.0.0.0", null)]
    [InlineData(null, "1.0.0.0", null)]
    [InlineData("1.1.0", "", null)]
    public void IsNewer_ComparesMajorMinorBuild(string? published, string current, bool? expected) =>
        Assert.Equal(expected, UpdateChecker.IsNewer(published, current));

    [Theory]
    [InlineData("1.1.0", null, true)]
    [InlineData("1.1.0", "1.1", false)] // already announced this run
    [InlineData("1.2.0", "1.1.0", true)]
    [InlineData("1.0.0", null, false)] // not newer
    public void ShouldNotify_OncePerRunForANewerVersion(string published, string? announced, bool expected) =>
        Assert.Equal(expected, UpdateChecker.ShouldNotify(published, "1.0.0.0", announced));

    [Fact]
    public void IsDue_OnceADayAfterASuccess()
    {
        var now = new DateTime(2027, 1, 10, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(UpdateChecker.IsDue(null, now));
        Assert.False(UpdateChecker.IsDue(now.AddHours(-23), now));
        Assert.True(UpdateChecker.IsDue(now.AddHours(-24), now));
        Assert.True(UpdateChecker.IsDue(now.AddHours(1), now)); // the clock moved back
    }

    // --- The license agreement version ---

    [Theory]
    [InlineData("2.3", null, "2.3")] // never checked, or offline: the version built in
    [InlineData("2.3", "2.4", "2.4")] // philterd.ai published a newer agreement
    [InlineData("2.3", "2.2", "2.3")] // the manifest can't lower it
    [InlineData("2.3", "2.3.0", "2.3")]
    [InlineData("2.3", "later", "2.3")]
    public void Required_IsTheNewerOfBuiltInAndPublished(string builtIn, string? published, string expected) =>
        Assert.Equal(expected, LicenseTerms.Required(builtIn, published));

    [Theory]
    [InlineData(null, "2.3", true)] // never agreed
    [InlineData("", "2.3", true)]
    [InlineData("garbled", "2.3", true)]
    [InlineData("2.2", "2.3", true)] // agreed to an older one
    [InlineData("2.3", "2.3", false)]
    [InlineData("2.3.0", "2.3", false)]
    [InlineData("2.4", "2.3", false)] // agreed to a newer one, seen by an earlier check
    public void NeedsAgreement_UnlessTheAcceptedVersionIsCurrent(string? accepted, string required, bool expected) =>
        Assert.Equal(expected, LicenseTerms.NeedsAgreement(accepted, required));

    [Theory]
    [InlineData(null, "2.3", "2.3")]
    [InlineData("2.3", "2.4", "2.4")]
    [InlineData("2.4", "2.3", "2.4")] // an older announcement changes nothing
    [InlineData("2.3", "2.3.0", "2.3")]
    [InlineData("2.3", null, "2.3")] // the field is missing
    [InlineData("2.3", "", "2.3")]
    [InlineData(null, "next", null)]
    [InlineData(null, " 2.5 ", "2.5")]
    public void RecordPublished_KeepsTheNewestAnnounced(string? stored, string? announced, string? expected) =>
        Assert.Equal(expected, LicenseTerms.RecordPublished(stored, announced));

    [Fact]
    public void Settings_CheckForUpdatesByDefault_AndRoundTripTheCheckState()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"philter-paste-{Guid.NewGuid():N}");
        try
        {
            var store = new SettingsStore(Path.Combine(dir, "settings.json"));
            Assert.True(store.Load().CheckForUpdates);

            var settings = new AppSettings { CheckForUpdates = false, PublishedLicenseVersion = "2.4" };
            store.Save(settings);
            var loaded = store.Load();
            Assert.False(loaded.CheckForUpdates);
            Assert.Equal("2.4", loaded.PublishedLicenseVersion);

            // A file from before the announced version stopped being saved still loads.
            File.WriteAllText(store.Path, "{\"CheckForUpdates\":false,\"PublishedLicenseVersion\":\"2.5\",\"LastNotifiedUpdateVersion\":\"1.1.0\"}");
            loaded = store.Load();
            Assert.False(loaded.CheckForUpdates);
            Assert.Equal("2.5", loaded.PublishedLicenseVersion);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best effort */ }
        }
    }
}
