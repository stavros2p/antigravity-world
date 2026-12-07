@echo off
if exist "%~dp0AntigravityWorld.exe" (
  start "" "%~dp0AntigravityWorld.exe"
) else (
  start "" powershell.exe -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -File "%~dp0Start-AntigravityWorld.ps1"
)
