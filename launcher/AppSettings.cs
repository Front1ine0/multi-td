using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace MultiTDLauncher
{
    /// <summary>Launcher genelindeki sabitler ve dosya yollari.</summary>
    public static class AppSettings
    {
        public const string GameName = "Multi TD";
        public const string GitHubRepo = "Front1ine0/multi-td";
        public const string LauncherExeName = "MultiTDLauncher.exe";

        public static readonly string DefaultManifestUrl =
            "https://github.com/" + GitHubRepo + "/releases/latest/download/latest.json";
        public static readonly string SiteUrl = "https://front1ine0.github.io/multi-td/";

        public static string ManifestUrl { get; private set; } = DefaultManifestUrl;
        public static string InstallRoot { get; private set; } =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MultiTD");
        public static bool SelfInstall { get; private set; } = true;

        private static string _gameDir;

        /// <summary>Varsayilan oyun klasoru (kullanici baska bir yer secmezse).</summary>
        public static string DefaultGameDir => Path.Combine(InstallRoot, "game");

        /// <summary>Oyunun kurulu oldugu (ya da kurulacagi) klasor. Kullanici secimi settings.json'da saklanir.</summary>
        public static string GameDir => _gameDir ?? DefaultGameDir;

        public static string UserSettingsFile => Path.Combine(InstallRoot, "settings.json");
        public static string InstalledFile => Path.Combine(InstallRoot, "installed.json");
        public static string DownloadDir => Path.Combine(InstallRoot, "download");
        public static string LogFile => Path.Combine(InstallRoot, "launcher.log");
        public static string InstalledLauncherPath => Path.Combine(InstallRoot, LauncherExeName);

        public static string CurrentExePath => Process.GetCurrentProcess().MainModule.FileName;

        public static Version CurrentLauncherVersion => Assembly.GetExecutingAssembly().GetName().Version;

        /// <summary>Launcher .exe'nin yaninda launcher.json varsa ayarlari ondan okur.</summary>
        public static void Load()
        {
            try
            {
                var cfgPath = Path.Combine(Path.GetDirectoryName(CurrentExePath), "launcher.json");
                if (File.Exists(cfgPath))
                {
                    var cfg = Json.Parse<LauncherConfig>(File.ReadAllText(cfgPath));
                    if (!string.IsNullOrWhiteSpace(cfg.ManifestUrl)) ManifestUrl = cfg.ManifestUrl;
                    if (!string.IsNullOrWhiteSpace(cfg.InstallDir)) InstallRoot = Environment.ExpandEnvironmentVariables(cfg.InstallDir);
                    if (cfg.SelfInstall.HasValue) SelfInstall = cfg.SelfInstall.Value;
                }
            }
            catch (Exception ex)
            {
                Log.Write("launcher.json okunamadi: " + ex.Message);
            }

            LoadUserSettings();
        }

        private static void LoadUserSettings()
        {
            try
            {
                if (!File.Exists(UserSettingsFile)) return;
                var s = Json.Parse<UserSettings>(File.ReadAllText(UserSettingsFile));
                if (!string.IsNullOrWhiteSpace(s?.GameDir) && Path.IsPathRooted(s.GameDir))
                    _gameDir = Path.GetFullPath(s.GameDir);
            }
            catch (Exception ex)
            {
                Log.Write("settings.json okunamadi: " + ex.Message);
            }
        }

        /// <summary>Oyun klasorunu degistirir ve settings.json'a kaydeder.</summary>
        public static void SetGameDir(string dir)
        {
            var full = Path.GetFullPath(dir);
            _gameDir = string.Equals(full, Path.GetFullPath(DefaultGameDir), StringComparison.OrdinalIgnoreCase) ? null : full;
            Directory.CreateDirectory(InstallRoot);
            File.WriteAllText(UserSettingsFile, Json.Write(new UserSettings { GameDir = _gameDir }));
        }
    }

    public static class Log
    {
        private static readonly object Gate = new object();

        public static void Write(string message)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(AppSettings.InstallRoot);
                    var fi = new FileInfo(AppSettings.LogFile);
                    if (fi.Exists && fi.Length > 1024 * 1024) fi.Delete();
                    File.AppendAllText(AppSettings.LogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine);
                }
            }
            catch { /* log yazilamazsa sessizce gec */ }
        }
    }
}
