// Adapted from PhilterDesktop/UpdateChecker.cs and EulaTerms.cs. Differences: Philter Paste's manifest
// (philterpaste.json), FetchAsync returns null on every failure instead of throwing, the User-Agent is
// passed in, the policy value is read from HKLM only (like Philter Paste's other policy values), the
// published agreement version is kept in settings.json rather than the registry, and the version built
// into the app is a floor the manifest can only raise. Carry fixes between the two.

using System.Net.Http.Headers;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;
using PhilterPaste.Core.Licensing;

namespace PhilterPaste.Core;

/// <summary>philterpaste.json on philterd.ai: the latest release and the current license agreement.</summary>
public sealed class UpdateManifest
{
    /// <summary>The latest published version of Philter Paste, e.g. "1.1.0".</summary>
    [JsonPropertyName("version")]
    public string? Version { get; set; }

    [JsonPropertyName("releaseDate")]
    public string? ReleaseDate { get; set; }

    /// <summary>The current license agreement's version, e.g. "2.3"; a newer one asks users to agree again.</summary>
    [JsonPropertyName("eulaVersion")]
    public string? EulaVersion { get; set; }
}

/// <summary>
/// The update check: one HTTPS GET of <see cref="ManifestUrl"/>, a few hundred bytes, with a
/// PhilterPaste/&lt;version&gt; User-Agent and nothing else. It downloads and installs nothing; it only learns
/// the latest version and the current agreement version. Never throws.
/// </summary>
public sealed class UpdateChecker
{
    public const string ManifestUrl = "https://philterd.ai/philterpaste.json";

    /// <summary>How long a check may take before it gives up.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(15);

    /// <summary>An automatic check contacts philterd.ai at most this often after one succeeds.</summary>
    public static readonly TimeSpan CheckInterval = TimeSpan.FromHours(24);

    /// <summary>
    /// The DWORD under <c>HKLM\SOFTWARE\Policies\PhilterPaste</c> that, set to 1, turns automatic checks off
    /// for everyone on the computer.
    /// </summary>
    public const string PolicyValueName = "DisableUpdateCheck";

    /// <summary>The manifest is a few hundred bytes; anything far larger (e.g. a captive portal's page) is refused.</summary>
    internal const int MaxManifestBytes = 64 * 1024;

    private readonly HttpMessageHandler? _handler;
    private readonly TimeSpan _timeout;
    private readonly string _url;
    private readonly string _userAgent;

    /// <param name="version">Philter Paste's version, for the User-Agent (PhilterPaste/1.2.3.0).</param>
    public UpdateChecker(string version) : this(null, DefaultTimeout, version)
    {
    }

    /// <summary>With a handler, timeout and address tests can supply.</summary>
    internal UpdateChecker(HttpMessageHandler? handler, TimeSpan timeout, string version = "0.0.0.0", string url = ManifestUrl)
    {
        _handler = handler;
        _timeout = timeout;
        _url = url;
        _userAgent = LicenseClient.UserAgent(version);
    }

    /// <summary>
    /// Downloads and reads the manifest. Null if it couldn't: offline, blocked, timed out, not HTTP 200, too
    /// big, not JSON, or an address that isn't absolute HTTPS (the manifest's integrity rests on TLS alone).
    /// </summary>
    public async Task<UpdateManifest?> FetchAsync(CancellationToken ct = default)
    {
        if (!Uri.TryCreate(_url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }
        try
        {
            using var http = _handler is null ? new HttpClient() : new HttpClient(_handler, disposeHandler: false);
            http.Timeout = _timeout;
            http.MaxResponseContentBufferSize = MaxManifestBytes;
            http.DefaultRequestHeaders.UserAgent.Add(ProductInfoHeaderValue.Parse(_userAgent));

            using var response = await http.GetAsync(uri, ct).ConfigureAwait(false);
            if ((int)response.StatusCode != 200)
            {
                return null;
            }
            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            return JsonSerializer.Deserialize<UpdateManifest>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or OperationCanceledException
            or JsonException or InvalidOperationException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>
    /// Whether an automatic check is due: none has succeeded this run, or the last success was
    /// <see cref="CheckInterval"/> ago. A last success in the future (the clock moved back) counts as due.
    /// </summary>
    public static bool IsDue(DateTime? lastSuccessUtc, DateTime nowUtc) =>
        lastSuccessUtc is not DateTime last || last > nowUtc || nowUtc - last >= CheckInterval;

    /// <summary>
    /// A version such as "1.1" or "2.3", compared on Major.Minor.Build: 2.3, 2.3.0 and 2.3.0.0 are equal.
    /// Null if it isn't one.
    /// </summary>
    public static Version? ParseVersion(string? value) =>
        Version.TryParse(value?.Trim(), out var v)
            ? new Version(Math.Max(v.Major, 0), Math.Max(v.Minor, 0), Math.Max(v.Build, 0))
            : null;

    /// <summary>True if <paramref name="published"/> is newer than <paramref name="current"/>; null if either can't be read.</summary>
    public static bool? IsNewer(string? published, string? current) =>
        ParseVersion(published) is { } p && ParseVersion(current) is { } c ? p > c : null;

    /// <summary>Whether to announce <paramref name="published"/>: it's newer, and not the version already announced this run.</summary>
    public static bool ShouldNotify(string? published, string? current, string? announced) =>
        IsNewer(published, current) == true && ParseVersion(published) != ParseVersion(announced);

    /// <summary>True when an administrator turned automatic checks off (<see cref="PolicyValueName"/> = 1).</summary>
    [SupportedOSPlatform("windows")]
    public static bool IsDisabledByPolicy()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(MachineLicenseFile.PolicyKeyPath, writable: false);
            return key?.GetValue(PolicyValueName) is int value && value == 1;
        }
        catch (Exception)
        {
            return false;
        }
    }
}

/// <summary>
/// Which version of the license agreement a user must have agreed to. It's the newer of the version built
/// into the app and the newest one philterd.ai has announced (the manifest's <c>eulaVersion</c>), so the
/// agreement can change without a new release, and an offline computer still knows the version it shipped
/// with. The manifest can only raise the version, never lower it.
/// </summary>
public static class LicenseTerms
{
    /// <summary>The version to agree to: the newer of <paramref name="builtIn"/> and <paramref name="published"/>.</summary>
    public static string Required(string builtIn, string? published) =>
        UpdateChecker.ParseVersion(published) is { } p && UpdateChecker.ParseVersion(builtIn) is { } b && p > b
            ? published!.Trim()
            : builtIn;

    /// <summary>
    /// True if the user must agree (again): they haven't agreed, the version they agreed to can't be read,
    /// or it's older than <paramref name="required"/>.
    /// </summary>
    public static bool NeedsAgreement(string? accepted, string required) =>
        UpdateChecker.ParseVersion(accepted) is not { } a || (UpdateChecker.ParseVersion(required) is { } r && a < r);

    /// <summary>
    /// The published version to remember after a check: <paramref name="announced"/> if it's newer than
    /// <paramref name="stored"/>, otherwise <paramref name="stored"/>. A missing, unreadable or older
    /// announcement changes nothing.
    /// </summary>
    public static string? RecordPublished(string? stored, string? announced)
    {
        if (UpdateChecker.ParseVersion(announced) is not { } a)
        {
            return stored;
        }
        return UpdateChecker.ParseVersion(stored) is { } s && s >= a ? stored : announced!.Trim();
    }
}
