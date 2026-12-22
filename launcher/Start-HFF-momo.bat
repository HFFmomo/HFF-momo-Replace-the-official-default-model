@echo off
chcp 65001 >nul
setlocal
title HFF-momo Launcher
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0HFFMomoLauncher.ps1" %*
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" (
  echo.
  echo [HFF-momo] 启动器失败，退出码 %RC%，请查看上方提示。
  pause
)
exit /b %RC%
