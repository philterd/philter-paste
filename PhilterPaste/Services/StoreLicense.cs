using Microsoft.UI.Dispatching;
using Windows.ApplicationModel;
using Windows.Services.Store;

namespace PhilterPaste.Services
{
    internal enum LicenseKind
    {
        /// <summary>Not installed from the Store (download MSIX, zip, or a developer build): no Store license applies.</summary>
        NotFromStore,

        /// <summary>Bought in the Store.</summary>
        Full,

        /// <summary>In the Store's free trial.</summary>
        Trial,

        /// <summary>The Store trial has ended without a purchase.</summary>
        Expired,
    }

    internal enum PurchaseOutcome
    {
        Bought,
        Cancelled,
        NetworkError,
        StoreError,
    }

    /// <summary>
    /// The Microsoft Store license of a Store install: bought, in the free trial, or trial ended. The trial's
    /// length is set in Partner Center, not here; this only reports what the Store says. Copies from the
    /// download MSIX or the zip are sold directly by Philterd and aren't restricted.
    /// </summary>
    internal sealed class StoreLicense
    {
        /// <summary>Philter Paste's Store ID, from Partner Center.</summary>
        public const string StoreId = "9N9NSVD5SGGL";

        private readonly DispatcherQueue _dispatcher;
        private StoreContext? _context;
        private bool _windowAttached;

        public StoreLicense(DispatcherQueue dispatcher)
        {
            _dispatcher = dispatcher;
            Kind = IsStoreInstall ? LicenseKind.Full : LicenseKind.NotFromStore;
#if DEBUG
            ApplyTestLicense();
#endif
        }

        /// <summary>
        /// The current license. A Store install counts as bought until the Store answers, so a slow or
        /// failed check never locks out someone who paid.
        /// </summary>
        public LicenseKind Kind { get; private set; }

        /// <summary>The trial time left, when <see cref="Kind"/> is <see cref="LicenseKind.Trial"/>.</summary>
        public TimeSpan TrialRemaining { get; private set; }

        /// <summary>False once the Store trial has ended without a purchase.</summary>
        public bool CanRedact => Kind != LicenseKind.Expired;

        /// <summary>Raised on the UI thread when <see cref="Kind"/> or the trial time left changes.</summary>
        public event EventHandler? Changed;

        /// <summary>True if this copy came from the Microsoft Store (the Store signed the package).</summary>
        public static bool IsStoreInstall
        {
            get
            {
                try
                {
                    return PackageInfo.IsPackaged && Package.Current.SignatureKind == PackageSignatureKind.Store;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>The Store's purchase dialog needs a window to belong to: the main window.</summary>
        public void AttachWindow(IntPtr hwnd)
        {
            if (_windowAttached || Context is not { } context)
            {
                return;
            }
            WinRT.Interop.InitializeWithWindow.Initialize(context, hwnd);
            _windowAttached = true;
        }

        /// <summary>Asks the Store for the license again. It answers from its cache, so this is quick and works offline.</summary>
        public async Task RefreshAsync()
        {
            if (Context is not { } context || _testMode)
            {
                return;
            }
            try
            {
                var license = await context.GetAppLicenseAsync();
                var kind = !license.IsActive ? LicenseKind.Expired
                    : license.IsTrial ? LicenseKind.Trial
                    : LicenseKind.Full;
                Set(kind, kind == LicenseKind.Trial ? license.TrialTimeRemaining : TimeSpan.Zero);
            }
            catch (Exception)
            {
                // Keep what we had; the next check tries again.
            }
        }

        /// <summary>Shows the Store's purchase dialog for Philter Paste.</summary>
        public async Task<PurchaseOutcome> PurchaseAsync()
        {
#if DEBUG
            if (_testMode)
            {
                Set(LicenseKind.Full, TimeSpan.Zero);
                return PurchaseOutcome.Bought;
            }
#endif
            if (Context is not { } context)
            {
                return PurchaseOutcome.StoreError;
            }
            try
            {
                var result = await context.RequestPurchaseAsync(StoreId);
                switch (result.Status)
                {
                    case StorePurchaseStatus.Succeeded:
                    case StorePurchaseStatus.AlreadyPurchased:
                        await RefreshAsync();
                        return PurchaseOutcome.Bought;
                    case StorePurchaseStatus.NotPurchased:
                        return PurchaseOutcome.Cancelled;
                    case StorePurchaseStatus.NetworkError:
                        return PurchaseOutcome.NetworkError;
                    default:
                        return PurchaseOutcome.StoreError;
                }
            }
            catch (Exception)
            {
                return PurchaseOutcome.StoreError;
            }
        }

        /// <summary>What a failed purchase means for the user, or null if there's nothing to say.</summary>
        public static string? Describe(PurchaseOutcome outcome) => outcome switch
        {
            PurchaseOutcome.NetworkError => "Couldn't reach the Microsoft Store. Check your internet connection and try again.",
            PurchaseOutcome.StoreError => "The Microsoft Store couldn't complete the purchase. Try again, or buy Philter Paste in the Microsoft Store app.",
            _ => null,
        };

        /// <summary>"12 days left", "1 day left" or "Less than a day left".</summary>
        public static string DescribeRemaining(TimeSpan remaining)
        {
            var days = (int)Math.Ceiling(remaining.TotalDays);
            return remaining.TotalHours < 24 ? "Less than a day left"
                : days == 1 ? "1 day left"
                : $"{days} days left";
        }

        private StoreContext? Context
        {
            get
            {
                if (_context is null && IsStoreInstall)
                {
                    try
                    {
                        _context = StoreContext.GetDefault();
                        _context.OfflineLicensesChanged += (_, _) => _dispatcher.TryEnqueue(async () => await RefreshAsync());
                    }
                    catch (Exception)
                    {
                        // No Store on this machine; the license stays as it is.
                    }
                }
                return _context;
            }
        }

        private void Set(LicenseKind kind, TimeSpan remaining)
        {
            // Changed fires when the day count shown would change, not every minute.
            var changed = kind != Kind
                || (kind == LicenseKind.Trial && DescribeRemaining(remaining) != DescribeRemaining(TrialRemaining));
            Kind = kind;
            TrialRemaining = remaining;
            if (changed)
            {
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }

#if DEBUG
        private bool _testMode;
#else
        private const bool _testMode = false;
#endif

#if DEBUG
        /// <summary>
        /// Debug builds only, to try the trial screens without the Store: set PHILTERPASTE_TEST_LICENSE to
        /// "trial:5" (days left), "expired" or "full" before starting. Buying in this mode just succeeds.
        /// </summary>
        private void ApplyTestLicense()
        {
            var value = Environment.GetEnvironmentVariable("PHILTERPASTE_TEST_LICENSE")?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(value))
            {
                return;
            }
            _testMode = true;
            if (value == "expired")
            {
                Kind = LicenseKind.Expired;
            }
            else if (value == "full")
            {
                Kind = LicenseKind.Full;
            }
            else if (value.StartsWith("trial:") && double.TryParse(value[6..], out var days))
            {
                Kind = LicenseKind.Trial;
                TrialRemaining = TimeSpan.FromDays(days);
            }
            else
            {
                _testMode = false;
            }
        }
#endif
    }
}
