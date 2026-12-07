using PhilterPaste.Core;
using static PhilterPaste.Interop.NativeMethods;

namespace PhilterPaste.Interop
{
    /// <summary>One system-wide hotkey, registered to the main window.</summary>
    internal sealed class GlobalHotkey : IDisposable
    {
        private const int HotkeyId = 0x5050;

        private readonly WindowMessageHook _hook;
        private bool _registered;

        public GlobalHotkey(WindowMessageHook hook)
        {
            _hook = hook;
            _hook.Message += OnMessage;
        }

        /// <summary>Raised on the UI thread when the hotkey is pressed.</summary>
        public event EventHandler? Pressed;

        /// <summary>The registered hotkey, or null.</summary>
        public Hotkey? Current { get; private set; }

        /// <summary>
        /// Registers <paramref name="hotkey"/> in place of the current one; null registers none.
        /// Returns false if Windows refused it, usually because another app already uses it.
        /// </summary>
        public bool Register(Hotkey? hotkey)
        {
            Unregister();
            if (hotkey is null || !hotkey.IsValid)
            {
                return hotkey is null;
            }

            _registered = RegisterHotKey(_hook.Handle, HotkeyId, (uint)hotkey.Modifiers | MOD_NOREPEAT, (uint)hotkey.VirtualKey);
            Current = _registered ? hotkey : null;
            return _registered;
        }

        public void Unregister()
        {
            if (_registered)
            {
                UnregisterHotKey(_hook.Handle, HotkeyId);
                _registered = false;
            }
            Current = null;
        }

        private bool OnMessage(uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg != WM_HOTKEY || wParam.ToInt32() != HotkeyId)
            {
                return false;
            }
            Pressed?.Invoke(this, EventArgs.Empty);
            return true;
        }

        public void Dispose()
        {
            Unregister();
            _hook.Message -= OnMessage;
        }
    }
}
