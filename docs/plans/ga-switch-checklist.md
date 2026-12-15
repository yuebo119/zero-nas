# .NET 11 GA 切换清单与复跑脚本

> 制定 2026-10-16。状态：**已完成（2026-12-16 全量依赖升级）**——后端包统一到 11.0.1、Dockerfile 切到 11.0 稳定标签；BenchmarkDotNet 0.16.0 GA 仍未发布，保持 0.16.0-preview.2；性能基准 R4 复跑未在本轮执行。
> GA 落地后按本清单执行，预计 0.5-1 人日（不含复跑基准）。

## 一、切换清单

### 1. SDK 与运行时

- 安装 .NET 11 GA SDK（`winget install Microsoft.DotNet.SDK.11` 或官方脚本）
- 验证：`dotnet --list-sdks` 出现 `11.0.1xx`（GA 版本号），`dotnet --list-runtimes` 出现 `Microsoft.NETCore.App 11.0.x` 与 `Microsoft.AspNetCore.App 11.0.x`
- 本机 RC2 SDK 可保留（并行安装），切换后默认 SDK 为 GA

### 2. 包版本（6 处 csproj 引用）

当前全部锁定 `11.0.0-rc.2.26504.105`，GA 后统一改 `11.0.0`：

| 包 | 所在项目 |
|---|---|
| Microsoft.AspNetCore.OpenApi | Nexus.API |
| Microsoft.AspNetCore.Authentication.JwtBearer | Nexus.API |
| Microsoft.AspNetCore.Mvc.Testing | Nexus.Tests.Integration、Nexus.Tests |
| Microsoft.Extensions.Localization | Nexus.Shared |
| Microsoft.EntityFrameworkCore | Nexus.Tests.Unit、Nexus.Tests |
| System.Security.Cryptography.Pkcs | Nexus.Core、Nexus.Benchmarks、Nexus.Tests.Unit |

一条命令（在 backend/ 下执行，GA 版本号以实际为准）：

```bash
grep -rl '11.0.0-rc' --include='*.csproj' src tests | while read f; do
  sed -i 's/11\.0\.0-rc\.2\.26504\.105/11.0.0/g' "$f"
done
```

### 3. BenchmarkDotNet

当前 `0.16.0-preview.2`（Nexus.Benchmarks 与 PalOrmProbes）。GA 后切最新稳定版：

```bash
dotnet add backend/tests/Nexus.Benchmarks package BenchmarkDotNet
dotnet add backend/probes/PalOrmProbes package BenchmarkDotNet
```

### 4. Dockerfile（2 处）

```
mcr.microsoft.com/dotnet/sdk:11.0-preview    → mcr.microsoft.com/dotnet/sdk:11.0
mcr.microsoft.com/dotnet/aspnet:11.0-preview → mcr.microsoft.com/dotnet/aspnet:11.0
```

### 5. CI（ci/ci.yml）

`DOTNET_VERSION: '11.0.x'` 已就绪，无需改。

### 6. 其他 RC 专属项

- `Program.cs` 中 Kestrel 并发闸门与 PalORM 池无需改动（版本无关）
- RC2 引入的 PRAGMA 行为（busy_timeout=5000 等）GA 后复核一次健康检查端点

## 二、复跑脚本（GA 后）

```bash
# 1. 全量构建 + 测试
cd backend && dotnet build src/Nexus.slnx -c Release && dotnet test src/Nexus.slnx -c Release --no-build

# 2. 微基准（R4，GA 态）
dotnet run --project tests/Nexus.Benchmarks -c Release -- micro --filter '*'

# 3. 负载基准（R4，GA 态）：6 场景 × 3 重复
bash <负载战役脚本>   # 脚本内输出前缀改为 r4-

# 4. 对比：R4 vs R3（同为 PalORM，唯一变量是 RC2→GA）
node tests/Nexus.Benchmarks/tools/compare-benchmarks.mjs docs/performance/raw
```

## 三、验收标准

1. Release 构建 0 错误 0 警告（ImageSharp NU1902/1903 为用户已接受的已知项）
2. 全量测试 Unit 1,915 + Integration 202 全绿
3. R4 微基准与负载相对 R3 的偏差写入 `docs/performance/benchmark-comparison.md` 附录：
   - 关注 health 场景（RC2 为 net10 的 71%）：若 GA 回升到 90% 以上，管线回归确认为 RC 调优缺失；若仍低于 85%，立项排查 Kestrel 配置
   - 关注 File_CreateMany100：PalORM 批量插入 +72% 差异是否随 GA 收敛
4. 混合场景 c32 闸门行为复测（默认 16 槽）

## 四、阻塞与升级路径

- 若 GA 后某包无稳定 11.0.0 版（生态滞后），该包单独保持 RC 版并在报告标注
- 若 GA 引入行为回归（测试红），按 `git log` 定位包变更，优先回退到最后一个 RC 版本并登记
