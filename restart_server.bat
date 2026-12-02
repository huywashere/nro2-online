@ECHO OFF
cd /d "%~dp0"
echo Sever se tu khoi dong lai sau 5 giay...
timeout /t 5 /nobreak >nul
if exist "%~dp0run-server-bg.bat" (
    call "%~dp0run-server-bg.bat"
) else (
    call "%~dp0run.bat"
)