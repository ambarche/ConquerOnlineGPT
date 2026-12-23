@echo off
title Classic Evolution - package for a player
set "address="
set /p "address=Address of this PC for the players, for example 192.168.1.20 (only Enter: without an address): "
if defined address (powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\New-PlayerPackage.ps1" -ServerAddress "%address%") else (powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\New-PlayerPackage.ps1")
echo.
pause
