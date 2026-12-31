using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using PhilterPaste.Core;
using PhilterPaste.Core.Licensing;
using PhilterPaste.Services;
using Windows.System;
using Windows.UI.Core;

namespace PhilterPaste
{
    /// <summary>Settings: what to redact, the hotkey, clipboard history and when the session clears. Changes save at once.</summary>
    public sealed partial class SettingsPage : Page
    {
        private const int KindColumns = 3;

        private readonly Dictionary<RedactionKind, CheckBox> _kindBoxes = new();
        private bool _loading;

        public SettingsPage()
        {
            InitializeComponent();
            BuildKindsGrid();

            // Settings can change elsewhere too, e.g. a preset picked from the tray menu.
            Loaded += (_, _) =>
            {
                App.Current.SettingsChanged += Settings_Changed;
                App.Current.License.Changed += License_Changed;
            };
            Unloaded += (_, _) =>
            {
                App.Current.SettingsChanged -= Settings_Changed;
                App.Current.License.Changed -= License_Changed;
            };
        }

        private static MainWindow? Window => App.Current.MainWindow;

        private void Settings_Changed(object? sender, EventArgs e)
        {
            if (!_loading)
            {
                Load();
            }
        }

        private static AppSettings Settings => App.Current.Settings;

        /// <summary>Navigation parameter that opens the page scrolled to About.</summary>
        public const string AboutSection = "about";

        /// <summary>Navigation parameter that opens the page scrolled to Work license.</summary>
        public const string WorkLicenseSection = "work-license";

        private string? _pendingSection;

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            Load();
            VersionText.Text = $"Version {AppInfo.Version}";
            CopyrightText.Text = AppInfo.Copyright;
            ShowWorkLicense();
            if (e.Parameter is string section)
            {
                // Wait for layout, so the card has a position to scroll to.
                _pendingSection = section;
                Loaded += ScrollToSectionOnLoad;
            }
            // Windows owns this setting (the user can change it in Windows Settings), so ask it each time.
            ShowStartupState(await StartupLauncher.GetStateAsync());
        }

        private void ScrollToSectionOnLoad(object sender, RoutedEventArgs e)
        {
            Loaded -= ScrollToSectionOnLoad;
            ShowSection(_pendingSection);
        }

        /// <summary>Scrolls to <see cref="AboutSection"/> or <see cref="WorkLicenseSection"/>; anything else stays put.</summary>
        public void ShowSection(string? section)
        {
            switch (section)
            {
                case AboutSection:
                    AboutCard.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false, VerticalAlignmentRatio = 1 });
                    break;
                case WorkLicenseSection:
                    WorkLicenseCard.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false, VerticalAlignmentRatio = 0 });
                    if (!App.Current.License.IsLicensed)
                    {
                        EmailBox.Focus(FocusState.Programmatic);
                    }
                    break;
            }
        }

        // ----- Work license -----

        private LicenseActivation? _activation;
        private bool _showingUsage;
        private bool _licenseBusy;

        private LicenseActivation Activation => _activation ??= App.Current.License.CreateActivation();

        private void License_Changed(object? sender, EventArgs e) => ShowWorkLicense();

        /// <summary>Shows the license, or how to enter one, here and in About.</summary>
        private void ShowWorkLicense()
        {
            var service = App.Current.License;
            var license = service.Current;
            var licensed = license is not null;

            // A managed license is set by an administrator and has no end date that matters, so it's described
            // without one and can't be removed here.
            WorkLicenseStatus.Text = service.Managed is { } managed
                ? ManagedLicense.Describe(managed)
                : license is not null
                ? LicenseActivation.Describe(license)
                : service.Usage switch
                {
                    UsageKind.Work => "No work license is entered on this computer.",
                    UsageKind.Personal => "You use Philter Paste for personal use: no license needed.",
                    _ => "No work license is entered on this computer.",
                };
            AboutLicenseText.Text = service.IsManaged
                ? "Licensed for work use by your organization"
                : license is not null
                ? $"Licensed for work use through {license.Expires.ToString("MMMM d, yyyy", System.Globalization.CultureInfo.CurrentCulture)}"
                : service.Usage == UsageKind.Personal ? "Personal use" : "No work license";

            UsageRow.Visibility = licensed ? Visibility.Collapsed : Visibility.Visible;
            EnterPanel.Visibility = licensed ? Visibility.Collapsed : Visibility.Visible;
            ImportLink.Visibility = licensed ? Visibility.Collapsed : Visibility.Visible;
            RemoveLink.Visibility = licensed && !service.IsManaged ? Visibility.Visible : Visibility.Collapsed;

            _showingUsage = true;
            UsageBox.SelectedIndex = service.Usage switch
            {
                UsageKind.Personal => 0,
                UsageKind.Work => 1,
                _ => -1,
            };
            _showingUsage = false;
        }

        private void UsageBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_showingUsage || (UsageBox.SelectedItem as FrameworkElement)?.Tag is not string tag)
            {
                return;
            }
            App.Current.License.SetUsage(Enum.Parse<UsageKind>(tag));
        }

        private void EmailBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                SendCodeButton_Click(sender, e);
            }
        }

        private void CodeBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                VerifyButton_Click(sender, e);
            }
        }

        private async void SendCodeButton_Click(object sender, RoutedEventArgs e)
        {
            var step = await RunLicenseStepAsync(() => Activation.SendCodeAsync(EmailBox.Text));
            if (step.Success)
            {
                CodePanel.Visibility = Visibility.Visible;
                CodeBox.Text = string.Empty;
                CodeBox.Focus(FocusState.Programmatic);
            }
        }

        private async void VerifyButton_Click(object sender, RoutedEventArgs e)
        {
            var step = await RunLicenseStepAsync(() => Activation.VerifyAsync(CodeBox.Text));
            if (!Activation.CodeRequested)
            {
                // The code is used up (licensed, or no license for that email): a new one is needed.
                CodePanel.Visibility = Visibility.Collapsed;
            }
            if (step.Success)
            {
                LicenseChanged();
            }
        }

        private async void ImportLink_Click(object sender, RoutedEventArgs e)
        {
            if (Window is not { } window)
            {
                return;
            }
            var picker = new Windows.Storage.Pickers.FileOpenPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(window));
            picker.FileTypeFilter.Add(".txt");
            picker.FileTypeFilter.Add("*");
            var file = await picker.PickSingleFileAsync();
            if (file is null)
            {
                return;
            }
            var text = LicenseActivation.ReadLicenseFile(file.Path);
            var step = text is null
                ? new ActivationStep(false, LicenseActivation.InvalidFileMessage)
                : Activation.Import(text);
            ShowActivationStatus(step);
            if (step.Success)
            {
                LicenseChanged();
            }
        }

        private async void RemoveLink_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Remove the work license?",
                Content = "Philter Paste keeps working. To license it again, enter your subscription or import a license file.",
                PrimaryButtonText = "Remove",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close,
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            {
                return;
            }
            ShowActivationStatus(Activation.Remove());
            LicenseChanged();
        }

        private void PricingLink_Click(object sender, RoutedEventArgs e) => AppInfo.OpenPricing();

        private void AccountLink_Click(object sender, RoutedEventArgs e) => AppInfo.OpenAccount();

        /// <summary>Runs a step with the buttons disabled and the busy ring on, then shows its message.</summary>
        private async Task<ActivationStep> RunLicenseStepAsync(Func<Task<ActivationStep>> step)
        {
            if (_licenseBusy)
            {
                // Enter pressed again while a request is out: ignore it, the first answer is on its way.
                return new ActivationStep(false, ActivationStatus.Text);
            }
            _licenseBusy = true;
            SendCodeButton.IsEnabled = false;
            VerifyButton.IsEnabled = false;
            LicenseBusyRing.IsActive = true;
            LicenseBusyRing.Visibility = Visibility.Visible;
            try
            {
                var result = await step();
                ShowActivationStatus(result);
                return result;
            }
            finally
            {
                _licenseBusy = false;
                SendCodeButton.IsEnabled = true;
                VerifyButton.IsEnabled = true;
                LicenseBusyRing.IsActive = false;
                LicenseBusyRing.Visibility = Visibility.Collapsed;
            }
        }

        private void ShowActivationStatus(ActivationStep step)
        {
            ActivationStatus.Text = step.Message;
            if (step.Success)
            {
                ActivationStatus.ClearValue(TextBlock.ForegroundProperty);
            }
            else
            {
                ActivationStatus.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["CautionTextBrush"];
            }
            ActivationStatus.Visibility = Visibility.Visible;
            Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.CreatePeerForElement(ActivationStatus)?
                .RaiseAutomationEvent(Microsoft.UI.Xaml.Automation.Peers.AutomationEvents.LiveRegionChanged);
        }

        /// <summary>Updates this page, and the main page's reminder, after a license was entered or removed.</summary>
        private void LicenseChanged() => App.Current.License.NotifyChanged();

        // ----- About -----

        /// <summary>Scrolls to the About card.</summary>
        public void ShowAbout() => ShowSection(AboutSection);

        private void HelpLink_Click(object sender, RoutedEventArgs e) => AppInfo.OpenHelp();

        private void PrivacyLink_Click(object sender, RoutedEventArgs e) => AppInfo.OpenPrivacy();

        private void LicenseLink_Click(object sender, RoutedEventArgs e) => AppInfo.OpenLicense();

        private void FeedbackLink_Click(object sender, RoutedEventArgs e) =>
            NoEmailAppText.Visibility = AppInfo.OpenFeedback() ? Visibility.Collapsed : Visibility.Visible;

        private void NoticesLink_Click(object sender, RoutedEventArgs e) =>
            NoticesMissingText.Visibility = AppInfo.OpenNotices() ? Visibility.Collapsed : Visibility.Visible;

        // ----- Updates -----

        /// <summary>The automatic-check box, off and disabled when policy or a managed license rules checks out.</summary>
        private void ShowUpdateSettings()
        {
            var updates = App.Current.Updates;
            CheckForUpdatesBox.IsEnabled = updates.AutomaticChecksAllowed;
            CheckForUpdatesBox.IsChecked = updates.AutomaticChecksAllowed && Settings.CheckForUpdates;
            string? note = updates.DisabledByPolicy
                ? "Your organization turned off automatic checks on this computer."
                : App.Current.License.IsManaged
                    ? "Your organization manages Philter Paste on this computer, so it doesn't check automatically."
                    : null;
            UpdatePolicyNote.Text = note ?? "";
            UpdatePolicyNote.Visibility = note is null ? Visibility.Collapsed : Visibility.Visible;
        }

        private void CheckForUpdatesBox_Click(object sender, RoutedEventArgs e)
        {
            Settings.CheckForUpdates = CheckForUpdatesBox.IsChecked == true;
            Save();
            if (Settings.CheckForUpdates)
            {
                _ = App.Current.Updates.CheckIfDueAsync();
            }
        }

        private async void CheckUpdatesButton_Click(object sender, RoutedEventArgs e)
        {
            CheckUpdatesButton.IsEnabled = false;
            UpdateStatus.Visibility = Visibility.Collapsed;
            DownloadUpdateLink.Visibility = Visibility.Collapsed;
            UpdateBusyRing.IsActive = true;
            UpdateBusyRing.Visibility = Visibility.Visible;
            try
            {
                var manifest = await App.Current.Updates.CheckNowAsync();
                var current = AppInfo.Version;
                var newer = UpdateChecker.IsNewer(manifest?.Version, current);
                UpdateStatus.Text = manifest is null || string.IsNullOrWhiteSpace(manifest.Version)
                    ? "Philter Paste couldn't reach philterd.ai to check. Check your internet connection and try again."
                    : newer == true
                        ? PackageInfo.IsPackaged
                            ? $"Philter Paste {manifest.Version.Trim()} is available. Copies from the Microsoft Store or an App Installer link update themselves."
                            : $"Philter Paste {manifest.Version.Trim()} is available."
                        : newer == false
                            ? $"You have the latest version ({current})."
                            : $"The latest version is {manifest.Version.Trim()}. You have {current}.";
                DownloadUpdateLink.Visibility = newer == true ? Visibility.Visible : Visibility.Collapsed;
                UpdateStatus.Visibility = Visibility.Visible;
            }
            finally
            {
                UpdateBusyRing.IsActive = false;
                UpdateBusyRing.Visibility = Visibility.Collapsed;
                CheckUpdatesButton.IsEnabled = true;
            }
        }

        private void DownloadUpdateLink_Click(object sender, RoutedEventArgs e) => AppInfo.OpenDownloadPage();

        // ----- Start at sign-in -----

        private async void StartAtSignInBox_Click(object sender, RoutedEventArgs e)
        {
            StartAtSignInBox.IsEnabled = false;
            try
            {
                ShowStartupState(await StartupLauncher.SetEnabledAsync(StartAtSignInBox.IsChecked == true));
            }
            finally
            {
                StartAtSignInBox.IsEnabled = true;
            }
        }

        private void ShowStartupState(StartupState state)
        {
            StartAtSignInBox.IsChecked = state is StartupState.On or StartupState.OnByPolicy;
            // Only the user (in Windows Settings) or the administrator can change these.
            StartAtSignInBox.IsEnabled = state is not (StartupState.OffByUser or StartupState.OffByPolicy or StartupState.OnByPolicy);

            string? message = state switch
            {
                StartupState.OffByUser => "You turned this off in Windows Settings. To turn it back on, go to Settings > Apps > Startup and switch Philter Paste on.",
                StartupState.OffByPolicy => "Your organization has turned this off.",
                StartupState.OnByPolicy => "Your organization has turned this on.",
                StartupState.Unavailable => "Windows didn't allow this change. Try again, or use Settings > Apps > Startup.",
                _ => null,
            };
            StartAtSignInStatus.Text = message ?? string.Empty;
            StartAtSignInStatus.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        }

        private void BuildKindsGrid()
        {
            for (var c = 0; c < KindColumns; c++)
            {
                KindsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }

            var kinds = RedactionKindInfo.All;
            for (var r = 0; r < (kinds.Count + KindColumns - 1) / KindColumns; r++)
            {
                KindsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            for (var i = 0; i < kinds.Count; i++)
            {
                var kind = kinds[i];
                var box = new CheckBox { Content = kind.DisplayName() };
                box.Click += (_, _) => KindBox_Click(kind, box.IsChecked == true);
                Grid.SetRow(box, i / KindColumns);
                Grid.SetColumn(box, i % KindColumns);
                KindsGrid.Children.Add(box);
                _kindBoxes[kind] = box;
            }
        }

        private void Load()
        {
            _loading = true;
            try
            {
                foreach (var (kind, box) in _kindBoxes)
                {
                    box.IsChecked = Settings.Kinds.Contains(kind);
                }
                UpdatePresetBox();
                KeepOutOfHistoryBox.IsChecked = Settings.KeepRedactedOutOfHistory;
                ShowNotificationBox.IsChecked = Settings.ShowNotificationAfterRedacting;
                ShowHotkey();
                SessionClearBox.SelectedIndex = Settings.SessionClear == SessionClearMode.OnExit ? 1 : 0;
                UpdateNameModelNote();
                ShowUpdateSettings();
            }
            finally
            {
                _loading = false;
            }
        }

        private void UpdatePresetBox()
        {
            var wasLoading = _loading;
            _loading = true;
            try
            {
                var names = Presets.All.Select(p => p.Name).ToList();
                if (Settings.PresetName == Presets.CustomName)
                {
                    names.Add(Presets.CustomName);
                }
                PresetBox.ItemsSource = names;
                PresetBox.SelectedItem = Settings.PresetName;
            }
            finally
            {
                _loading = wasLoading;
            }
        }

        // ----- Hotkey -----

        private void ShowHotkey()
        {
            HotkeyBox.Text = Settings.Hotkey?.ToString() ?? string.Empty;
            TurnOffHotkeyButton.IsEnabled = Settings.Hotkey is not null;
            ResetHotkeyButton.IsEnabled = Settings.Hotkey != Hotkey.Default;
            if (Settings.Hotkey is not null && Window is { HotkeyRegistered: false })
            {
                ShowHotkeyStatus($"Another app is already using {Settings.Hotkey}. Choose a different shortcut.");
            }
            else
            {
                ShowHotkeyStatus(null);
            }
        }

        private void ShowHotkeyStatus(string? message)
        {
            HotkeyStatus.Text = message ?? string.Empty;
            HotkeyStatus.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        }

        // While the box has focus the hotkey is off, so pressing it records it instead of redacting.
        private void HotkeyBox_GotFocus(object sender, RoutedEventArgs e)
        {
            Window?.SuspendHotkey();
            HotkeyBox.PlaceholderText = "Press a shortcut";
            ShowHotkeyStatus(null);
        }

        private void HotkeyBox_LostFocus(object sender, RoutedEventArgs e)
        {
            HotkeyBox.PlaceholderText = "Off";
            Window?.ResumeHotkey();
            ShowHotkey();
        }

        private void HotkeyBox_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            var key = (int)e.Key;
            var modifiers = CurrentModifiers();

            // Leave Tab alone so keyboard users can move on; Esc leaves the box unchanged.
            if (modifiers == HotkeyModifiers.None && e.Key is VirtualKey.Tab)
            {
                return;
            }
            e.Handled = true;
            if (modifiers == HotkeyModifiers.None && e.Key is VirtualKey.Escape)
            {
                TurnOffHotkeyButton.Focus(FocusState.Keyboard);
                return;
            }
            if (Hotkey.IsModifierKey(key))
            {
                // Show what's held so far while the user builds the shortcut.
                HotkeyBox.Text = Hotkey.ModifiersText(modifiers);
                return;
            }

            var hotkey = new Hotkey(modifiers, key);
            if (!hotkey.IsValid)
            {
                HotkeyBox.Text = Settings.Hotkey?.ToString() ?? string.Empty;
                ShowHotkeyStatus("Use Ctrl, Alt or the Windows key with another key, for example Ctrl+Shift+R.");
                return;
            }

            SaveHotkey(hotkey);
            // Leave the box so the new hotkey is registered and works at once.
            TurnOffHotkeyButton.Focus(FocusState.Keyboard);
        }

        private static HotkeyModifiers CurrentModifiers()
        {
            static bool Down(VirtualKey key) =>
                InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

            var modifiers = HotkeyModifiers.None;
            if (Down(VirtualKey.Control)) modifiers |= HotkeyModifiers.Control;
            if (Down(VirtualKey.Menu)) modifiers |= HotkeyModifiers.Alt;
            if (Down(VirtualKey.Shift)) modifiers |= HotkeyModifiers.Shift;
            if (Down(VirtualKey.LeftWindows) || Down(VirtualKey.RightWindows)) modifiers |= HotkeyModifiers.Windows;
            return modifiers;
        }

        private void SaveHotkey(Hotkey? hotkey)
        {
            Settings.Hotkey = hotkey;
            Save();
            Window?.ApplyHotkey(hotkey);
            ShowHotkey();
        }

        private void TurnOffHotkeyButton_Click(object sender, RoutedEventArgs e) => SaveHotkey(null);

        private void ResetHotkeyButton_Click(object sender, RoutedEventArgs e) => SaveHotkey(Hotkey.Default);

        private void ShowNotificationBox_Click(object sender, RoutedEventArgs e)
        {
            Settings.ShowNotificationAfterRedacting = ShowNotificationBox.IsChecked == true;
            Save();
        }

        /// <summary>Saves without reloading this page from the change it just made.</summary>
        private void Save()
        {
            var wasLoading = _loading;
            _loading = true;
            try
            {
                App.Current.SaveSettings();
            }
            finally
            {
                _loading = wasLoading;
            }
        }

        // With names on: best-effort if the model is there, a warning if it's missing.
        private void UpdateNameModelNote()
        {
            var namesOn = Settings.Kinds.Contains(RedactionKind.Names);
            var canDetect = App.Current.Redactor.CanDetectNames;
            NamesBestEffortNote.Visibility = namesOn && canDetect ? Visibility.Visible : Visibility.Collapsed;
            NameModelNote.Visibility = namesOn && !canDetect ? Visibility.Visible : Visibility.Collapsed;
        }

        private void PresetBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || PresetBox.SelectedItem is not string name || Presets.Find(name) is not { } preset)
            {
                return;
            }

            Settings.ApplyPreset(preset);
            Save();
            Load();
        }

        private void KindBox_Click(RedactionKind kind, bool isChecked)
        {
            if (isChecked)
            {
                Settings.Kinds.Add(kind);
            }
            else
            {
                Settings.Kinds.Remove(kind);
            }
            Save();
            UpdatePresetBox();
            UpdateNameModelNote();
        }

        private void KeepOutOfHistoryBox_Click(object sender, RoutedEventArgs e)
        {
            Settings.KeepRedactedOutOfHistory = KeepOutOfHistoryBox.IsChecked == true;
            Save();
        }

        private void SessionClearBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || SessionClearBox.SelectedItem is not ComboBoxItem { Tag: string tag })
            {
                return;
            }

            Settings.SessionClear = Enum.Parse<SessionClearMode>(tag);
            Save();
        }
    }
}
