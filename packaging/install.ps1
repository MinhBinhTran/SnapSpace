param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA "Programs\SnapSpace"),
    [switch]$EnableStartup,
    [switch]$SkipSystemRegistration
)

$ErrorActionPreference = "Stop"
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$sourceAppDir = Join-Path $scriptDir "app"
if (-not (Test-Path (Join-Path $sourceAppDir "SnapSpace.App.exe"))) {
    throw "Khong tim thay SnapSpace.App.exe trong thu muc '$sourceAppDir'."
}

# Stop running SnapSpace instance if upgrading in-place.
Get-Process -Name "SnapSpace.App" -ErrorAction SilentlyContinue | ForEach-Object {
    $_.CloseMainWindow() | Out-Null
    if (-not $_.WaitForExit(3000)) { $_.Kill() }
}

New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
Copy-Item -Path (Join-Path $sourceAppDir "*") -Destination $InstallDir -Recurse -Force
Copy-Item -Path (Join-Path $scriptDir "uninstall.ps1") -Destination (Join-Path $InstallDir "uninstall.ps1") -Force
Copy-Item -Path (Join-Path $scriptDir "Uninstall-SnapSpace.cmd") -Destination (Join-Path $InstallDir "Uninstall-SnapSpace.cmd") -Force

$exePath = Join-Path $InstallDir "SnapSpace.App.exe"

if (-not $SkipSystemRegistration) {
    $startMenuDir = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs"
    New-Item -ItemType Directory -Path $startMenuDir -Force | Out-Null
    $shortcutPath = Join-Path $startMenuDir "SnapSpace.lnk"

    $ws = New-Object -ComObject WScript.Shell
    $sc = $ws.CreateShortcut($shortcutPath)
    $sc.TargetPath = $exePath
    $sc.WorkingDirectory = $InstallDir
    $sc.Description = "SnapSpace - Sap xep cua so theo bo cuc co khoang cach"
    $sc.IconLocation = "$exePath,0"
    $sc.Save()

    $uninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SnapSpace"
    New-Item -Path $uninstallKey -Force | Out-Null
    Set-ItemProperty -Path $uninstallKey -Name "DisplayName" -Value "SnapSpace"
    Set-ItemProperty -Path $uninstallKey -Name "DisplayVersion" -Value "1.0.0"
    Set-ItemProperty -Path $uninstallKey -Name "Publisher" -Value "SnapSpace"
    Set-ItemProperty -Path $uninstallKey -Name "InstallLocation" -Value $InstallDir
    Set-ItemProperty -Path $uninstallKey -Name "DisplayIcon" -Value $exePath
    Set-ItemProperty -Path $uninstallKey -Name "UninstallString" -Value "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $InstallDir 'uninstall.ps1')`""
    Set-ItemProperty -Path $uninstallKey -Name "NoModify" -Value 1 -Type DWord
    Set-ItemProperty -Path $uninstallKey -Name "NoRepair" -Value 1 -Type DWord

    if ($EnableStartup) {
        $runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
        New-Item -Path $runKey -Force | Out-Null
        Set-ItemProperty -Path $runKey -Name "SnapSpace" -Value "`"$exePath`" --minimized"
    }
}

Write-Output "SnapSpace v1.0.0 da duoc cai dat tai: $InstallDir"
