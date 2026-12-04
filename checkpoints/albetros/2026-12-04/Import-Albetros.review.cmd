@echo off
setlocal
title Albetros - isolated database import
echo Albetros database validation - MySQL 8.4
echo Original backup remains unchanged. A new database will be created.
rem Original pre-marker new-schema import only. Never use as a recovery restore.
set "IMPORT_SQL=%~dp0Import-Albetros.sql"
powershell.exe -NoProfile -Command "$ErrorActionPreference='Stop'; if ((Get-FileHash -LiteralPath $env:IMPORT_SQL -Algorithm SHA256).Hash -ne '219D986CFC90A38C8DB38A5F10EE288876AA29993BED3A8014AA38B00E8803CF') { exit 1 }; exit 0"
if errorlevel 1 (
 echo Import artifact mismatch. No database changes made.
 exit /b 1
)
echo Enter the MySQL root password at the prompt. It will not be displayed.
"C:\Program Files\MySQL\MySQL Server 8.4\bin\mysql.exe" --no-defaults --no-login-paths --protocol=TCP --host=127.0.0.1 --port=3306 --user=root --password --binary-mode --local-infile=0 --default-character-set=utf8mb4 --batch < "%~dp0Import-Albetros.sql" > "%~dp0import-result.log"
set "RESULT=%ERRORLEVEL%"
> "%~dp0import-exit.txt" echo %RESULT%
if not "%RESULT%"=="0" (
 echo Import stopped. Do not rerun or drop the database.
 echo Exit code: %RESULT%
) else (
 type "%~dp0import-result.log"
 echo Import finished successfully.
)
pause
