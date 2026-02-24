@echo off
chcp 65001 >nul
title Nexus NAS - 一键启动

echo.
echo ╔══════════════════════════════════════════════════════════════╗
echo ║                    Nexus NAS 一键启动                        ║
echo ║                  现代化个人云存储系统                        ║
echo ╚══════════════════════════════════════════════════════════════╝
echo.

:: 检查 .NET SDK
echo [1/4] 检查 .NET SDK...
dotnet --version >nul 2>&1
if errorlevel 1 (
    echo [错误] 未找到 .NET SDK，请先安装 .NET 10 SDK
    echo 下载地址: https://dotnet.microsoft.com/download
    pause
    exit /b 1
)
echo       √ .NET SDK 已安装

:: 检查 Node.js
echo [2/4] 检查 Node.js...
node --version >nul 2>&1
if errorlevel 1 (
    echo [错误] 未找到 Node.js，请先安装 Node.js 18+
    echo 下载地址: https://nodejs.org/
    pause
    exit /b 1
)
echo       √ Node.js 已安装

:: 安装前端依赖
echo [3/4] 检查前端依赖...
if not exist "frontend\node_modules" (
    echo       正在安装前端依赖，请稍候...
    cd frontend
    call npm install
    cd ..
)
echo       √ 前端依赖已就绪

:: 停止旧服务（避免 DLL 锁定）
powershell -NoProfile -Command "Get-NetTCPConnection -LocalPort 5000,3200 -State Listen -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.OwningProcess -Force -ErrorAction SilentlyContinue }"

:: 构建后端
echo [4/4] 构建后端项目...
cd backend\src\Nexus.API
dotnet build -c Debug --nologo -v q
if errorlevel 1 (
    echo [错误] 后端构建失败
    cd ..\..\..
    pause
    exit /b 1
)
cd ..\..\..

echo       √ 后端构建成功

echo.
echo ══════════════════════════════════════════════════════════════
echo   启动服务中...
echo ══════════════════════════════════════════════════════════════
echo.
echo   后端 API:  http://localhost:5000
echo   前端应用:  http://localhost:3200
echo   API 文档:  http://localhost:5000/scalar
echo.
echo   按 Ctrl+C 停止所有服务
echo ══════════════════════════════════════════════════════════════
echo.

:: 启动后端（新窗口）
start "Nexus API" cmd /k "cd backend\src\Nexus.API && dotnet run --no-build"

:: 等待后端启动
timeout /t 3 /nobreak >nul

:: 启动前端（新窗口）
start "Nexus Frontend" cmd /k "cd frontend && npm run dev"

:: 等待前端启动
timeout /t 5 /nobreak >nul

:: 打开浏览器
echo 正在打开浏览器...
start http://localhost:3200

echo.
echo 服务已启动！关闭此窗口不会停止服务。
echo 要停止服务，请关闭 "Nexus API" 和 "Nexus Frontend" 窗口。
echo.
pause
