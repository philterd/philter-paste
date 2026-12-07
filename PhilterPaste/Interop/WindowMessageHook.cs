using static PhilterPaste.Interop.NativeMethods;

namespace PhilterPaste.Interop
{
    /// <summary>
    /// Sees the messages sent to a window (here the main window, which lives on while hidden in the tray),
    /// so the hotkey and tray icon can post to it.
    /// </summary>
    internal sealed class WindowMessageHook : IDisposable
    {
        private static readonly UIntPtr SubclassId = new(0x5048_5054); // "PHPT"

        private readonly IntPtr _hwnd;
        private readonly SubclassProc _proc; // Kept in a field so the GC doesn't collect the callback.
        private bool _disposed;

        public WindowMessageHook(IntPtr hwnd)
        {
            _hwnd = hwnd;
            _proc = WndProc;
            SetWindowSubclass(_hwnd, _proc, SubclassId, UIntPtr.Zero);
        }

        public IntPtr Handle => _hwnd;

        /// <summary>A handler returns true if it handled the message, which then goes no further.</summary>
        public delegate bool MessageHandler(uint msg, IntPtr wParam, IntPtr lParam);

        public event MessageHandler? Message;

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, UIntPtr idSubclass, UIntPtr refData)
        {
            var handlers = Message;
            if (handlers is not null)
            {
                foreach (MessageHandler handler in handlers.GetInvocationList())
                {
                    if (handler(msg, wParam, lParam))
                    {
                        return IntPtr.Zero;
                    }
                }
            }
            return DefSubclassProc(hWnd, msg, wParam, lParam);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            RemoveWindowSubclass(_hwnd, _proc, SubclassId);
        }
    }
}
