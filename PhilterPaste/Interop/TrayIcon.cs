using System.Runtime.InteropServices;
using static PhilterPaste.Interop.NativeMethods;

namespace PhilterPaste.Interop
{
    /// <summary>An item in the tray icon's menu.</summary>
    internal sealed record TrayMenuItem(string Text, Action? Invoke = null)
    {
        public static TrayMenuItem Separator { get; } = new("-");

        /// <summary>Text after a tab is drawn right-aligned, as for a shortcut.</summary>
        public string? Shortcut { get; init; }

        public bool IsChecked { get; init; }

        public bool IsEnabled { get; init; } = true;

        public bool IsDefault { get; init; }

        public IReadOnlyList<TrayMenuItem>? Children { get; init; }
    }

    /// <summary>
    /// The notification-area (tray) icon. Clicking it raises <see cref="Selected"/>; right-clicking shows
    /// the menu <see cref="BuildMenu"/> returns. It comes back if Explorer restarts.
    /// </summary>
    internal sealed class TrayIcon : IDisposable
    {
        private const int IconId = 1;
        private const int CallbackMessage = WM_APP + 1;

        private static readonly uint TaskbarCreatedMessage = RegisterWindowMessageW("TaskbarCreated");

        private readonly WindowMessageHook _hook;
        private readonly string _iconPath;
        private IntPtr _icon;
        private string _tooltip;
        private bool _added;

        public TrayIcon(WindowMessageHook hook, string iconPath, string tooltip)
        {
            _hook = hook;
            _iconPath = iconPath;
            _tooltip = tooltip;
            _hook.Message += OnMessage;
            Add();
        }

        /// <summary>Raised when the icon is clicked or chosen with the keyboard.</summary>
        public event EventHandler? Selected;

        /// <summary>Builds the menu each time it opens, so it shows the current state.</summary>
        public Func<IReadOnlyList<TrayMenuItem>>? BuildMenu { get; set; }

        public string Tooltip
        {
            get => _tooltip;
            set
            {
                _tooltip = value;
                if (_added)
                {
                    var data = NewData();
                    data.uFlags = NIF_TIP | NIF_SHOWTIP;
                    Shell_NotifyIconW(NIM_MODIFY, ref data);
                }
            }
        }

        private void Add()
        {
            if (_icon == IntPtr.Zero)
            {
                var dpi = GetDpiForWindow(_hook.Handle);
                _icon = LoadImageW(IntPtr.Zero, _iconPath, IMAGE_ICON,
                    GetSystemMetricsForDpi(SM_CXSMICON, dpi), GetSystemMetricsForDpi(SM_CYSMICON, dpi), LR_LOADFROMFILE);
            }

            var data = NewData();
            data.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_SHOWTIP;
            data.uCallbackMessage = CallbackMessage;
            data.hIcon = _icon;
            _added = Shell_NotifyIconW(NIM_ADD, ref data);
            if (_added)
            {
                data.uVersion = NOTIFYICON_VERSION_4;
                Shell_NotifyIconW(NIM_SETVERSION, ref data);
            }
        }

        private NOTIFYICONDATAW NewData() => new()
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATAW>(),
            hWnd = _hook.Handle,
            uID = IconId,
            szTip = _tooltip.Length > 127 ? _tooltip[..127] : _tooltip,
            szInfo = string.Empty,
            szInfoTitle = string.Empty,
        };

        private bool OnMessage(uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == TaskbarCreatedMessage && TaskbarCreatedMessage != 0)
            {
                // Explorer restarted and forgot our icon.
                _added = false;
                Add();
                return false;
            }

            if (msg != CallbackMessage)
            {
                return false;
            }

            // With NOTIFYICON_VERSION_4 the event is in the low word of lParam.
            switch (lParam.ToInt32() & 0xFFFF)
            {
                case NIN_SELECT:
                case NIN_KEYSELECT:
                    Selected?.Invoke(this, EventArgs.Empty);
                    break;
                case WM_CONTEXTMENU:
                    ShowMenu();
                    break;
            }
            return true;
        }

        private void ShowMenu()
        {
            var items = BuildMenu?.Invoke();
            if (items is null || items.Count == 0)
            {
                return;
            }

            var actions = new List<Action?>();
            var menu = CreateMenu(items, actions);
            try
            {
                GetCursorPos(out var point);
                // Without this the menu doesn't close when the user clicks elsewhere.
                SetForegroundWindow(_hook.Handle);
                var chosen = TrackPopupMenuEx(menu, TPM_RIGHTBUTTON | TPM_BOTTOMALIGN | TPM_RETURNCMD, point.X, point.Y, _hook.Handle, IntPtr.Zero);
                PostMessageW(_hook.Handle, WM_NULL, IntPtr.Zero, IntPtr.Zero);
                if (chosen > 0 && chosen <= actions.Count)
                {
                    actions[chosen - 1]?.Invoke();
                }
            }
            finally
            {
                DestroyMenu(menu); // Destroys the submenus too.
            }
        }

        private static IntPtr CreateMenu(IReadOnlyList<TrayMenuItem> items, List<Action?> actions)
        {
            var menu = CreatePopupMenu();
            foreach (var item in items)
            {
                if (ReferenceEquals(item, TrayMenuItem.Separator))
                {
                    AppendMenuW(menu, MF_SEPARATOR, UIntPtr.Zero, null);
                    continue;
                }

                var text = item.Shortcut is null ? item.Text : $"{item.Text}\t{item.Shortcut}";
                var flags = MF_STRING | (item.IsEnabled ? 0 : MF_GRAYED) | (item.IsChecked ? MF_CHECKED | MFT_RADIOCHECK : 0);
                if (item.Children is { Count: > 0 } children)
                {
                    var submenu = CreateMenu(children, actions);
                    AppendMenuW(menu, flags | MF_POPUP, (UIntPtr)(ulong)submenu, text);
                    continue;
                }

                actions.Add(item.Invoke);
                var id = (uint)actions.Count; // 1-based: 0 means nothing was chosen.
                AppendMenuW(menu, flags, (UIntPtr)id, text);
                if (item.IsDefault)
                {
                    SetMenuDefaultItem(menu, id, 0);
                }
            }
            return menu;
        }

        public void Dispose()
        {
            _hook.Message -= OnMessage;
            if (_added)
            {
                var data = NewData();
                Shell_NotifyIconW(NIM_DELETE, ref data);
                _added = false;
            }
            if (_icon != IntPtr.Zero)
            {
                DestroyIcon(_icon);
                _icon = IntPtr.Zero;
            }
        }
    }
}
