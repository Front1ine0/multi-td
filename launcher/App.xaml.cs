using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;

namespace MultiTDLauncher
{
    public partial class App : Application
    {
        private Mutex _singleInstance;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            AppSettings.Load();

            // Kendini yeniden baslatan onceki surecin kapanmasini bekle
            WaitForPreviousProcess(e.Args);

            _singleInstance = new Mutex(true, "MultiTDLauncher_SingleInstance", out var isFirst);
            if (!isFirst)
            {
                Shutdown();
                return;
            }

            Updater.CleanupOldLauncher();

            try
            {
                var installed = Updater.SelfInstallIfNeeded();
                if (installed != null)
                {
                    Restart(installed);
                    return;
                }
            }
            catch (Exception ex)
            {
                // Kurulum yapilamazsa bulundugu yerden calismaya devam et
                Log.Write("Kendini kurma basarisiz: " + ex);
            }

            var window = new MainWindow();
            MainWindow = window;
            window.Show();
        }

        /// <summary>Verilen exe'yi baslatir ve bu sureci kapatir.</summary>
        public void Restart(string exePath)
        {
            ReleaseMutex();
            Process.Start(new ProcessStartInfo(exePath, "--wait-pid " + Process.GetCurrentProcess().Id)
            {
                UseShellExecute = false,
                WorkingDirectory = System.IO.Path.GetDirectoryName(exePath)
            });
            Shutdown();
        }

        private void ReleaseMutex()
        {
            try { _singleInstance?.ReleaseMutex(); } catch { }
            _singleInstance?.Dispose();
            _singleInstance = null;
        }

        protected override void OnExit(ExitEventArgs e)
        {
            ReleaseMutex();
            base.OnExit(e);
        }

        private static void WaitForPreviousProcess(string[] args)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] != "--wait-pid" || !int.TryParse(args[i + 1], out var pid)) continue;
                try
                {
                    using (var p = Process.GetProcessById(pid)) p.WaitForExit(10000);
                }
                catch { /* zaten kapanmis */ }
            }
        }
    }
}
