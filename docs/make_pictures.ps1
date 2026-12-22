# Redraws docs\demo.gif, src\critters.ico and the plugin's icon from the app's own drawing code, with made-up sessions.
# usage: docs\make_pictures.ps1     Needs a built Critters.exe, and Python 3 with Pillow.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$root = Split-Path $PSScriptRoot
$app = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root\Critters.exe"))
$frames = Join-Path ([IO.Path]::GetTempPath()) "critters-$PID"
New-Item -ItemType Directory $frames | Out-Null
$view = $app.GetType('Critters.CritterView')
$update = $view.GetMethod('Update')

function Save-Picture($element, $width, $height, $background, $file) {
    $bitmap = New-Object Windows.Media.Imaging.RenderTargetBitmap $width, $height, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32)
    if ($background) {
        $paper = New-Object Windows.Media.DrawingVisual
        $dc = $paper.RenderOpen(); $dc.DrawRectangle($background, $null, (New-Object Windows.Rect 0, 0, $width, $height)); $dc.Close()
        $bitmap.Render($paper)
    }
    $bitmap.Render($element)
    $png = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $out = [IO.File]::Create($file); $png.Save($out); $out.Close()
}

$dot = [char]183
# Agent, mood, name, object, question
$cast = @(
    @('Claude', 'Typing', 'Bake the cookie shop', 1), @('Codex', 'Running', 'Teach the robot to wave', 2), @('Claude', 'Waiting', 'Paint the fence', 0, 'Blue or green?'),
    @('Gemini', 'Thinking', 'Name all the stars', 6), @('Docker', 'Running', 'tidy-the-harbour', 0), @('Usage', 'Idle', "Claude 41% $dot wk 60%", 0),
    @('Claude', 'Team', 'Plan a picnic', 5), @('Antigravity', 'Web', 'Where do kites go?', 4), @('Codex', 'Done', 'Fix the squeaky door', 3), @('Claude', 'Sleeping', 'Count the sheep', 2))
$stage = New-Object Windows.Controls.WrapPanel
$phase = 0
$critters = foreach ($c in $cast) {
    $s = New-Object Critters.Session
    $s.Kind = $c[0]; $s.Id = $c[2]; $s.Name = $c[2]
    if ($c[0] -eq 'Usage') { $s.Status = "Codex 25% $dot wk 30%"; $s.Levels = [double[]](60, 60, 30) }
    $v = [Activator]::CreateInstance($view, [object[]]@([int]$c[3], [int]($phase += 5)))
    if ($c[1] -eq 'Done') { $s.Mood = 'Typing'; $null = $update.Invoke($v, [object[]]@($s.PSObject.BaseObject, [double]4, $false)); $s = $s.GetType().GetMethod('MemberwiseClone', [Reflection.BindingFlags]'Instance,NonPublic').Invoke($s.PSObject.BaseObject, @()) }
    $s.Mood = $c[1]; $s.Ask = $c[4]
    $null = $update.Invoke($v, [object[]]@($s.PSObject.BaseObject, [double]4, $false))
    $v.Margin = '6,4,6,4'; $v.VerticalAlignment = 'Bottom'
    $null = $stage.Children.Add($v)
    $v
}
$stage.Width = 5 * 122
$stage.Measure((New-Object Windows.Size 610, ([double]::PositiveInfinity)))
$stage.Arrange((New-Object Windows.Rect $stage.DesiredSize))
$paper = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromRgb(110, 140, 170))
$sprite = $view.GetField('Sprite')
foreach ($i in 0..47) {
    foreach ($v in $critters) { $k = $sprite.GetValue($v); $k.Age = 100; $k.Frame = $i; $k.InvalidateVisual() }
    $stage.UpdateLayout()
    Save-Picture $stage 610 ([int][math]::Ceiling($stage.DesiredSize.Height)) $paper ("$frames\{0:00}.png" -f $i)
}

# The icon: the teapot, cut out close.
$k = New-Object Critters.Sprite
$k.Px = 12; $k.Age = 100; $k.Frame = 5; $k.Mood = 'Idle'; $k.Kind = 'Claude'; $k.Form = 1
$k.Measure((New-Object Windows.Size 312, 324)); $k.Arrange((New-Object Windows.Rect 0, 0, 312, 324)); $k.UpdateLayout()
Save-Picture $k 312 324 $null "$frames\icon.png"

@'
import sys
from pathlib import Path
from PIL import Image
frames, root = Path(sys.argv[1]), Path(sys.argv[2])
shots = [Image.open(f).convert("RGB") for f in sorted(frames.glob("[0-9]*.png"))]
tall = Image.new("RGB", (shots[0].width, shots[0].height * 4))
for i in range(4):
    tall.paste(shots[i * 11], (0, i * shots[0].height))
palette = tall.quantize(255)
shots = [s.quantize(palette=palette, dither=Image.Dither.NONE) for s in shots]
shots[0].save(root / "docs" / "demo.gif", save_all=True, append_images=shots[1:], duration=100, loop=0, optimize=True)
icon = Image.open(frames / "icon.png").convert("RGBA")
icon = icon.crop(icon.getbbox())
side = max(icon.size) + 8
square = Image.new("RGBA", (side, side))
square.paste(icon, ((side - icon.width) // 2, (side - icon.height) // 2))
square.resize((256, 256), Image.Resampling.NEAREST).save(root / "src" / "critters.ico", sizes=[(n, n) for n in (16, 24, 32, 48, 64, 256)])
card = Image.new("RGB", (640, 640), (110, 140, 170))
big = square.resize((480, 480), Image.Resampling.NEAREST)
card.paste(big, (80, 80), big)
card.save(root / ".claude-plugin" / "icon.png", optimize=True)
'@ | Out-File "$frames\join.py" -Encoding ascii
python "$frames\join.py" $frames $root
if ($LASTEXITCODE -ne 0) { throw 'Could not join the pictures' }
Remove-Item $frames -Recurse
Write-Host 'Drew docs\demo.gif, src\critters.ico and .claude-plugin\icon.png'
