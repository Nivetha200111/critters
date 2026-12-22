# Runs Critters.exe on made-up sessions from every agent, checks what it makes of them, and draws them all.
# usage: test\run.ps1 [work folder]     Needs Python 3. Pictures end up in the work folder.
param([string]$Work = "$PSScriptRoot\out")
$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot '..\Critters.exe'
New-Item -ItemType Directory -Force $Work | Out-Null
$Work = (Resolve-Path $Work).Path
$fakeHome = Join-Path $Work 'home'
$expected = python "$PSScriptRoot\make_fixtures.py" $fakeHome $PID
if ($LASTEXITCODE -ne 0) { throw 'Could not write the made-up sessions' }

# A stand-in for Docker's sbx.exe: "ls" prints a list, anything else just keeps running for a while.
$sbx = "$fakeHome\AppData\Local\DockerSandboxes\bin"
@'
using System; using System.IO;
class F { static void Main(string[] a) { if (a[0] == "ls") Console.Write(File.ReadAllText(AppDomain.CurrentDomain.BaseDirectory + "ls.json")); else System.Threading.Thread.Sleep(20000); } }
'@ | Out-File "$Work\sbx.cs" -Encoding utf8
if (!(Test-Path "$sbx\sbx.exe")) { & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo "/out:$sbx\sbx.exe" "$Work\sbx.cs" }
$busy = Start-Process "$sbx\sbx.exe" 'exec -it sd-want-running claude' -WindowStyle Hidden -PassThru

$failed = $false
Remove-Item "$Work\list.txt", "$Work\all.png", "$Work\hidden.png" -ErrorAction SilentlyContinue
$jobs = "--list `"$Work\list.txt`"", "--snapshot `"$Work\all.png`"", "--hide-names --snapshot `"$Work\hidden.png`"" |
    ForEach-Object { $p = Start-Process $exe "--dir `"$fakeHome`" $_" -PassThru; $null = $p.Handle; $p }
foreach ($j in $jobs) {
    if (!$j.WaitForExit(40000)) { $j.Kill(); $failed = $true; Write-Host 'FAIL: Critters.exe took too long' }
    elseif ($j.ExitCode -ne 0) { $failed = $true; Write-Host "FAIL: Critters.exe stopped with code $($j.ExitCode)" }
}
if (!$busy.HasExited) { $busy.Kill() }
foreach ($f in 'list.txt', 'all.png', 'hidden.png') { if (!(Test-Path "$Work\$f")) { $failed = $true; Write-Host "FAIL: no $f" } }
if ($failed) { exit 1 }
python "$PSScriptRoot\check.py" "$Work\list.txt" $expected.Split(' ')[0]
exit $LASTEXITCODE
