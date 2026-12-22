@echo off
chcp 65001 >nul
setlocal
title HFF-momo Uninstall
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0HFFMomoUninstall.ps1" %*
set "RC=%ERRORLEVEL%"
echo.
if not "%RC%"=="0" (echo [HFF-momo] 卸载失败，退出码 %RC%，请查看上方提示。)
pause
exit /b %RC%
