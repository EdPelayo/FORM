# Draws the ribbon icons into the icons folder. Run it again after changing a color or shape.
# Images have twice the pixels at 192 dpi, so Revit shows them at 32 and 16 px and they stay sharp on scaled screens.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase
$folder = Join-Path (Split-Path -Parent $PSScriptRoot) 'icons'
New-Item -ItemType Directory -Force -Path $folder | Out-Null

function New-Brush([string]$color) {
    New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString($color))
}
# This green is readable on both the light and the dark theme of Revit.
$green = New-Brush '#5B965B'
$glass = New-Brush '#E3ECE6'
$black = New-Brush '#161616'
$white = New-Brush '#FFFFFF'

function Save-Icon([string]$name, [int]$size, [scriptblock]$draw) {
    $visual = New-Object Windows.Media.DrawingVisual
    $dc = $visual.RenderOpen()
    & $draw $dc
    $dc.Close()
    $bitmap = New-Object Windows.Media.Imaging.RenderTargetBitmap ($size * 2), ($size * 2), 192, 192, ([Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.File]::Create((Join-Path $folder $name))
    try { $encoder.Save($stream) } finally { $stream.Close() }
    Write-Host "Created $name"
}
function Add-Box($dc, $brush, $x, $y, $w, $h, $r) {
    $dc.DrawRoundedRectangle($brush, $null, (New-Object Windows.Rect $x, $y, $w, $h), $r, $r)
}
function Add-Dot($dc, $brush, $x, $y, $r) {
    $dc.DrawEllipse($brush, $null, (New-Object Windows.Point $x, $y), $r, $r)
}

# Black slider with a white edge, so that it is also visible on the dark theme.
function Add-Slider($dc, $x, $y, $w, $h, $knob, $r, $edge) {
    Add-Box $dc $white ($x - $edge) ($y - $h / 2 - $edge) ($w + 2 * $edge) ($h + 2 * $edge) ($h / 2 + $edge)
    Add-Dot $dc $white $knob $y ($r + $edge)
    Add-Box $dc $black $x ($y - $h / 2) $w $h ($h / 2)
    Add-Dot $dc $black $knob $y $r
}

# Window with three sliders: a family whose values can be set.
Save-Icon 'configurador-32.png' 32 {
    param($dc)
    Add-Box $dc $green 0.5 2 17 28 2
    foreach ($x in 3, 10) {
        Add-Box $dc $glass $x 4.5 5 7.5 0.5
        Add-Box $dc $glass $x 14 5 13.5 0.5
    }
    $knobs = 27.5, 23, 26.5
    foreach ($i in 0..2) { Add-Slider $dc 20 (7 + 9 * $i) 11 1.8 $knobs[$i] 2.7 0.9 }
}

Save-Icon 'configurador-16.png' 16 {
    param($dc)
    Add-Box $dc $green 0 1 8.5 14 1
    Add-Box $dc $glass 1.5 2.5 2.25 11 0.25
    Add-Box $dc $glass 4.75 2.5 2.25 11 0.25
    $knobs = 13.5, 11.25, 13
    foreach ($i in 0..2) { Add-Slider $dc 9.75 (3.5 + 4.5 * $i) 5.75 1 $knobs[$i] 1.5 0.5 }
}
