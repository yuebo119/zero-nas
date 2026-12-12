# 设计文档：健康检查与可观测性

## 概述

本设计为 Nexus NAS 系统添加全面的健康检查与可观测性能力，涵盖三个核心领域：

1. **健康检查端点** — 基于 ASP.NET Core 内置 `Microsoft.Extensions.Diagnostics.HealthChecks` 框架，提供 `/health`、`/health/ready`、`/health/live`、`/health/startup` 四个标准端点，对 SQLite、Hangfire、SignalR、磁盘存储、ONNX AI 模型五个组件执行独立检查
2. **Prometheus 指标导出** — 基于 `OpenTelemetry.Exporter.Prometheus.AspNetCore` 导出 HTTP 请求指标、系统资源指标、业务指标和 SignalR 指标
3. **结构化 APM 集成** — 基于 OpenTelemetry SDK 实现分布式追踪，与 Serilog 结构化日志关联，支持 OTLP 导出

### 技术选型

| 领域 | 库/框架 | 版本 | 说明 |
|------|---------|------|------|
| 健康检查 | `Microsoft.Extensions.Diagnostics.HealthChecks` | 内置 | ASP.NET Core 内置框架 |
| 健康检查 UI | `AspNetCore.HealthChecks.UI` | 最新 | 可选的健康检查 UI |
| Prometheus | `OpenTelemetry.Exporter.Prometheus.AspNetCore` | 最新 | Prometheus 指标导出 |
| OpenTelemetry | `OpenTelemetry.Extensions.Hosting` | 最新 | OTel SDK 宿主集成 |
| OTel ASP.NET Core | `OpenTelemetry.Instrumentation.AspNetCore` | 最新 | HTTP 请求自动 instrumentation |
| OTel EF Core | `OpenTelemetry.Instrumentation.EntityFrameworkCore` | 最新 | EF Core 查询追踪 |
| OTel HTTP | `OpenTelemetry.Instrumentation.Http` | 最新 | 出站 HTTP 请求追踪 |
| OTel Runtime | `OpenTelemetry.Instrumentation.Runtime` | 最新 | .NET 运行时指标 |
| OTel Process | `OpenTelemetry.Instrumentation.Process` | 最新 | 进程级指标 |
| OTLP 导出 | `OpenTelemetry.Exporter.OpenTelemetryProtocol` | 最新 | OTLP gRPC/HTTP 导出 |
| Serilog OTel | `Serilog.Sinks.OpenTelemetry` | 最新 | Serilog 日志关联 TraceId |

## 架构

### 整体架构图

```mermaid
graph TB
    subgraph "外部监控系统"
        Prometheus["Prometheus Server"]
        Grafana["Grafana Dashboard"]
        OTLP["OTLP Collector<br/>(Jaeger/Zipkin/等)"]
    end

    subgraph "Nexus NAS 后端"
        subgraph "中间件层"
            MetricsMiddleware["指标收集中间件"]
            TracingMiddleware["追踪中间件<br/>(OTel ASP.NET Core)"]
        end

        subgraph "健康检查层"
            HealthEndpoints["/health 端点组"]
            HC_SQLite["SQLite 健康检查"]
            HC_Hangfire["Hangfire 健康检查"]
            HC_SignalR["SignalR 健康检查"]
            HC_Disk["磁盘空间健康检查"]
            HC_AI["AI 模型健康检查"]
        end

        subgraph "指标层"
            MetricsEndpoint["/metrics 端点"]
            HttpMetrics["HTTP 请求指标"]
            RuntimeMetrics["运行时指标"]
            BusinessMetrics["业务指标"]
            SignalRMetrics["SignalR 指标"]
        end

        subgraph "追踪层"
            OTelSDK["OpenTelemetry SDK"]
            SerilogEnricher["Serilog TraceId 关联"]
        end
    end

    subgraph "Nexus NAS 前端"
        HealthDashboard["健康检查仪表盘"]
    end

    HealthEndpoints --> HC_SQLite
    HealthEndpoints --> HC_Hangfire
    HealthEndpoints --> HC_SignalR
    HealthEndpoints --> HC_Disk
    HealthEndpoints --> HC_AI

    MetricsEndpoint --> HttpMetrics
    MetricsEndpoint --> RuntimeMetrics
    MetricsEndpoint --> BusinessMetrics
    MetricsEndpoint --> SignalRMetrics

    MetricsEndpoint -->|"Prometheus 格式"| Prometheus
    Prometheus --> Grafana
    OTelSDK -->|"OTLP gRPC/HTTP"| OTLP
    SerilogEnricher --> OTelSDK

    HealthDashboard -->|"HTTP 轮询"| HealthEndpoints
    HealthDashboard -->|"HTTP 轮询"| MetricsEndpoint
```

### 请求处理流程

```mermaid
sequenceDiagram
    participant Client as 客户端
    participant MW as 中间件管道
    participant OTel as OpenTelemetry
    participant Metrics as 指标收集器
    participant Handler as 请求处理器
    participant Serilog as Serilog

    Client->>MW: HTTP 请求
    MW->>OTel: 创建 Trace/Span
    OTel->>Serilog: 注入 TraceId/SpanId
    MW->>Metrics: 记录请求开始
    MW->>Handler: 转发请求
    Handler-->>MW: 返回响应
    MW->>Metrics: 记录请求完成（耗时、状态码）
    MW->>OTel: 完成 Span（标记慢请求）
    MW-->>Client: HTTP 响应
```

## 组件与接口

### 1. 健康检查组件

#### 1.1 自定义健康检查实现

每个组件检查实现 `IHealthCheck` 接口：

```csharp
// SQLite 数据库健康检查
public class SqliteHealthCheck : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default);
}

// Hangfire 后台任务健康检查
public class HangfireHealthCheck : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default);
}

// SignalR 连接健康检查
public class SignalRHealthCheck : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default);
}

// 磁盘空间健康检查
public class DiskSpaceHealthCheck : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default);
}

// ONNX AI 模型健康检查
public class AiModelHealthCheck : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default);
}
```

#### 1.2 健康检查端点映射

```csharp
public static class HealthCheckEndpoints
{
    public static IEndpointRouteBuilder MapHealthCheckEndpoints(
        this IEndpointRouteBuilder app);
}
```

端点映射规则：
- `/health` — 聚合所有检查，需要管理员认证，返回详细组件状态
- `/health/ready` — 就绪探针，需要管理员认证，检查 SQLite + Hangfire + 磁盘空间
- `/health/live` — 存活探针，匿名访问，仅检查进程存活
- `/health/startup` — 启动探针，匿名访问，检查 SQLite + AI 模型初始化

#### 1.3 健康检查配置

```csharp
public class HealthCheckOptions
{
    public int DefaultTimeoutSeconds { get; set; } = 5;
    public int CheckIntervalSeconds { get; set; } = 30;
    public long DiskSpaceWarningThresholdMB { get; set; } = 1024;
    public long DiskSpaceCriticalThresholdMB { get; set; } = 256;
}
```

### 2. Prometheus 指标组件

#### 2.1 自定义业务指标服务

```csharp
public interface IMetricsService
{
    // HTTP 请求指标
    void RecordHttpRequest(string method, string path, int statusCode, double durationMs);

    // 业务指标
    void IncrementFileOperation(string operation); // upload, download, delete
    void SetActiveUserSessions(int count);
    void SetStorageUsedBytes(long bytes);

    // Hangfire 指标
    void SetHangfireQueueDepth(string queue, int depth);
    void SetHangfireJobStatus(string status, int count);

    // SignalR 指标
    void SetSignalRConnections(string hub, int count);
    void IncrementSignalRMessages(string hub, string direction);
}
```

#### 2.2 指标收集中间件

```csharp
public class MetricsMiddleware
{
    public async Task InvokeAsync(HttpContext context);
}
```

该中间件在请求管道中自动收集 HTTP 请求指标（方法、路径、状态码、耗时）。

### 3. APM 集成组件

#### 3.1 OpenTelemetry 配置扩展

```csharp
public static class OpenTelemetryExtensions
{
    // 注册 OpenTelemetry 追踪和指标
    public static IServiceCollection AddNexusOpenTelemetry(
        this IServiceCollection services,
        IConfiguration configuration);
}
```

#### 3.2 慢请求标记处理器

```csharp
public class SlowRequestEnricher : BaseProcessor<Activity>
{
    public override void OnEnd(Activity data);
}
```

当请求处理时间超过配置阈值（默认 1 秒）时，在 Span 上添加 `slow_request=true` 标签。

#### 3.3 APM 配置

```csharp
public class ObservabilityOptions
{
    public string ServiceName { get; set; } = "nexus-nas";
    public string ServiceVersion { get; set; } = "1.0.0";
    public bool EnableTracing { get; set; } = true;
    public bool EnableMetrics { get; set; } = true;
    public double SlowRequestThresholdMs { get; set; } = 1000;
    public string? OtlpEndpoint { get; set; }
    public string OtlpProtocol { get; set; } = "grpc"; // grpc 或 http
}
```

### 4. 前端健康检查仪表盘组件

#### 4.1 健康检查 Hook

```typescript
// useHealthCheck hook
interface HealthCheckData {
  status: 'Healthy' | 'Degraded' | 'Unhealthy';
  totalDuration: string;
  entries: Record<string, HealthCheckEntry>;
}

interface HealthCheckEntry {
  status: 'Healthy' | 'Degraded' | 'Unhealthy';
  description: string;
  duration: string;
  data: Record<string, unknown>;
}

function useHealthCheck(options?: { interval?: number }): {
  data: HealthCheckData | undefined;
  isLoading: boolean;
  error: Error | null;
  refetch: () => void;
};
```

#### 4.2 健康检查仪表盘页面

前端页面路径：`frontend/src/app/[locale]/(dashboard)/health/page.tsx`

页面包含：
- 组件健康状态卡片（颜色编码：绿/黄/红）
- 状态变更通知（toast 提示）
- 关键性能指标趋势图（CPU、内存、请求延迟，使用 Recharts）
- 自动刷新（30 秒间隔，使用 TanStack Query 的 `refetchInterval`）

### 5. 安全与访问控制

#### 5.1 端点权限矩阵

| 端点 | 认证要求 | 说明 |
|------|----------|------|
| `/health/live` | 匿名 | 容器编排存活探测 |
| `/health/startup` | 匿名 | 容器编排启动探测 |
| `/health/ready` | 管理员认证 | 就绪状态详情 |
| `/health` | 管理员认证 | 完整健康状态 |
| `/metrics` | 管理员认证或 API Key | Prometheus 抓取 |

#### 5.2 Metrics 端点 API Key 认证

```csharp
public class MetricsApiKeyMiddleware
{
    public async Task InvokeAsync(HttpContext context);
}
```

支持通过 `Authorization: Bearer <api-key>` 或查询参数 `?api_key=<key>` 进行认证，API Key 在 `appsettings.json` 中配置。

## 数据模型

### 健康检查响应模型

```csharp
/// <summary>
/// 健康检查聚合响应
/// </summary>
public record HealthReportResponse
{
    public string Status { get; init; }           // "Healthy" | "Degraded" | "Unhealthy"
    public string TotalDuration { get; init; }     // 总检查耗时
    public Dictionary<string, HealthEntryResponse> Entries { get; init; }
}

/// <summary>
/// 单个组件健康检查结果
/// </summary>
public record HealthEntryResponse
{
    public string Status { get; init; }            // "Healthy" | "Degraded" | "Unhealthy"
    public string Description { get; init; }       // 描述信息
    public string Duration { get; init; }          // 检查耗时
    public Dictionary<string, object>? Data { get; init; } // 附加数据
    public string[]? Tags { get; init; }           // 标签（ready/live/startup）
}
```

### Prometheus 指标命名规范

```
# HTTP 请求指标
nexus_http_requests_total{method, path, status_code}          # Counter
nexus_http_request_duration_seconds{method, path}              # Histogram
nexus_http_requests_in_progress                                # Gauge

# 系统资源指标（由 OTel Runtime/Process instrumentation 自动提供）
process_cpu_usage                                              # Gauge
process_memory_usage_bytes                                     # Gauge
dotnet_gc_collections_total{generation}                        # Counter
dotnet_gc_pause_duration_seconds                               # Histogram
dotnet_threadpool_threads_count                                # Gauge

# 业务指标
nexus_file_operations_total{operation}                         # Counter
nexus_active_user_sessions                                     # Gauge
nexus_storage_used_bytes                                       # Gauge
nexus_hangfire_queue_depth{queue}                              # Gauge
nexus_hangfire_jobs{status}                                    # Gauge

# SignalR 指标
nexus_signalr_connections{hub}                                 # Gauge
nexus_signalr_messages_total{hub, direction}                   # Counter
```

### 配置模型（appsettings.json）

```json
{
  "HealthChecks": {
    "DefaultTimeoutSeconds": 5,
    "CheckIntervalSeconds": 30,
    "DiskSpaceWarningThresholdMB": 1024,
    "DiskSpaceCriticalThresholdMB": 256
  },
  "Observability": {
    "ServiceName": "nexus-nas",
    "ServiceVersion": "1.0.0",
    "EnableTracing": true,
    "EnableMetrics": true,
    "SlowRequestThresholdMs": 1000,
    "OtlpEndpoint": null,
    "OtlpProtocol": "grpc",
    "MetricsApiKey": null
  }
}
```



## 正确性属性

*正确性属性是一种在系统所有有效执行中都应成立的特征或行为——本质上是关于系统应该做什么的形式化陈述。属性作为人类可读规范与机器可验证正确性保证之间的桥梁。*

### Property 1：健康检查报告组件完整性

*For any* 健康检查报告，`/health` 端点返回的结果 SHALL 包含所有五个已注册组件（SQLite、Hangfire、SignalR、磁盘空间、AI 模型）的检查条目，且每个条目的状态值为 Healthy、Degraded 或 Unhealthy 之一。

**Validates: Requirements 1.5**

### Property 2：健康状态聚合正确性

*For any* 一组组件健康检查结果，如果其中至少有一个组件状态为 Unhealthy，则聚合后的整体状态 SHALL 为 Unhealthy；如果没有 Unhealthy 但至少有一个 Degraded，则整体状态 SHALL 为 Degraded；仅当所有组件都为 Healthy 时，整体状态 SHALL 为 Healthy。

**Validates: Requirements 1.6**

### Property 3：HTTP 请求指标一致性

*For any* 一组已完成的 HTTP 请求（随机方法、路径、状态码组合），Prometheus `/metrics` 端点输出中 SHALL 包含与这些请求对应的 `nexus_http_requests_total` 计数器条目，且计数值与实际请求数一致。

**Validates: Requirements 2.2**

### Property 4：业务指标递增正确性

*For any* 文件操作类型（upload、download、delete）和任意执行次数 N，执行 N 次该操作后，`nexus_file_operations_total{operation=<type>}` 指标的值 SHALL 增加 N。

**Validates: Requirements 2.4**

### Property 5：慢请求标记正确性

*For any* 请求持续时间 D 和配置阈值 T，当 D > T 时，对应的 Span SHALL 包含 `slow_request=true` 标签；当 D <= T 时，Span SHALL 不包含该标签。

**Validates: Requirements 3.4**

### Property 6：配置验证与回退

*For any* 配置值组合（包括合法值、非法值如负数/零、以及缺失值），`HealthCheckOptions` 绑定后 SHALL 产生一个所有字段都为正数的有效 Options 对象。合法值应被原样保留，非法值和缺失值应回退到预定义的默认值。

**Validates: Requirements 4.1, 4.3**

### Property 7：健康状态颜色映射正确性

*For any* 健康状态值，前端颜色映射函数 SHALL 将 "Healthy" 映射为绿色、"Degraded" 映射为黄色、"Unhealthy" 映射为红色，且不存在其他映射结果。

**Validates: Requirements 5.1**

### Property 8：状态变更通知检测

*For any* 两个连续的健康状态快照（前一次和当前），如果某个组件的状态从 Healthy 变为 Degraded 或 Unhealthy，状态变更检测函数 SHALL 返回该组件的变更信息；如果所有组件状态未恶化，SHALL 返回空列表。

**Validates: Requirements 5.3**

### Property 9：受保护端点认证强制

*For any* 受保护的健康检查端点路径（`/health`、`/health/ready`、`/metrics`），未携带有效认证凭据的请求 SHALL 收到 401 状态码响应。

**Validates: Requirements 6.4**

## 错误处理

### 健康检查错误处理

| 错误场景 | 处理策略 | 返回状态 |
|----------|----------|----------|
| SQLite 连接失败 | 捕获异常，返回 Unhealthy，附带错误信息 | Unhealthy |
| Hangfire 服务不可用 | 捕获异常，返回 Degraded（非核心服务） | Degraded |
| SignalR Hub 连接异常 | 捕获异常，返回 Degraded | Degraded |
| 磁盘空间低于警告阈值 | 返回 Degraded，附带剩余空间信息 | Degraded |
| 磁盘空间低于临界阈值 | 返回 Unhealthy，附带剩余空间信息 | Unhealthy |
| AI 模型未初始化 | 返回 Degraded（AI 功能可选） | Degraded |
| 健康检查超时 | 取消检查，返回 Unhealthy，记录超时日志 | Unhealthy |

### 指标收集错误处理

- 指标收集失败不应影响正常请求处理
- 使用 try-catch 包裹指标记录操作，失败时仅记录警告日志
- Prometheus 端点不可用时返回 503 Service Unavailable

### APM 错误处理

- OpenTelemetry SDK 初始化失败不应阻止应用启动
- OTLP 导出端点不可达时，SDK 自动重试并最终丢弃数据
- Span 创建失败时静默降级，不影响业务逻辑

### 配置错误处理

- 配置节缺失时使用默认值
- 配置值不合法时记录 Warning 日志并回退到默认值
- API Key 未配置时，`/metrics` 端点仅接受管理员 JWT 认证

## 测试策略

### 测试框架选择

| 层级 | 框架 | 说明 |
|------|------|------|
| 后端单元测试 | xUnit + Moq | .NET 标准测试框架 |
| 后端 Property 测试 | FsCheck.Xunit | .NET 生态最成熟的 property-based testing 库 |
| 后端集成测试 | `Microsoft.AspNetCore.Mvc.Testing` (WebApplicationFactory) | ASP.NET Core 集成测试 |
| 前端单元测试 | Vitest + React Testing Library | 前端组件和 hook 测试 |
| 前端 Property 测试 | fast-check | JavaScript/TypeScript 生态的 property-based testing 库 |

### 单元测试覆盖

- 每个自定义 `IHealthCheck` 实现的正常和异常路径
- `IMetricsService` 的指标记录和查询
- `SlowRequestEnricher` 的阈值判断逻辑
- 配置绑定和验证逻辑
- 前端状态颜色映射函数
- 前端状态变更检测函数

### Property-Based 测试覆盖

每个 property test 至少运行 100 次迭代。每个 property test 必须用注释引用设计文档中的 property 编号。

标签格式：**Feature: health-observability, Property {number}: {property_text}**

- Property 1：健康检查报告组件完整性 — 生成随机的组件状态组合，验证报告完整性
- Property 2：健康状态聚合正确性 — 生成随机的组件状态数组，验证聚合逻辑
- Property 3：HTTP 请求指标一致性 — 生成随机的 HTTP 请求参数，验证指标计数
- Property 4：业务指标递增正确性 — 生成随机的操作类型和次数，验证计数器递增
- Property 5：慢请求标记正确性 — 生成随机的持续时间和阈值，验证标记逻辑
- Property 6：配置验证与回退 — 生成随机的配置值（含非法值），验证 Options 有效性
- Property 7：健康状态颜色映射正确性 — 生成随机的状态值，验证颜色映射
- Property 8：状态变更通知检测 — 生成随机的状态快照对，验证变更检测
- Property 9：受保护端点认证强制 — 生成受保护端点路径列表，验证 401 响应

### 集成测试覆盖

- 使用 `WebApplicationFactory` 测试所有健康检查端点的 HTTP 响应
- 测试 `/metrics` 端点的 Prometheus 格式输出
- 测试端点的认证和授权行为
- 测试 OpenTelemetry 追踪的 Span 创建
