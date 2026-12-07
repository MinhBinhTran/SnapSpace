param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA "Programs\SnapSpace"),
    [switch]$RemoveUserSettings,
    [switch]$ForceStop,
    [switch]$SkipSystemRegistration
)

$ErrorActionPreference = "Stop"

function Assert-SafeUninstallDirectory {
    param([string]$PathValue)

    if ([string]::IsNullOrWhiteSpace($PathValue)) {
        throw "Duong dan go cai dat khong duoc de trong."
    }

    $full = [System.IO.Path]::GetFullPath($PathValue).TrimEnd('\', '/')
    $root = [System.IO.Path]::GetPathRoot($full).TrimEnd('\', '/')
    if ($full -eq $root -or $full.Length -le 3) {
        throw "Tu choi go cai dat tai goc o dia: '$full'."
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
        throw "Tu choi xoa thu muc he thong/nguoi dung: '$full'."
    }

    if (-not (Test-Path $full)) {
        return $null
    }

    $item = Get-Item -LiteralPath $full -Force
    if (($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) {
        throw "Tu choi xoa symlink/junction khong an toan tai: '$full'."
    }

    $exePath = Join-Path $full "SnapSpace.App.exe"
    $manifestPath = Join-Path $full ".snapspace-install-manifest.json"
    if (-not (Test-Path $exePath) -or -not (Test-Path $manifestPath)) {
        throw "Thu muc '$full' khong phai thu muc cai dat hop le cua SnapSpace (thieu SnapSpace.App.exe hoac .snapspace-install-manifest.json)."
    }

    try {
        $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
        if ($manifest.product -ne "SnapSpace") {
            throw "Manifest khong thuoc san pham SnapSpace."
        }
    } catch {
        throw "Khong the xac minh manifest cai dat SnapSpace tai '$full': $($_.Exception.Message)"
    }

    return $full
}

$verifiedDir = Assert-SafeUninstallDirectory -PathValue $InstallDir

$procs = @(Get-Process -Name "SnapSpace.App" -ErrorAction SilentlyContinue)
if ($procs.Count -gt 0) {
    if ($null -ne $verifiedDir) {
        $exePath = Join-Path $verifiedDir "SnapSpace.App.exe"
        if (Test-Path $exePath) {
            try { & $exePath --shutdown-running | Out-Null } catch {}
        }
    }

    $deadline = [DateTime]::UtcNow.AddSeconds(5)
    while ([DateTime]::UtcNow -lt $deadline) {
        if (@(Get-Process -Name "SnapSpace.App" -ErrorAction SilentlyContinue).Count -eq 0) {
            break
        }
        Start-Sleep -Milliseconds 150
    }

    if (@(Get-Process -Name "SnapSpace.App" -ErrorAction SilentlyContinue).Count -gt 0) {
        if ($ForceStop) {
            Get-Process -Name "SnapSpace.App" -ErrorAction SilentlyContinue | ForEach-Object {
                $_.Kill()
                $_.WaitForExit(3000) | Out-Null
            }
        } else {
            throw "SnapSpace van dang chay. Vui long chon Thoat truoc khi go cai dat hoac dung -ForceStop."
        }
    }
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

if ($null -ne $verifiedDir -and (Test-Path $verifiedDir)) {
    Remove-Item -LiteralPath $verifiedDir -Recurse -Force
}

if ($RemoveUserSettings) {
    $settingsDir = Join-Path $env:LOCALAPPDATA "SnapSpace"
    if (Test-Path $settingsDir) {
        Remove-Item -LiteralPath $settingsDir -Recurse -Force
    }
}

Write-Output "Da go cai dat SnapSpace khoi: $InstallDir"
