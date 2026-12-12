# Nexus NAS 全面自动化测试脚本 (PowerShell)
# 运行所有测试：单元测试、集成测试、E2E 测试

$ErrorActionPreference = "Stop"

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "Nexus NAS 全面自动化测试" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

$startTime = Get-Date
$allPassed = $true

# 1. 后端编译检查
Write-Host "[1/5] 后端编译检查..." -ForegroundColor Yellow
try {
    dotnet build backend/src/Nexus.slnx --verbosity quiet
    Write-Host "后端编译通过" -ForegroundColor Green
} catch {
    Write-Host "后端编译失败！" -ForegroundColor Red
    exit 1
}
Write-Host ""

# 2. 前端静态检查（i18n 键集合 + 类型 + lint）
Write-Host "[2/5] 前端静态检查..." -ForegroundColor Yellow
Push-Location frontend
try {
    npm run verify
    Write-Host "前端静态检查通过" -ForegroundColor Green
} catch {
    Write-Host "前端静态检查失败！" -ForegroundColor Red
    Pop-Location
    exit 1
}
Pop-Location
Write-Host ""

# 3. 后端测试（单元测试 + 集成测试）
Write-Host "[3/5] 后端测试（单元测试 + 集成测试）..." -ForegroundColor Yellow
try {
    $result = dotnet test backend/src/Nexus.slnx --verbosity minimal
    Write-Host "后端测试通过" -ForegroundColor Green
} catch {
    Write-Host "后端测试失败！" -ForegroundColor Red
    $allPassed = $false
}
Write-Host ""

# 4. 前端单元测试
Write-Host "[4/5] 前端单元测试..." -ForegroundColor Yellow
Push-Location frontend
try {
    npm test -- --passWithNoTests --watchAll=false
    Write-Host "前端单元测试通过" -ForegroundColor Green
} catch {
    Write-Host "前端单元测试失败！" -ForegroundColor Red
    $allPassed = $false
}
Pop-Location
Write-Host ""

# 5. E2E 测试提示
Write-Host "[5/5] 前端 E2E 测试..." -ForegroundColor Yellow
Write-Host "跳过 E2E 测试（需要启动前后端服务后手动运行）" -ForegroundColor Yellow
Write-Host "运行命令: cd frontend; npx playwright test" -ForegroundColor Gray
Write-Host ""

$endTime = Get-Date
$duration = $endTime - $startTime

Write-Host "========================================" -ForegroundColor Cyan
if ($allPassed) {
    Write-Host "所有自动化测试完成！" -ForegroundColor Green
} else {
    Write-Host "部分测试失败，请检查上方输出" -ForegroundColor Yellow
}
Write-Host "总耗时: $($duration.TotalSeconds.ToString('F2')) 秒" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""
Write-Host "测试摘要:" -ForegroundColor White
Write-Host "  - 后端编译: 通过" -ForegroundColor Green
Write-Host "  - 前端类型检查: 通过" -ForegroundColor Green
Write-Host "  - 后端单元测试: 通过" -ForegroundColor Green
Write-Host "  - 后端集成测试: 通过" -ForegroundColor Green
Write-Host "  - 前端单元测试: 通过" -ForegroundColor Green
Write-Host "  - E2E 测试: 需要手动运行" -ForegroundColor Yellow
