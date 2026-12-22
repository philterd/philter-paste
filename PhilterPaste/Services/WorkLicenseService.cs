using PhilterPaste.Core;
using PhilterPaste.Core.Licensing;

namespace PhilterPaste.Services
{
    /// <summary>
    /// The work license for the app: whether this user has a current Philter Paste license, how they said
    /// they use Philter Paste, and the monthly refresh. Nothing is ever locked: without a license, someone
    /// who said they use it for work is only reminded that work use needs a subscription.
    /// Philter Paste contacts account.philterd.ai only on computers where someone has entered a license
    /// (to refresh it about monthly), or while someone is entering one; never with a managed license
    /// (<see cref="ManagedLicense"/>), which an administrator sets for everyone on the computer.
    /// </summary>
    internal sealed class WorkLicenseService
    {
        private readonly WorkLicense _license = new(WorkLicenseStore.Default);
        private readonly LicenseClient _client = new(AppInfo.Version);
        private readonly LicenseAcceptanceStore _acceptance = LicenseAcceptanceStore.Default;

        /// <summary>Raised on the UI thread when the license or the usage answer changes.</summary>
        public event EventHandler? Changed;

        /// <summary>
        /// The license an administrator set for everyone on this computer in the machine policy, if genuine
        /// (see <see cref="ManagedLicense"/>); read once, at startup. While set, it's the license: users aren't
        /// asked to agree or about personal or work use, and nothing is imported, entered or renewed.
        /// </summary>
        public LicenseInfo? Managed { get; } = ManagedLicense.Read(ManagedLicense.ReadPolicyValue(), LicenseToken.ProductionKeys);

        public bool IsManaged => Managed is not null;

        /// <summary>The current license: the managed one, else the user's own (through its expiry plus grace), or null.</summary>
        public LicenseInfo? Current => Managed ?? _license.Current(DateTime.UtcNow);

        public bool IsLicensed => Current is not null;

        /// <summary>Personal or work use, as the user last said; null if they haven't been asked.</summary>
        public UsageKind? Usage => _acceptance.Load()?.Usage;

        /// <summary>True when the user said work use and has no current license.</summary>
        public bool ShouldRemind => LicenseAcceptance.ShouldRemind(Usage, IsLicensed);

        /// <summary>The steps for entering a license, for Settings. Each holds its own pending code request.</summary>
        public LicenseActivation CreateActivation() => new(_license, _client, () => DateTime.UtcNow);

        /// <summary>
        /// Imports the license file an administrator placed for every user of this computer, if there is a
        /// new one. Off the UI thread, since the file may be on a share that doesn't answer for a few seconds.
        /// </summary>
        public Task ImportMachineFileAsync() => IsManaged ? Task.CompletedTask : Task.Run(() =>
        {
            try
            {
                // The policy path wins; otherwise license.txt, or the file as downloaded, in %ProgramData%.
                var policy = MachineLicenseFile.ReadPolicyValue();
                var path = MachineLicenseFile.ResolvePath(policy, MachineLicenseFile.FindDefaultPath(MachineLicenseFile.DefaultFolder, _license.Keys));
                MachineLicenseFile.ImportAtStartup(_license, path, MachineLicenseFile.ReadTimeout, DateTime.UtcNow);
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
            if (IsManaged)
            {
                // A managed license is never renewed, and the user's own isn't needed while it's set.
                return;
            }
            try
            {
                var outcome = await _license.RefreshIfDueAsync(_client, DateTime.UtcNow);
                if (outcome is LicenseOutcome.Licensed or LicenseOutcome.NotLicensed or LicenseOutcome.InvalidToken)
                {
                    NotifyChanged();
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The profile can't be written right now; the next check tries again.
            }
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
