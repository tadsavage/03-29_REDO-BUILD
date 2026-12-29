# Colours, stencil numbers, words and the hazard sticker of the sanitation kit (2026-12-24). No Python on this PC, so PowerShell:
#   powershell -ExecutionPolicy Bypass -File Art/Tools/sanitation_art.ps1        then Tools > Sanitation > Build Items
Add-Type -AssemblyName System.Drawing
$root = Split-Path (Split-Path $PSScriptRoot)
$fonts = New-Object System.Drawing.Text.PrivateFontCollection
$ttf = Get-ChildItem "$root/Assets/_Project" -Recurse -Filter 'WorkSans-Black.ttf' | Select-Object -First 1
$fonts.AddFontFile($ttf.FullName)
$bmp = New-Object System.Drawing.Bitmap 1024, 512, ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'
function Brush($hex) { New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml($hex)) }
$g.Clear([System.Drawing.ColorTranslator]::FromHtml('#2A5F8C'))

# 16 colour squares of 64 px, same order as SanitationSetup.Swatch
$i = 0
foreach ($c in '#2A5F8C','#1B4468','#3F8F4F','#2B6638','#8A5A32','#5F3C20','#6C737A','#474D53','#22262A','#E8C23A','#C79A5E','#A87A42','#DCE8EE','#C23B34','#F2F0E8','#B9C2C8') {
  $b = Brush $c; $g.FillRectangle($b, $i * 64, 0, 64, 64); $i++ }

$fmt = New-Object System.Drawing.StringFormat; $fmt.Alignment = 'Center'; $fmt.LineAlignment = 'Center'
$fmt.FormatFlags = 'NoWrap,NoClip'
$white = Brush '#EEF1F2'; $blue = Brush '#2A5F8C'

# digits, each 96 x 192, cut like a stencil
$big = New-Object System.Drawing.Font $fonts.Families[0], 150, 'Regular', 'Pixel'
for ($d = 0; $d -lt 10; $d++) {
  $r = New-Object System.Drawing.RectangleF ($d * 96), 128, 96, 200
  $g.DrawString("$d", $big, $white, $r, $fmt)
  if ('1','7' -notcontains "$d") { $g.FillRectangle($blue, $d * 96 + 44, 128, 8, 192) } else { $g.FillRectangle($blue, $d * 96, 236, 96, 7) }
}

# words, each 340 x 96 on the colour of their dumpster
$mid = New-Object System.Drawing.Font $fonts.Families[0], 56, 'Regular', 'Pixel'
$i = 0
foreach ($w in @('PLASTIC','#3F8F4F'), @('WOOD','#8A5A32'), @('GARBAGE','#6C737A')) {
  $b = Brush $w[1]; $g.FillRectangle($b, $i * 340, 320, 340, 96)
  $r = New-Object System.Drawing.RectangleF ($i * 340), 322, 340, 96
  $g.DrawString($w[0], $mid, $white, $r, $fmt); $i++ }

# hazard sticker, 160 x 96
$g.SetClip((New-Object System.Drawing.Rectangle 0, 416, 160, 96))
$yellow = Brush '#E8C23A'; $black = Brush '#22262A'
$g.FillRectangle($yellow, 0, 416, 160, 96)
for ($x = -96; $x -lt 180; $x += 48) {
  $g.FillPolygon($black, [System.Drawing.Point[]]@((New-Object System.Drawing.Point $x, 512), (New-Object System.Drawing.Point ($x + 24), 512), (New-Object System.Drawing.Point ($x + 120), 416), (New-Object System.Drawing.Point ($x + 96), 416))) }
$g.ResetClip(); $g.Dispose()
$out = "$root/Assets/_Project/Models/Sanitation"; New-Item -ItemType Directory -Force $out | Out-Null
$bmp.Save("$out/SanitationAtlas.png", [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
Write-Output "$out/SanitationAtlas.png"
