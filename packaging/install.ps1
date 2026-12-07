param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA "Programs\SnapSpace"),
    [switch]$EnableStartup,
    [switch]$ForceStop,
    [switch]$SkipSystemRegistration
)

$ErrorActionPreference = "Stop"

function Assert-SafeTargetDirectory {
    param([string]$PathValue)

    if ([string]::IsNullOrWhiteSpace($PathValue)) {
        throw "Duong dan cai dat khong duoc de trong."
    }

    $full = [System.IO.Path]::GetFullPath($PathValue).TrimEnd('\', '/')
    $root = [System.IO.Path]::GetPathRoot($full).TrimEnd('\', '/')
    if ($full -eq $root -or $full.Length -le 3) {
        throw "Tu choi duong dan goc o dia: '$full'."
    }

    $protected = @(
        $env:SystemRoot,
        $env:ProgramFiles,
        ${env:ProgramFiles(x86)},
        $env:ProgramData,
        $env:USERPROFILE,
        $env:APPDATA,
        $env:LOCALAPPDATA
    ) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) } | ForEach-Object {
        [System.IO.Path]::GetFullPath($_).TrimEnd('\', '/')
    }

    if ($protected -contains $full) {
        throw "Tu choi thu muc he thong/nguoi dung: '$full'."
    }

    if (Test-Path $full) {
        $item = Get-Item -LiteralPath $full -Force
        if (($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) {
            throw "Tu choi symlink/junction khong an toan tai: '$full'."
        }
    }

    return $full
}

function Stop-RunningSnapSpaceGracefully {
    param(
        [string]$ExistingExePath,
        [switch]$AllowForceKill
    )

    $procs = @(Get-Process -Name "SnapSpace.App" -ErrorAction SilentlyContinue)
    if ($procs.Count -eq 0) {
        return
    }

    if (Test-Path $ExistingExePath) {
        try {
            & $ExistingExePath --shutdown-running | Out-Null
        } catch {
            # Continue to wait check below.
        }
    }

    $deadline = [DateTime]::UtcNow.AddSeconds(5)
    while ([DateTime]::UtcNow -lt $deadline) {
        $alive = @(Get-Process -Name "SnapSpace.App" -ErrorAction SilentlyContinue)
        if ($alive.Count -eq 0) {
            return
        }
        Start-Sleep -Milliseconds 150
    }

    if ($AllowForceKill) {
        Get-Process -Name "SnapSpace.App" -ErrorAction SilentlyContinue | ForEach-Object {
            $_.Kill()
            $_.WaitForExit(3000) | Out-Null
        }
        return
    }

    throw "SnapSpace van dang chay va chua thoat kip. Vui long chon Thoat tu khay he thong hoac dung -ForceStop."
}

$targetDir = Assert-SafeTargetDirectory -PathValue $InstallDir
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$sourceAppDir = Join-Path $scriptDir "app"
if (-not (Test-Path (Join-Path $sourceAppDir "SnapSpace.App.exe"))) {
    throw "Khong tim thay SnapSpace.App.exe trong thu muc '$sourceAppDir'."
}

$exePath = Join-Path $targetDir "SnapSpace.App.exe"
Stop-RunningSnapSpaceGracefully -ExistingExePath $exePath -AllowForceKill:$ForceStop

New-Item -ItemType Directory -Path $targetDir -Force | Out-Null
Copy-Item -Path (Join-Path $sourceAppDir "*") -Destination $targetDir -Recurse -Force
Copy-Item -Path (Join-Path $scriptDir "uninstall.ps1") -Destination (Join-Path $targetDir "uninstall.ps1") -Force
Copy-Item -Path (Join-Path $scriptDir "Uninstall-SnapSpace.cmd") -Destination (Join-Path $targetDir "Uninstall-SnapSpace.cmd") -Force

$manifest = @{
    product = "SnapSpace"
    version = "1.0.0"
    installedAtUtc = [DateTime]::UtcNow.ToString("o")
} | ConvertTo-Json
Set-Content -Path (Join-Path $targetDir ".snapspace-install-manifest.json") -Value $manifest -Encoding UTF8

if (-not $SkipSystemRegistration) {
    $startMenuDir = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs"
    New-Item -ItemType Directory -Path $startMenuDir -Force | Out-Null
    $shortcutPath = Join-Path $startMenuDir "SnapSpace.lnk"

    $ws = New-Object -ComObject WScript.Shell
    $sc = $ws.CreateShortcut($shortcutPath)
    $sc.TargetPath = $exePath
    $sc.WorkingDirectory = $targetDir
    $sc.Description = "SnapSpace - Sap xep cua so theo bo cuc co khoang cach"
    $sc.IconLocation = "$exePath,0"
    $sc.Save()

    $uninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SnapSpace"
    New-Item -Path $uninstallKey -Force | Out-Null
    Set-ItemProperty -Path $uninstallKey -Name "DisplayName" -Value "SnapSpace"
    Set-ItemProperty -Path $uninstallKey -Name "DisplayVersion" -Value "1.0.0"
    Set-ItemProperty -Path $uninstallKey -Name "Publisher" -Value "SnapSpace"
    Set-ItemProperty -Path $uninstallKey -Name "InstallLocation" -Value $targetDir
    Set-ItemProperty -Path $uninstallKey -Name "DisplayIcon" -Value $exePath
    Set-ItemProperty -Path $uninstallKey -Name "UninstallString" -Value "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $targetDir 'uninstall.ps1')`""
    Set-ItemProperty -Path $uninstallKey -Name "NoModify" -Value 1 -Type DWord
    Set-ItemProperty -Path $uninstallKey -Name "NoRepair" -Value 1 -Type DWord

    if ($EnableStartup) {
        $runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
        New-Item -Path $runKey -Force | Out-Null
        Set-ItemProperty -Path $runKey -Name "SnapSpace" -Value "`"$exePath`" --minimized"
    }
}

Write-Output "SnapSpace v1.0.0 da duoc cai dat tai: $targetDir"
