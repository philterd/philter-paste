using static PhilterPaste.Interop.NativeMethods;

namespace PhilterPaste.Interop
{
    /// <summary>
    /// Keeps to one running Philter Paste per Windows session across every way it can be installed: the
    /// Store package, the download package (another publisher, so Windows sees another app) and the zip.
    /// Program's AppInstance check only covers launches of the same package; this covers the rest. Two
    /// copies would fight over the hotkey and show two tray icons.
    /// </summary>
    internal static class OtherCopy
    {
        // "Local\" makes it per session, so on a shared Citrix or Remote Desktop server each user runs their
        // own copy. The user's SID keeps users apart within a session too ("Run as different user"):
        // without it, a second user would find a mutex they may not open.
        private static readonly string MutexName =
            $@"Local\Philterd.PhilterPaste.Running.{System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value}";

        /// <summary>Posted to the running copy's window, which then shows itself.</summary>
        public static readonly uint ShowWindowMessage = RegisterWindowMessageW("Philterd.PhilterPaste.ShowWindow");

        // Held for the life of the process; Windows releases it when the process ends.
        private static Mutex? _mutex;

        /// <summary>
        /// True if another copy of Philter Paste is already running in this session, so this one should
        /// exit. With <paramref name="showIt"/>, the running copy is asked to show its window, as if
        /// the user had opened it; a background start (sign-in, after an update) leaves it alone.
        /// </summary>
        public static bool IsRunning(bool showIt)
        {
            bool createdNew;
            try
            {
                _mutex = new Mutex(initiallyOwned: false, MutexName, out createdNew);
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException or WaitHandleCannotBeOpenedException)
            {
                // Can't tell. Run rather than refuse to start: at worst the hotkey is taken, which Settings reports.
                return false;
            }
            if (createdNew)
            {
                return false;
            }

            if (showIt)
            {
                // Let the running copy come to the front, then ask it to show itself.
                AllowSetForegroundWindow(ASFW_ANY);
                PostMessageW(HWND_BROADCAST, ShowWindowMessage, IntPtr.Zero, IntPtr.Zero);
            }
            _mutex.Dispose();
            _mutex = null;
            return true;
        }
    }
}
