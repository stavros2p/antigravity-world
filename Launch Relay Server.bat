@echo off
title Antigravity World - 8-Player Room Relay
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0relay-server.ps1" -Port 45888 -BindHost 0.0.0.0
pause
