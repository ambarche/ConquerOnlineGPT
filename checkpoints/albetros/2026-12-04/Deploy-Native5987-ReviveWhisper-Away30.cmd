@echo off
setlocal
cd /d "%~dp0"
powershell.exe -NoProfile -Command "$ErrorActionPreference='Stop'; if(Get-Process -Name 'Conquer','Albetros.Game','Albetros.Login','StartAlbetros*' -ErrorAction SilentlyContinue){throw 'Close clients and stop existing launcher normally first'}; if(Get-NetTCPConnection -State Listen -LocalPort 5816,9959,9960 -ErrorAction SilentlyContinue){throw 'Target ports are still busy'}"
if errorlevel 1 exit /b 1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\Set-Native5987-AwayTest.ps1" -Mode Test
if errorlevel 1 exit /b 1
call ".\Deploy-Native5987-ReviveWhisper.cmd"
exit /b %errorlevel%
