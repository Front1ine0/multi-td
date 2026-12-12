using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace MultiTDLauncher
{
    public partial class MainWindow : Window
    {
        private enum Mode { Checking, Retry, Install, Update, Play, Busy }

        private Manifest _manifest;
        private InstalledInfo _installed;
        private Mode _mode = Mode.Checking;
        private CancellationTokenSource _busyCts;
        private readonly DispatcherTimer _autoCheck;

        public MainWindow()
        {
            InitializeComponent();
            LauncherVersionText.Text = "Launcher v" + Versions.Pretty(AppSettings.CurrentLauncherVersion);

            // Launcher acik kaldikca 10 dakikada bir guncelleme denetle
            _autoCheck = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) };
            _autoCheck.Tick += async (s, e) => { if (_mode != Mode.Busy) await RefreshAsync(quiet: true); };

            Loaded += async (s, e) =>
            {
                await RefreshAsync(quiet: false);
                _autoCheck.Start();
            };
        }

        // ---------------------------------------------------------------- Durum yenileme

        private async Task RefreshAsync(bool quiet)
        {
            _installed = Updater.GetInstalled();
            if (!quiet)
            {
                SetMode(Mode.Checking);
                SetStatus("Güncellemeler denetleniyor…", " ", -1);
            }

            try
            {
                _manifest = await Updater.FetchManifestAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                Log.Write("latest.json alinamadi: " + ex.Message);
                if (quiet) return; // arka plan denetimi: mevcut durumu bozma
                _manifest = null;
            }

            // Launcher'in yeni surumu varsa once onu guncelle
            if (_manifest?.Launcher != null && !string.IsNullOrEmpty(_manifest.Launcher.Url) &&
                Versions.Parse(_manifest.Launcher.Version) > AppSettings.CurrentLauncherVersion)
            {
                if (await TryUpdateLauncherAsync()) return;
            }

            UpdateUi();
        }

        private async Task<bool> TryUpdateLauncherAsync()
        {
            SetMode(Mode.Busy);
            MainButton.IsEnabled = false;
            try
            {
                var progress = new Progress<ProgressInfo>(p => SetStatus(p.Stage, p.Detail, p.Fraction));
                var exe = await Updater.UpdateLauncherAsync(_manifest.Launcher, progress, CancellationToken.None);
                SetStatus("Launcher güncellendi, yeniden başlatılıyor…", " ", -1);
                await Task.Delay(600);
                ((App)Application.Current).Restart(exe);
                return true;
            }
            catch (Exception ex)
            {
                // Launcher guncellenemezse mevcut surumle devam et
                Log.Write("Launcher guncellenemedi: " + ex);
                return false;
            }
        }

        private void UpdateUi()
        {
            var latest = _manifest?.Game;

            InstalledChip.Text = _installed != null ? "Kurulu: v" + _installed.Version : "Kurulu değil";
            LatestChip.Text = latest != null ? "Son sürüm: v" + latest.Version : "Sunucuya ulaşılamadı";

            if (latest != null)
            {
                NotesVersion.Text = "v" + latest.Version;
                NotesDate.Text = FormatDate(latest.Date);
                NoteFormatter.Render(NotesPanel, string.IsNullOrWhiteSpace(latest.Notes) ? "Bu sürüm için not yazılmamış." : latest.Notes);
            }
            else
            {
                NotesVersion.Text = "—";
                NotesDate.Text = "";
                NoteFormatter.Render(NotesPanel, "Yama notları şu an alınamadı. İnternet bağlantını kontrol edip \"Yeniden denetle\"ye tıkla.");
            }

            if (_installed == null && latest == null)
            {
                SetMode(Mode.Retry);
                SetStatus("Sunucuya ulaşılamadı", "İnternet bağlantını kontrol edip tekrar dene.", 0);
            }
            else if (_installed == null)
            {
                SetMode(Mode.Install);
                SetStatus("Oyun henüz kurulu değil", "İndirme boyutu: " + Updater.FormatSize(latest.Size), 0);
            }
            else if (latest != null && Versions.Compare(latest.Version, _installed.Version) > 0)
            {
                SetMode(Mode.Update);
                SetStatus("Yeni güncelleme var!", "v" + _installed.Version + " → v" + latest.Version + "  ·  " + Updater.FormatSize(latest.Size), 0);
            }
            else
            {
                SetMode(Mode.Play);
                if (latest == null)
                    SetStatus("Oynamaya hazır (çevrimdışı)", "Güncellemeler denetlenemedi, kurulu sürümle oynayabilirsin.", 1);
                else
                    SetStatus("Oynamaya hazır", "En güncel sürüm kurulu (v" + _installed.Version + ").", 1);
            }
        }

        private void SetMode(Mode mode)
        {
            _mode = mode;
            MainButton.Style = (Style)FindResource(mode == Mode.Busy ? "SecondaryButton" : "PrimaryButton");
            MainButton.IsEnabled = mode != Mode.Checking;
            MainButtonSub.Visibility = Visibility.Collapsed;

            switch (mode)
            {
                case Mode.Checking: MainButtonText.Text = "BEKLEYİN"; break;
                case Mode.Retry: MainButtonText.Text = "TEKRAR DENE"; break;
                case Mode.Install:
                    MainButtonText.Text = "KUR";
                    ShowSub(_manifest?.Game != null ? Updater.FormatSize(_manifest.Game.Size) : null);
                    break;
                case Mode.Update:
                    MainButtonText.Text = "GÜNCELLE";
                    ShowSub("v" + _manifest.Game.Version);
                    break;
                case Mode.Play: MainButtonText.Text = "OYNA"; break;
                case Mode.Busy: MainButtonText.Text = "İPTAL"; break;
            }

            var hasGame = _installed != null && mode != Mode.Busy;
            OpenFolderLink.IsEnabled = hasGame;
            OpenFolderLink.ToolTip = _installed != null ? "Konum: " + AppSettings.GameDir : null;
            RepairLink.IsEnabled = hasGame && _manifest != null;
            UninstallLink.IsEnabled = mode != Mode.Busy;
            RefreshLink.IsEnabled = mode != Mode.Busy && mode != Mode.Checking;
        }

        private void ShowSub(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            MainButtonSub.Text = text;
            MainButtonSub.Visibility = Visibility.Visible;
        }

        private void SetStatus(string title, string detail, double fraction)
        {
            StatusTitle.Text = title ?? "";
            StatusDetail.Text = string.IsNullOrEmpty(detail) ? " " : detail;
            if (fraction < 0)
            {
                Progress.IsIndeterminate = true;
            }
            else
            {
                Progress.IsIndeterminate = false;
                Progress.Value = Math.Max(0, Math.Min(1, fraction));
            }
        }

        // ---------------------------------------------------------------- Islemler

        private async void MainButton_Click(object sender, RoutedEventArgs e)
        {
            switch (_mode)
            {
                case Mode.Busy:
                    _busyCts?.Cancel();
                    MainButton.IsEnabled = false;
                    break;
                case Mode.Retry:
                    await RefreshAsync(quiet: false);
                    break;
                case Mode.Install:
                    if (_manifest?.Game == null) break;
                    var picker = new InstallLocationWindow(_manifest.Game) { Owner = this };
                    if (picker.ShowDialog() == true) await InstallAsync(picker.SelectedPath);
                    break;
                case Mode.Update:
                    await InstallAsync(AppSettings.GameDir);
                    break;
                case Mode.Play:
                    LaunchGame();
                    break;
            }
        }

        private async Task InstallAsync(string targetDir)
        {
            if (_manifest?.Game == null) return;
            if (Updater.IsGameRunning(_installed))
            {
                MessageBox.Show(this, "Güncellemeden önce oyunu kapatman gerekiyor.", "Multi TD",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _busyCts = new CancellationTokenSource();
            SetMode(Mode.Busy);
            var progress = new Progress<ProgressInfo>(p =>
            {
                if (_mode == Mode.Busy) SetStatus(p.Stage, p.Detail, p.Fraction);
            });

            var success = false;
            try
            {
                await Updater.InstallGameAsync(_manifest.Game, targetDir, progress, _busyCts.Token);
                success = true;
            }
            catch (OperationCanceledException)
            {
                Log.Write("Kurulum iptal edildi");
            }
            catch (Exception ex)
            {
                Log.Write("Kurulum hatasi: " + ex);
                MessageBox.Show(this, "Kurulum tamamlanamadı:\n\n" + ex.Message, "Multi TD",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _busyCts.Dispose();
                _busyCts = null;
            }

            _installed = Updater.GetInstalled();
            UpdateUi();
            if (success) SetStatus("Kurulum tamamlandı!", "v" + _installed?.Version + " oynamaya hazır  ·  " + AppSettings.GameDir, 1);
        }

        private void LaunchGame()
        {
            if (_installed == null) return;
            var exe = Path.Combine(AppSettings.GameDir, _installed.Exe);
            if (!File.Exists(exe))
            {
                _installed = null;
                UpdateUi();
                return;
            }
            if (Updater.IsGameRunning(_installed))
            {
                SetStatus("Oyun zaten açık", " ", 1);
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = AppSettings.GameDir, UseShellExecute = true });
                SetStatus("Oyun başlatıldı", "İyi eğlenceler!", 1);
                WindowState = WindowState.Minimized;
            }
            catch (Exception ex)
            {
                Log.Write("Oyun baslatilamadi: " + ex);
                MessageBox.Show(this, "Oyun başlatılamadı:\n\n" + ex.Message, "Multi TD", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OpenFolder_Click(object sender, RoutedEventArgs e)
        {
            if (Directory.Exists(AppSettings.GameDir))
                Process.Start("explorer.exe", "\"" + AppSettings.GameDir + "\"");
        }

        private async void Repair_Click(object sender, RoutedEventArgs e)
        {
            var r = MessageBox.Show(this,
                "Oyun dosyaları yeniden indirilip kurulacak. Kayıtların ve ayarların etkilenmez.\n\nDevam edilsin mi?",
                "Dosyaları onar", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (r == MessageBoxResult.Yes) await InstallAsync(AppSettings.GameDir);
        }

        private void Uninstall_Click(object sender, RoutedEventArgs e)
        {
            if (Updater.IsGameRunning(_installed))
            {
                MessageBox.Show(this, "Önce oyunu kapatman gerekiyor.", "Multi TD", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var r = MessageBox.Show(this,
                "Multi TD ve launcher bu bilgisayardan kaldırılacak (masaüstü kısayolu dahil).\n\nDevam edilsin mi?",
                "Kaldır", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (r != MessageBoxResult.Yes) return;

            try
            {
                Updater.Uninstall();
            }
            catch (Exception ex)
            {
                Log.Write("Kaldirma hatasi: " + ex);
            }
            MessageBox.Show(this, "Multi TD kaldırıldı.", "Multi TD", MessageBoxButton.OK, MessageBoxImage.Information);
            Application.Current.Shutdown();
        }

        private async void Refresh_Click(object sender, RoutedEventArgs e)
        {
            await RefreshAsync(quiet: false);
        }

        private void Site_Click(object sender, RoutedEventArgs e)
        {
            try { Process.Start(new ProcessStartInfo(AppSettings.SiteUrl) { UseShellExecute = true }); } catch { }
        }

        private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            if (_mode == Mode.Busy)
            {
                var r = MessageBox.Show(this, "İndirme devam ediyor. Yine de kapatılsın mı?", "Multi TD",
                    MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (r != MessageBoxResult.Yes) return;
                _busyCts?.Cancel();
            }
            Close();
        }

        private static string FormatDate(string iso)
        {
            if (DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d))
                return d.ToLocalTime().ToString("d MMMM yyyy", new CultureInfo("tr-TR"));
            return iso ?? "";
        }
    }
}
