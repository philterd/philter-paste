using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using PhilterPaste.Core;
using PhilterPaste.Interop;
using PhilterPaste.Services;
using Windows.Graphics;

namespace PhilterPaste
{
    /// <summary>
    /// The application window. It also owns the clipboard hotkey, the tray icon and notifications, so it
    /// stays alive while hidden: closing it hides it to the tray, and only Exit ends the app.
    /// </summary>
    public sealed partial class MainWindow : Window
    {
        private readonly WindowMessageHook _hook;
        private readonly GlobalHotkey _hotkey;
        private readonly TrayIcon _trayIcon;
        private readonly Notifier _notifier = new();
        private bool _exiting;
        private bool _redactingClipboard;
        // The original text of recent hotkey redactions, for their notifications' buttons. Memory only;
        // the oldest go first, and the session clearing forgets them all.
        private const int RecentOriginalsKept = 5;
        private readonly List<(string Id, string Text)> _recentOriginals = new();

        public MainWindow()
        {
            InitializeComponent();

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);
            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
            AppWindow.SetIcon(iconPath);

            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);

            // The mockup's size, in effective pixels.
            var scale = NativeMethods.GetDpiForWindow(hwnd) / 96.0;
            AppWindow.Resize(new SizeInt32((int)(1000 * scale), (int)(680 * scale)));
            AppWindow.Closing += AppWindow_Closing;

            _hook = new WindowMessageHook(hwnd);
            _hook.Message += OnSessionEnding;
            _hook.Message += OnOtherCopyLaunched;

            _hotkey = new GlobalHotkey(_hook);
            _hotkey.Pressed += async (_, _) => await RedactClipboardAsync();

            _trayIcon = new TrayIcon(_hook, iconPath, "Philter Paste")
            {
                BuildMenu = BuildTrayMenu,
            };
            _trayIcon.Selected += (_, _) => ShowMainPage();

            _notifier.Invoked += (_, args) => DispatcherQueue.TryEnqueue(async () => await OnNotificationInvokedAsync(args.Action, args.Id));
            _notifier.Register();

            App.Current.Session.Changed += (_, _) =>
            {
                if (App.Current.Session.PlaceholderCount == 0)
                {
                    _recentOriginals.Clear();
                }
            };

            HotkeyRegistered = ApplyHotkey(App.Current.Settings.Hotkey);

            RootFrame.Navigate(typeof(MainPage));
        }

        /// <summary>False if Windows refused the saved hotkey (another app uses it).</summary>
        public bool HotkeyRegistered { get; private set; }

        // ----- Showing and hiding -----

        /// <summary>Shows the window and brings it to the front.</summary>
        public void ShowAndActivate()
        {
            if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
            {
                presenter.Restore();
            }
            AppWindow.Show();
            Activate();
            NativeMethods.SetForegroundWindow(_hook.Handle);
        }

        /// <summary>Shows the main page, optionally with <paramref name="text"/> in "Your text".</summary>
        public void ShowMainPage(string? text = null)
        {
            ShowAndActivate();
            if (!App.Current.License.CanRedact)
            {
                if (RootFrame.Content is not TrialEndedPage)
                {
                    NavigateFresh(typeof(TrialEndedPage));
                }
                return;
            }
            if (RootFrame.CurrentSourcePageType != typeof(MainPage))
            {
                // Back to the main page the user came from (it keeps their text), unless what's behind is
                // the trial-ended page from before a purchase.
                if (RootFrame.CanGoBack && RootFrame.BackStack[^1].SourcePageType == typeof(MainPage))
                {
                    RootFrame.GoBack();
                }
                else
                {
                    NavigateFresh(typeof(MainPage));
                }
            }
            if (text is not null && RootFrame.Content is MainPage page)
            {
                page.LoadText(text);
            }
        }

        /// <summary>
        /// Follows the Store license: once the trial has ended the window shows the trial-ended page in
        /// place of the main page, and after a purchase the main page comes back.
        /// </summary>
        public void ApplyLicense()
        {
            var ended = !App.Current.License.CanRedact;
            if (ended && RootFrame.Content is MainPage)
            {
                NavigateFresh(typeof(TrialEndedPage));
            }
            else if (!ended && RootFrame.Content is TrialEndedPage)
            {
                NavigateFresh(typeof(MainPage));
            }
        }

        /// <summary>Shows a page with nothing to go back to.</summary>
        private void NavigateFresh(Type page)
        {
            RootFrame.Navigate(page);
            RootFrame.BackStack.Clear();
            AppTitleBar.IsBackButtonVisible = false;
        }

        /// <summary>Shows the settings page.</summary>
        public void ShowSettings() => ShowSettings(about: false);

        /// <summary>Shows the settings page scrolled to About.</summary>
        public void ShowAbout() => ShowSettings(about: true);

        private void ShowSettings(bool about)
        {
            ShowAndActivate();
            if (RootFrame.Content is SettingsPage page)
            {
                if (about)
                {
                    page.ShowAbout();
                }
            }
            else
            {
                RootFrame.Navigate(typeof(SettingsPage), about ? SettingsPage.AboutSection : null);
            }
        }

        private void SettingsButton_Click(object sender, RoutedEventArgs e) => ShowSettings();

        private void HelpAccelerator_Invoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
        {
            args.Handled = true;
            AppInfo.OpenHelp();
        }

        private void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
        {
            if (_exiting)
            {
                return;
            }

            // Keep running in the tray so the hotkey still works.
            args.Cancel = true;
            AppWindow.Hide();

            var settings = App.Current.Settings;
            if (!settings.TrayHintShown)
            {
                settings.TrayHintShown = true;
                App.Current.SaveSettings();
                var how = _hotkey.Current is { } hotkey ? $"Press {hotkey} to redact the clipboard, or use" : "Use";
                _notifier.ShowMessage("Philter Paste is still running",
                    $"{how} the Philter Paste icon in the notification area. Choose Exit there to close it.");
            }
        }

        /// <summary>Ends the app. The session's placeholders, in memory only, go with it.</summary>
        public void ExitApp()
        {
            _exiting = true;
            _hotkey.Dispose();
            _trayIcon.Dispose();
            _notifier.Dispose();
            _hook.Dispose();
            Close();
            Application.Current.Exit();
        }

        /// <summary>
        /// Windows is ending the session, or Restart Manager is closing the app for an update (it sends
        /// the same message). Closing the window only hides it, so leave for real: take the tray icon
        /// down now, as the process may be ended as soon as this returns, then exit.
        /// </summary>
        private bool OnSessionEnding(uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == NativeMethods.WM_ENDSESSION && wParam != IntPtr.Zero)
            {
                _trayIcon.Dispose();
                DispatcherQueue.TryEnqueue(ExitApp);
            }
            return false;
        }

        /// <summary>A copy of Philter Paste installed another way was launched and exited: show this one.</summary>
        private bool OnOtherCopyLaunched(uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg != OtherCopy.ShowWindowMessage)
            {
                return false;
            }
            DispatcherQueue.TryEnqueue(() => ShowMainPage());
            return true;
        }

        // ----- Hotkey -----

        /// <summary>Registers <paramref name="hotkey"/> (null for none). False if Windows refused it.</summary>
        public bool ApplyHotkey(Hotkey? hotkey)
        {
            HotkeyRegistered = _hotkey.Register(hotkey);
            _trayIcon.Tooltip = _hotkey.Current is { } current
                ? $"Philter Paste: {current} redacts the clipboard"
                : "Philter Paste";
            return HotkeyRegistered;
        }

        /// <summary>Stops the hotkey, e.g. while the user records a new one in Settings.</summary>
        public void SuspendHotkey() => _hotkey.Unregister();

        /// <summary>Registers the saved hotkey again after <see cref="SuspendHotkey"/>.</summary>
        public bool ResumeHotkey() => ApplyHotkey(App.Current.Settings.Hotkey);

        /// <summary>Redacts the clipboard in place and says what happened.</summary>
        public async Task RedactClipboardAsync()
        {
            if (_redactingClipboard)
            {
                return;
            }
            if (!App.Current.License.CanRedact)
            {
                // Always say so, even with notifications off: otherwise the hotkey seems broken.
                _notifier.ShowMessage("Your free trial has ended",
                    "The clipboard is unchanged. Open Philter Paste to buy it in the Microsoft Store.");
                return;
            }

            _redactingClipboard = true;
            try
            {
                var outcome = await ClipboardRedactor.RedactClipboardAsync(App.Current);
                string? id = null;
                if (outcome.Status == ClipboardRedactionStatus.Redacted)
                {
                    id = Guid.NewGuid().ToString("N");
                    _recentOriginals.Add((id, outcome.Result!.Input));
                    if (_recentOriginals.Count > RecentOriginalsKept)
                    {
                        _recentOriginals.RemoveAt(0);
                    }
                }

                if (!App.Current.Settings.ShowNotificationAfterRedacting && outcome.Status != ClipboardRedactionStatus.Failed)
                {
                    return;
                }

                switch (outcome.Status)
                {
                    case ClipboardRedactionStatus.Redacted:
                        _notifier.ShowRedacted(outcome, id!);
                        break;
                    case ClipboardRedactionStatus.NothingFound:
                        _notifier.ShowMessage("Nothing to redact",
                            App.Current.DetectingNames
                                ? "Philter Paste found nothing to redact in the clipboard text. It's unchanged. Name detection is best-effort, so check for names before you paste."
                                : "Philter Paste found nothing to redact in the clipboard text. It's unchanged.", aboutHotkey: true);
                        break;
                    case ClipboardRedactionStatus.NoText:
                        _notifier.ShowMessage("No text to redact", "Copy some text, then press the hotkey again.", aboutHotkey: true);
                        break;
                    case ClipboardRedactionStatus.Failed:
                        _notifier.ShowMessage("The clipboard wasn't redacted",
                            $"{outcome.Error} Its contents are unchanged. Try again.", aboutHotkey: true);
                        break;
                }
            }
            finally
            {
                _redactingClipboard = false;
            }
        }

        private string? RecentOriginal(string? id) =>
            _recentOriginals.FirstOrDefault(o => o.Id == id).Text;

        private async Task OnNotificationInvokedAsync(string action, string? id)
        {
            switch (action)
            {
                case Notifier.ReviewAction:
                    ShowMainPage(RecentOriginal(id));
                    break;
                case Notifier.RemoveFromHistoryAction:
                    await RemoveFromHistoryAsync(id);
                    break;
                default:
                    ShowMainPage();
                    break;
            }
        }

        /// <summary>Removes a hotkey redaction's original text from Windows clipboard history.</summary>
        private async Task RemoveFromHistoryAsync(string? id)
        {
            if (RecentOriginal(id) is not { } original)
            {
                _notifier.ShowMessage("Nothing removed from clipboard history",
                    "Philter Paste no longer has that text, because the session was cleared or the app restarted. Open clipboard history (Windows+V) to remove it yourself.",
                    aboutHotkey: true);
                return;
            }

            var (status, _) = await ClipboardRedactor.RemoveFromHistoryAsync(original);
            if (status == HistoryRemovalStatus.AccessDenied)
            {
                // Windows only shows clipboard history to the app in front.
                ShowAndActivate();
                (status, _) = await ClipboardRedactor.RemoveFromHistoryAsync(original);
            }

            switch (status)
            {
                case HistoryRemovalStatus.Removed:
                case HistoryRemovalStatus.NotFound:
                    // Either way it's gone from history now; Philter Paste has no more use for it.
                    _recentOriginals.RemoveAll(o => o.Id == id);
                    _notifier.ShowMessage("Removed from clipboard history",
                        "The original text is no longer in clipboard history. The redacted text is still on the clipboard.",
                        aboutHotkey: true);
                    break;
                case HistoryRemovalStatus.HistoryDisabled:
                    _notifier.ShowMessage("Clipboard history is off",
                        "Windows isn't keeping clipboard history, so there was nothing to remove.", aboutHotkey: true);
                    break;
                default:
                    _notifier.ShowMessage("Couldn't remove it from clipboard history",
                        "Windows didn't allow it. Open clipboard history (Windows+V) and remove the original yourself.",
                        aboutHotkey: true);
                    break;
            }
        }

        // ----- Tray menu -----

        private TrayMenuItem[] BuildTrayMenu()
        {
            var app = App.Current;
            var presetName = app.Settings.PresetName;
            var presets = Presets.All
                .Select(p => new TrayMenuItem(p.Name, () => ChoosePreset(p)) { IsChecked = p.Name == presetName })
                .ToList();
            if (presetName == Presets.CustomName)
            {
                presets.Add(new TrayMenuItem(Presets.CustomName) { IsChecked = true, IsEnabled = false });
            }

            return
            [
                new TrayMenuItem("Open Philter Paste", () => ShowMainPage()) { IsDefault = true },
                new TrayMenuItem("Redact clipboard", async () => await RedactClipboardAsync())
                {
                    Shortcut = _hotkey.Current?.ToString(),
                },
                new TrayMenuItem("Redact for") { Children = presets },
                new TrayMenuItem("Clear session", app.Session.Clear)
                {
                    IsEnabled = app.Session.PlaceholderCount > 0 || app.Session.KeptCount > 0,
                },
                TrayMenuItem.Separator,
                .. (app.License.Kind is LicenseKind.Trial or LicenseKind.Expired
                    ? new[] { new TrayMenuItem("Buy Philter Paste", async () => await BuyFromTrayAsync()) }
                    : []),
                new TrayMenuItem("Settings", ShowSettings),
                new TrayMenuItem("Help", AppInfo.OpenHelp),
                new TrayMenuItem("About Philter Paste", ShowAbout),
                TrayMenuItem.Separator,
                new TrayMenuItem("Exit", ExitApp),
            ];
        }

        /// <summary>Opens the Store's purchase dialog over the window, and says so if it fails.</summary>
        private async Task BuyFromTrayAsync()
        {
            ShowMainPage();
            if (StoreLicense.Describe(await App.Current.License.PurchaseAsync()) is { } problem)
            {
                _notifier.ShowMessage("Philter Paste wasn't bought", problem);
            }
        }

        private void ChoosePreset(Preset preset)
        {
            App.Current.Settings.ApplyPreset(preset);
            App.Current.SaveSettings();
        }

        // ----- Navigation -----

        private void RootFrame_Navigated(object sender, NavigationEventArgs e)
        {
            AppTitleBar.IsBackButtonVisible = RootFrame.CanGoBack;
            var onSettings = e.SourcePageType == typeof(SettingsPage);
            AppTitleBar.Title = onSettings ? "Philter Paste settings" : "Philter Paste";
            SettingsButton.Visibility = onSettings ? Visibility.Collapsed : Visibility.Visible;

            // The license may have changed while the user was in Settings: going back must not reach the
            // main page after the trial ended, nor the trial-ended page after a purchase.
            var ended = !App.Current.License.CanRedact;
            if ((ended && e.SourcePageType == typeof(MainPage)) || (!ended && e.SourcePageType == typeof(TrialEndedPage)))
            {
                DispatcherQueue.TryEnqueue(ApplyLicense);
            }
        }

        private void AppTitleBar_BackRequested(TitleBar sender, object args)
        {
            if (RootFrame.CanGoBack)
            {
                RootFrame.GoBack();
            }
        }
    }
}
