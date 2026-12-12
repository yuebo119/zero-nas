---
inclusion: manual
title: "健康检查端点 - 自定义 IHealthCheck 实现与 JSON 响应格式化"
category: "best-practices"
tags: ["health-check", "IHealthCheck", "Docker", "运维", "监控", "healthz"]
tech_stack: "csharp"
scope: "universal"
steering_mode: "manual"
file_match: ""
confidence: 2
created: "2026-02-09"
updated: "2026-02-09"
---

## 实践名称

健康检查端点（Health Check Endpoint）— 实现 `IHealthCheck` 接口检查数据库连接等依赖，通过 `/healthz` 端点暴露 JSON 格式的健康状态。

## 适用场景

容器化部署（Docker/Kubernetes）需要健康检查探针判断服务是否就绪。运维监控需要统一的健康状态 API。Docker Compose 的 `healthcheck` 配置依赖此端点。

## 实现方式

1. 实现 `IHealthCheck` 接口，执行简单查询验证数据库连接（如 `SELECT 1`）
2. 在 `AddHealthChecks()` 中注册，指定名称和失败状态
3. 自定义 `ResponseWriter` 输出 JSON（包含 service、status、timestamp、checks）
4. 使用 `TimeProvider` 抽象生成时间戳（便于测试）
5. Healthy/Degraded → 200，Unhealthy → 503

## 代码

```csharp
public class SqlSugarHealthCheck : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken ct = default)
    {
        await Task.Run(() => _db.Ado.GetInt("SELECT 1"), ct);
        return HealthCheckResult.Healthy("数据库连接正常");
    }
}

services.AddHealthChecks()
    .AddCheck<SqlSugarHealthCheck>("database", HealthStatus.Unhealthy);
```

## 收益说明

Docker Compose 和 Kubernetes 可通过健康检查端点自动判断服务状态，实现依赖服务的有序启动和故障自动重启。

## 更新历史
- 2026-02-09: 从 Flavor CMS 项目导入
