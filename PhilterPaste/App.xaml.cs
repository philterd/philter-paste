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

        protected override void OnLaunched(LaunchActivatedEventArgs args)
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
                else
                {
                    _licenseWindow?.ShowAndActivate();
                }
            });

            // Nothing runs, not even the hotkey or tray icon, until this user has agreed to the current terms.
            var licenses = LicenseAcceptanceStore.Default;
            if (licenses.HasAccepted(AppInfo.LicenseVersion))
            {
                Start();
                return;
            }

            _licenseWindow = new LicenseWindow(termsChanged: licenses.Load() is not null);
            _licenseWindow.Decided += (_, agreed) =>
            {
                _licenseWindow = null;
                if (!agreed)
                {
                    Exit();
                    return;
                }
                try
                {
                    licenses.Save(new LicenseAcceptance(AppInfo.LicenseVersion, DateTimeOffset.Now));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // The profile can't be written (e.g. a roaming folder on an unreachable share). The user
                    // has agreed, so carry on; they're asked again next launch, which is the safe side.
                }
                // The user is here and just agreed: show the window even if this launch came from sign-in.
                Start(showWindow: true);
            };
            _licenseWindow.Activate();
        }

        private LicenseWindow? _licenseWindow;

        private void Start(bool showWindow = false)
        {
            // Before the window: its pages read the license as they open.
            License = new StoreLicense(DispatcherQueue.GetForCurrentThread());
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

            // Store installs: bought, in the trial, or trial ended. The Store also reports purchases made
            // elsewhere (e.g. in the Store app), and an hourly check catches the trial running out while
            // Philter Paste sits in the tray for days.
            License.AttachWindow(WinRT.Interop.WindowNative.GetWindowHandle(_window));
            License.Changed += (_, _) => _window.ApplyLicense();
            _window.ApplyLicense();
            _ = License.RefreshAsync();
            _licenseTimer = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _licenseTimer.Interval = TimeSpan.FromHours(1);
            _licenseTimer.Tick += async (_, _) => await License.RefreshAsync();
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

        /// <summary>The Microsoft Store license. Copies not from the Store report <see cref="LicenseKind.NotFromStore"/>.</summary>
        internal StoreLicense License { get; private set; } = null!;
    }
}
