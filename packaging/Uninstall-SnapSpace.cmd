@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall.ps1" %*
if %ERRORLEVEL% NEQ 0 (
    echo Go cai dat that bai voi ma loi %ERRORLEVEL%.
    pause
    exit /b %ERRORLEVEL%
)
echo Da go cai dat SnapSpace.
pause
