@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" %*
if %ERRORLEVEL% NEQ 0 (
    echo Cai dat that bai voi ma loi %ERRORLEVEL%.
    pause
    exit /b %ERRORLEVEL%
)
echo Cai dat thanh cong!
pause
