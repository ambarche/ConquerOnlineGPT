@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\Add-ClanTables.ps1" -GuildArsenal
echo.
pause
