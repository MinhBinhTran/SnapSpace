param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA "Programs\SnapSpace"),
    [switch]$RemoveUserSettings,
    [switch]$SkipSystemRegistration
)

$ErrorActionPreference = "Stop"

Get-Process -Name "SnapSpace.App" -ErrorAction SilentlyContinue | ForEach-Object {
    $_.CloseMainWindow() | Out-Null
    if (-not $_.WaitForExit(3000)) { $_.Kill() }
}

if (-not $SkipSystemRegistration) {
    $shortcutPath = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\SnapSpace.lnk"
    if (Test-Path $shortcutPath) {
        Remove-Item -Path $shortcutPath -Force
    }

    $runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
    if (Test-Path $runKey) {
        Remove-ItemProperty -Path $runKey -Name "SnapSpace" -ErrorAction SilentlyContinue
    }

    $uninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SnapSpace"
    if (Test-Path $uninstallKey) {
        Remove-Item -Path $uninstallKey -Recurse -Force
    }
}

if (Test-Path $InstallDir) {
    Remove-Item -Path $InstallDir -Recurse -Force
}

if ($RemoveUserSettings) {
    $settingsDir = Join-Path $env:LOCALAPPDATA "SnapSpace"
    if (Test-Path $settingsDir) {
        Remove-Item -Path $settingsDir -Recurse -Force
    }
}

Write-Output "Da go cai dat SnapSpace khoi: $InstallDir"
