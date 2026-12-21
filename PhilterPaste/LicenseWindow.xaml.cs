using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using PhilterPaste.Interop;
using PhilterPaste.Services;
using Windows.Graphics;

namespace PhilterPaste
{
    /// <summary>
    /// Asks the user to agree to the Philterd Commercial License Agreement before Philter Paste does anything:
    /// on first launch, and again when <see cref="AppInfo.LicenseVersion"/> changes. The agreement is not
    /// downloaded or bundled: the user opens it at <see cref="AppInfo.LicenseUrl"/> in their browser, and
    /// I Agree stays disabled until they have. I Disagree, or closing the window, exits the app.
    /// </summary>
    public sealed partial class LicenseWindow : Window
    {
        private bool _decided;

        public LicenseWindow(bool termsChanged)
        {
            InitializeComponent();

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);
            AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));

            CenterOnScreen(560, 420);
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
            // If no browser starts, the address is shown (selectable) so the user can open it another way.
            StatusText.Text = AppInfo.OpenLicense()
                ? "The agreement opened in your browser. When you've read it, choose I Agree or I Disagree."
                : $"Your browser couldn't be opened. Read the agreement at {AppInfo.LicenseUrl}, then choose I Agree or I Disagree.";
            StatusText.Visibility = Visibility.Visible;
            AgreeButton.IsEnabled = true;
            // Tell screen readers that I Agree is now available (StatusText is a polite live region).
            FrameworkElementAutomationPeer.CreatePeerForElement(StatusText)?
                .RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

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
