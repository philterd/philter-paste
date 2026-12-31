using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace PhilterPaste.Services
{
    /// <summary>Windows notifications: what the hotkey did, and a way back to review it.</summary>
    internal sealed class Notifier : IDisposable
    {
        private const string ActionKey = "action";
        private const string IdKey = "id";
        public const string ReviewAction = "review";
        public const string RemoveFromHistoryAction = "removeFromHistory";
        public const string OpenAction = "open";
        public const string UpdateAction = "update";

        // One notification at a time for the hotkey: each replaces the last.
        private const string HotkeyTag = "hotkey";

        private bool _registered;

        /// <summary>
        /// Raised, on a background thread, when the user picks a notification or one of its buttons: the action,
        /// and the id of the redaction it is about (or null).
        /// </summary>
        public event EventHandler<(string Action, string? Id)>? Invoked;

        public void Register()
        {
            try
            {
                var manager = AppNotificationManager.Default;
                manager.NotificationInvoked += OnInvoked;
                if (PackageInfo.IsPackaged)
                {
                    manager.Register();
                }
                else
                {
                    // An app that isn't installed as a package names itself and its icon.
                    var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "Square44x44Logo.scale-200.png");
                    manager.Register("Philter Paste", new Uri(icon));
                }
                _registered = true;
            }
            catch (Exception)
            {
                // Notifications are a convenience: without them the hotkey still redacts.
                _registered = false;
            }
        }

        /// <summary>Says the clipboard was redacted. <paramref name="id"/> names the redaction for the buttons.</summary>
        public void ShowRedacted(ClipboardRedactionOutcome outcome, string id)
        {
            var result = outcome.Result!;
            var count = result.Redactions.Count;
            var builder = new AppNotificationBuilder()
                .AddArgument(ActionKey, ReviewAction)
                .AddArgument(IdKey, id)
                .AddText($"Clipboard redacted: {count} {(count == 1 ? "redaction" : "redactions")}")
                // The hotkey skips the review step, so say here that names may have been missed.
                .AddText($"{Capitalize(result.Summary)}. "
                    + (App.Current.DetectingNames ? "Name detection is best-effort: check names before you paste." : "Paste when ready."));
            if (outcome.OriginalInHistory)
            {
                builder.AddText("The original is still in clipboard history.");
            }
            builder.AddButton(new AppNotificationButton("Review").AddArgument(ActionKey, ReviewAction).AddArgument(IdKey, id));
            if (outcome.OriginalInHistory)
            {
                builder.AddButton(new AppNotificationButton("Remove from history")
                    .AddArgument(ActionKey, RemoveFromHistoryAction)
                    .AddArgument(IdKey, id));
            }
            Show(builder, HotkeyTag);
        }

        /// <summary>A plain message; selecting it opens the main window. A hotkey message replaces the last one.</summary>
        public void ShowMessage(string title, string body, bool aboutHotkey = false)
        {
            Show(new AppNotificationBuilder()
                .AddArgument(ActionKey, OpenAction)
                .AddText(title)
                .AddText(body), aboutHotkey ? HotkeyTag : null);
        }

        /// <summary>A newer version is out; selecting it opens Philter Paste's download page on philterd.ai.</summary>
        public void ShowUpdateAvailable(string version)
        {
            Show(new AppNotificationBuilder()
                .AddArgument(ActionKey, UpdateAction)
                .AddText($"Philter Paste {version} is available")
                .AddText("Select to download it from philterd.ai."));
        }

        private void Show(AppNotificationBuilder builder, string? tag = null)
        {
            if (!_registered)
            {
                return;
            }
            try
            {
                if (tag is not null)
                {
                    builder.SetTag(tag);
                }
                var notification = builder.BuildNotification();
                notification.ExpiresOnReboot = true;
                AppNotificationManager.Default.Show(notification);
            }
            catch (Exception)
            {
                // A notification that can't be shown isn't worth failing the redaction for.
            }
        }

        private void OnInvoked(AppNotificationManager sender, AppNotificationActivatedEventArgs args)
        {
            var action = args.Arguments.TryGetValue(ActionKey, out var value) ? value : OpenAction;
            Invoked?.Invoke(this, (action, args.Arguments.TryGetValue(IdKey, out var id) ? id : null));
        }

        private static string Capitalize(string text) =>
            text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

        public void Dispose()
        {
            if (_registered)
            {
                AppNotificationManager.Default.NotificationInvoked -= OnInvoked;
                try
                {
                    AppNotificationManager.Default.Unregister();
                }
                catch (Exception)
                {
                    // Nothing to do on the way out.
                }
                _registered = false;
            }
        }
    }

    internal static class PackageInfo
    {
        /// <summary>True when the app runs installed as an MSIX package (with package identity).</summary>
        public static bool IsPackaged { get; } = GetIsPackaged();

        private static bool GetIsPackaged()
        {
            try
            {
                return Windows.ApplicationModel.Package.Current is not null;
            }
            catch (Exception)
            {
                // No package identity: running as a plain exe.
                return false;
            }
        }
    }
}
