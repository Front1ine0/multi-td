using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace MultiTDLauncher
{
    public class ProgressInfo
    {
        public string Stage { get; set; }
        /// <summary>0..1 arasi; negatifse belirsiz ilerleme.</summary>
        public double Fraction { get; set; } = -1;
        public string Detail { get; set; }
    }

    /// <summary>Oyunun ve launcher'in indirilmesi, kurulmasi ve guncellenmesi.</summary>
    public static class Updater
    {
        private static readonly HttpClient Http = CreateClient();

        private static HttpClient CreateClient()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true }) { Timeout = Timeout.InfiniteTimeSpan };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("MultiTDLauncher/" + AppSettings.CurrentLauncherVersion);
            return client;
        }

        // ---------------------------------------------------------------- Durum

        public static InstalledInfo GetInstalled()
        {
            try
            {
                if (!File.Exists(AppSettings.InstalledFile)) return null;
                var info = Json.Parse<InstalledInfo>(File.ReadAllText(AppSettings.InstalledFile));
                if (info == null || string.IsNullOrEmpty(info.Exe)) return null;
                if (!File.Exists(Path.Combine(AppSettings.GameDir, info.Exe))) return null;
                return info;
            }
            catch (Exception ex)
            {
                Log.Write("installed.json okunamadi: " + ex.Message);
                return null;
            }
        }

        public static async Task<Manifest> FetchManifestAsync(CancellationToken ct)
        {
            var url = AppSettings.ManifestUrl;
            url += (url.Contains("?") ? "&" : "?") + "t=" + DateTime.UtcNow.Ticks; // onbellegi atla
            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                cts.CancelAfter(TimeSpan.FromSeconds(20));
                using (var req = new HttpRequestMessage(HttpMethod.Get, url))
                {
                    req.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
                    using (var resp = await Http.SendAsync(req, cts.Token).ConfigureAwait(false))
                    {
                        resp.EnsureSuccessStatusCode();
                        var text = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        var m = Json.Parse<Manifest>(text);
                        if (m?.Game == null || string.IsNullOrEmpty(m.Game.Url))
                            throw new InvalidDataException("latest.json gecersiz.");
                        return m;
                    }
                }
            }
        }

        public static bool IsGameRunning(InstalledInfo installed)
        {
            var exe = installed?.Exe;
            if (string.IsNullOrEmpty(exe)) return false;
            var name = Path.GetFileNameWithoutExtension(exe);
            var fullExe = Path.GetFullPath(Path.Combine(AppSettings.GameDir, exe));
            foreach (var p in Process.GetProcessesByName(name))
            {
                try
                {
                    if (string.Equals(p.MainModule.FileName, fullExe, StringComparison.OrdinalIgnoreCase)) return true;
                }
                catch { return true; } // erisilemiyorsa guvenli tarafta kal
                finally { p.Dispose(); }
            }
            return false;
        }

        // ---------------------------------------------------------------- Oyun kurulumu

        /// <summary>Oyunu indirip <paramref name="targetDir"/> klasorune kurar (varsa eski surumun yerine).</summary>
        public static async Task InstallGameAsync(GameInfo game, string targetDir, IProgress<ProgressInfo> progress, CancellationToken ct)
        {
            targetDir = Path.GetFullPath(targetDir).TrimEnd('\\');
            Directory.CreateDirectory(AppSettings.DownloadDir);
            var zipPath = Path.Combine(AppSettings.DownloadDir, "MultiTD-" + game.Version + ".zip");
            var partPath = zipPath + ".part";
            var newDir = targetDir + ".new";
            var oldDir = targetDir + ".old";

            Log.Write("Oyun kurulumu basladi: " + game.Version + " -> " + targetDir);
            try
            {
                await InstallCoreAsync(game, targetDir, zipPath, partPath, newDir, oldDir, progress, ct).ConfigureAwait(false);
            }
            catch
            {
                // Yarim kalan gecici klasorleri birakma
                TryDeleteDir(newDir);
                TryDelete(partPath);
                throw;
            }

            AppSettings.SetGameDir(targetDir);
            File.WriteAllText(AppSettings.InstalledFile, Json.Write(new InstalledInfo { Version = game.Version, Exe = game.Exe }));
            Log.Write("Oyun kuruldu: " + game.Version);
        }

        private static async Task InstallCoreAsync(GameInfo game, string targetDir, string zipPath, string partPath,
            string newDir, string oldDir, IProgress<ProgressInfo> progress, CancellationToken ct)
        {

            // 1) Indir
            await DownloadFileAsync(game.Url, partPath, game.Size, "İndiriliyor", progress, ct).ConfigureAwait(false);

            // 2) Dogrula
            progress.Report(new ProgressInfo { Stage = "Dosyalar doğrulanıyor…", Fraction = -1 });
            if (!string.IsNullOrEmpty(game.Sha256))
            {
                var hash = await Task.Run(() => Sha256Of(partPath), ct).ConfigureAwait(false);
                if (!string.Equals(hash, game.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    TryDelete(partPath);
                    throw new InvalidDataException("İndirilen dosya bozuk (doğrulama başarısız). Lütfen tekrar dene.");
                }
            }
            if (File.Exists(zipPath)) File.Delete(zipPath);
            File.Move(partPath, zipPath);

            // 3) Cikar
            TryDeleteDir(newDir);
            await Task.Run(() => Extract(zipPath, newDir, progress, ct), ct).ConfigureAwait(false);

            // Zip tek bir ust klasor icerdiyse onu kok kabul et
            var root = newDir;
            if (!File.Exists(Path.Combine(root, game.Exe)))
            {
                var dirs = Directory.GetDirectories(newDir);
                if (dirs.Length == 1 && File.Exists(Path.Combine(dirs[0], game.Exe))) root = dirs[0];
                else throw new InvalidDataException("İndirilen pakette \"" + game.Exe + "\" bulunamadı.");
            }

            // 4) Eski surumle yer degistir
            progress.Report(new ProgressInfo { Stage = "Kurulum tamamlanıyor…", Fraction = -1 });
            ct.ThrowIfCancellationRequested();
            TryDeleteDir(oldDir);
            Directory.CreateDirectory(Path.GetDirectoryName(targetDir));
            if (Directory.Exists(targetDir)) Directory.Move(targetDir, oldDir);
            try
            {
                Directory.Move(root, targetDir);
            }
            catch
            {
                if (Directory.Exists(oldDir) && !Directory.Exists(targetDir)) Directory.Move(oldDir, targetDir);
                throw;
            }
            TryDeleteDir(newDir);
            TryDeleteDir(oldDir);
            TryDelete(zipPath);
        }

        private static void Extract(string zipPath, string destDir, IProgress<ProgressInfo> progress, CancellationToken ct)
        {
            Directory.CreateDirectory(destDir);
            var destFull = Path.GetFullPath(destDir) + Path.DirectorySeparatorChar;
            using (var zip = ZipFile.OpenRead(zipPath))
            {
                var total = zip.Entries.Sum(e => e.Length);
                long done = 0;
                var sw = Stopwatch.StartNew();
                foreach (var entry in zip.Entries)
                {
                    ct.ThrowIfCancellationRequested();
                    var target = Path.GetFullPath(Path.Combine(destDir, entry.FullName));
                    if (!target.StartsWith(destFull, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Zip içinde geçersiz dosya yolu: " + entry.FullName);

                    if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
                    {
                        Directory.CreateDirectory(target);
                        continue;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    entry.ExtractToFile(target, true);
                    done += entry.Length;
                    if (sw.ElapsedMilliseconds > 100)
                    {
                        sw.Restart();
                        progress.Report(new ProgressInfo
                        {
                            Stage = "Dosyalar çıkarılıyor…",
                            Fraction = total > 0 ? (double)done / total : -1,
                            Detail = FormatSize(done) + " / " + FormatSize(total)
                        });
                    }
                }
            }
        }

        // ---------------------------------------------------------------- Launcher kendini guncelleme

        /// <summary>Yeni launcher'i indirir, calisan exe ile yer degistirir. Sonra yeni exe baslatilmalidir.</summary>
        public static async Task<string> UpdateLauncherAsync(LauncherInfo info, IProgress<ProgressInfo> progress, CancellationToken ct)
        {
            var current = AppSettings.CurrentExePath;
            var newPath = current + ".new";
            var oldPath = current + ".old";

            Log.Write("Launcher guncelleniyor: " + info.Version);
            await DownloadFileAsync(info.Url, newPath, 0, "Launcher güncelleniyor", progress, ct).ConfigureAwait(false);

            if (!string.IsNullOrEmpty(info.Sha256) &&
                !string.Equals(Sha256Of(newPath), info.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                TryDelete(newPath);
                throw new InvalidDataException("Launcher güncellemesi doğrulanamadı.");
            }

            TryDelete(oldPath);
            File.Move(current, oldPath);   // calisan exe yeniden adlandirilabilir
            File.Move(newPath, current);
            return current;
        }

        /// <summary>Onceki guncellemeden kalan .old dosyasini temizler.</summary>
        public static void CleanupOldLauncher()
        {
            TryDelete(AppSettings.CurrentExePath + ".old");
            TryDelete(AppSettings.CurrentExePath + ".new");
        }

        // ---------------------------------------------------------------- Ilk kurulum (Steam gibi kendini kurma)

        /// <summary>
        /// Launcher indirildigi yerden (or. Indirilenler) calistiysa kendini AppData'ya kopyalar,
        /// masaustu ve Baslat menusu kisayolu olusturur. Kopyalanan exe'nin yolunu dondurur; gerek yoksa null.
        /// </summary>
        public static string SelfInstallIfNeeded()
        {
            if (!AppSettings.SelfInstall) return null;

            var current = Path.GetFullPath(AppSettings.CurrentExePath);
            var target = Path.GetFullPath(AppSettings.InstalledLauncherPath);
            if (string.Equals(current, target, StringComparison.OrdinalIgnoreCase)) return null;

            Directory.CreateDirectory(AppSettings.InstallRoot);

            var copy = true;
            if (File.Exists(target))
            {
                try
                {
                    var installedVer = Versions.Parse(FileVersionInfo.GetVersionInfo(target).FileVersion);
                    copy = AppSettings.CurrentLauncherVersion >= installedVer;
                }
                catch { copy = true; }
            }

            if (copy)
            {
                try
                {
                    File.Copy(current, target, true);
                    // Test ayari (launcher.json) varsa onu da tasi ki kurulan kopya ayni ayarlarla calissin
                    var cfg = Path.Combine(Path.GetDirectoryName(current), "launcher.json");
                    if (File.Exists(cfg)) File.Copy(cfg, Path.Combine(AppSettings.InstallRoot, "launcher.json"), true);
                }
                catch (IOException)
                {
                    // Kurulu launcher su an aciksa kopyalanamaz; mevcut olani kullan
                    if (!File.Exists(target)) throw;
                }
            }

            CreateShortcuts(target);
            Log.Write("Launcher kuruldu: " + target);
            return target;
        }

        public static void CreateShortcuts(string targetExe)
        {
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            foreach (var dir in new[] { desktop, programs })
            {
                try
                {
                    CreateShortcut(Path.Combine(dir, AppSettings.GameName + ".lnk"), targetExe);
                }
                catch (Exception ex)
                {
                    Log.Write("Kisayol olusturulamadi (" + dir + "): " + ex.Message);
                }
            }
        }

        private static void CreateShortcut(string lnkPath, string targetExe)
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(shellType);
            try
            {
                dynamic sh = shell;
                dynamic lnk = sh.CreateShortcut(lnkPath);
                lnk.TargetPath = targetExe;
                lnk.WorkingDirectory = Path.GetDirectoryName(targetExe);
                lnk.IconLocation = targetExe + ",0";
                lnk.Description = AppSettings.GameName + " Launcher";
                lnk.Save();
                Marshal.FinalReleaseComObject(lnk);
            }
            finally
            {
                Marshal.FinalReleaseComObject(shell);
            }
        }

        /// <summary>Oyunu, launcher'i ve kisayollari kaldirir. Launcher kapandiktan sonra klasor silinir.</summary>
        public static void Uninstall()
        {
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            TryDelete(Path.Combine(desktop, AppSettings.GameName + ".lnk"));
            TryDelete(Path.Combine(programs, AppSettings.GameName + ".lnk"));

            TryDeleteDir(AppSettings.GameDir);
            TryDelete(AppSettings.InstalledFile);
            TryDeleteDir(AppSettings.DownloadDir);

            // Calisan exe kendini silemez: kapandiktan birkac saniye sonra klasoru sildir
            var root = AppSettings.InstallRoot;
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/c timeout /t 3 /nobreak >nul & rmdir /s /q \"" + root + "\"",
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            });
        }

        // ---------------------------------------------------------------- Yardimcilar

        private static async Task DownloadFileAsync(string url, string path, long expectedSize, string stage,
            IProgress<ProgressInfo> progress, CancellationToken ct)
        {
            progress.Report(new ProgressInfo { Stage = stage + "…", Fraction = -1 });
            using (var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
            {
                resp.EnsureSuccessStatusCode();
                var total = resp.Content.Headers.ContentLength ?? expectedSize;
                using (var src = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var dst = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, true))
                {
                    var buffer = new byte[1 << 16];
                    long done = 0;
                    var sw = Stopwatch.StartNew();
                    var tick = Stopwatch.StartNew();
                    long lastBytes = 0;
                    double speed = 0;
                    int read;
                    while ((read = await src.ReadAsync(buffer, 0, buffer.Length, ct).ConfigureAwait(false)) > 0)
                    {
                        await dst.WriteAsync(buffer, 0, read, ct).ConfigureAwait(false);
                        done += read;
                        if (tick.ElapsedMilliseconds >= 250)
                        {
                            var instant = (done - lastBytes) / tick.Elapsed.TotalSeconds;
                            speed = speed <= 0 ? instant : speed * 0.7 + instant * 0.3;
                            lastBytes = done;
                            tick.Restart();

                            var detail = FormatSize(done) + (total > 0 ? " / " + FormatSize(total) : "") + "  ·  " + FormatSize((long)speed) + "/sn";
                            if (total > 0 && speed > 0) detail += "  ·  " + FormatEta((total - done) / speed) + " kaldı";
                            progress.Report(new ProgressInfo
                            {
                                Stage = stage + "…",
                                Fraction = total > 0 ? (double)done / total : -1,
                                Detail = detail
                            });
                        }
                    }
                }
            }
        }

        public static string Sha256Of(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
                return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
        }

        public static string FormatSize(long bytes)
        {
            if (bytes >= 1L << 30) return (bytes / (double)(1L << 30)).ToString("0.00") + " GB";
            if (bytes >= 1L << 20) return (bytes / (double)(1L << 20)).ToString("0.0") + " MB";
            if (bytes >= 1L << 10) return (bytes / (double)(1L << 10)).ToString("0") + " KB";
            return bytes + " B";
        }

        private static string FormatEta(double seconds)
        {
            if (seconds < 60) return Math.Max(1, (int)seconds) + " sn";
            if (seconds < 3600) return (int)(seconds / 60) + " dk " + (int)(seconds % 60) + " sn";
            return (int)(seconds / 3600) + " sa " + (int)(seconds % 3600 / 60) + " dk";
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }

        private static void TryDeleteDir(string path)
        {
            try { if (Directory.Exists(path)) Directory.Delete(path, true); } catch (Exception ex) { Log.Write("Klasor silinemedi " + path + ": " + ex.Message); }
        }
    }
}
