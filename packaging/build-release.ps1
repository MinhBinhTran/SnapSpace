$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$distDir = Join-Path $repoRoot "dist"
$stageDir = Join-Path $distDir "stage"
$portableStage = Join-Path $stageDir "portable"
$installerStage = Join-Path $stageDir "installer"
$appStage = Join-Path $installerStage "app"

if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
New-Item -ItemType Directory -Path $portableStage -Force | Out-Null
New-Item -ItemType Directory -Path $appStage -Force | Out-Null

$csproj = Join-Path $repoRoot "src\SnapSpace.App\SnapSpace.App.csproj"
& dotnet publish $csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o $appStage
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)." }

Copy-Item -Path (Join-Path $appStage "*") -Destination $portableStage -Recurse -Force
Copy-Item -Path (Join-Path $repoRoot "docs\USER_GUIDE.md") -Destination $portableStage -Force
Copy-Item -Path (Join-Path $repoRoot "docs\RELEASE_NOTES_v1.0.md") -Destination $portableStage -Force

Copy-Item -Path (Join-Path $repoRoot "packaging\install.ps1") -Destination $installerStage -Force
Copy-Item -Path (Join-Path $repoRoot "packaging\uninstall.ps1") -Destination $installerStage -Force
Copy-Item -Path (Join-Path $repoRoot "packaging\Install-SnapSpace.cmd") -Destination $installerStage -Force
Copy-Item -Path (Join-Path $repoRoot "packaging\Uninstall-SnapSpace.cmd") -Destination $installerStage -Force
Copy-Item -Path (Join-Path $repoRoot "docs\USER_GUIDE.md") -Destination $installerStage -Force
Copy-Item -Path (Join-Path $repoRoot "docs\RELEASE_NOTES_v1.0.md") -Destination $installerStage -Force

$portableZip = Join-Path $distDir "SnapSpace-1.0.0-win-x64-portable.zip"
$installerZip = Join-Path $distDir "SnapSpace-1.0.0-win-x64-installer.zip"
if (Test-Path $portableZip) { Remove-Item $portableZip -Force }
if (Test-Path $installerZip) { Remove-Item $installerZip -Force }

Compress-Archive -Path (Join-Path $portableStage "*") -DestinationPath $portableZip -CompressionLevel Optimal
Compress-Archive -Path (Join-Path $installerStage "*") -DestinationPath $installerZip -CompressionLevel Optimal

$sumsPath = Join-Path $distDir "SHA256SUMS.txt"
$h1 = (Get-FileHash -Path $portableZip -Algorithm SHA256).Hash
$h2 = (Get-FileHash -Path $installerZip -Algorithm SHA256).Hash
@(
    "$h1  SnapSpace-1.0.0-win-x64-portable.zip"
    "$h2  SnapSpace-1.0.0-win-x64-installer.zip"
) | Set-Content -Path $sumsPath -Encoding UTF8

Write-Output "Built:"
Get-Item $portableZip, $installerZip, $sumsPath | Select-Object Name, Length
