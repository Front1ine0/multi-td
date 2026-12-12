<#
.SYNOPSIS
    Multi TD'nin yeni surumunu yayinlar.

.DESCRIPTION
    1. Launcher'i derler
    2. Unity build klasorunu zip'ler (DoNotShip klasorleri haric)
    3. latest.json dosyasini uretir (surum, indirme linki, SHA-256, yama notlari)
    4. Hepsini GitHub Releases'e yukler. Arkadaslarin launcher'i acinca guncellemeyi gorur.

.EXAMPLE
    .\publish.ps1 1.0.1
    Yama notlarini notes\1.0.1.md (ya da .txt) dosyasindan okur. Dosya yoksa satir satir sorar.

.EXAMPLE
    .\publish.ps1 1.0.1 -NotesFile "C:\Users\Emre_\Desktop\notlar.txt"
    Yama notlarini istenen dosyadan okur.

.EXAMPLE
    .\publish.ps1 1.0.1 -Notes "- Yeni harita eklendi`n- Kule hasarlari dengelendi"

.EXAMPLE
    .\publish.ps1 -LauncherOnly
    Oyuna dokunmadan sadece launcher'i gunceller (once launcher\MultiTDLauncher.csproj icindeki
    <Version> degerini artir). Arkadaslarin oyunu yeniden indirmez, sadece launcher kendini gunceller.

.EXAMPLE
    .\publish.ps1 1.0.1 -Local -BaseUrl http://localhost:8765
    GitHub'a yuklemeden dist\ klasorunde hazirlar (test icin).
#>
param(
    [Parameter(Position = 0)][string]$Version,
    [string]$Notes,
    [string]$NotesFile,
    [string]$BuildDir = "C:\Users\Emre_\Desktop\Multi TD",
    [switch]$LauncherOnly,
    [switch]$Local,
    [string]$BaseUrl = "http://localhost:8765"
)

$ErrorActionPreference = 'Stop'
$Repo = 'Front1ine0/multi-td'
$Root = $PSScriptRoot
$LauncherProj = Join-Path $Root 'launcher\MultiTDLauncher.csproj'
$LauncherBuilt = Join-Path $Root 'launcher\bin\Release\net48\MultiTDLauncher.exe'

function Step($text) { Write-Host ""; Write-Host "==> $text" -ForegroundColor Cyan }
function Fail($text) { Write-Host ""; Write-Host "HATA: $text" -ForegroundColor Red; exit 1 }
function Write-Utf8NoBom($path, $text) { [System.IO.File]::WriteAllText($path, $text, (New-Object System.Text.UTF8Encoding($false))) }
function ConvertTo-Ver($s) {
    $p = @($s.Trim().TrimStart('v', 'V').Split('.') | ForEach-Object { [int]$_ })
    while ($p.Count -lt 4) { $p += 0 }
    New-Object System.Version $p[0], $p[1], $p[2], $p[3]
}
# Metin dosyasini kodlamasini tahmin ederek okur: UTF-8 (BOM'lu/BOM'suz), UTF-16 ya da eski Turkce ANSI (Windows-1254).
# Boylece Not Defteri'nde hangi kodlamayla kaydedilirse kaydedilsin Turkce harfler bozulmaz.
function Read-TextAuto($path) {
    $b = [System.IO.File]::ReadAllBytes($path)
    if ($b.Length -ge 2 -and $b[0] -eq 0xFF -and $b[1] -eq 0xFE) { return [System.Text.Encoding]::Unicode.GetString($b, 2, $b.Length - 2) }
    if ($b.Length -ge 2 -and $b[0] -eq 0xFE -and $b[1] -eq 0xFF) { return [System.Text.Encoding]::BigEndianUnicode.GetString($b, 2, $b.Length - 2) }
    $start = 0
    if ($b.Length -ge 3 -and $b[0] -eq 0xEF -and $b[1] -eq 0xBB -and $b[2] -eq 0xBF) { $start = 3 }
    try {
        return (New-Object System.Text.UTF8Encoding($false, $true)).GetString($b, $start, $b.Length - $start)
    }
    catch {
        return [System.Text.Encoding]::GetEncoding(1254).GetString($b)
    }
}
function Build-Launcher {
    Step "Launcher derleniyor"
    dotnet build $LauncherProj -c Release -nologo -v q | Out-Host
    if ($LASTEXITCODE -ne 0) { Fail "Launcher derlenemedi." }
    $v = ([xml](Get-Content $LauncherProj)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
    Write-Host "Launcher surumu: $v"
    return $v
}

# ------------------------------------------------------------------ Kontroller
if ($LauncherOnly -and $Local) { Fail "-LauncherOnly ve -Local birlikte kullanilamaz." }
if (-not $LauncherOnly) {
    if (-not $Version) { Fail "Surum numarasi ver. Ornek: .\publish.ps1 1.0.1" }
    if ($Version -notmatch '^\d+(\.\d+){1,3}$') { Fail "Surum '1.0.1' gibi olmali (verilen: $Version)." }
    if (-not (Test-Path $BuildDir)) { Fail "Build klasoru bulunamadi: $BuildDir" }
    $gameExe = Get-ChildItem $BuildDir -Filter *.exe |
        Where-Object { $_.Name -notlike 'UnityCrashHandler*' } | Select-Object -First 1
    if (-not $gameExe) { Fail "Build klasorunde oyunun .exe dosyasi yok: $BuildDir" }
}

$gh = $null
$latestTag = $null
if (-not $Local) {
    $cmd = Get-Command gh -ErrorAction SilentlyContinue
    $gh = if ($cmd) { $cmd.Source } else { 'C:\Program Files\GitHub CLI\gh.exe' }
    if (-not (Test-Path $gh)) { Fail "GitHub CLI (gh) bulunamadi." }

    # Bu kontroller basarisiz olabilir (or. surum yok); PowerShell 5.1 gh'in uyarilarini hata saymasin
    $ErrorActionPreference = 'Continue'
    & $gh auth status *> $null
    if ($LASTEXITCODE -ne 0) { Fail "GitHub'a giris yapilmamis. Once 'gh auth login --web' calistir." }

    $latestTag = & $gh release view --repo $Repo --json tagName --jq .tagName 2>$null
    if ($LASTEXITCODE -ne 0) { $latestTag = $null }

    if (-not $LauncherOnly) {
        & $gh release view "v$Version" --repo $Repo *> $null
        if ($LASTEXITCODE -eq 0) { Fail "v$Version zaten yayinlanmis. Daha yuksek bir surum numarasi ver." }
        if ($latestTag -and (ConvertTo-Ver $Version) -le (ConvertTo-Ver $latestTag)) {
            Fail "Yeni surum ($Version), son yayinlanan surumden ($latestTag) buyuk olmali. Yoksa launcher'lar guncellemeyi gormez."
        }
    }
    $ErrorActionPreference = 'Stop'
}

# ------------------------------------------------------------------ Sadece launcher guncellemesi
if ($LauncherOnly) {
    if (-not $latestTag) { Fail "Henuz yayinlanmis bir surum yok. Once normal yayin yap: .\publish.ps1 1.0.0" }
    $launcherVersion = Build-Launcher

    $tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("MultiTD-launcher-" + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force $tmp | Out-Null

    Step "$latestTag surumunun latest.json dosyasi aliniyor"
    $ErrorActionPreference = 'Continue'
    & $gh release download $latestTag --repo $Repo --pattern latest.json --dir $tmp --clobber
    if ($LASTEXITCODE -ne 0) { Fail "latest.json indirilemedi." }
    $ErrorActionPreference = 'Stop'

    $manifest = Get-Content (Join-Path $tmp 'latest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    if ((ConvertTo-Ver $launcherVersion) -le (ConvertTo-Ver $manifest.launcher.version)) {
        Fail "Launcher surumu ($launcherVersion) yayindakinden ($($manifest.launcher.version)) buyuk olmali. launcher\MultiTDLauncher.csproj icindeki <Version> degerini artir."
    }

    $exe = Join-Path $tmp 'MultiTDLauncher.exe'
    Copy-Item $LauncherBuilt $exe
    $manifest.launcher.version = $launcherVersion
    $manifest.launcher.url = "https://github.com/$Repo/releases/download/$latestTag/MultiTDLauncher.exe"
    $manifest.launcher.sha256 = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLower()
    Write-Utf8NoBom (Join-Path $tmp 'latest.json') ($manifest | ConvertTo-Json -Depth 5)

    Step "Launcher $launcherVersion, $latestTag surumune yukleniyor"
    $ErrorActionPreference = 'Continue'
    & $gh release upload $latestTag $exe (Join-Path $tmp 'latest.json') --repo $Repo --clobber
    if ($LASTEXITCODE -ne 0) { Fail "GitHub'a yukleme basarisiz." }
    Remove-Item $tmp -Recurse -Force

    Step "Tamam! Launcher $launcherVersion yayinda"
    Write-Host "Arkadaslarinin launcher'i bir sonraki acilista kendini guncelleyecek."
    exit 0
}

# ------------------------------------------------------------------ Yama notlari
# Oncelik: -Notes > -NotesFile > notes\<surum>.md (ya da .txt) > terminalden sor
if (-not $Notes -and -not $NotesFile) {
    foreach ($name in "$Version.md", "$Version.txt", "v$Version.md", "v$Version.txt") {
        $candidate = Join-Path $Root "notes\$name"
        if (Test-Path $candidate) { $NotesFile = $candidate; break }
    }
}
if ($NotesFile) {
    if (-not (Test-Path $NotesFile)) { Fail "Yama notu dosyasi bulunamadi: $NotesFile" }
    $Notes = Read-TextAuto (Resolve-Path $NotesFile).Path
    Write-Host ""
    Write-Host "Yama notlari dosyadan okundu: $NotesFile" -ForegroundColor Green
}
if (-not $Notes) {
    Write-Host ""
    Write-Host "Yama notlarini yaz (her satir bir madde). Bitirmek icin bos satirda Enter'a bas:" -ForegroundColor Yellow
    $lines = @()
    while ($true) {
        $line = Read-Host ' '
        if ([string]::IsNullOrWhiteSpace($line)) { break }
        if ($line -notmatch '^\s*[-*]') { $line = "- $line" }
        $lines += $line
    }
    $Notes = $lines -join "`n"
}
$Notes = ($Notes -replace "`r`n", "`n").Trim()
if ($Notes) {
    $noteLines = $Notes -split "`n"
    Write-Host ("Yama notlari: {0} satir. Ilk satirlar:" -f $noteLines.Count)
    $noteLines | Select-Object -First 5 | ForEach-Object { Write-Host "   $_" -ForegroundColor DarkGray }
    if ($noteLines.Count -gt 5) { Write-Host "   ..." -ForegroundColor DarkGray }
}

# ------------------------------------------------------------------ Launcher
$launcherVersion = Build-Launcher

# ------------------------------------------------------------------ Oyun paketi
$dist = Join-Path $Root "dist\v$Version"
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
New-Item -ItemType Directory -Force $dist | Out-Null

Step "Build kopyalaniyor (DoNotShip klasorleri haric)"
$stage = Join-Path ([System.IO.Path]::GetTempPath()) ("MultiTD-stage-" + [guid]::NewGuid().ToString('N'))
robocopy $BuildDir $stage /E /NFL /NDL /NJH /NJS /NP /XD '*_DoNotShip' '*_ButDontShipItInABuild' | Out-Null
if ($LASTEXITCODE -ge 8) { Fail "Build kopyalanamadi (robocopy kodu $LASTEXITCODE)." }
$installSize = (Get-ChildItem $stage -Recurse -File | Measure-Object Length -Sum).Sum

Step "Zip olusturuluyor"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zipName = "MultiTD-$Version.zip"
$zipPath = Join-Path $dist $zipName
[System.IO.Compression.ZipFile]::CreateFromDirectory($stage, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)
Remove-Item $stage -Recurse -Force
$zipInfo = Get-Item $zipPath
$zipHash = (Get-FileHash $zipPath -Algorithm SHA256).Hash.ToLower()
Write-Host ("Zip: {0:N1} MB (kurulunca {1:N1} MB)" -f ($zipInfo.Length / 1MB), ($installSize / 1MB))

Copy-Item $LauncherBuilt (Join-Path $dist 'MultiTDLauncher.exe')
$launcherHash = (Get-FileHash $LauncherBuilt -Algorithm SHA256).Hash.ToLower()

# ------------------------------------------------------------------ latest.json
if ($Local) { $dl = $BaseUrl.TrimEnd('/') } else { $dl = "https://github.com/$Repo/releases/download/v$Version" }

$manifest = [ordered]@{
    game     = [ordered]@{
        version     = $Version
        url         = "$dl/$zipName"
        sha256      = $zipHash
        size        = $zipInfo.Length
        installSize = $installSize
        exe         = $gameExe.Name
        notes       = $Notes
        date        = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
    }
    launcher = [ordered]@{
        version = $launcherVersion
        url     = "$dl/MultiTDLauncher.exe"
        sha256  = $launcherHash
    }
}
Write-Utf8NoBom (Join-Path $dist 'latest.json') ($manifest | ConvertTo-Json -Depth 5)

if ($Local) {
    Step "Hazir (yerel test)"
    Write-Host "Dosyalar: $dist"
    exit 0
}

# ------------------------------------------------------------------ GitHub'a yukle
Step "GitHub'a yukleniyor (bu biraz surebilir)"
$notesPath = Join-Path $dist 'notes.md'
Write-Utf8NoBom $notesPath $(if ($Notes) { $Notes } else { 'Yama notu yok.' })
$ErrorActionPreference = 'Continue'   # gh ilerleme mesajlarini hata akisina yazar
& $gh release create "v$Version" $zipPath (Join-Path $dist 'MultiTDLauncher.exe') (Join-Path $dist 'latest.json') `
    --repo $Repo --title "Multi TD v$Version" --notes-file $notesPath --latest
if ($LASTEXITCODE -ne 0) { Fail "GitHub'a yukleme basarisiz." }

Step "Tamam! v$Version yayinda"
Write-Host "Arkadaslarin launcher'i acinca 'GUNCELLE' butonunu gorecek."
Write-Host "Site: https://front1ine0.github.io/multi-td/"
