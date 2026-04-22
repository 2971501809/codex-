@echo off
setlocal
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0CodexHistorySync.ps1" -Mode Restore
echo.
pause
