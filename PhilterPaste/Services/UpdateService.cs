using PhilterPaste.Core;

namespace PhilterPaste.Services
{
    /// <summary>
    /// The update check against philterd.ai/philterpaste.json (see <see cref="UpdateChecker"/>): about once a
    /// day while Philter Paste runs, and from Settings → About → Check for updates. It learns two things:
    /// <list type="bullet">
    /// <item>The current license agreement version. A newer one than the user agreed to raises
    /// <see cref="TermsChanged"/>, and the version is remembered so the next launch asks too, even offline.</item>
    /// <item>The latest version of Philter Paste. Only a copy that isn't installed as a package (the zip) is told
    /// about it: the Microsoft Store and App Installer update packaged copies themselves.</item>
    /// </list>
    /// Automatic checks are off when the user turns them off, when an administrator sets the
    /// <see cref="UpdateChecker.PolicyValueName"/> policy, and with a managed license, whose computers
    /// IT keeps up to date and whose organization accepted the agreement.
    /// </summary>
    internal sealed class UpdateService
    {
        private readonly UpdateChecker _checker = new(AppInfo.Version);
        private DateTime? _lastSuccessUtc;

        // The newer version already announced this run. Kept in memory only, so each start announces it again
        // until the user updates.
        private string? _announcedThisRun;

        // The check under way, if any: a second request while it runs shares it rather than fetching again.
        private Task<UpdateManifest?>? _inFlight;

        /// <summary>The administrator's policy, read once at startup.</summary>
        public bool DisabledByPolicy { get; } = UpdateChecker.IsDisabledByPolicy();

        /// <summary>Raised on the UI thread when philterd.ai has a newer license agreement than the user agreed to.</summary>
        public event EventHandler? TermsChanged;

        /// <summary>Raised on the UI thread with a newer version the user hasn't been told about (unpackaged copies only).</summary>
        public event EventHandler<string>? UpdateAvailable;

        private static AppSettings Settings => App.Current.Settings;

        /// <summary>Whether automatic checks run: the user wants them, and neither policy nor a managed license rules them out.</summary>
        public bool AutomaticChecksAllowed => !DisabledByPolicy && !App.Current.License.IsManaged;

        /// <summary>The agreement version this user must have agreed to: built in, or newer if philterd.ai announced one.</summary>
        public static string RequiredLicenseVersion => LicenseTerms.Required(AppInfo.LicenseVersion, Settings.PublishedLicenseVersion);

        /// <summary>The automatic check: runs only when allowed, turned on and due. Never throws.</summary>
        public async Task CheckIfDueAsync()
        {
            if (!AutomaticChecksAllowed || !Settings.CheckForUpdates || !UpdateChecker.IsDue(_lastSuccessUtc, DateTime.UtcNow))
            {
                return;
            }
            await RunAsync(automatic: true);
        }

        /// <summary>The user asked to check now. Null if philterd.ai couldn't be reached.</summary>
        public Task<UpdateManifest?> CheckNowAsync() => RunAsync(automatic: false);

        // A finished task is never shared, even one that finished before it was stored here.
        private Task<UpdateManifest?> RunAsync(bool automatic) =>
            _inFlight is { IsCompleted: false } running ? running : _inFlight = RunOnceAsync(automatic);

        private async Task<UpdateManifest?> RunOnceAsync(bool automatic)
        {
            try
            {
                // Back on the UI thread after the await: the settings and events below belong to it.
                var manifest = await _checker.FetchAsync();
                if (manifest is null)
                {
                    return null;
                }
                _lastSuccessUtc = DateTime.UtcNow;

                var changed = false;
                var published = LicenseTerms.RecordPublished(Settings.PublishedLicenseVersion, manifest.EulaVersion);
                if (published != Settings.PublishedLicenseVersion)
                {
                    Settings.PublishedLicenseVersion = published;
                    changed = true;
                }

                var announce = automatic && !PackageInfo.IsPackaged
                    && UpdateChecker.ShouldNotify(manifest.Version, AppInfo.Version, _announcedThisRun);
                if (announce)
                {
                    _announcedThisRun = manifest.Version!.Trim();
                }

                if (changed)
                {
                    Save();
                }
                if (TermsNeedAgreement())
                {
                    TermsChanged?.Invoke(this, EventArgs.Empty);
                }
                if (announce)
                {
                    UpdateAvailable?.Invoke(this, manifest.Version!.Trim());
                }
                return manifest;
            }
            finally
            {
                _inFlight = null;
            }
        }

        /// <summary>True if this user must agree to a newer agreement. Never with a managed license.</summary>
        public static bool TermsNeedAgreement() =>
            !App.Current.License.IsManaged
            && LicenseTerms.NeedsAgreement(LicenseAcceptanceStore.Default.Load()?.Version, RequiredLicenseVersion);

        private static void Save()
        {
            try
            {
                App.Current.SaveSettings();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Not remembered this time: the next check records it again.
            }
        }
    }
}
