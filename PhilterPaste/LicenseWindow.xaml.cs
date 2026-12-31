using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using PhilterPaste.Core;
using PhilterPaste.Interop;
using PhilterPaste.Services;
using Windows.Graphics;

namespace PhilterPaste
{
    /// <summary>
    /// Asks the user to agree to the Philterd Commercial License Agreement before Philter Paste does anything:
    /// on first launch, and again when the agreement's version changes (<see cref="AppInfo.LicenseVersion"/>, or a
    /// newer one announced on philterd.ai: see <see cref="UpdateService"/>). The agreement is not
    /// downloaded or bundled: the user opens it at <see cref="AppInfo.LicenseUrl"/> in their browser. The
    /// window also asks whether they use Philter Paste for personal use or work, unless they already have a
    /// work license. I Agree stays disabled until the agreement has been opened and that's answered.
    /// I Disagree, or closing the window, exits the app.
    /// </summary>
    public sealed partial class LicenseWindow : Window
    {
        private readonly bool _licensed;
        private bool _decided;
        private bool _opened;

        /// <param name="termsChanged">The user agreed to an earlier version.</param>
        /// <param name="licensed">The user has a current work license, so personal or work use isn't asked.</param>
        public LicenseWindow(bool termsChanged, bool licensed)
        {
            InitializeComponent();
            _licensed = licensed;

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);
            AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));

            UsagePanel.Visibility = licensed ? Visibility.Collapsed : Visibility.Visible;
            CenterOnScreen(600, licensed ? 420 : 660);
            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsMinimizable = false;
                presenter.IsMaximizable = false;
            }
            AppWindow.Closing += (_, _) => Decide(agreed: false);

            IntroText.Text = termsChanged
                ? "Philterd has updated the agreement. To keep using Philter Paste, read it and choose I Agree."
                : "To use Philter Paste, read the agreement and choose I Agree.";

            // Start on the button that opens the agreement: it's the first step, and I Agree is disabled.
            OpenAgreementButton.Loaded += (_, _) => OpenAgreementButton.Focus(FocusState.Programmatic);
        }

        /// <summary>Raised once: true for I Agree, false for I Disagree or closing the window.</summary>
        public event EventHandler<bool>? Decided;

        /// <summary>Personal or work use, as chosen; null when the question wasn't asked (the user has a license).</summary>
        public UsageKind? Usage => SelectedTag switch
        {
            "personal" => UsageKind.Personal,
            "trying" or "licensed" => UsageKind.Work,
            _ => null,
        };

        /// <summary>The user said they have a subscription: Settings opens at Work license next, to enter it.</summary>
        public bool EnterLicenseNext => SelectedTag == "licensed";

        private string? SelectedTag => (UsageChoice.SelectedItem as FrameworkElement)?.Tag as string;

        /// <summary>Brings the window to the front, e.g. when Philter Paste is launched again.</summary>
        public void ShowAndActivate()
        {
            AppWindow.Show();
            Activate();
            NativeMethods.SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));
        }

        private void AgreeButton_Click(object sender, RoutedEventArgs e)
        {
            Decide(agreed: true);
            Close();
        }

        // Closing the window declines (see the Closing handler), so I Disagree and the close button behave alike.
        private void DisagreeButton_Click(object sender, RoutedEventArgs e) => Close();

        private void OpenAgreement_Click(object sender, RoutedEventArgs e)
        {
            _opened = true;
            var next = _licensed
                ? "choose I Agree or I Disagree"
                : "choose how you'll use Philter Paste, then I Agree or I Disagree";
            // If no browser starts, the address is shown (selectable) so the user can open it another way.
            StatusText.Text = AppInfo.OpenLicense()
                ? $"The agreement opened in your browser. When you've read it, {next}."
                : $"Your browser couldn't be opened. Read the agreement at {AppInfo.LicenseUrl}, then {next}.";
            StatusText.Visibility = Visibility.Visible;
            UpdateAgreeButton();
            // Tell screen readers what's next (StatusText is a polite live region).
            FrameworkElementAutomationPeer.CreatePeerForElement(StatusText)?
                .RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        private void UsageChoice_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateAgreeButton();

        private void Pricing_Click(object sender, RoutedEventArgs e) => AppInfo.OpenPricing();

        /// <summary>I Agree needs the agreement opened and, unless the user has a license, personal or work answered.</summary>
        private void UpdateAgreeButton() => AgreeButton.IsEnabled = _opened && (_licensed || Usage is not null);

        /// <summary>
        /// Sizes the window to <paramref name="width"/> × <paramref name="height"/> device-independent pixels and
        /// centers it in the work area (the screen minus the taskbar) of the monitor the pointer is on, which is
        /// where the user just launched the app. Falls back to the primary monitor.
        /// </summary>
        private void CenterOnScreen(int width, int height)
        {
            var cursor = NativeMethods.GetCursorPos(out var point) ? new PointInt32(point.X, point.Y) : new PointInt32();
            var display = DisplayArea.GetFromPoint(cursor, DisplayAreaFallback.Primary);

            // Move onto that monitor first, so the DPI read next is that monitor's, not the one Windows
            // created the window on (they can differ with mixed-DPI monitors).
            AppWindow.Move(new PointInt32(display.WorkArea.X, display.WorkArea.Y));

            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var scale = NativeMethods.GetDpiForWindow(hwnd) / 96.0;
            var work = display.WorkArea;
            var w = Math.Min((int)(width * scale), work.Width);
            var h = Math.Min((int)(height * scale), work.Height);
            AppWindow.MoveAndResize(new RectInt32(work.X + (work.Width - w) / 2, work.Y + (work.Height - h) / 2, w, h));
        }

        private void Decide(bool agreed)
        {
            if (_decided)
            {
                return;
            }
            _decided = true;
            Decided?.Invoke(this, agreed);
        }
    }
}
