using PhilterPaste.Core;
using PhilterPaste.Core.Licensing;

namespace PhilterPaste.Services
{
    /// <summary>
    /// The work license for the app: whether this user has a current Philter Paste license, how they said
    /// they use Philter Paste, and the monthly refresh. Nothing is ever locked: without a license, someone
    /// who said they use it for work is only reminded that work use needs a subscription.
    /// Philter Paste contacts account.philterd.ai only on computers where someone has entered a license
    /// (to refresh it about monthly), or while someone is entering one.
    /// </summary>
    internal sealed class WorkLicenseService
    {
        private readonly WorkLicense _license = new(WorkLicenseStore.Default);
        private readonly LicenseClient _client = new(AppInfo.Version);
        private readonly LicenseAcceptanceStore _acceptance = LicenseAcceptanceStore.Default;

        /// <summary>Raised on the UI thread when the license or the usage answer changes.</summary>
        public event EventHandler? Changed;

        /// <summary>The current license (through its expiry plus grace), or null.</summary>
        public LicenseInfo? Current => _license.Current(DateTime.UtcNow);

        public bool IsLicensed => Current is not null;

        /// <summary>Personal or work use, as the user last said; null if they haven't been asked.</summary>
        public UsageKind? Usage => _acceptance.Load()?.Usage;

        /// <summary>True when the user said work use and has no current license.</summary>
        public bool ShouldRemind => LicenseAcceptance.ShouldRemind(Usage, IsLicensed);

        /// <summary>The steps for entering a license, for Settings. Each holds its own pending code request.</summary>
        public LicenseActivation CreateActivation() => new(_license, _client, () => DateTime.UtcNow);

        /// <summary>How long startup waits to renew a license that has ended before going on without it.</summary>
        private static readonly TimeSpan StartupRenewalTimeout = TimeSpan.FromSeconds(3);

        /// <summary>
        /// The account site's rate-limit window. After it answers "too many requests", renewals wait this long,
        /// so a busy farm of sessions doesn't ask again straight away and make the crowd worse.
        /// </summary>
        private static readonly TimeSpan RateLimitedBackoff = TimeSpan.FromMinutes(15);

        // Startup's renewal finishes (or times out) before Start's begins, so these never overlap.
        private DateTime _noRenewalUntilUtc = DateTime.MinValue;

        /// <summary>
        /// Imports the license file an administrator placed for every user of this computer, if there is a
        /// new one. Off the UI thread, since the file may be on a share that doesn't answer for a few seconds.
        /// If that stored a file whose license has ended, it's renewed now, waiting a few seconds at most, so a
        /// paid-up user starts licensed and isn't asked about personal or work use. Only then: any other license
        /// that has ended is renewed in the background, so startup never waits on the network for it.
        /// </summary>
        public Task ImportMachineFileAsync() => Task.Run(async () =>
        {
            try
            {
                // The policy path wins; otherwise license.txt, or the file as downloaded, in %ProgramData%.
                var policy = MachineLicenseFile.ReadPolicyValue();
                var path = MachineLicenseFile.ResolvePath(policy, MachineLicenseFile.FindDefaultPath(MachineLicenseFile.DefaultFolder, _license.Keys));
                var result = MachineLicenseFile.ImportAtStartup(_license, path, MachineLicenseFile.ReadTimeout, DateTime.UtcNow);

                if (result == MachineLicenseImport.StoredForRenewal)
                {
                    using var timeout = new CancellationTokenSource(StartupRenewalTimeout);
                    await RenewAsync(timeout.Token);
                }
            }
            catch (Exception)
            {
                // Deliberately broad: this runs before anything else at startup, and a bad or unreachable
                // license file must never stop Philter Paste from starting. The user can still enter a license.
            }
        });

        /// <summary>
        /// Refreshes the license with account.philterd.ai if it's due (about monthly, or once it has passed
        /// its expiry date). Does nothing, and sends nothing, when no license is stored.
        /// </summary>
        public async Task RefreshIfDueAsync()
        {
            try
            {
                if (await RenewAsync(CancellationToken.None) is LicenseOutcome.Licensed or LicenseOutcome.NotLicensed or LicenseOutcome.InvalidToken)
                {
                    NotifyChanged();
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The profile can't be written right now; the next check tries again.
            }
        }

        /// <summary>
        /// Renews the stored license if it's due, unless the account site recently said "too many requests".
        /// Null when nothing was sent.
        /// </summary>
        private async Task<LicenseOutcome?> RenewAsync(CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            if (now < _noRenewalUntilUtc)
            {
                return null;
            }
            var outcome = await _license.RefreshIfDueAsync(_client, now, ct);
            if (outcome == LicenseOutcome.RateLimited)
            {
                _noRenewalUntilUtc = DateTime.UtcNow + RateLimitedBackoff;
            }
            return outcome;
        }

        /// <summary>Records personal or work use, keeping the agreement it was given with.</summary>
        public void SetUsage(UsageKind usage)
        {
            if (_acceptance.Load() is not { } accepted || accepted.Usage == usage)
            {
                return;
            }
            try
            {
                _acceptance.Save(accepted with { Usage = usage });
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Not saved; only the reminder depends on it.
            }
            NotifyChanged();
        }

        /// <summary>Tells the pages the license changed, e.g. after Settings entered or removed one.</summary>
        public void NotifyChanged() => Changed?.Invoke(this, EventArgs.Empty);
    }
}
