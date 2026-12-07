using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using PhilterPaste.Core;
using PhilterPaste.Services;
using Windows.ApplicationModel.DataTransfer;
using VirtualKey = Windows.System.VirtualKey;
using VirtualKeyModifiers = Windows.System.VirtualKeyModifiers;

namespace PhilterPaste
{
    /// <summary>
    /// The main window, in one of two directions. Redact: the user's text on the left, the redacted text on
    /// the right. Restore: an AI's reply on the left, with the session's placeholders turned back into the
    /// original text on the right. Each direction keeps its own text. Work runs as the user types.
    /// </summary>
    public sealed partial class MainPage : Page
    {
        private enum Mode
        {
            Redact,
            Restore,
        }

        private static readonly TimeSpan TypingDelay = TimeSpan.FromMilliseconds(300);

        private readonly DispatcherQueueTimer _typingTimer;
        private readonly Dictionary<Mode, string> _inputs = new() { [Mode.Redact] = string.Empty, [Mode.Restore] = string.Empty };
        private Mode _mode = Mode.Redact;
        private RedactionResult _result = RedactionResult.Empty;
        private RestoreResult _restoreResult = RestoreResult.Empty;
        private Run? _outputRun;
        private int _version;
        private Task? _pending;
        private bool _updatingPresetBox;
        private bool _switchingMode;

        public MainPage()
        {
            InitializeComponent();

            _typingTimer = DispatcherQueue.CreateTimer();
            _typingTimer.Interval = TypingDelay;
            _typingTimer.IsRepeating = false;
            _typingTimer.Tick += (_, _) => _pending = UpdateOutputAsync();

            // Handled events too: text selection would otherwise swallow the tap.
            OutputBlock.AddHandler(TappedEvent, new TappedEventHandler(OutputBlock_Tapped), handledEventsToo: true);

            CopyButton.KeyboardAccelerators.Add(new KeyboardAccelerator
            {
                Key = VirtualKey.C,
                Modifiers = VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift,
            });
            SetUpOutputCopy();

            // The page is cached, so it unloads and loads again as the user goes to Settings and back.
            Loaded += (_, _) =>
            {
                App.Current.Session.Changed += Session_Changed;
                App.Current.SettingsChanged += Settings_Changed;
                App.Current.License.Changed += License_Changed;
                ShowTrial();
            };
            Unloaded += (_, _) =>
            {
                App.Current.Session.Changed -= Session_Changed;
                App.Current.SettingsChanged -= Settings_Changed;
                App.Current.License.Changed -= License_Changed;
            };

            ApplyModeText();
        }

        private static App AppState => App.Current;

        /// <summary>Puts <paramref name="text"/> in "Your text" and redacts it, e.g. to review what the hotkey did.</summary>
        public void LoadText(string text)
        {
            SetMode(Mode.Redact);
            InputBox.Text = text;
            _pending = UpdateOutputAsync();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            // Settings may have changed on the settings page.
            RefreshFromSettings();
            if (e.NavigationMode == NavigationMode.Back)
            {
                _pending = UpdateOutputAsync();
            }
        }

        // ----- Store trial -----

        private bool _trialBarClosed;

        private void License_Changed(object? sender, EventArgs e) => ShowTrial();

        private void ShowTrial()
        {
            var license = App.Current.License;
            if (license.Kind != LicenseKind.Trial)
            {
                TrialBar.IsOpen = false;
                return;
            }
            TrialBar.Message = $"{StoreLicense.DescribeRemaining(license.TrialRemaining)}. Everything works during the trial.";
            TrialBar.Severity = InfoBarSeverity.Informational;
            // Closing it hides it until Philter Paste restarts.
            TrialBar.IsOpen = !_trialBarClosed;
        }

        private void TrialBar_Closed(InfoBar sender, InfoBarClosedEventArgs args) => _trialBarClosed = true;

        private async void TrialBuyButton_Click(object sender, RoutedEventArgs e)
        {
            TrialBuyButton.IsEnabled = false;
            try
            {
                if (StoreLicense.Describe(await App.Current.License.PurchaseAsync()) is { } problem)
                {
                    TrialBar.Message = problem;
                    TrialBar.Severity = InfoBarSeverity.Warning;
                }
            }
            finally
            {
                TrialBuyButton.IsEnabled = true;
            }
        }

        // ----- Direction -----

        private void ModeBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
        {
            if (_switchingMode)
            {
                return;
            }
            SetMode(ModeBar.SelectedItem == RestoreModeItem ? Mode.Restore : Mode.Redact);
        }

        private void SetMode(Mode mode)
        {
            if (mode == _mode)
            {
                return;
            }

            _switchingMode = true;
            try
            {
                _inputs[_mode] = InputBox.Text;
                _mode = mode;
                ModeBar.SelectedItem = mode == Mode.Restore ? RestoreModeItem : RedactModeItem;
                ApplyModeText();
                RefreshFromSettings();
                InputBox.Text = _inputs[mode];
            }
            finally
            {
                _switchingMode = false;
            }
            _pending = UpdateOutputAsync();
        }

        private void ApplyModeText()
        {
            var redact = _mode == Mode.Redact;
            var redactOnly = redact ? Visibility.Visible : Visibility.Collapsed;
            RedactForLabel.Visibility = redactOnly;
            PresetBox.Visibility = redactOnly;
            KindsLink.Visibility = redactOnly;

            InputTitle.Text = redact ? "Your text" : "AI reply";
            InputSubtitle.Text = redact ? "Stays on this computer" : "Paste the answer you got back";
            InputBox.PlaceholderText = redact
                ? "Paste or type the text you want to send to an AI assistant."
                : "Paste the AI's reply. Placeholders from this session, such as [PERSON-1], are replaced with the original text.";
            OutputTitle.Text = redact ? "Redacted, ready to paste" : "With your details restored";
            ReminderText.Text = redact
                ? "Check the redacted text before you copy it."
                : "This text holds your private details again.";
            UpdateReminderDetail();
            CopyButton.Content = redact ? "Copy redacted" : "Copy restored";
        }

        private void UpdateReminderDetail() =>
            ReminderDetailText.Text = _mode != Mode.Redact
                ? "Paste it only where those details belong. It's kept out of clipboard history."
                : AppState.DetectingNames
                    ? "Name detection is best-effort and can miss names, so check them closely."
                    : "Redaction is automatic and can miss things.";

        // ----- Redacting and restoring -----

        private void InputBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_switchingMode)
            {
                return;
            }
            _typingTimer.Stop();
            _typingTimer.Start();
            CopyButton.IsEnabled = false;
        }

        /// <summary>Redacts or restores the input box's text and shows it. A newer call supersedes an older one.</summary>
        private async Task UpdateOutputAsync()
        {
            _typingTimer.Stop();
            var version = ++_version;
            var input = TextUtil.NormalizeLineEndings(InputBox.Text);

            if (_mode == Mode.Restore)
            {
                // Looking up placeholders is quick: no need to leave the UI thread.
                ShowRestoreResult(Restorer.Restore(input, AppState.Session));
                BusyRing.IsActive = false;
                return;
            }

            var kinds = AppState.Settings.Kinds.ToArray();
            BusyRing.IsActive = true;
            try
            {
                var result = await Task.Run(() => AppState.Redactor.Redact(input, kinds, AppState.Session));
                if (version == _version && _mode == Mode.Redact)
                {
                    ShowRedactionResult(result);
                }
            }
            catch (Exception ex)
            {
                if (version == _version)
                {
                    ShowError(ex);
                }
            }
            finally
            {
                if (version == _version)
                {
                    BusyRing.IsActive = false;
                }
            }
        }

        private void ShowRedactionResult(RedactionResult result)
        {
            _result = result;
            ShowOutput(result.Text, result.Redactions.Select(r => (r.OutputStart, r.Placeholder.Length)));

            var count = result.Redactions.Count;
            RedactionCountText.Text = result.Input.Length == 0 ? string.Empty
                : count == 1 ? "1 redaction" : $"{count} redactions";

            ChipsPanel.Children.Clear();
            foreach (var (kind, n) in result.CountsByKind)
            {
                ChipsPanel.Children.Add(MakeChip(kind.CountText(n)));
            }
            if (count > 0)
            {
                ChipsPanel.Children.Add(MakeHint("Click a redaction to undo it"));
            }
            if (AppState.Session.KeptCount > 0)
            {
                var kept = AppState.Session.KeptCount;
                var redactAgain = new HyperlinkButton
                {
                    Content = kept == 1 ? "Redact the 1 undone value again" : $"Redact the {kept} undone values again",
                    Padding = new Thickness(0),
                    FontSize = 12,
                };
                redactAgain.Click += (_, _) => AppState.Session.ClearKept(); // Session_Changed redacts again.
                ChipsPanel.Children.Add(redactAgain);
            }
            if (result.Input.Length == 0)
            {
                ChipsPanel.Children.Add(MakeHint("Redactions will be listed here."));
            }

            CopyButton.IsEnabled = result.Text.Length > 0;
        }

        private void ShowRestoreResult(RestoreResult result)
        {
            _restoreResult = result;
            ShowOutput(result.Text, result.Restorations.Select(r => (r.OutputStart, r.Original.Length)));

            var count = result.Restorations.Count;
            RedactionCountText.Text = result.Input.Length == 0 ? string.Empty : $"{count} restored";

            ChipsPanel.Children.Clear();
            foreach (var (kind, n) in result.CountsByKind)
            {
                ChipsPanel.Children.Add(MakeChip(kind.CountText(n)));
            }
            if (result.Unknown.Count > 0)
            {
                var list = string.Join(", ", result.Unknown.Take(3)) + (result.Unknown.Count > 3 ? ", …" : string.Empty);
                ChipsPanel.Children.Add(MakeCaution(result.Unknown.Count == 1
                    ? $"{list} isn't in this session, so it's left as is."
                    : $"{list} aren't in this session, so they're left as they are."));
            }
            if (AppState.Session.PlaceholderCount == 0)
            {
                ChipsPanel.Children.Add(MakeHint("No placeholders saved yet. Copy redacted text first: restoring uses this session's placeholders."));
            }
            else if (result.Input.Length == 0)
            {
                ChipsPanel.Children.Add(MakeHint("Restored details will be listed here."));
            }

            CopyButton.IsEnabled = result.Text.Length > 0;
        }

        /// <summary>
        /// Shows <paramref name="text"/> as one run with highlighters over <paramref name="highlights"/>, so a
        /// tap's character index maps straight onto the text.
        /// </summary>
        private void ShowOutput(string text, IEnumerable<(int Start, int Length)> highlights)
        {
            _outputRun = new Run { Text = text };
            var paragraph = new Paragraph();
            paragraph.Inlines.Add(_outputRun);
            OutputBlock.Blocks.Clear();
            OutputBlock.Blocks.Add(paragraph);
            OutputBlock.TextHighlighters.Clear();

            var highlighter = new TextHighlighter
            {
                Background = (Brush)Application.Current.Resources["RedactionHighlightBackgroundBrush"],
                Foreground = (Brush)Application.Current.Resources["RedactionHighlightForegroundBrush"],
            };
            foreach (var (start, length) in highlights)
            {
                highlighter.Ranges.Add(new TextRange { StartIndex = start, Length = length });
            }
            if (highlighter.Ranges.Count > 0)
            {
                OutputBlock.TextHighlighters.Add(highlighter);
            }
        }

        private void ShowError(Exception ex)
        {
            _result = RedactionResult.Empty;
            _restoreResult = RestoreResult.Empty;
            ShowOutput($"The text could not be redacted: {ex.Message}", []);
            RedactionCountText.Text = string.Empty;
            ChipsPanel.Children.Clear();
            CopyButton.IsEnabled = false;
        }

        private static Border MakeChip(string text) => new()
        {
            Style = (Style)Application.Current.Resources["ChipStyle"],
            Child = new TextBlock { Text = text, FontSize = 12 },
        };

        private static TextBlock MakeHint(string text) => new()
        {
            Text = text,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            Margin = new Thickness(0, 2, 0, 0),
        };

        private static TextBlock MakeCaution(string text)
        {
            var block = MakeHint(text);
            block.Foreground = (Brush)Application.Current.Resources["CautionTextBrush"];
            return block;
        }

        /// <summary>In Redact, a tap on a placeholder undoes it: that value stays unredacted for the session.</summary>
        private void OutputBlock_Tapped(object sender, TappedRoutedEventArgs e)
        {
            if (_mode != Mode.Redact || _outputRun is null || _result.Redactions.Count == 0 || OutputBlock.SelectedText.Length > 0)
            {
                return;
            }

            var point = e.GetPosition(OutputBlock);
            var pointer = OutputBlock.GetPositionFromPoint(point);
            if (pointer is null)
            {
                return;
            }

            // GetPositionFromPoint gives the nearest position; make sure the tap was on the character itself.
            var index = pointer.Offset - _outputRun.ContentStart.Offset;
            var redaction = _result.At(index) ?? _result.At(index - 1);
            if (redaction is null)
            {
                return;
            }
            var rect = pointer.GetCharacterRect(LogicalDirection.Forward);
            if (point.Y < rect.Top - 2 || point.Y > rect.Bottom + 2)
            {
                return;
            }

            // The session's Changed event redacts again.
            AppState.Session.Keep(redaction.Original);
        }

        // ----- Clipboard -----

        private async void PasteButton_Click(object sender, RoutedEventArgs e)
        {
            var content = Clipboard.GetContent();
            if (!content.Contains(StandardDataFormats.Text))
            {
                return;
            }

            InputBox.Text = await content.GetTextAsync();
            await UpdateOutputAsync();
            CopyButton.Focus(FocusState.Programmatic);
        }

        private async void CopyButton_Click(object sender, RoutedEventArgs e)
        {
            // Copy what the input says now, not what it said before the last keystroke.
            var current = TextUtil.NormalizeLineEndings(InputBox.Text);
            var stale = _mode == Mode.Redact ? _result.Input != current : _restoreResult.Input != current;
            if (_typingTimer.IsRunning || stale)
            {
                await UpdateOutputAsync();
            }
            else if (_pending is { IsCompleted: false })
            {
                await _pending;
            }

            var text = _mode == Mode.Redact ? _result.Text : _restoreResult.Text;
            if (text.Length == 0 || !TryCopy(text))
            {
                return;
            }

            var label = _mode == Mode.Redact ? "Copy redacted" : "Copy restored";
            CopyButton.Content = "Copied";
            await Task.Delay(1500);
            if (CopyButton.Content is "Copied")
            {
                CopyButton.Content = label;
            }
        }

        /// <summary>
        /// Copying a selection in the output (Ctrl+C or the right-click menu) goes through <see cref="TryCopy"/>
        /// too, so redacted placeholders are saved for restoring later and restored text stays out of history.
        /// </summary>
        private void SetUpOutputCopy()
        {
            var ctrlC = new KeyboardAccelerator { Key = VirtualKey.C, Modifiers = VirtualKeyModifiers.Control };
            ctrlC.Invoked += (_, args) =>
            {
                args.Handled = true;
                CopySelection();
            };
            OutputBlock.KeyboardAccelerators.Add(ctrlC);
            OutputBlock.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;

            var copy = new MenuFlyoutItem { Text = "Copy", Icon = new SymbolIcon(Symbol.Copy), KeyboardAcceleratorTextOverride = "Ctrl+C" };
            copy.Click += (_, _) => CopySelection();
            var selectAll = new MenuFlyoutItem { Text = "Select all", KeyboardAcceleratorTextOverride = "Ctrl+A" };
            selectAll.Click += (_, _) => OutputBlock.SelectAll();
            var menu = new MenuFlyout { Items = { copy, selectAll } };
            menu.Opening += (_, _) => copy.IsEnabled = OutputBlock.SelectedText.Length > 0;
            OutputBlock.ContextFlyout = menu;
            OutputBlock.SelectionFlyout = null; // Its Copy would bypass TryCopy.
        }

        private void CopySelection()
        {
            var selected = OutputBlock.SelectedText;
            if (selected.Length > 0)
            {
                TryCopy(TextUtil.NormalizeLineEndings(selected));
            }
        }

        private bool TryCopy(string text)
        {
            try
            {
                if (_mode == Mode.Redact)
                {
                    ClipboardRedactor.Copy(text, AppState.Settings.KeepRedactedOutOfHistory);
                    // The placeholders are now in use outside the app: keep them for the session.
                    AppState.Session.Commit(_result);
                }
                else
                {
                    // Restored text holds the private details: never put it in clipboard history or sync.
                    ClipboardRedactor.Copy(text, keepOutOfHistory: true);
                }
                return true;
            }
            catch (Exception ex)
            {
                // Another app may have the clipboard open; it's usually free again a moment later.
                _ = ShowCopyFailedAsync(ex.Message);
                return false;
            }
        }

        private async Task ShowCopyFailedAsync(string message)
        {
            var label = CopyButton.Content;
            CopyButton.Content = "Couldn't copy, try again";
            ToolTipService.SetToolTip(CopyButton, message);
            await Task.Delay(2500);
            CopyButton.Content = label;
            ToolTipService.SetToolTip(CopyButton, null);
        }

        // ----- Preset, kinds and session -----

        private void RefreshFromSettings()
        {
            UpdatePresetBox();
            UpdateKindsLink();
            UpdateSessionText();
            UpdateReminderDetail();
            NameModelWarning.IsOpen = _mode == Mode.Redact
                && AppState.Settings.Kinds.Contains(RedactionKind.Names)
                && !AppState.Redactor.CanDetectNames;
        }

        /// <summary>Settings saved elsewhere, such as a preset picked from the tray menu.</summary>
        private void Settings_Changed(object? sender, EventArgs e)
        {
            RefreshFromSettings();
            if (InputBox.Text.Length > 0)
            {
                _pending = UpdateOutputAsync();
            }
        }

        private void UpdatePresetBox()
        {
            _updatingPresetBox = true;
            try
            {
                var names = Presets.All.Select(p => p.Name).ToList();
                var current = AppState.Settings.PresetName;
                if (current == Presets.CustomName)
                {
                    names.Add(Presets.CustomName);
                }
                PresetBox.ItemsSource = names;
                PresetBox.SelectedItem = current;
            }
            finally
            {
                _updatingPresetBox = false;
            }
        }

        private void UpdateKindsLink()
        {
            var n = AppState.Settings.Kinds.Count;
            KindsLink.Content = n switch
            {
                0 => "Nothing is being redacted",
                1 => "1 kind of information on",
                _ => $"{n} kinds of information on",
            };
        }

        private void PresetBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updatingPresetBox || PresetBox.SelectedItem is not string name || Presets.Find(name) is not { } preset)
            {
                return;
            }

            AppState.Settings.ApplyPreset(preset);
            AppState.SaveSettings(); // Settings_Changed refreshes the page and redacts again.
        }

        private void KindsLink_Click(object sender, RoutedEventArgs e) =>
            (AppState.MainWindow as MainWindow)?.ShowSettings();

        private void ClearSessionButton_Click(object sender, RoutedEventArgs e)
        {
            AppState.Session.Clear();
        }

        private void Session_Changed(object? sender, EventArgs e)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                UpdateSessionText();
                // Placeholders may now be numbered differently, or no longer restorable.
                if (InputBox.Text.Length > 0)
                {
                    _pending = UpdateOutputAsync();
                }
            });
        }

        private void UpdateSessionText()
        {
            var n = AppState.Session.PlaceholderCount;
            var until = AppState.Settings.SessionClear == SessionClearMode.OnExit
                ? "kept until you clear them or exit"
                : "kept until you clear them or after an hour idle";
            SessionText.Text = n switch
            {
                0 => "Session: no placeholders yet",
                1 => $"Session: 1 placeholder, {until}",
                _ => $"Session: {n} placeholders, {until}",
            };
            ClearSessionButton.IsEnabled = n > 0 || AppState.Session.KeptCount > 0;
        }
    }
}
