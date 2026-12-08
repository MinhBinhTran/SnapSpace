param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA "Programs\SnapSpace"),
    [switch]$RemoveUserSettings,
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
                throw "Tu choi xoa duong dan co symlink/junction tai: '$probe'."
            }
        }
        $parent = Split-Path -Parent $probe
        if ($parent -eq $probe) { break }
        $probe = $parent
    }
}

function Assert-SafeUninstallDirectory {
    param([string]$PathValue)

    if ([string]::IsNullOrWhiteSpace($PathValue)) {
        throw "Duong dan go cai dat khong duoc de trong."
    }

    if ($PathValue -match '(^|[\\/])\.\.([\\/]|$)') {
        throw "Tu choi duong dan chua path traversal ('..'): '$PathValue'."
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

    foreach ($p in $protected) {
        if ([string]::Equals($full, $p, [StringComparison]::OrdinalIgnoreCase)) {
            throw "Tu choi xoa thu muc he thong/nguoi dung: '$full'."
        }
    }

    if (-not (Test-Path -LiteralPath $full)) {
        return $null
    }

    Assert-NoReparsePointsInHierarchy -FullPath $full

    $exePath = Join-Path $full "SnapSpace.App.exe"
    $manifestPath = Join-Path $full ".snapspace-install-manifest.json"
    if (-not (Test-Path -LiteralPath $exePath) -or -not (Test-Path -LiteralPath $manifestPath)) {
        throw "Thu muc '$full' khong phai thu muc cai dat hop le cua SnapSpace (thieu SnapSpace.App.exe hoac .snapspace-install-manifest.json)."
    }

    try {
        $manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($manifest.product -ne "SnapSpace") {
            throw "Manifest khong thuoc san pham SnapSpace."
        }
        if ([int]$manifest.schemaVersion -lt 2 -or -not $manifest.ownedFiles -or $manifest.ownedFiles.Count -eq 0) {
            throw "Manifest khong co danh sach ownedFiles hop le; tu choi xoa tu dong de bao ve du lieu."
        }
    } catch {
        throw "Khong the xac minh manifest cai dat SnapSpace tai '$full': $($_.Exception.Message)"
    }

    return @{
        Root = $full
        Manifest = $manifest
    }
}

$verified = Assert-SafeUninstallDirectory -PathValue $InstallDir
if ($null -eq $verified) {
    Write-Output "Thu muc cai dat khong ton tai: $InstallDir"
    exit 0
}

$verifiedDir = $verified.Root
$manifest = $verified.Manifest
$exePath = Join-Path $verifiedDir "SnapSpace.App.exe"

$procs = @(Get-Process -Name "SnapSpace.App" -ErrorAction SilentlyContinue | Where-Object {
    try {
        $_.MainModule -and [string]::Equals(
            [System.IO.Path]::GetFullPath($_.MainModule.FileName),
            [System.IO.Path]::GetFullPath($exePath),
            [StringComparison]::OrdinalIgnoreCase)
    } catch {
        $false
    }
})

if ($procs.Count -gt 0) {
    if (Test-Path -LiteralPath $exePath) {
        try { & $exePath --shutdown-running | Out-Null } catch {}
    }

    $deadline = [DateTime]::UtcNow.AddSeconds(5)
    while ([DateTime]::UtcNow -lt $deadline) {
        if (@($procs | Where-Object { -not $_.HasExited }).Count -eq 0) {
            break
        }
        Start-Sleep -Milliseconds 150
    }

    $stillAlive = @($procs | Where-Object { -not $_.HasExited })
    if ($stillAlive.Count -gt 0) {
        if ($ForceStop) {
            foreach ($p in $stillAlive) {
                $p.Kill()
                $p.WaitForExit(3000) | Out-Null
            }
        } else {
            throw "SnapSpace van dang chay. Vui long chon Thoat truoc khi go cai dat hoac dung -ForceStop."
        }
    }
}

if (-not $SkipSystemRegistration) {
    $shortcutPath = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\SnapSpace.lnk"
    if (Test-Path -LiteralPath $shortcutPath) {
        Remove-Item -LiteralPath $shortcutPath -Force
    }

    $runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
    if (Test-Path $runKey) {
        $runVal = (Get-ItemProperty -Path $runKey -Name "SnapSpace" -ErrorAction SilentlyContinue).SnapSpace
        if ($null -ne $runVal -and $runVal.IndexOf($verifiedDir, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
            Remove-ItemProperty -Path $runKey -Name "SnapSpace" -ErrorAction SilentlyContinue
        }
    }

    $uninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SnapSpace"
    if (Test-Path $uninstallKey) {
        $instLoc = (Get-ItemProperty -Path $uninstallKey -Name "InstallLocation" -ErrorAction SilentlyContinue).InstallLocation
        if ([string]::IsNullOrWhiteSpace($instLoc) -or [string]::Equals([System.IO.Path]::GetFullPath($instLoc).TrimEnd('\', '/'), $verifiedDir, [StringComparison]::OrdinalIgnoreCase)) {
            Remove-Item -Path $uninstallKey -Recurse -Force
        }
    }
}

$rootPrefix = $verifiedDir + [System.IO.Path]::DirectorySeparatorChar
$ownedDirs = New-Object System.Collections.Generic.HashSet[string]([StringComparer]::OrdinalIgnoreCase)

foreach ($relPath in $manifest.ownedFiles) {
    if ([string]::IsNullOrWhiteSpace($relPath) -or [System.IO.Path]::IsPathRooted($relPath) -or $relPath -match '(^|[\\/])\.\.([\\/]|$)') {
        throw "Phat hien duong dan khong an toan trong manifest: '$relPath'."
    }

    $candidate = [System.IO.Path]::GetFullPath((Join-Path $verifiedDir $relPath))
    if (-not $candidate.StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Phat hien duong dan vuot ra ngoai thu muc cai dat: '$relPath'."
    }

    if (Test-Path -LiteralPath $candidate) {
        $item = Get-Item -LiteralPath $candidate -Force
        if (($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) {
            throw "Tu choi xoa reparse point trong thu muc cai dat: '$candidate'."
        }
        if (-not $item.PSIsContainer) {
            Remove-Item -LiteralPath $candidate -Force
        }
    }

    $parent = Split-Path -Parent $candidate
    while (-not [string]::IsNullOrWhiteSpace($parent) -and $parent.StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        [void]$ownedDirs.Add($parent)
        $parent = Split-Path -Parent $parent
    }
}

foreach ($dir in ($ownedDirs | Sort-Object { $_.Length } -Descending)) {
    if (Test-Path -LiteralPath $dir) {
        if (@(Get-ChildItem -LiteralPath $dir -Force).Count -eq 0) {
            Remove-Item -LiteralPath $dir -Force
        }
    }
}

if (Test-Path -LiteralPath $verifiedDir) {
    if (@(Get-ChildItem -LiteralPath $verifiedDir -Force).Count -eq 0) {
        Remove-Item -LiteralPath $verifiedDir -Force
    }
}

if ($RemoveUserSettings) {
    $settingsDir = Join-Path $env:LOCALAPPDATA "SnapSpace"
    if (Test-Path -LiteralPath $settingsDir) {
        Assert-NoReparsePointsInHierarchy -FullPath $settingsDir
        Remove-Item -LiteralPath $settingsDir -Recurse -Force
    }
}

Write-Output "Da go cai dat SnapSpace khoi: $verifiedDir"
