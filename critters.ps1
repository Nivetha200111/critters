# Starts and stops the critters. The plugin's own folder is replaced on every update, so the built app,
# its settings and your own version of the source live in .critters in your user folder.
#   critters.ps1 start       build if needed, then show the critters
#   critters.ps1 stop        close them
#   critters.ps1 status      say what is running and from which source
#   critters.ps1 customize   make your own copy of the source; from then on, start builds that one
#   critters.ps1 autostart   start them whenever you sign in to Windows; autostart-off undoes it
#   critters.ps1 test        build the source in use and check it against made-up sessions (needs Python 3)
param([ValidateSet('start', 'stop', 'status', 'customize', 'autostart', 'autostart-off', 'test')][string]$Do = 'start', [string]$Folder = "$HOME\.critters")
$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { Write-Host 'Critters only runs on Windows.'; exit 1 }
if ($Do -in 'start', 'customize') { New-Item -ItemType Directory -Force $Folder | Out-Null }
$Folder = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Folder)
$exe = "$Folder\Critters.exe"
$stamp = "$Folder\built-from.txt"
$own = "$Folder\source"
$shortcut = Join-Path ([Environment]::GetFolderPath('Startup')) 'Critters.lnk'
$source = if (Test-Path "$own\build.ps1") { $own } else { $PSScriptRoot }

function Get-Running { Get-Process Critters -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } }
function Get-Fingerprint {
    $files = @("$source\build.ps1") + @(Get-ChildItem "$source\src" -File | Sort-Object Name | ForEach-Object FullName)
    ($files | ForEach-Object { (Get-FileHash $_).Hash }) -join ' '
}
function Stop-Critters {
    $running = @(Get-Running)
    $running | ForEach-Object { Stop-Process -Id $_.Id; $null = $_.WaitForExit(5000) }
    $running.Count -gt 0
}

switch ($Do) {
    'start' {
        $now = Get-Fingerprint
        $built = if (Test-Path $stamp) { (Get-Content $stamp -Raw).Trim() }
        if (!(Test-Path $exe) -or $now -ne $built) {
            # Build beside the old one first, so that a mistake in the source leaves the old critters running.
            & "$source\build.ps1" -Out "$Folder\Critters.new.exe"
            $null = Stop-Critters
            Move-Item "$Folder\Critters.new.exe" $exe -Force
            Set-Content $stamp $now
        }
        elseif (Get-Running) { Write-Host 'The critters are already out.'; break }
        Start-Process $exe -WorkingDirectory $Folder
        Start-Sleep 3
        if (Get-Running) { Write-Host 'The critters are out. Right-click one for its menu.' }
        elseif (Get-Process Critters -ErrorAction SilentlyContinue) { Write-Host 'Another copy of Critters is already running, so this one closed again. Quit that one from its right-click menu first.'; exit 1 }
        else { Write-Host 'Critters started but closed again.'; exit 1 }
    }
    'stop' { if (Stop-Critters) { Write-Host 'The critters went home.' } else { Write-Host 'No critters were out.' } }
    'status' {
        Write-Host "Running: $(@(Get-Running).Count -gt 0)"
        Write-Host "Source:  $source $(if ($source -eq $own) { '(your own version)' } else { '(the plugin''s)' })"
        Write-Host "Folder:  $Folder"
        Write-Host "Starts with Windows: $(Test-Path $shortcut)"
        if (Test-Path "$Folder\critters-settings.txt.error.txt") { Write-Host "Last problem: $Folder\critters-settings.txt.error.txt" }
    }
    'customize' {
        if ($source -eq $own) { Write-Host "Your own version is already in $own" }
        else {
            New-Item -ItemType Directory $own | Out-Null
            foreach ($item in 'src', 'test', 'docs', 'build.ps1', 'README.md', 'LICENSE') { Copy-Item "$PSScriptRoot\$item" $own -Recurse }
            Write-Host "Your own version is now in $own"
        }
    }
    'autostart' {
        if (!(Test-Path $exe)) { Write-Host 'Start the critters once first, so that they are built.'; exit 1 }
        $link = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcut)
        $link.TargetPath = $exe
        $link.WorkingDirectory = $Folder
        $link.Description = 'Critters'
        $link.Save()
        Write-Host 'The critters will come out whenever you sign in to Windows.'
    }
    'autostart-off' {
        if (Test-Path $shortcut) { Remove-Item $shortcut; Write-Host 'The critters will no longer start with Windows.' }
        else { Write-Host 'The critters were not set to start with Windows.' }
    }
    'test' {
        & "$source\build.ps1"
        & "$source\test\run.ps1"
        exit $LASTEXITCODE
    }
}
