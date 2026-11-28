@echo off
setlocal

set "SCRIPT=%~dp0scripts\emergency-restore-network.ps1"

net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Trazi se Administrator dozvola...
    powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath powershell.exe -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File','%SCRIPT%') -Verb RunAs"
    exit /b
)

powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%"
pause
