using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PhilterPaste.Services;

namespace PhilterPaste
{
    /// <summary>
    /// Shown in place of the main page once the Microsoft Store trial has ended. Buying brings the main
    /// page back (MainWindow follows the license). Only Store installs ever see it.
    /// </summary>
    public sealed partial class TrialEndedPage : Page
    {
        public TrialEndedPage()
        {
            InitializeComponent();
        }

        private async void BuyButton_Click(object sender, RoutedEventArgs e)
        {
            SetBusy(true);
            try
            {
                ShowStatus(StoreLicense.Describe(await App.Current.License.PurchaseAsync()));
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async void CheckAgainLink_Click(object sender, RoutedEventArgs e)
        {
            SetBusy(true);
            try
            {
                await App.Current.License.RefreshAsync();
                // Still here means the Store still reports no purchase.
                ShowStatus(App.Current.License.CanRedact
                    ? null
                    : "The Microsoft Store doesn't show a purchase for this account yet. If you just bought it, wait a minute and check again, and make sure the Microsoft Store app is signed in with the account you used.");
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void SetBusy(bool busy)
        {
            BuyButton.IsEnabled = !busy;
            CheckAgainLink.IsEnabled = !busy;
            BusyRing.IsActive = busy;
        }

        private void ShowStatus(string? message)
        {
            StatusText.Text = message ?? string.Empty;
            StatusText.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
