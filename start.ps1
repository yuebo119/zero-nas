# Nexus NAS 一键启动脚本 (PowerShell)
# 使用方法: .\start.ps1

$ErrorActionPreference = "Stop"

# 颜色输出函数
function Write-ColorOutput($ForegroundColor) {
    $fc = $host.UI.RawUI.ForegroundColor
    $host.UI.RawUI.ForegroundColor = $ForegroundColor
    if ($args) {
        Write-Output $args
    }
    $host.UI.RawUI.ForegroundColor = $fc
}

function Write-Success($message) {
    Write-Host "  √ " -ForegroundColor Green -NoNewline
    Write-Host $message
}

function Write-Error($message) {
    Write-Host "  × " -ForegroundColor Red -NoNewline
    Write-Host $message
}

function Write-Info($message) {
    Write-Host "  → " -ForegroundColor Cyan -NoNewline
    Write-Host $message
}

# 显示标题
Clear-Host
Write-Host ""
Write-Host "╔══════════════════════════════════════════════════════════════╗" -ForegroundColor Cyan
Write-Host "║                    Nexus NAS 一键启动                        ║" -ForegroundColor Cyan
Write-Host "║                  现代化个人云存储系统                        ║" -ForegroundColor Cyan
Write-Host "╚══════════════════════════════════════════════════════════════╝" -ForegroundColor Cyan
Write-Host ""

# 检查 .NET SDK
Write-Host "[1/4] 检查 .NET SDK..." -ForegroundColor Yellow
try {
    $dotnetVersion = dotnet --version 2>$null
    Write-Success ".NET SDK $dotnetVersion 已安装"
} catch {
    Write-Error "未找到 .NET SDK，请先安装 .NET 10 SDK"
    Write-Host "      下载地址: https://dotnet.microsoft.com/download" -ForegroundColor Gray
    exit 1
}

# 检查 Node.js
Write-Host "[2/4] 检查 Node.js..." -ForegroundColor Yellow
try {
    $nodeVersion = node --version 2>$null
    Write-Success "Node.js $nodeVersion 已安装"
} catch {
    Write-Error "未找到 Node.js，请先安装 Node.js 18+"
    Write-Host "      下载地址: https://nodejs.org/" -ForegroundColor Gray
    exit 1
}

# 安装前端依赖
Write-Host "[3/4] 检查前端依赖..." -ForegroundColor Yellow
if (-not (Test-Path "frontend\node_modules")) {
    Write-Info "正在安装前端依赖，请稍候..."
    Push-Location frontend
    npm install
    Pop-Location
}
Write-Success "前端依赖已就绪"

# 构建后端
Write-Host "[4/4] 构建后端项目..." -ForegroundColor Yellow
Push-Location backend\src
$buildResult = dotnet build Nexus.slnx -c Debug --nologo -v q 2>&1
if ($LASTEXITCODE -ne 0) {
    Write-Error "后端构建失败"
    Pop-Location
    exit 1
}
Pop-Location
Write-Success "后端构建成功"

Write-Host ""
Write-Host "══════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host "  启动服务中..." -ForegroundColor White
Write-Host "══════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host ""
Write-Host "  后端 API:  " -NoNewline; Write-Host "http://localhost:5000" -ForegroundColor Green
Write-Host "  前端应用:  " -NoNewline; Write-Host "http://localhost:3200" -ForegroundColor Green
Write-Host "  API 文档:  " -NoNewline; Write-Host "http://localhost:5000/scalar" -ForegroundColor Green
Write-Host ""
Write-Host "  按 Ctrl+C 停止所有服务" -ForegroundColor Gray
Write-Host "══════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host ""

# 启动后端
$backendJob = Start-Process -FilePath "dotnet" -ArgumentList "run", "--no-build" -WorkingDirectory "backend\src\Nexus.API" -PassThru -WindowStyle Normal

# 等待后端启动
Start-Sleep -Seconds 3

# 启动前端
$frontendJob = Start-Process -FilePath "npm" -ArgumentList "run", "dev" -WorkingDirectory "frontend" -PassThru -WindowStyle Normal

# 等待前端启动
Start-Sleep -Seconds 5

# 打开浏览器
Write-Info "正在打开浏览器..."
Start-Process "http://localhost:3200"

Write-Host ""
Write-Host "服务已启动！" -ForegroundColor Green
Write-Host ""
Write-Host "进程信息:" -ForegroundColor Yellow
Write-Host "  后端 PID: $($backendJob.Id)"
Write-Host "  前端 PID: $($frontendJob.Id)"
Write-Host ""
Write-Host "按任意键停止所有服务..." -ForegroundColor Gray
$null = $Host.UI.RawUI.ReadKey("NoEcho,IncludeKeyDown")

# 停止服务
Write-Host ""
Write-Info "正在停止服务..."
Stop-Process -Id $backendJob.Id -Force -ErrorAction SilentlyContinue
Stop-Process -Id $frontendJob.Id -Force -ErrorAction SilentlyContinue

# 清理 node 进程
Get-Process -Name "node" -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like "*npm*" -or $_.MainWindowTitle -like "*next*" } | Stop-Process -Force -ErrorAction SilentlyContinue

Write-Success "所有服务已停止"
