// Copied from PhilterDesktop/WorkLicense.cs. Differences: it stores the token in a WorkLicenseStore (a JSON
// file) instead of Desktop's LicenseRepository (its database), and a machine license file whose license has
// ended is stored for online renewal (StoredForRenewal) instead of refused. Carry fixes between the two.

using System.Security.Cryptography;
using System.Text;

namespace PhilterPaste.Core.Licensing;

/// <summary>
/// The work-use license on this computer: stores a verified token, says whether it is current, and
/// refreshes it about monthly. Nothing is ever locked; a missing or lapsed license only means the app
/// keeps reminding that work use needs one.
/// </summary>
public sealed class WorkLicense
{
    /// <summary>How often a stored token is refreshed while online.</summary>
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromDays(30);

    private readonly WorkLicenseStore _store;
    private readonly IReadOnlyDictionary<string, string> _keys;

    public WorkLicense(WorkLicenseStore store) : this(store, LicenseToken.ProductionKeys)
    {
    }

    /// <summary>With the keys tests can supply.</summary>
    public WorkLicense(WorkLicenseStore store, IReadOnlyDictionary<string, string> keys)
    {
        _store = store;
        _keys = keys;
    }

    /// <summary>The public keys tokens are checked against.</summary>
    public IReadOnlyDictionary<string, string> Keys => _keys;

    /// <summary>The stored license if it verifies, current or not; null if none or it doesn't verify.</summary>
    public LicenseInfo? Stored() => LicenseToken.Verify(_store.Get()?.Token, _keys);

    /// <summary>The stored license if it verifies and is current (through its expiry plus grace).</summary>
    public LicenseInfo? Current(DateTime nowUtc) => Stored() is { } info && info.IsCurrent(nowUtc) ? info : null;

    /// <summary>Stores <paramref name="token"/> if it verifies. Returns what it carries, or null (nothing stored).</summary>
    public LicenseInfo? Accept(string? token, DateTime nowUtc)
    {
        LicenseInfo? info = LicenseToken.Verify(token, _keys);
        if (info is not null)
        {
            _store.Save(token!.Trim(), nowUtc);
        }
        return info;
    }

    public void Remove() => _store.Clear();

    /// <summary>
    /// Imports the machine-wide license file's text if it verifies and runs longer than the user's own license.
    /// A file whose license has ended is stored to be renewed online (see
    /// <see cref="MachineLicenseImport.StoredForRenewal"/>), not refused. Each file is handled once (by hash),
    /// so a license the server later removes isn't re-imported from the same file; a different file is. A
    /// file skipped for the user's own longer license is looked at again, and imported if that license has since gone.
    /// </summary>
    public MachineLicenseImport ImportMachineFile(string? fileText, DateTime nowUtc)
    {
        string text = fileText?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            return MachineLicenseImport.Empty;
        }
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
        HandledLicenseFile? handled = _store.GetHandledFile();
        bool sameFile = handled?.Hash == hash;
        if (sameFile && !handled!.KeptExisting)
        {
            return MachineLicenseImport.AlreadyHandled;
        }

        MachineLicenseImport result;
        if (LicenseToken.Verify(text, _keys) is not { } info)
        {
            result = MachineLicenseImport.Invalid;
        }
        else if (!info.IsCurrent(nowUtc))
        {
            // Ended, but genuine: store it to be renewed online (it's due at once, being past its expiry)
            // rather than refusing it, so the file works for as long as the subscription is paid. The
            // user's own license is kept if it runs at least as long; it's renewed the same way.
            result = Stored() is { } own && own.Expires.Date >= info.Expires.Date
                ? MachineLicenseImport.KeptExisting
                : Accept(text, nowUtc) is not null ? MachineLicenseImport.StoredForRenewal : MachineLicenseImport.Invalid;
        }
        else if (Current(nowUtc) is { } current && current.Expires.Date >= info.Expires.Date)
        {
            result = MachineLicenseImport.KeptExisting;
        }
        else
        {
            result = Accept(text, nowUtc) is not null ? MachineLicenseImport.Imported : MachineLicenseImport.Invalid;
        }
        if (sameFile && result == MachineLicenseImport.KeptExisting)
        {
            return MachineLicenseImport.AlreadyHandled; // still kept: nothing new to record
        }
        _store.SetHandledFile(hash, result == MachineLicenseImport.KeptExisting);
        return result;
    }

    /// <summary>
    /// Due when a token is stored and it's been <see cref="RefreshInterval"/> since the last refresh,
    /// the clock moved back past it, or the license has run out (a renewal may be waiting).
    /// </summary>
    public bool IsRefreshDue(DateTime nowUtc)
    {
        StoredLicense? stored = _store.Get();
        if (stored is null || string.IsNullOrEmpty(stored.Token))
        {
            return false;
        }
        DateTime last = stored.LastRefreshUtc;
        bool lapsed = LicenseToken.Verify(stored.Token, _keys) is { } info && nowUtc.Date > info.Expires.Date;
        return lapsed || last > nowUtc || nowUtc - last >= RefreshInterval;
    }

    /// <summary>
    /// Refreshes the stored token if due. A new token that verifies replaces it; a definite "not
    /// licensed" or a refused token removes it; anything else (offline, rate limited, a token that
    /// doesn't verify) keeps it and tries again later.
    /// </summary>
    public async Task<LicenseOutcome?> RefreshIfDueAsync(LicenseClient client, DateTime nowUtc, CancellationToken ct = default)
    {
        if (!IsRefreshDue(nowUtc) || _store.Get()?.Token is not { Length: > 0 } token)
        {
            return null;
        }
        LicenseResult result = await client.RefreshAsync(token, ct);
        switch (result.Outcome)
        {
            case LicenseOutcome.Licensed:
                return Accept(result.Token, nowUtc) is not null ? LicenseOutcome.Licensed : LicenseOutcome.Unavailable;
            case LicenseOutcome.NotLicensed:
            case LicenseOutcome.InvalidToken:
                Remove();
                return result.Outcome;
            default:
                return result.Outcome;
        }
    }
}
