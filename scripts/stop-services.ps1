# Nexus NAS 停止服务脚本
# 按端口精准查杀后端(5000)和前端(3200)进程

$ports = @(
    @{ Port = 5000; Name = '后端服务' },
    @{ Port = 3200; Name = '前端服务' }
)

$killed = $false

foreach ($svc in $ports) {
    $port = $svc.Port
    $name = $svc.Name
    
    $connections = Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue
    if ($connections) {
        foreach ($conn in $connections) {
            $procId = $conn.OwningProcess
            $proc = Get-Process -Id $procId -ErrorAction SilentlyContinue
            if ($proc) {
                Write-Host "  停止 $name : PID $procId ($($proc.ProcessName))" -ForegroundColor Yellow
                Stop-Process -Id $procId -Force -ErrorAction SilentlyContinue
                $killed = $true
            }
        }
    } else {
        Write-Host "  $name (端口 $port): 未运行" -ForegroundColor DarkGray
    }
}

# 兜底：杀掉 start.bat 启动的 cmd /k 子窗口
$cmdProcs = Get-CimInstance Win32_Process -Filter "Name='cmd.exe'" -ErrorAction SilentlyContinue |
    Where-Object { $_.CommandLine -match 'Nexus' }

foreach ($p in $cmdProcs) {
    Write-Host "  关闭启动窗口: PID $($p.ProcessId)" -ForegroundColor Yellow
    Stop-Process -Id $p.ProcessId -Force -ErrorAction SilentlyContinue
    $killed = $true
}

Write-Host ""
if ($killed) {
    Write-Host "  All services stopped." -ForegroundColor Green
} else {
    Write-Host "  No running services detected." -ForegroundColor DarkGray
}
