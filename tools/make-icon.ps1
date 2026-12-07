# Draws the 1024 px source icon (three sliders on a rounded basalt tile, amber knobs) to src-tauri\app-icon.png.
# Then run: npx tauri icon src-tauri\app-icon.png   (writes src-tauri\icons\*)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'src-tauri\app-icon.png'
$size = 1024
$s = $size / 256.0
$bmp = New-Object System.Drawing.Bitmap $size, $size
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)

$r = 60 * $s
$rect = New-Object System.Drawing.RectangleF (8 * $s), (8 * $s), (240 * $s), (240 * $s)
$path = New-Object System.Drawing.Drawing2D.GraphicsPath
$path.AddArc($rect.X, $rect.Y, $r, $r, 180, 90)
$path.AddArc($rect.Right - $r, $rect.Y, $r, $r, 270, 90)
$path.AddArc($rect.Right - $r, $rect.Bottom - $r, $r, $r, 0, 90)
$path.AddArc($rect.X, $rect.Bottom - $r, $r, $r, 90, 90)
$path.CloseFigure()
$top = [System.Drawing.Color]::FromArgb(255, 44, 58, 50)
$bottom = [System.Drawing.Color]::FromArgb(255, 22, 32, 27)
$brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, $top, $bottom, 90
$g.FillPath($brush, $path)

$trackPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(110, 231, 226, 212)), (14 * $s)
$trackPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
$trackPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
$amber = [System.Drawing.Color]::FromArgb(255, 232, 163, 61)
$bone = [System.Drawing.Color]::FromArgb(255, 231, 226, 212)
foreach ($k in @(@{ Y = 78; X = 170; C = $amber }, @{ Y = 128; X = 92; C = $bone }, @{ Y = 178; X = 140; C = $amber })) {
    $g.DrawLine($trackPen, (52 * $s), ($k.Y * $s), (204 * $s), ($k.Y * $s))
    $d = 46 * $s
    $kb = New-Object System.Drawing.SolidBrush $k.C
    $g.FillEllipse($kb, ($k.X * $s - $d / 2), ($k.Y * $s - $d / 2), $d, $d)
    $kb.Dispose()
}
$g.Dispose()
$bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
"Wrote $out"
