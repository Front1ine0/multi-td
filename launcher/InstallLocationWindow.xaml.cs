using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MultiTDLauncher
{
    /// <summary>"KUR"a basinca acilan, kurulum klasorunu sectiren pencere.</summary>
    public partial class InstallLocationWindow : Window
    {
        private const string FolderName = "Multi TD";
        private readonly GameInfo _game;

        /// <summary>Kullanicinin onayladigi tam klasor yolu.</summary>
        public string SelectedPath { get; private set; }

        public InstallLocationWindow(GameInfo game)
        {
            InitializeComponent();
            _game = game;
            PathBox.Text = AppSettings.GameDir;
            Loaded += (s, e) =>
            {
                PathBox.Focus();
                PathBox.CaretIndex = PathBox.Text.Length;
            };
        }

        /// <summary>Kurulum icin gereken tahmini alan (zip acildiktan sonra).</summary>
        private long RequiredBytes =>
            (long)((_game.InstallSize > 0 ? _game.InstallSize : _game.Size * 4) * 1.1);

        // ---------------------------------------------------------------- Olaylar

        private void PathBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            ErrorBox.Visibility = Visibility.Collapsed;
            ResetLink.Visibility = IsSamePath(PathBox.Text, AppSettings.DefaultGameDir) ? Visibility.Collapsed : Visibility.Visible;

            var text = "Gereken alan: ~" + Updater.FormatSize(RequiredBytes);
            var drive = TryGetDrive(PathBox.Text);
            if (drive != null && drive.IsReady)
                text += "  ·  " + drive.Name.TrimEnd('\\') + " sürücüsünde boş: " + Updater.FormatSize(drive.AvailableFreeSpace);
            SpaceText.Text = text;
        }

        private void Browse_Click(object sender, RoutedEventArgs e)
        {
            string picked;
            try
            {
                picked = FolderPicker.Show(this, "Multi TD'nin kurulacağı klasörü seç", PathBox.Text);
            }
            catch (Exception ex)
            {
                Log.Write("Klasor secici acilamadi: " + ex);
                ShowError("Klasör seçici açılamadı. Yolu kutuya elle yazabilirsin.");
                return;
            }
            if (picked == null) return;

            // Dolu bir klasor ya da disk koku secildiyse icine "Multi TD" klasoru ac (D:\Oyunlar -> D:\Oyunlar\Multi TD)
            var name = Path.GetFileName(picked.TrimEnd('\\'));
            var isRoot = string.IsNullOrEmpty(name);
            if (!string.Equals(name, FolderName, StringComparison.OrdinalIgnoreCase) && (isRoot || !IsEmptyDir(picked)))
                picked = Path.Combine(picked, FolderName);

            PathBox.Text = picked;
            PathBox.CaretIndex = PathBox.Text.Length;
        }

        private void Reset_Click(object sender, RoutedEventArgs e)
        {
            PathBox.Text = AppSettings.DefaultGameDir;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        private void Install_Click(object sender, RoutedEventArgs e)
        {
            var error = Validate(PathBox.Text, out var full);
            if (error != null)
            {
                ShowError(error);
                return;
            }
            SelectedPath = full;
            DialogResult = true;
        }

        // ---------------------------------------------------------------- Dogrulama

        private string Validate(string input, out string full)
        {
            full = null;
            input = (input ?? "").Trim().Trim('"');
            if (input.Length == 0) return "Bir klasör seç.";

            try
            {
                if (!Path.IsPathRooted(input) || input.StartsWith(@"\\")) throw new ArgumentException();
                full = Path.GetFullPath(input).TrimEnd('\\');
            }
            catch
            {
                return "Geçerli bir klasör yolu yaz. Örnek: D:\\Oyunlar\\Multi TD";
            }

            if (Path.GetPathRoot(full).TrimEnd('\\').Equals(full, StringComparison.OrdinalIgnoreCase))
                return "Oyun diskin kök dizinine kurulamaz. " + full + "\\" + FolderName + " gibi bir klasör seç.";

            var drive = TryGetDrive(full);
            if (drive == null || !drive.IsReady) return "Bu sürücü bulunamadı ya da şu an kullanılamıyor.";

            if (File.Exists(full)) return "Bu yolda bir dosya var. Başka bir klasör adı seç.";

            if (Directory.Exists(full) && !IsEmptyDir(full) && !IsOurGameFolder(full))
                return "Bu klasör boş değil. İçindeki dosyalar silinebileceği için boş bir klasör seç " +
                       "ya da yolun sonuna yeni bir klasör adı ekle (ör. " + full + "\\" + FolderName + ").";

            if (drive.AvailableFreeSpace < RequiredBytes)
                return "Bu sürücüde yeterli boş alan yok. Gereken: ~" + Updater.FormatSize(RequiredBytes) +
                       ", boş: " + Updater.FormatSize(drive.AvailableFreeSpace) + ".";

            // Yazma izni var mi? (Program Files gibi klasorler yonetici izni ister)
            var created = !Directory.Exists(full);
            try
            {
                Directory.CreateDirectory(full);
                var probe = Path.Combine(full, ".multitd-yazma-testi");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException)
            {
                if (created) TryDeleteEmpty(full);
                return "Bu klasöre yazma izni yok. Program Files gibi korumalı klasörler yerine başka bir yer seç " +
                       "(ör. D:\\Oyunlar\\" + FolderName + ").";
            }
            return null;
        }

        /// <summary>Klasor bu launcher'in daha onceki bir Multi TD kurulumu mu?</summary>
        private bool IsOurGameFolder(string dir)
        {
            if (IsSamePath(dir, AppSettings.GameDir)) return true;
            return !string.IsNullOrEmpty(_game.Exe) && File.Exists(Path.Combine(dir, _game.Exe));
        }

        private static bool IsEmptyDir(string dir)
        {
            try { return !Directory.EnumerateFileSystemEntries(dir).Any(); }
            catch { return false; }
        }

        private static bool IsSamePath(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        private static DriveInfo TryGetDrive(string path)
        {
            try
            {
                var root = Path.GetPathRoot(Path.GetFullPath(path));
                return string.IsNullOrEmpty(root) || root.StartsWith(@"\\") ? null : new DriveInfo(root);
            }
            catch { return null; }
        }

        private static void TryDeleteEmpty(string dir)
        {
            try { if (IsEmptyDir(dir)) Directory.Delete(dir); } catch { }
        }

        private void ShowError(string message)
        {
            ErrorText.Text = message;
            ErrorBox.Visibility = Visibility.Visible;
        }
    }
}
