# Multi TD icin basit bir ikon uretir (gercek logo gelene kadar).
# Cikti: launcher/assets/icon.ico, docs/favicon.ico, docs/icon.png
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $PSScriptRoot

function New-IconBitmap([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.TextRenderingHint = 'AntiAliasGridFit'
    $g.Clear([System.Drawing.Color]::Transparent)

    # Yuvarlatilmis kare arka plan
    $r = [Math]::Max(2, [int]($s * 0.22))
    $rect = New-Object System.Drawing.Rectangle 0, 0, ($s - 1), ($s - 1)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc($rect.X, $rect.Y, $r * 2, $r * 2, 180, 90)
    $path.AddArc($rect.Right - $r * 2, $rect.Y, $r * 2, $r * 2, 270, 90)
    $path.AddArc($rect.Right - $r * 2, $rect.Bottom - $r * 2, $r * 2, $r * 2, 0, 90)
    $path.AddArc($rect.X, $rect.Bottom - $r * 2, $r * 2, $r * 2, 90, 90)
    $path.CloseFigure()
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(255, 255, 138, 30)), ([System.Drawing.Color]::FromArgb(255, 226, 45, 80)), 45.0
    $g.FillPath($bg, $path)

    # Kule silueti (kucuk boyutlarda cizme, okunmaz)
    if ($s -ge 48) {
        $w = [System.Drawing.Color]::FromArgb(60, 255, 255, 255)
        $b = New-Object System.Drawing.SolidBrush $w
        $u = $s / 16.0
        $g.FillRectangle($b, [float](11 * $u), [float](5 * $u), [float](3 * $u), [float](9 * $u))
        $g.FillRectangle($b, [float](10.5 * $u), [float](3.5 * $u), [float](1 * $u), [float](2 * $u))
        $g.FillRectangle($b, [float](12 * $u), [float](3.5 * $u), [float](1 * $u), [float](2 * $u))
        $g.FillRectangle($b, [float](13.5 * $u), [float](3.5 * $u), [float](1 * $u), [float](2 * $u))
    }

    # "TD" yazisi
    $fontSize = [float]($s * 0.46)
    $font = New-Object System.Drawing.Font 'Segoe UI Black', $fontSize, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat
    $sf.Alignment = 'Center'; $sf.LineAlignment = 'Center'
    $textRect = New-Object System.Drawing.RectangleF 0, ([float]($s * 0.02)), $s, $s
    $shadow = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(90, 60, 0, 20))
    $off = [Math]::Max(1, $s / 64.0)
    $g.DrawString('TD', $font, $shadow, (New-Object System.Drawing.RectangleF ([float]$off), ([float]($s * 0.02 + $off)), $s, $s), $sf)
    $g.DrawString('TD', $font, [System.Drawing.Brushes]::White, $textRect, $sf)
    $g.Dispose()
    return $bmp
}

$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = @()
foreach ($s in $sizes) {
    $bmp = New-IconBitmap $s
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += , $ms.ToArray()
    if ($s -eq 256) { $bmp.Save((Join-Path $root 'docs\icon.png'), [System.Drawing.Imaging.ImageFormat]::Png) }
    $bmp.Dispose()
}

# ICO dosyasini PNG girdileriyle yaz
$out = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $out
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $d = $pngs[$i]
    $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$d.Length); $bw.Write([UInt32]$offset)
    $offset += $d.Length
}
foreach ($d in $pngs) { $bw.Write($d) }
$bw.Flush()
$bytes = $out.ToArray()
[System.IO.File]::WriteAllBytes((Join-Path $root 'launcher\assets\icon.ico'), $bytes)
[System.IO.File]::WriteAllBytes((Join-Path $root 'docs\favicon.ico'), $bytes)
Write-Host "Ikon olusturuldu."
