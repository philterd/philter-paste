using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using PhilterPaste.Interop;
using PhilterPaste.Services;
using Windows.Graphics;

namespace PhilterPaste
{
    /// <summary>
    /// Asks the user to agree to the Philterd Commercial License Agreement before Philter Paste does anything:
    /// on first launch, and again when <see cref="AppInfo.LicenseVersion"/> changes. Declining, or closing
    /// the window, exits the app.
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

            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var scale = NativeMethods.GetDpiForWindow(hwnd) / 96.0;
            AppWindow.Resize(new SizeInt32((int)(760 * scale), (int)(640 * scale)));
            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsMinimizable = false;
                presenter.IsMaximizable = false;
            }
            AppWindow.Closing += (_, _) => Decide(agreed: false);

            IntroText.Text = termsChanged
                ? "Philterd has updated the agreement. To keep using Philter Paste, read it and choose I Agree."
                : "To use Philter Paste, read the agreement and choose I Agree.";

            // The bundled copy is the version being agreed to. If it's missing, the web page is the agreement.
            TermsText.Text = AppInfo.ReadLicenseText()
                ?? $"The agreement couldn't be shown here. Read it at {AppInfo.LicenseUrl} before choosing I Agree.";

            // Start on the agreement, not on I Agree, so Enter doesn't agree unread.
            TermsScroller.Loaded += (_, _) => TermsScroller.Focus(FocusState.Programmatic);
        }

        /// <summary>Raised once: true for I Agree, false for Decline or closing the window.</summary>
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

        // Closing the window declines (see the Closing handler), so Decline and the close button behave alike.
        private void DeclineButton_Click(object sender, RoutedEventArgs e) => Close();

        private void OpenInBrowser_Click(object sender, RoutedEventArgs e) => AppInfo.OpenLicense();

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
