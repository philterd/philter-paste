// Copied from PhilterDesktop.Tests/LicenseActivationTests.cs (the steps, not Desktop's dialog). Differences:
// a WorkLicenseStore file, Philter Paste's wording, and Philter Desktop tokens and saving errors.

using System.Net;
using System.Text;
using PhilterPaste.Core.Licensing;
using Stub = PhilterPaste.Core.Tests.Licensing.TestLicenses.StubHandler;

namespace PhilterPaste.Core.Tests.Licensing;

public sealed class LicenseActivationTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

    private readonly string _dir;
    private readonly WorkLicenseStore _store;
    private readonly WorkLicense _license;

    public LicenseActivationTests()
    {
        _store = TestLicenses.TempStore(out _dir);
        _license = new WorkLicense(_store, TestLicenses.Keys);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* best effort */ }
    }

    // A stub that answers request-code with a request id, and token with the given reply.
    private static Stub Server(HttpStatusCode tokenStatus, string tokenJson) => new((request, _, _) =>
    {
        string path = request.RequestUri!.AbsolutePath;
        (HttpStatusCode status, string json) = path.EndsWith("/request-code", StringComparison.Ordinal)
            ? (HttpStatusCode.Accepted, "{\"status\":\"sent_if_eligible\",\"request\":\"req-1\"}")
            : (tokenStatus, tokenJson);
        return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
    });

    private LicenseActivation Activation(HttpMessageHandler handler) => new(_license, TestLicenses.Client(handler), () => Now);

    private static string Licensed(string token) => $"{{\"licensed\":true,\"token\":\"{token}\"}}";

    // --- Email ---

    [Theory]
    [InlineData("jane@example.com", true)]
    [InlineData("  jane@smithlaw.co.uk ", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("jane", false)]
    [InlineData("@example.com", false)]
    [InlineData("jane@", false)]
    [InlineData("jane@example", false)]
    [InlineData("jane@example.", false)]
    [InlineData("jane@@example.com", false)]
    [InlineData("jane doe@example.com", false)]
    [InlineData(null, false)]
    public void LooksLikeEmail(string? email, bool expected) => Assert.Equal(expected, LicenseActivation.LooksLikeEmail(email));

    [Fact]
    public async Task SendCode_ABadEmail_DoesNotCallTheServer()
    {
        Stub stub = Server(HttpStatusCode.OK, "{}");
        ActivationStep step = await Activation(stub).SendCodeAsync("not-an-email");
        Assert.False(step.Success);
        Assert.Equal(LicenseActivation.InvalidEmailMessage, step.Message);
        Assert.Empty(stub.Requests);
    }

    [Fact]
    public async Task SendCode_RemembersTheRequest()
    {
        LicenseActivation activation = Activation(Server(HttpStatusCode.OK, "{}"));
        ActivationStep step = await activation.SendCodeAsync(" Jane@Example.com ");
        Assert.True(step.Success);
        Assert.Equal(LicenseActivation.CodeSentMessage, step.Message);
        Assert.Equal("jane@example.com", activation.Email);
        Assert.Equal("req-1", activation.RequestId);
    }

    [Fact]
    public async Task SendCode_Offline_SaysSo()
    {
        LicenseActivation activation = Activation(Stub.Throws(new HttpRequestException("offline")));
        ActivationStep step = await activation.SendCodeAsync("jane@example.com");
        Assert.False(step.Success);
        Assert.Equal(LicenseActivation.UnreachableMessage, step.Message);
        Assert.False(activation.CodeRequested);
    }

    // --- Code ---

    [Fact]
    public async Task Verify_BeforeSending_AsksForACode()
    {
        Stub stub = Server(HttpStatusCode.OK, "{}");
        ActivationStep step = await Activation(stub).VerifyAsync("123456");
        Assert.Equal(LicenseActivation.NoCodeRequestedMessage, step.Message);
        Assert.Empty(stub.Requests);
    }

    [Fact]
    public async Task Verify_AnEmptyCode_DoesNotCallTheServer()
    {
        Stub stub = Server(HttpStatusCode.OK, "{}");
        LicenseActivation activation = Activation(stub);
        await activation.SendCodeAsync("jane@example.com");
        ActivationStep step = await activation.VerifyAsync("   ");
        Assert.Equal(LicenseActivation.EmptyCodeMessage, step.Message);
        Assert.Single(stub.Requests); // only the request-code call
    }

    [Fact]
    public async Task Verify_Licensed_StoresTheLicense()
    {
        LicenseActivation activation = Activation(Server(HttpStatusCode.OK, Licensed(TestLicenses.Valid)));
        await activation.SendCodeAsync("jane@example.com");
        ActivationStep step = await activation.VerifyAsync("123456");

        Assert.True(step.Success);
        Assert.Equal("jane@example.com", step.License?.Email);
        Assert.StartsWith("Verified. Licensed for work use to jane@example.com (3 seats)", step.Message);
        Assert.NotNull(_license.Current(Now));
        Assert.False(activation.CodeRequested); // the code is used up
    }

    [Theory]
    [InlineData("tampered")]
    [InlineData(TestLicenses.DesktopVector)]
    public async Task Verify_ATokenThatDoesntVerify_IsNotStored(string token)
    {
        LicenseActivation activation = Activation(Server(HttpStatusCode.OK, Licensed(token)));
        await activation.SendCodeAsync("jane@example.com");
        ActivationStep step = await activation.VerifyAsync("123456");
        Assert.False(step.Success);
        Assert.Equal(LicenseActivation.BadTokenMessage, step.Message);
        Assert.Null(_license.Stored());
    }

    [Fact]
    public async Task Verify_NotLicensed_NamesTheEmail_AndSuggestsAnotherAddress()
    {
        LicenseActivation activation = Activation(Server(HttpStatusCode.OK, "{\"licensed\":false}"));
        await activation.SendCodeAsync("jane@example.com");
        ActivationStep step = await activation.VerifyAsync("123456");
        Assert.False(step.Success);
        Assert.Contains("jane@example.com", step.Message);
        Assert.Contains("different email", step.Message);
        Assert.DoesNotContain("Philter Desktop", step.Message);
        Assert.False(activation.CodeRequested);
        Assert.Null(_license.Stored());
    }

    // A wrong code, a rate limit, or no answer leaves the request in place, so the person can retry.
    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "{\"error\":\"invalid_code\"}", LicenseActivation.InvalidCodeMessage)]
    [InlineData(HttpStatusCode.TooManyRequests, "{\"error\":\"rate_limited\"}", LicenseActivation.RateLimitedMessage)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "{\"error\":\"unavailable\"}", LicenseActivation.UnreachableMessage)]
    public async Task Verify_Failures_KeepTheRequestForARetry(HttpStatusCode status, string json, string message)
    {
        LicenseActivation activation = Activation(Server(status, json));
        await activation.SendCodeAsync("jane@example.com");
        ActivationStep step = await activation.VerifyAsync("123456");
        Assert.False(step.Success);
        Assert.Equal(message, step.Message);
        Assert.True(activation.CodeRequested);
    }

    // A profile that can't be written (for example a roaming folder on an unreachable share) is reported,
    // not thrown.
    [Fact]
    public async Task Verify_WhenTheLicenseCantBeSaved_SaysSo()
    {
        Directory.CreateDirectory(_store.Path); // a folder where the file should go: writing it fails
        LicenseActivation activation = Activation(Server(HttpStatusCode.OK, Licensed(TestLicenses.Valid)));
        await activation.SendCodeAsync("jane@example.com");
        ActivationStep step = await activation.VerifyAsync("123456");
        Assert.False(step.Success);
        Assert.Equal(LicenseActivation.UnexpectedErrorMessage, step.Message);
    }

    // --- License file ---

    [Fact]
    public void Import_AValidFile_StoresIt()
    {
        ActivationStep step = Activation(Server(HttpStatusCode.OK, "{}")).Import(TestLicenses.Valid + "\n");
        Assert.True(step.Success);
        Assert.Equal("jane@example.com", _license.Current(Now)?.Email);
    }

    [Theory]
    [InlineData(TestLicenses.DesktopVector)]
    [InlineData("this is not a license")]
    [InlineData("")]
    public void Import_AnInvalidFile_IsRefused(string text)
    {
        ActivationStep step = Activation(Server(HttpStatusCode.OK, "{}")).Import(text);
        Assert.False(step.Success);
        Assert.Equal(LicenseActivation.InvalidFileMessage, step.Message);
        Assert.Null(_license.Stored());
    }

    [Fact]
    public void Import_AnExpiredFile_IsRefused()
    {
        ActivationStep step = Activation(Server(HttpStatusCode.OK, "{}")).Import(TestLicenses.Make(expires: "2026-01-01"));
        Assert.False(step.Success);
        Assert.Equal(LicenseActivation.ExpiredFileMessage, step.Message);
        Assert.Null(_license.Stored());
    }

    [Fact]
    public void Import_NeverTouchesTheNetwork()
    {
        Stub stub = Server(HttpStatusCode.OK, "{}");
        Activation(stub).Import(TestLicenses.Valid);
        Assert.Empty(stub.Requests);
    }

    [Fact]
    public void ReadLicenseFile_RefusesOversizedOrMissingFiles()
    {
        string dir = Directory.CreateTempSubdirectory("licfile-").FullName;
        try
        {
            string small = Path.Combine(dir, "ok.txt");
            File.WriteAllText(small, TestLicenses.Valid + "\n");
            Assert.Equal(TestLicenses.Valid + "\n", LicenseActivation.ReadLicenseFile(small));

            string big = Path.Combine(dir, "big.txt");
            File.WriteAllText(big, new string('x', LicenseActivation.MaxLicenseFileBytes + 1));
            Assert.Null(LicenseActivation.ReadLicenseFile(big));

            Assert.Null(LicenseActivation.ReadLicenseFile(Path.Combine(dir, "missing.txt")));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void Remove_ClearsTheLicense()
    {
        _license.Accept(TestLicenses.Valid, Now);
        ActivationStep step = Activation(Server(HttpStatusCode.OK, "{}")).Remove();
        Assert.Equal(LicenseActivation.RemovedMessage, step.Message);
        Assert.Null(_license.Stored());
    }

    // --- Wording ---

    [Fact]
    public void Describe_ShowsSeatsOnlyWhenThereAreSeveral()
    {
        LicenseInfo three = LicenseToken.Verify(TestLicenses.Valid, TestLicenses.Keys)!;
        LicenseInfo one = LicenseToken.Verify(TestLicenses.Make(seats: 1), TestLicenses.Keys)!;
        Assert.Contains("(3 seats)", LicenseActivation.Describe(three));
        Assert.DoesNotContain("seat", LicenseActivation.Describe(one));
        Assert.StartsWith("Licensed for work use to jane@example.com", LicenseActivation.Describe(one));
    }

    [Fact]
    public void Messages_HaveNoEmDashes()
    {
        foreach (string text in new[]
                 {
                     LicenseActivation.InvalidEmailMessage, LicenseActivation.CodeSentMessage, LicenseActivation.NoCodeRequestedMessage,
                     LicenseActivation.EmptyCodeMessage, LicenseActivation.InvalidCodeMessage, LicenseActivation.RateLimitedMessage,
                     LicenseActivation.UnreachableMessage, LicenseActivation.BadTokenMessage, LicenseActivation.InvalidFileMessage,
                     LicenseActivation.ExpiredFileMessage, LicenseActivation.RemovedMessage, LicenseActivation.UnexpectedErrorMessage,
                     LicenseActivation.NotLicensedMessage("a@b.co"),
                 })
        {
            Assert.DoesNotContain('\u2014', text);
        }
    }
}
