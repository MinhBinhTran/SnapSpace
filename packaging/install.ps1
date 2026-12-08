param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA "Programs\SnapSpace"),
    [switch]$EnableStartup,
    [switch]$ForceStop,
    [switch]$SkipSystemRegistration
)

$ErrorActionPreference = "Stop"

function Assert-NoReparsePointsInHierarchy {
    param([string]$FullPath)

    $probe = $FullPath
    $root = [System.IO.Path]::GetPathRoot($FullPath).TrimEnd('\', '/')
    while (-not [string]::IsNullOrWhiteSpace($probe) -and $probe.TrimEnd('\', '/') -ne $root) {
        if (Test-Path -LiteralPath $probe) {
            $item = Get-Item -LiteralPath $probe -Force
            if (($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) {
                throw "Tu choi duong dan co symlink/junction tai: '$probe'."
            }
        }
        $parent = Split-Path -Parent $probe
        if ($parent -eq $probe) { break }
        $probe = $parent
    }
}

function Assert-SafeTargetDirectory {
    param([string]$PathValue)

    if ([string]::IsNullOrWhiteSpace($PathValue)) {
        throw "Duong dan cai dat khong duoc de trong."
    }

    if ($PathValue -match '(^|[\\/])\.\.([\\/]|$)') {
        throw "Tu choi duong dan chua path traversal ('..'): '$PathValue'."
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

    foreach ($p in $protected) {
        if ([string]::Equals($full, $p, [StringComparison]::OrdinalIgnoreCase)) {
            throw "Tu choi thu muc he thong/nguoi dung: '$full'."
        }
    }

    Assert-NoReparsePointsInHierarchy -FullPath $full

    if (Test-Path -LiteralPath $full) {
        $item = Get-Item -LiteralPath $full -Force
        if (-not $item.PSIsContainer) {
            throw "Duong dan dich khong phai la thu muc: '$full'."
        }

        $children = @(Get-ChildItem -LiteralPath $full -Force)
        if ($children.Count -gt 0) {
            $manifestPath = Join-Path $full ".snapspace-install-manifest.json"
            $exePath = Join-Path $full "SnapSpace.App.exe"
            if (-not (Test-Path -LiteralPath $manifestPath) -or -not (Test-Path -LiteralPath $exePath)) {
                throw "Thu muc '$full' khong trong va khong phai ban cai dat SnapSpace hop le. Tu choi ghi de."
            }

            try {
                $existingManifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
                if ($existingManifest.product -ne "SnapSpace" -or [int]$existingManifest.schemaVersion -lt 2) {
                    throw "Manifest cu khong ho tro nang cap tu dong an toan."
                }
            } catch {
                throw "Khong the xac minh quyen so huu SnapSpace tai '$full': $($_.Exception.Message)"
            }
        }
    }

    return $full
}

function Stop-RunningSnapSpaceGracefully {
    param(
        [string]$ExistingExePath,
        [switch]$AllowForceKill
    )

    $procs = @(Get-Process -Name "SnapSpace.App" -ErrorAction SilentlyContinue | Where-Object {
        try {
            $_.MainModule -and [string]::Equals(
                [System.IO.Path]::GetFullPath($_.MainModule.FileName),
                [System.IO.Path]::GetFullPath($ExistingExePath),
                [StringComparison]::OrdinalIgnoreCase)
        } catch {
            $false
        }
    })

    if ($procs.Count -eq 0) {
        return
    }

    if (Test-Path -LiteralPath $ExistingExePath) {
        try {
            & $ExistingExePath --shutdown-running | Out-Null
        } catch {
            # Continue to wait check below.
        }
    }

    $deadline = [DateTime]::UtcNow.AddSeconds(5)
    while ([DateTime]::UtcNow -lt $deadline) {
        $alive = @($procs | Where-Object { -not $_.HasExited })
        if ($alive.Count -eq 0) {
            return
        }
        Start-Sleep -Milliseconds 150
    }

    if ($AllowForceKill) {
        foreach ($p in $procs) {
            if (-not $p.HasExited) {
                $p.Kill()
                $p.WaitForExit(3000) | Out-Null
            }
        }
        return
    }

    throw "SnapSpace van dang chay tai '$ExistingExePath'. Vui long chon Thoat tu khay he thong hoac dung -ForceStop."
}

$targetDir = Assert-SafeTargetDirectory -PathValue $InstallDir
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$sourceAppDir = Join-Path $scriptDir "app"
if (-not (Test-Path -LiteralPath (Join-Path $sourceAppDir "SnapSpace.App.exe"))) {
    throw "Khong tim thay SnapSpace.App.exe trong thu muc '$sourceAppDir'."
}

$exePath = Join-Path $targetDir "SnapSpace.App.exe"
Stop-RunningSnapSpaceGracefully -ExistingExePath $exePath -AllowForceKill:$ForceStop

New-Item -ItemType Directory -Path $targetDir -Force | Out-Null

$ownedFiles = New-Object System.Collections.Generic.List[string]

$sourceRootFull = [System.IO.Path]::GetFullPath($sourceAppDir).TrimEnd('\', '/')
foreach ($file in Get-ChildItem -LiteralPath $sourceAppDir -Recurse -File) {
    $rel = $file.FullName.Substring($sourceRootFull.Length).TrimStart('\', '/')
    $destFile = Join-Path $targetDir $rel
    $destParent = Split-Path -Parent $destFile
    if (-not (Test-Path -LiteralPath $destParent)) {
        New-Item -ItemType Directory -Path $destParent -Force | Out-Null
    }
    Copy-Item -LiteralPath $file.FullName -Destination $destFile -Force
    $ownedFiles.Add($rel)
}

foreach ($extra in @("uninstall.ps1", "Uninstall-SnapSpace.cmd")) {
    $src = Join-Path $scriptDir $extra
    if (Test-Path -LiteralPath $src) {
        Copy-Item -LiteralPath $src -Destination (Join-Path $targetDir $extra) -Force
        $ownedFiles.Add($extra)
    }
}

$ownedFiles.Add(".snapspace-install-manifest.json")

$manifest = @{
    schemaVersion = 2
    product = "SnapSpace"
    version = "1.0.0"
    installId = [Guid]::NewGuid().ToString("N")
    installRoot = $targetDir
    installedAtUtc = [DateTime]::UtcNow.ToString("o")
    ownedFiles = @($ownedFiles | Sort-Object -Unique)
} | ConvertTo-Json -Depth 4
Set-Content -LiteralPath (Join-Path $targetDir ".snapspace-install-manifest.json") -Value $manifest -Encoding UTF8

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
    $uninstallScript = Join-Path $targetDir "uninstall.ps1"
    Set-ItemProperty -Path $uninstallKey -Name "UninstallString" -Value "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$uninstallScript`" -InstallDir `"$targetDir`""
    Set-ItemProperty -Path $uninstallKey -Name "NoModify" -Value 1 -Type DWord
    Set-ItemProperty -Path $uninstallKey -Name "NoRepair" -Value 1 -Type DWord

    $runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
    $existingRun = (Get-ItemProperty -Path $runKey -Name "SnapSpace" -ErrorAction SilentlyContinue).SnapSpace
    if ($EnableStartup -or ($null -ne $existingRun -and $existingRun -like "*SnapSpace.App.exe*")) {
        New-Item -Path $runKey -Force | Out-Null
        Set-ItemProperty -Path $runKey -Name "SnapSpace" -Value "`"$exePath`" --minimized"
    }
}

Write-Output "SnapSpace v1.0.0 da duoc cai dat tai: $targetDir"
