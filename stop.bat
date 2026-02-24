@echo off
chcp 65001 >nul
title Nexus NAS - 停止服务

echo.
echo ╔══════════════════════════════════════════════════════════════╗
echo ║                    Nexus NAS 停止服务                        ║
echo ╚══════════════════════════════════════════════════════════════╝
echo.

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\stop-services.ps1"

echo.
pause
