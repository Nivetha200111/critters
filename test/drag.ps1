# Moves and clicks critters by driving the app's own code (never the real mouse), and prints where they end up.
# usage: powershell -STA -File test\drag.ps1
param($Exe = "$PSScriptRoot\..\Critters.exe", $FakeHome = "$PSScriptRoot\out\drag")
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$sess="$FakeHome\.claude\sessions"; New-Item -ItemType Directory -Force $sess | Out-Null
$t=[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
1..3|%{ (@{pid=$PID;sessionId="s$_";name="critter $_";cwd='C:\x';status=$(if($_ -eq 2){'waiting'}else{'busy'});startedAt=$t-9000000+$_;statusUpdatedAt=$t}|ConvertTo-Json -Compress)|Set-Content "$sess\$_.json" -Encoding ascii }
"4;0;800;400;0`n" | Set-Content "$FakeHome\critters-settings.txt" -Encoding ascii
$asm=[Reflection.Assembly]::LoadFrom((Resolve-Path $Exe).Path); $T=$asm.GetType('Critters.App'); $f=[Reflection.BindingFlags]'NonPublic,Public,Instance'
$app=$T.GetConstructors($f)[0].Invoke(@([string]$FakeHome))
function Get-F($o,$n){ $o.GetType().GetField($n,$f).GetValue($o) }
function Call($n,$a){ $T.GetMethod($n,$f).Invoke($app,$a) | Out-Null }
$script:step=0
function Where-All($label){ $ps=Get-F $app 'perches'; "$label : "+((@($ps.Keys|Sort-Object)|%{ $q=$ps[$_]; $v=Get-F $q 'View'; $w=Get-F $q 'Window'; "$_=($([math]::Round($w.Left)),$([math]::Round($w.Top+$v.Above)))$(if($v.Calling){' calling'})" }) -join '  ') }
function Grab($id,$all){ $q=(Get-F $app 'perches')[$id]; $w=Get-F $q 'Window'; $v=Get-F $q 'View'; $T.GetField('held',$f).SetValue($app,$q); $T.GetField('moving',$f).SetValue($app,$false); $T.GetField('everyone',$f).SetValue($app,$all); $T.GetField('grabbed',$f).SetValue($app,[Windows.Point]::new(500,500)); $T.GetField('heldFrom',$f).SetValue($app,[Windows.Point]::new($w.Left,$w.Top+$v.Above)) }
$out=New-Object Collections.ArrayList
$timer=New-Object Windows.Threading.DispatcherTimer; $timer.Interval=[TimeSpan]::FromSeconds(1.5)
$timer.Add_Tick({ try{ switch($script:step++){
 0 { [void]$out.Add((Where-All 'start           ')) }
 1 { Grab 'claude-s2' $false; Call 'Drag' @([Windows.Point]::new(400,350)); [void]$out.Add("held pose: $((Get-F (Get-F (Get-F $app 'perches')['claude-s2'] 'View') 'Sprite').Held)"); Call 'Drop' @($true); [void]$out.Add((Where-All 's2 by -100,-150 ')) }
 2 { Grab 'claude-s1' $true; Call 'Drag' @([Windows.Point]::new(450,480)); Call 'Drop' @($true); [void]$out.Add((Where-All 'all by -50,-20  ')) }
 3 { $q=(Get-F $app 'perches')['claude-s2']; $w=Get-F $q 'Window'; foreach($ev in [Windows.UIElement]::MouseLeftButtonDownEvent,[Windows.UIElement]::MouseLeftButtonUpEvent){ $e=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left); $e.RoutedEvent=$ev; $w.RaiseEvent($e) }; [void]$out.Add((Where-All 'clicked s2      ')) }
 4 { [void]$out.Add('saved: '+((Get-Content "$FakeHome\critters-settings.txt") -join ' | ')); [Windows.Application]::Current.Shutdown() } } }catch{ [void]$out.Add("ERROR $_"); [Windows.Application]::Current.Shutdown() } })
$timer.Start(); Call 'Run' @(); $out
