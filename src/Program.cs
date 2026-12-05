using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;

namespace AgyPet
{
    static class Program
    {
        static Mutex singleInstance;

        [STAThread]
        static void Main(string[] args)
        {
            if (args != null && args.Length >= 2 && args[0] == "--update")
            {
                Updater.RunSelfUpdate(args[1]);
                return;
            }

            bool created;
            singleInstance = new Mutex(true, "Local\\AgyPet.SingleInstance", out created);
            if (!created) return;

            var settings = PetSettings.Load();
            try { settings.SyncStartupIfEnabled(Process.GetCurrentProcess().MainModule.FileName); } catch { }
            var monitor = new ActivityMonitor();
            monitor.Start();

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var updater = new Updater(settings);
            var window = new PetWindow(settings, monitor, updater);
            var tray = new TrayMenu(window, settings, updater);

            updater.Start();

            app.Exit += (s, e) =>
            {
                updater.Dispose();
                tray.Dispose();
                ReleaseSingleInstance();
            };

            window.Show();
            app.Run();
        }

        public static void ReleaseSingleInstance()
        {
            if (singleInstance != null)
            {
                try { singleInstance.ReleaseMutex(); } catch { }
                try { singleInstance.Dispose(); } catch { }
                singleInstance = null;
            }
        }

        public static void RestartApplication()
        {
            try
            {
                string exe = Process.GetCurrentProcess().MainModule != null ? Process.GetCurrentProcess().MainModule.FileName : "";
                ReleaseSingleInstance();
                if (!string.IsNullOrEmpty(exe))
                    Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
            }
            catch { }
            try
            {
                if (Application.Current != null) Application.Current.Shutdown();
            }
            catch { }
        }
    }
}
