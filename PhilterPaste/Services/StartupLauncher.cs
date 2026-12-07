using Microsoft.Win32;
using Microsoft.Windows.AppLifecycle;
using PhilterPaste.Interop;
using StartupTask = Windows.ApplicationModel.StartupTask;
using StartupTaskState = Windows.ApplicationModel.StartupTaskState;

namespace PhilterPaste.Services
{
    /// <summary>Whether Philter Paste starts when the user signs in to Windows.</summary>
    internal enum StartupState
    {
        Off,
        On,

        /// <summary>The user turned it off in Windows Settings; only they can turn it back on there.</summary>
        OffByUser,

        /// <summary>An administrator's policy turned it off.</summary>
        OffByPolicy,

        /// <summary>An administrator's policy turned it on.</summary>
        OnByPolicy,

        /// <summary>Windows couldn't say, or refused the change.</summary>
        Unavailable,
    }

    /// <summary>
    /// Starts Philter Paste at sign-in, in the notification area. Installed as a package it uses the
    /// manifest's startup task (which the user also sees in Windows Settings > Apps > Startup); run as a
    /// plain exe it uses the per-user Run key.
    /// </summary>
    internal static class StartupLauncher
    {
        /// <summary>Must match the TaskId in Package.appxmanifest.</summary>
        private const string TaskId = "PhilterPasteStartup";

        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "PhilterPaste";

        /// <summary>
        /// Command-line argument for a start without the window: at sign-in when not packaged, and when
        /// Windows restarts the app after an update (see <see cref="RegisterRestartAfterUpdate"/>).
        /// </summary>
        private const string BackgroundArgument = "--background";

        /// <summary>
        /// Asks Windows to start Philter Paste again, in the tray, when an update (from the Store, App
        /// Installer or IT) closes it. It lives in the tray, so without this an update would leave the
        /// user without the hotkey until they noticed. Not after a crash or hang, so a broken build
        /// can't loop, and not after a reboot, which start at sign-in already covers.
        /// </summary>
        public static void RegisterRestartAfterUpdate() =>
            // Windows only honors it once the process has run for 60 seconds; failure just means no restart.
            _ = NativeMethods.RegisterApplicationRestart(BackgroundArgument,
                NativeMethods.RESTART_NO_CRASH | NativeMethods.RESTART_NO_HANG | NativeMethods.RESTART_NO_REBOOT);

        /// <summary>True if Windows started this process at sign-in or after an update, so it should stay in the tray.</summary>
        public static bool LaunchedAtSignIn()
        {
            try
            {
                if (AppInstance.GetCurrent().GetActivatedEventArgs().Kind == ExtendedActivationKind.StartupTask)
                {
                    return true;
                }
            }
            catch (Exception)
            {
                // Fall back to the command line.
            }
            return Environment.GetCommandLineArgs().Skip(1).Any(a => string.Equals(a, BackgroundArgument, StringComparison.OrdinalIgnoreCase));
        }

        public static async Task<StartupState> GetStateAsync()
        {
            try
            {
                if (PackageInfo.IsPackaged)
                {
                    return Map((await StartupTask.GetAsync(TaskId)).State);
                }

                using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
                return key?.GetValue(RunValueName) is string ? StartupState.On : StartupState.Off;
            }
            catch (Exception)
            {
                return StartupState.Unavailable;
            }
        }

        /// <summary>Turns starting at sign-in on or off, and returns the state Windows reports afterwards.</summary>
        public static async Task<StartupState> SetEnabledAsync(bool enabled)
        {
            try
            {
                if (PackageInfo.IsPackaged)
                {
                    var task = await StartupTask.GetAsync(TaskId);
                    if (enabled)
                    {
                        return Map(await task.RequestEnableAsync());
                    }
                    task.Disable();
                    return Map(task.State);
                }

                using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
                if (enabled)
                {
                    key.SetValue(RunValueName, $"\"{Environment.ProcessPath}\" {BackgroundArgument}");
                }
                else
                {
                    key.DeleteValue(RunValueName, throwOnMissingValue: false);
                }
                return enabled ? StartupState.On : StartupState.Off;
            }
            catch (Exception)
            {
                return StartupState.Unavailable;
            }
        }

        /// <summary>
        /// Run as a plain exe, points an existing Run entry at this exe, so a moved or updated copy still starts.
        /// </summary>
        public static void RefreshRunEntry()
        {
            if (PackageInfo.IsPackaged)
            {
                return;
            }
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
                var expected = $"\"{Environment.ProcessPath}\" {BackgroundArgument}";
                if (key?.GetValue(RunValueName) is string current && current != expected)
                {
                    key.SetValue(RunValueName, expected);
                }
            }
            catch (Exception)
            {
                // Not worth failing startup over.
            }
        }

        private static StartupState Map(StartupTaskState state) => state switch
        {
            StartupTaskState.Enabled => StartupState.On,
            StartupTaskState.Disabled => StartupState.Off,
            StartupTaskState.DisabledByUser => StartupState.OffByUser,
            StartupTaskState.DisabledByPolicy => StartupState.OffByPolicy,
            StartupTaskState.EnabledByPolicy => StartupState.OnByPolicy,
            _ => StartupState.Unavailable,
        };
    }
}
