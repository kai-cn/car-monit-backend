@echo off
rem Wrapper: run sync-wsl-prod-env.ps1 with ExecutionPolicy Bypass (no secret values printed)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0sync-wsl-prod-env.ps1" %*
