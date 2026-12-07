using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using PhilterPaste.Interop;
using PhilterPaste.Services;

namespace PhilterPaste
{
    /// <summary>
    /// The entry point. Philter Paste runs once per user: it owns a system-wide hotkey and a tray icon, so a
    /// second launch hands over to the running copy (which shows its window) and exits.
    /// </summary>
    public static class Program
    {
        private const string InstanceKey = "PhilterPaste.Main";

        [STAThread]
        private static int Main(string[] args)
        {
            WinRT.ComWrappersSupport.InitializeComWrappers();

            // The same package already running: it gets this launch's arguments and shows its window.
            // Otherwise, a copy installed another way (Store, download or zip) may be running.
            if (RedirectToRunningInstance() || OtherCopy.IsRunning(showIt: !StartupLauncher.LaunchedAtSignIn()))
            {
                return 0;
            }

            Application.Start(p =>
            {
                var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
                SynchronizationContext.SetSynchronizationContext(context);
                _ = new App();
            });
            return 0;
        }

        /// <summary>True if another copy is running and has been told to show itself.</summary>
        private static bool RedirectToRunningInstance()
        {
            var main = AppInstance.FindOrRegisterForKey(InstanceKey);
            if (main.IsCurrent)
            {
                return false;
            }

            // Redirect off this STA thread, and wait for it without blocking COM calls into this thread.
            var activation = AppInstance.GetCurrent().GetActivatedEventArgs();
            using var done = new ManualResetEvent(false);
            _ = Task.Run(async () =>
            {
                try
                {
                    await main.RedirectActivationToAsync(activation);
                }
                finally
                {
                    done.Set();
                }
            });
            done.WaitOne(TimeSpan.FromSeconds(10));
            return true;
        }
    }
}
