@echo off
set "INSTALL_DIR=%~dp0"
if "%INSTALL_DIR:~-1%"=="\" set "INSTALL_DIR=%INSTALL_DIR:~0,-1%"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall.ps1" -InstallDir "%INSTALL_DIR%" %*
if %ERRORLEVEL% NEQ 0 (
    echo Go cai dat that bai voi ma loi %ERRORLEVEL%.
    pause
    exit /b %ERRORLEVEL%
)
echo Da go cai dat SnapSpace.
pause
