@echo off
chcp 65001 >nul
title Nexus NAS - 停止服务

echo.
echo ╔══════════════════════════════════════════════════════════════╗
echo ║                    Nexus NAS 停止服务                        ║
echo ╚══════════════════════════════════════════════════════════════╝
echo.

echo 正在停止后端服务...
taskkill /F /IM "dotnet.exe" /FI "WINDOWTITLE eq Nexus*" >nul 2>&1

echo 正在停止前端服务...
taskkill /F /IM "node.exe" /FI "WINDOWTITLE eq Nexus*" >nul 2>&1

:: 清理可能残留的进程
for /f "tokens=5" %%a in ('netstat -aon ^| findstr ":5000"') do (
    taskkill /F /PID %%a >nul 2>&1
)
for /f "tokens=5" %%a in ('netstat -aon ^| findstr ":3000"') do (
    taskkill /F /PID %%a >nul 2>&1
)

echo.
echo √ 所有服务已停止
echo.
pause
