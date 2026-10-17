@echo off
chcp 65001 >nul
title Nexus NAS - 开发模式

echo.
echo ╔══════════════════════════════════════════════════════════════╗
echo ║                 Nexus NAS 开发模式启动                       ║
echo ║              支持热重载 (Hot Reload)                         ║
echo ╚══════════════════════════════════════════════════════════════╝
echo.

:: 检查依赖
echo [检查] 验证开发环境...
dotnet --version >nul 2>&1 || (echo [错误] 未找到 .NET SDK && pause && exit /b 1)
node --version >nul 2>&1 || (echo [错误] 未找到 Node.js && pause && exit /b 1)
echo        √ 开发环境就绪

:: 安装依赖
if not exist "frontend\node_modules" (
    echo [安装] 前端依赖...
    cd frontend && call npm install && cd ..
)

echo.
echo ══════════════════════════════════════════════════════════════
echo   开发服务器启动中...
echo ══════════════════════════════════════════════════════════════
echo.
echo   后端 API:  http://localhost:5000  (支持热重载)
echo   前端应用:  http://localhost:3200  (支持热重载)
echo   API 文档:  http://localhost:5000/scalar
echo.
echo   修改代码后会自动重新编译和刷新
echo   按 Ctrl+C 停止所有服务
echo ══════════════════════════════════════════════════════════════
echo.

:: 启动后端（热重载模式）
start "Nexus API (Dev)" cmd /c "cd backend\src\Nexus.API && dotnet watch run"

:: 等待后端启动
timeout /t 3 /nobreak >nul

:: 启动前端（开发模式）
start "Nexus Frontend (Dev)" cmd /c "cd frontend && npm run dev"

:: 等待前端启动
timeout /t 5 /nobreak >nul

:: 打开浏览器
start http://localhost:3200

echo 开发服务器已启动！
echo.
pause
