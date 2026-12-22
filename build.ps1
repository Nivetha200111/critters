# Builds Critters.exe with the C# compiler that ships with Windows. Nothing to install.
param([string]$Out = "$PSScriptRoot\Critters.exe")
$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$fw\csc.exe" /nologo /optimize /warnaserror /codepage:65001 /target:winexe "/win32icon:$PSScriptRoot\src\critters.ico" "/out:$Out" "/lib:$fw\WPF" `
    /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Web.Extensions.dll /r:System.Management.dll `
    "$PSScriptRoot\src\*.cs"
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
Write-Host 'Built Critters.exe'
