# Nexus.Benchmarks

zero-nas 性能基准设施。服务 .NET 11 升级与 PalORM 替换的三态对比（R1 net10+SqlSugar → R2 net11+SqlSugar → R3 net11+PalORM），方案见 `docs/plans/net11-palorm-migration-plan.md`。

## 组成

| 模式 | 说明 |
|---|---|
| `seed` | 生成确定性基准库（固定随机种子 20261015，所有 Id/时间戳可复现） |
| `micro` | BenchmarkDotNet 微基准，读路径与写路径各一类，走真实仓储方法 |
| `load` | HTTP 负载测试器（自研 HttpClient，无外部依赖），输出 JSON |

基准库默认落在 `%TEMP%/nexus-bench/`，不进入仓库（`*.db` 已被 .gitignore 覆盖）。BenchmarkDotNet 产物目录 `BenchmarkDotNet.Artifacts/` 已加入 .gitignore。

## 种子规模

| 表 | 行数 | 说明 |
|---|---|---|
| Users | 2,001 | 2,000 个 bench 用户 + 1 个负载账号 benchload |
| FileItems | 13,020 | 2,520 文件夹 + 10,500 文件（含 benchload 的 520） |
| MediaMetadata | 1,060 | 1,000 + benchload 的 60 张照片 |
| AuditLogs | 20,000 | 8 种 Action × 5 种 EntityType，跨 30 天 |
| ShareLinks / DownloadTasks / SystemSettings | 500 / 200 / 100 | |

benchload 账号（密码 `bench-pass-123`）拥有 500 个文件与 60 张照片，保证负载测试的 files/search/media 场景都有真实数据返回。

## 使用

```bash
# 1. 生成基准库
dotnet run -c Release --project backend/tests/Nexus.Benchmarks -- seed

# 2. 微基准（自动产出 BenchmarkDotNet.Artifacts/results/*.md）
dotnet run -c Release --project backend/tests/Nexus.Benchmarks -- micro

# 3. 启动压测宿主（Testing 环境：关闭限流、Hangfire 内存化、Serilog 静默）
cd backend/src/Nexus.API
ASPNETCORE_ENVIRONMENT=Testing \
ConnectionStrings__DefaultConnection="Data Source=$TEMP/nexus-bench/nexus-bench-template.db" \
dotnet run -c Release

# 4. 负载测试（另一个终端）
dotnet run -c Release --project backend/tests/Nexus.Benchmarks -- load \
  --base http://localhost:5000 --duration 30 --concurrency 8 --scenario mixed \
  --out artifacts/load-r1-mixed.json
```

负载场景：`health`（/health/live 地板）、`login`（POST 登录，含 BCrypt 校验）、`files`、`search`、`media`、`mixed`（files 50% / search 25% / media 15% / health 10% 加权）。`--server` 指定被采样进程名，用于记录服务端 CPU 与工作集。

## 注意事项

- 微基准中写路径（WriteBenchmarks）每轮迭代从模板库恢复，读写互不污染；读路径（ReadBenchmarks）全程只读。
- 三次运行必须同机、同 Release、同种子规模，重复 3 次取中位数，环境与方差记入报告。
- 迁移到 net11.0 时本项目 TFM 随分支一起升级，种子文件在三态间通用。
- 负载结果聚合用 `tools/aggregate-load.mjs`（node 脚本，对同组多次重复取中位数）：
  `node tools/aggregate-load.mjs <raw json 目录>`
