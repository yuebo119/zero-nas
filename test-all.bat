@echo off
REM Nexus NAS 全面自动化测试脚本
REM 运行所有测试：单元测试、集成测试、E2E 测试

echo ========================================
echo Nexus NAS 全面自动化测试
echo ========================================
echo.

REM 设置颜色
set "GREEN=[92m"
set "RED=[91m"
set "YELLOW=[93m"
set "RESET=[0m"

REM 记录开始时间
set start_time=%time%

echo %YELLOW%[1/5] 后端编译检查...%RESET%
dotnet build backend/src/Nexus.slnx --verbosity quiet
if %errorlevel% neq 0 (
    echo %RED%后端编译失败！%RESET%
    exit /b 1
)
echo %GREEN%后端编译通过%RESET%
echo.

echo %YELLOW%[2/5] 前端类型检查...%RESET%
cd frontend
call npx tsc --noEmit
if %errorlevel% neq 0 (
    echo %RED%前端类型检查失败！%RESET%
    cd ..
    exit /b 1
)
echo %GREEN%前端类型检查通过%RESET%
cd ..
echo.

echo %YELLOW%[3/5] 后端测试（单元测试 + 集成测试）...%RESET%
dotnet test backend/src/Nexus.slnx --verbosity minimal
if %errorlevel% neq 0 (
    echo %RED%后端测试失败！%RESET%
    exit /b 1
)
echo %GREEN%后端测试通过%RESET%
echo.

echo %YELLOW%[4/5] 前端单元测试...%RESET%
cd frontend
call npm test -- --passWithNoTests --watchAll=false
if %errorlevel% neq 0 (
    echo %RED%前端单元测试失败！%RESET%
    cd ..
    exit /b 1
)
echo %GREEN%前端单元测试通过%RESET%
cd ..
echo.

echo %YELLOW%[5/5] 前端 E2E 测试（需要启动前后端服务）...%RESET%
echo %YELLOW%跳过 E2E 测试（需要手动运行：cd frontend ^&^& npx playwright test）%RESET%
echo.

echo ========================================
echo %GREEN%所有自动化测试完成！%RESET%
echo 开始时间: %start_time%
echo 结束时间: %time%
echo ========================================
echo.
echo 测试摘要:
echo   - 后端编译: 通过
echo   - 前端类型检查: 通过
echo   - 后端单元测试: 通过
echo   - 后端集成测试: 通过
echo   - 前端单元测试: 通过
echo   - E2E 测试: 需要手动运行
echo.
