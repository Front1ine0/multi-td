# Multi TD — Launcher ve Web Sitesi

Arkadaşların bir kere launcher'ı kurar, sonraki her güncelleme otomatik gelir.

- **Site:** https://front1ine0.github.io/multi-td/
- **Sürümler:** https://github.com/Front1ine0/multi-td/releases

## Yeni sürüm yayınlamak

1. Unity'de oyunu her zamanki klasöre build et (`C:\Users\Emre_\Desktop\Multi TD`).
2. Bu klasörde PowerShell aç ve çalıştır:

   ```powershell
   .\publish.ps1 1.0.1
   ```

   Script yama notlarını satır satır sorar. Boş satırda Enter'a basınca yükleme başlar.
   Notları doğrudan da verebilirsin:

   ```powershell
   .\publish.ps1 1.0.1 -Notes "- Yeni harita`n- Hata düzeltmeleri"
   ```

3. Bitti. Arkadaşların launcher'ı açınca **GÜNCELLE** butonunu görür.

Sürüm numarası her seferinde bir öncekinden büyük olmalı (1.0.0 → 1.0.1 → 1.1.0 …).

PowerShell "script çalıştırma devre dışı" hatası verirse bir kerelik şunu çalıştır:

```powershell
Set-ExecutionPolicy -Scope CurrentUser RemoteSigned
```

## Nasıl çalışıyor

| Parça | Yer | Görevi |
|---|---|---|
| `launcher/` | WPF, .NET Framework 4.8 | ~100 KB'lık tek `.exe`. İlk açılışta kendini `%LOCALAPPDATA%\MultiTD`'ye kurar ve masaüstü kısayolu oluşturur. Her açılışta `latest.json`'a bakar, gerekirse oyunu ve kendini günceller. |
| `docs/` | GitHub Pages | İndirme sayfası. Yama notlarını GitHub Releases'ten çeker. |
| `publish.ps1` | Senin bilgisayarın | Build'i zip'ler, SHA-256 ile `latest.json` üretir, GitHub Releases'e yükler. |

Her release'te üç dosya bulunur: `MultiTD-x.y.z.zip`, `MultiTDLauncher.exe` ve `latest.json`.
Launcher her zaman `releases/latest/download/latest.json` adresine bakar.

### Launcher'ı değiştirirsen

`launcher/MultiTDLauncher.csproj` içindeki `<Version>` değerini artır. Sonra iki yolun var:

- Oyunla birlikte yayınla: bir sonraki `.\publish.ps1 1.0.x` launcher'ı da yükler.
- Sadece launcher'ı yayınla (arkadaşların oyunu yeniden indirmez):

  ```powershell
  .\publish.ps1 -LauncherOnly
  ```

Arkadaşlarının launcher'ı bir sonraki açılışta kendini otomatik günceller.

### Kurulum konumu

Arkadaşların **KUR**'a basınca açılan pencerede varsayılan yolu (`%LOCALAPPDATA%\MultiTD\game`)
görür, **Gözat…** ile başka bir klasör ya da disk seçebilir. Seçim launcher'ın
`%LOCALAPPDATA%\MultiTD\settings.json` dosyasında saklanır; güncellemeler ve onarım aynı yere yapılır.

### Yerel test

```powershell
.\publish.ps1 1.0.0 -Local -Notes "test"
```

Bu komut GitHub'a yüklemeden `dist\v1.0.0\` klasörünü hazırlar. Launcher'ın yanına `launcher.json`
koyarak onu yerel bir sunucuya yönlendirebilirsin (örnek: `launcher/launcher.json.example`).

### İkon

Geçici ikon `tools/make-icon.ps1` ile üretildi. Gerçek logo gelince `launcher/assets/icon.ico`,
`docs/favicon.ico` ve `docs/icon.png` dosyalarını değiştirmen yeterli.
