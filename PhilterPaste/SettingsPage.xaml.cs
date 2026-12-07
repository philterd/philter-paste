using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using PhilterPaste.Core;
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
            Loaded += (_, _) => App.Current.SettingsChanged += Settings_Changed;
            Unloaded += (_, _) => App.Current.SettingsChanged -= Settings_Changed;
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

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            Load();
            VersionText.Text = $"Version {AppInfo.Version}";
            CopyrightText.Text = AppInfo.Copyright;
            var license = App.Current.License;
            string? licenseText = license.Kind switch
            {
                LicenseKind.Full => "Bought in the Microsoft Store",
                LicenseKind.Trial => $"Microsoft Store free trial: {StoreLicense.DescribeRemaining(license.TrialRemaining).ToLowerInvariant()}",
                LicenseKind.Expired => "Microsoft Store free trial: ended",
                _ => null,
            };
            StoreLicenseText.Text = licenseText ?? string.Empty;
            StoreLicenseText.Visibility = licenseText is null ? Visibility.Collapsed : Visibility.Visible;
            if (e.Parameter as string == AboutSection)
            {
                // Wait for layout, so the card has a position to scroll to.
                Loaded += ScrollToAboutOnLoad;
            }
            // Windows owns this setting (the user can change it in Windows Settings), so ask it each time.
            ShowStartupState(await StartupLauncher.GetStateAsync());
        }

        // ----- About -----

        private void ScrollToAboutOnLoad(object sender, RoutedEventArgs e)
        {
            Loaded -= ScrollToAboutOnLoad;
            ShowAbout();
        }

        /// <summary>Scrolls to the About card.</summary>
        public void ShowAbout() =>
            AboutCard.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false, VerticalAlignmentRatio = 1 });

        private void HelpLink_Click(object sender, RoutedEventArgs e) => AppInfo.OpenHelp();

        private void PrivacyLink_Click(object sender, RoutedEventArgs e) => AppInfo.OpenPrivacy();

        private void LicenseLink_Click(object sender, RoutedEventArgs e) => AppInfo.OpenLicense();

        private void FeedbackLink_Click(object sender, RoutedEventArgs e) =>
            NoEmailAppText.Visibility = AppInfo.OpenFeedback() ? Visibility.Collapsed : Visibility.Visible;

        private void NoticesLink_Click(object sender, RoutedEventArgs e) =>
            NoticesMissingText.Visibility = AppInfo.OpenNotices() ? Visibility.Collapsed : Visibility.Visible;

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
