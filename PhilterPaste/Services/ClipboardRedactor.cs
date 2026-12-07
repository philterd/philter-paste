using PhilterPaste.Core;
using Windows.ApplicationModel.DataTransfer;

namespace PhilterPaste.Services
{
    /// <summary>What happened when the hotkey redacted the clipboard.</summary>
    internal enum ClipboardRedactionStatus
    {
        /// <summary>The clipboard now holds the redacted text.</summary>
        Redacted,

        /// <summary>The clipboard holds text with nothing to redact; it was left as it was.</summary>
        NothingFound,

        /// <summary>The clipboard holds no text.</summary>
        NoText,

        /// <summary>The clipboard could not be read or written, e.g. another app had it open.</summary>
        Failed,
    }

    internal sealed record ClipboardRedactionOutcome(ClipboardRedactionStatus Status, RedactionResult? Result = null, string? Error = null)
    {
        /// <summary>True if Windows clipboard history is on, so it still holds the original text.</summary>
        public bool OriginalInHistory { get; init; }
    }

    /// <summary>What happened when the original was removed from clipboard history.</summary>
    internal enum HistoryRemovalStatus
    {
        /// <summary>One or more copies of the original were removed.</summary>
        Removed,

        /// <summary>History no longer holds the original (e.g. the user cleared it).</summary>
        NotFound,

        /// <summary>Windows clipboard history is off.</summary>
        HistoryDisabled,

        /// <summary>Windows refused access, e.g. because the app wasn't in the foreground.</summary>
        AccessDenied,

        Failed,
    }

    /// <summary>Replaces the text on the clipboard with its redacted version.</summary>
    internal static class ClipboardRedactor
    {
        /// <summary>Must be called on the UI thread: the clipboard is only available there.</summary>
        public static async Task<ClipboardRedactionOutcome> RedactClipboardAsync(App app)
        {
            string text;
            try
            {
                var content = Clipboard.GetContent();
                if (!content.Contains(StandardDataFormats.Text))
                {
                    return new(ClipboardRedactionStatus.NoText);
                }
                text = TextUtil.NormalizeLineEndings(await content.GetTextAsync());
            }
            catch (Exception ex)
            {
                return new(ClipboardRedactionStatus.Failed, Error: ex.Message);
            }

            // The text is given back as the result's Input; history holds the clipboard's own text.
            if (string.IsNullOrWhiteSpace(text))
            {
                return new(ClipboardRedactionStatus.NoText);
            }

            var kinds = app.Settings.Kinds.ToArray();
            RedactionResult result;
            try
            {
                result = await Task.Run(() => app.Redactor.Redact(text, kinds, app.Session));
            }
            catch (Exception ex)
            {
                return new(ClipboardRedactionStatus.Failed, Error: ex.Message);
            }

            if (result.Redactions.Count == 0)
            {
                return new(ClipboardRedactionStatus.NothingFound, result);
            }

            try
            {
                Copy(result.Text, app.Settings.KeepRedactedOutOfHistory);
            }
            catch (Exception ex)
            {
                return new(ClipboardRedactionStatus.Failed, Error: ex.Message);
            }

            app.Session.Commit(result);
            return new(ClipboardRedactionStatus.Redacted, result) { OriginalInHistory = IsHistoryEnabled() };
        }

        /// <summary>Puts redacted text on the clipboard, optionally kept out of clipboard history and sync.</summary>
        public static void Copy(string text, bool keepOutOfHistory)
        {
            var package = new DataPackage();
            package.SetText(TextUtil.ToClipboardLineEndings(text));
            Clipboard.SetContentWithOptions(package, new ClipboardContentOptions
            {
                IsAllowedInHistory = !keepOutOfHistory,
                IsRoamable = !keepOutOfHistory,
            });
            Clipboard.Flush(); // Keep it on the clipboard after the app exits.
        }

        /// <summary>
        /// Removes every item in Windows clipboard history whose text is <paramref name="original"/>.
        /// Line endings don't matter. Call on the UI thread.
        /// </summary>
        public static async Task<(HistoryRemovalStatus Status, int Removed)> RemoveFromHistoryAsync(string original)
        {
            try
            {
                var history = await Clipboard.GetHistoryItemsAsync();
                switch (history.Status)
                {
                    case ClipboardHistoryItemsResultStatus.ClipboardHistoryDisabled:
                        return (HistoryRemovalStatus.HistoryDisabled, 0);
                    case ClipboardHistoryItemsResultStatus.AccessDenied:
                        return (HistoryRemovalStatus.AccessDenied, 0);
                }

                var target = TextUtil.NormalizeLineEndings(original);
                var removed = 0;
                foreach (var item in history.Items)
                {
                    if (!item.Content.Contains(StandardDataFormats.Text))
                    {
                        continue;
                    }
                    var text = TextUtil.NormalizeLineEndings(await item.Content.GetTextAsync());
                    if (text == target && Clipboard.DeleteItemFromHistory(item))
                    {
                        removed++;
                    }
                }
                return (removed > 0 ? HistoryRemovalStatus.Removed : HistoryRemovalStatus.NotFound, removed);
            }
            catch (Exception)
            {
                return (HistoryRemovalStatus.Failed, 0);
            }
        }

        private static bool IsHistoryEnabled()
        {
            try
            {
                return Clipboard.IsHistoryEnabled();
            }
            catch
            {
                return false;
            }
        }
    }

    internal static class TextUtil
    {
        /// <summary>The app works with \n line breaks; TextBox gives \r and the clipboard \r\n.</summary>
        public static string NormalizeLineEndings(string text) =>
            text.Replace("\r\n", "\n").Replace('\r', '\n');

        public static string ToClipboardLineEndings(string text) => text.Replace("\n", "\r\n");
    }
}
