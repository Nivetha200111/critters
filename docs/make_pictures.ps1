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

# Agent, mood, name, hat, question
$cast = @(
    @('Claude', 'Typing', 'Bake the cookie shop', 4), @('Codex', 'Running', 'Teach the robot to wave', 7), @('Claude', 'Waiting', 'Paint the fence', 2, 'Blue or green?'),
    @('Gemini', 'Thinking', 'Name all the stars', 0), @('Docker', 'Running', 'tidy-the-harbour', 0), @('Grok', 'Reading', 'Library Bot', 5),
    @('Claude', 'Team', 'Plan a picnic', 6), @('Antigravity', 'Web', 'Where do kites go?', 1), @('Codex', 'Done', 'Fix the squeaky door', 3), @('Claude', 'Sleeping', 'Count the sheep', 0))
$stage = New-Object Windows.Controls.WrapPanel
$phase = 0
$critters = foreach ($c in $cast) {
    $s = New-Object Critters.Session
    $s.Kind = $c[0]; $s.Id = $c[2]; $s.Name = $c[2]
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

# The icon: one critter with a sprout, cut out close.
$k = New-Object Critters.Sprite
$k.Px = 10; $k.Age = 100; $k.Frame = 5; $k.Mood = 'Idle'; $k.Kind = 'Claude'
$k.Measure((New-Object Windows.Size 260, 240)); $k.Arrange((New-Object Windows.Rect 0, 0, 260, 240)); $k.UpdateLayout()
Save-Picture $k 260 240 $null "$frames\icon.png"

@'
import sys
from pathlib import Path
from PIL import Image
frames, root = Path(sys.argv[1]), Path(sys.argv[2])
shots = [Image.open(f).convert("RGB") for f in sorted(frames.glob("[0-9]*.png"))]
palette = shots[0].quantize(128)
shots = [s.quantize(palette=palette, dither=Image.Dither.NONE) for s in shots]
shots[0].save(root / "docs" / "demo.gif", save_all=True, append_images=shots[1:], duration=100, loop=0, optimize=True)
icon = Image.open(frames / "icon.png").convert("RGBA").crop((50, 85, 210, 240))
square = Image.new("RGBA", (160, 160))
square.paste(icon, (0, 5))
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
