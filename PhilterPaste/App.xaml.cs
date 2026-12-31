using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using PhilterPaste.Core;
using PhilterPaste.Services;

namespace PhilterPaste
{
    /// <summary>
    /// The application. Holds the app-wide state: settings, the redaction session and the redactor.
    /// The session lives in memory only and dies with the process.
    /// </summary>
    public partial class App : Application
    {
        private MainWindow? _window;
        private DispatcherQueueTimer? _idleTimer;

        public App()
        {
            InitializeComponent();
        }

        public static new App Current => (App)Application.Current;

        public SettingsStore SettingsStore { get; } = SettingsStore.Default;

        public AppSettings Settings { get; private set; } = new();

        public RedactionSession Session { get; } = new();

        public Redactor Redactor { get; } = new();

        public MainWindow? MainWindow => _window;

        /// <summary>
        /// True if names are being redacted. Names are the one kind found by a model rather than a fixed
        /// pattern, so detection is best-effort and the app says so wherever the user relies on it.
        /// </summary>
        public bool DetectingNames => Settings.Kinds.Contains(RedactionKind.Names) && Redactor.CanDetectNames;

        /// <summary>Raised on the UI thread after the settings are saved.</summary>
        public event EventHandler? SettingsChanged;

        public void SaveSettings()
        {
            SettingsStore.Save(Settings);
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override async void OnLaunched(LaunchActivatedEventArgs args)
        {
            Settings = SettingsStore.Load();
            StartupLauncher.RegisterRestartAfterUpdate();

            // Someone launched Philter Paste again: Program sent that here, so show whichever window is up.
            var dispatcher = DispatcherQueue.GetForCurrentThread();
            AppInstance.GetCurrent().Activated += (_, _) => dispatcher.TryEnqueue(() =>
            {
                if (_window is not null)
                {
                    _window.ShowMainPage();
                }
                else if (_licenseWindow is not null)
                {
                    _licenseWindow.ShowAndActivate();
                }
                else
                {
                    // Still importing the machine license file: show the window once it's up.
                    _showWhenStarted = true;
                }
            });

            // A license file IT placed for everyone on this computer is imported first, so its users are
            // never asked whether they use Philter Paste for personal use or work.
            License = new WorkLicenseService();
            await License.ImportMachineFileAsync();

            // Nothing runs, not even the hotkey or tray icon, until this user has agreed to the current terms,
            // unless an administrator set a managed license: the organization accepted them when it subscribed,
            // and on Citrix and similar desktops, where profiles are often reset, users would otherwise be
            // asked at every sign-in. The current terms are the version built in, or a newer one an earlier
            // update check saw on philterd.ai.
            Updates = new UpdateService();
            if (!UpdateService.TermsNeedAgreement())
            {
                Start(showWindow: _showWhenStarted);
                return;
            }
            AskToAgree(running: false);
        }

        /// <summary>
        /// Shows the license window. At launch (<paramref name="running"/> false), agreeing starts the app. While
        /// it runs, after an update check found a newer agreement, agreeing carries on. Disagreeing exits either way.
        /// </summary>
        private void AskToAgree(bool running)
        {
            var dispatcher = DispatcherQueue.GetForCurrentThread();
            var licenses = LicenseAcceptanceStore.Default;
            var previous = licenses.Load();
            _licenseWindow = new LicenseWindow(termsChanged: previous is not null, licensed: License.IsLicensed);
            _licenseWindow.Decided += (sender, agreed) =>
            {
                var window = (LicenseWindow)sender!;
                _licenseWindow = null;
                if (!agreed)
                {
                    if (_window is not null)
                    {
                        _window.ExitApp();
                    }
                    else
                    {
                        Exit();
                    }
                    return;
                }
                try
                {
                    // Someone with a license isn't asked: keep what they said before, or else take it as work use,
                    // so if the license later ends (say, refunded) they get the reminder like anyone else.
                    var usage = window.Usage ?? previous?.Usage ?? (License.IsLicensed ? UsageKind.Work : null);
                    licenses.Save(new LicenseAcceptance(UpdateService.RequiredLicenseVersion, DateTimeOffset.Now, usage));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // The profile can't be written (e.g. a roaming folder on an unreachable share). The user
                    // has agreed, so carry on; they're asked again next launch, which is the safe side.
                }
                if (running)
                {
                    // The usage answer may have changed the work-use reminder.
                    License.NotifyChanged();
                }
                else
                {
                    // The user is here and just agreed: show the window even if this launch came from sign-in.
                    // Started now, so a window is open when the license window closes (the app exits when its
                    // last window closes).
                    Start(showWindow: true);
                }
                if (window.EnterLicenseNext)
                {
                    // Queued, so it runs after I Agree's click has finished and the license window has closed,
                    // rather than re-activating, navigating and focusing the new window from inside that click.
                    dispatcher.TryEnqueue(() => _window?.ShowWorkLicense());
                }
            };
            _licenseWindow.Activate();
        }

        // An update check found a newer agreement than the one accepted.
        private bool _termsChangePending;

        /// <summary>
        /// Asks about a newer agreement now if the main window is on screen, otherwise when the user next opens
        /// it (Philter Paste may be in the notification area for days; the next launch asks too).
        /// </summary>
        private void OnTermsChanged()
        {
            _termsChangePending = true;
            if (_window?.AppWindow.IsVisible == true)
            {
                AskAboutChangedTerms();
            }
        }

        private void AskAboutChangedTerms()
        {
            if (!_termsChangePending || _licenseWindow is not null || _window is null)
            {
                return;
            }
            _termsChangePending = false;
            if (UpdateService.TermsNeedAgreement())
            {
                AskToAgree(running: true);
            }
        }

        private LicenseWindow? _licenseWindow;

        // Philter Paste was launched again while the machine license file was still being read.
        private bool _showWhenStarted;

        private void Start(bool showWindow = false)
        {
            _window = new MainWindow();

            // Started at sign-in: wait in the notification area, ready for the hotkey. The window
            // exists (the hotkey and tray icon need it) but stays hidden until the user opens it.
            if (showWindow || !StartupLauncher.LaunchedAtSignIn())
            {
                _window.Activate();
            }
            StartupLauncher.RefreshRunEntry();

            // Load the name model now, not on the first redaction: loading it takes seconds. Again when the
            // settings change, in case they turned on a kind (names especially) that isn't loaded yet.
            WarmUpRedactor();
            SettingsChanged += (_, _) => WarmUpRedactor();

            // Forget placeholders after an hour without redactions, if the user chose that.
            _idleTimer = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _idleTimer.Interval = TimeSpan.FromMinutes(1);
            _idleTimer.Tick += (_, _) =>
            {
                if (Settings.SessionClear == SessionClearMode.AfterOneHourIdle)
                {
                    Session.ClearIfIdle(AppSettings.IdleTimeout);
                }
            };
            _idleTimer.Start();

            // A stored work license is refreshed about monthly, so renewals (and refunds) are picked up. The
            // hourly tick only checks whether a refresh is due: it contacts account.philterd.ai only then,
            // and never when no license is stored. Philter Paste can sit in the tray for weeks.
            _ = License.RefreshIfDueAsync();

            // The update check: at start and then once a day, through the same hourly tick, which retries
            // hourly until a check succeeds (at sign-in the network may not be up yet). It contacts
            // philterd.ai only for philterpaste.json; see UpdateService.
            Updates.TermsChanged += (_, _) => OnTermsChanged();
            Updates.UpdateAvailable += (_, version) => _window?.ShowUpdateAvailable(version);
            _window.Activated += (_, e) =>
            {
                if (e.WindowActivationState != WindowActivationState.Deactivated && _termsChangePending)
                {
                    // Queued, so the main window finishes activating before the license window takes the front.
                    DispatcherQueue.GetForCurrentThread().TryEnqueue(AskAboutChangedTerms);
                }
            };
            _ = Updates.CheckIfDueAsync();

            _licenseTimer = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _licenseTimer.Interval = TimeSpan.FromHours(1);
            _licenseTimer.Tick += async (_, _) =>
            {
                await License.RefreshIfDueAsync();
                await Updates.CheckIfDueAsync();
            };
            _licenseTimer.Start();
        }

        private DispatcherQueueTimer? _licenseTimer;

        /// <summary>Loads the filters for the kinds turned on, in the background. Quick once they're loaded.</summary>
        private void WarmUpRedactor()
        {
            var kinds = Settings.Kinds.ToArray();
            _ = Task.Run(() =>
            {
                try
                {
                    Redactor.WarmUp(kinds);
                }
                catch (Exception)
                {
                    // Only a head start: the first real redaction loads the model and reports any problem.
                }
            });
        }

        /// <summary>The work license and the personal-or-work answer. Nothing is locked either way.</summary>
        internal WorkLicenseService License { get; private set; } = null!;

        /// <summary>The update check, and the license agreement version it can raise.</summary>
        internal UpdateService Updates { get; private set; } = null!;
    }
}
