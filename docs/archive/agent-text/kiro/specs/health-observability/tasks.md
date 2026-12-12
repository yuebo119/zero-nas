# 实现计划：健康检查与可观测性

## 概述

基于已批准的需求和设计文档，将健康检查与可观测性功能分解为增量式编码任务。每个任务构建在前一个任务之上，确保无孤立代码。后端使用 C#/.NET 10，前端使用 TypeScript/React 19。所有任务均为必需，包含完整测试。

## 任务

- [x] 1. 项目基础设施与配置模型
  - [x] 1.1 添加 NuGet 包依赖到 `Nexus.API.csproj`
    - 添加 `AspNetCore.HealthChecks.UI.Client`（健康检查 JSON 响应格式化）
    - 添加 `OpenTelemetry.Extensions.Hosting`、`OpenTelemetry.Instrumentation.AspNetCore`、`OpenTelemetry.Instrumentation.EntityFrameworkCore`、`OpenTelemetry.Instrumentation.Http`、`OpenTelemetry.Instrumentation.Runtime`、`OpenTelemetry.Instrumentation.Process`
    - 添加 `OpenTelemetry.Exporter.Prometheus.AspNetCore`、`OpenTelemetry.Exporter.OpenTelemetryProtocol`
    - 添加 `Serilog.Sinks.OpenTelemetry`
    - 添加 `FsCheck.Xunit` 到测试项目
    - _Requirements: 1.1, 2.1, 3.1_

  - [x] 1.2 创建配置模型 `HealthCheckOptions` 和 `ObservabilityOptions`
    - 在 `Nexus.Core/Configuration/` 下创建 `HealthCheckOptions.cs`，包含 `DefaultTimeoutSeconds`、`CheckIntervalSeconds`、`DiskSpaceWarningThresholdMB`、`DiskSpaceCriticalThresholdMB`，带默认值
    - 在 `Nexus.Core/Configuration/` 下创建 `ObservabilityOptions.cs`，包含 `ServiceName`、`ServiceVersion`、`EnableTracing`、`EnableMetrics`、`SlowRequestThresholdMs`、`OtlpEndpoint`、`OtlpProtocol`、`MetricsApiKey`，带默认值
    - 实现配置验证逻辑：非法值（负数、零）回退到默认值并记录警告日志
    - 更新 `appsettings.json` 添加 `HealthChecks` 和 `Observability` 配置节
    - _Requirements: 4.1, 4.2, 4.3_

  - [x] 1.3 编写配置模型的单元测试和 Property 测试
    - 单元测试：验证默认值正确、合法配置值正确绑定、缺失配置节使用默认值
    - **Property 6: 配置验证与回退** — 使用 FsCheck 生成随机配置值（含负数、零、极大值），验证绑定后的 Options 对象所有字段均为正数
    - **Validates: Requirements 4.1, 4.3**
    - _Requirements: 4.1, 4.2, 4.3_

- [x] 2. 检查点 - 确保配置模型测试全部通过
  - 确保所有测试通过，如有问题请向用户确认。

- [x] 3. 自定义健康检查实现
  - [x] 3.1 实现 `SqliteHealthCheck`
    - 在 `Nexus.Infrastructure/Health/` 下创建 `SqliteHealthCheck.cs`
    - 实现 `IHealthCheck` 接口，通过 `AppDbContext.Database.CanConnectAsync()` 检查 SQLite 连接
    - 支持 CancellationToken 超时控制
    - 连接成功返回 Healthy，失败返回 Unhealthy 并附带错误信息
    - _Requirements: 1.5, 1.6_

  - [x] 3.2 实现 `HangfireHealthCheck`
    - 在 `Nexus.Infrastructure/Health/` 下创建 `HangfireHealthCheck.cs`
    - 实现 `IHealthCheck` 接口，通过 Hangfire `JobStorage.Current` 检查后台任务服务可用性
    - 服务可用返回 Healthy，不可用返回 Degraded
    - _Requirements: 1.5, 1.6_

  - [x] 3.3 实现 `SignalRHealthCheck`
    - 在 `Nexus.Infrastructure/Health/` 下创建 `SignalRHealthCheck.cs`
    - 实现 `IHealthCheck` 接口，检查 SignalR Hub 服务是否已注册
    - 正常返回 Healthy，异常返回 Degraded
    - _Requirements: 1.5, 1.6_

  - [x] 3.4 实现 `DiskSpaceHealthCheck`
    - 在 `Nexus.Infrastructure/Health/` 下创建 `DiskSpaceHealthCheck.cs`
    - 实现 `IHealthCheck` 接口，检查存储根目录所在磁盘的可用空间
    - 使用 `HealthCheckOptions` 中的阈值配置
    - 空间充足返回 Healthy，低于警告阈值返回 Degraded，低于临界阈值返回 Unhealthy
    - 在 Data 字典中附带 `availableMB`、`totalMB`、`usagePercent` 信息
    - _Requirements: 1.5, 1.6_

  - [x] 3.5 实现 `AiModelHealthCheck`
    - 在 `Nexus.Infrastructure/Health/` 下创建 `AiModelHealthCheck.cs`
    - 实现 `IHealthCheck` 接口，通过 `OnnxModelManager.IsInitialized` 和 `GetModelStatus()` 检查 AI 模型状态
    - 已初始化返回 Healthy，未初始化返回 Degraded（AI 功能可选）
    - 在 Data 字典中附带各模型的加载状态
    - _Requirements: 1.5, 1.6_

  - [x] 3.6 编写健康检查的单元测试和 Property 测试
    - 单元测试：每个 HealthCheck 的正常路径和异常路径（Mock 依赖）
    - 单元测试：超时场景（使用 CancellationToken）
    - **Property 1: 健康检查报告组件完整性** — 使用 FsCheck 生成随机的组件状态组合，注册到 HealthCheckService，验证报告包含所有 5 个组件且状态值合法
    - **Validates: Requirements 1.5**
    - **Property 2: 健康状态聚合正确性** — 使用 FsCheck 生成随机的 HealthStatus 数组，验证聚合逻辑：有 Unhealthy 则整体 Unhealthy，有 Degraded 则整体 Degraded，全 Healthy 则整体 Healthy
    - **Validates: Requirements 1.6**
    - _Requirements: 1.5, 1.6, 1.7_

- [x] 4. 健康检查端点与安全控制
  - [x] 4.1 创建健康检查端点映射 `HealthCheckEndpoints`
    - 在 `Nexus.API/Endpoints/` 下创建 `HealthCheckEndpoints.cs`
    - 映射 `/health` — 聚合所有检查，RequireAuthorization("AdminOnly")，使用 `UIResponseWriter.WriteHealthCheckUIResponse` 格式化输出
    - 映射 `/health/ready` — 过滤 tag="ready" 的检查（SQLite + Hangfire + 磁盘），RequireAuthorization("AdminOnly")
    - 映射 `/health/live` — 过滤 tag="live" 的检查（仅进程存活），AllowAnonymous
    - 映射 `/health/startup` — 过滤 tag="startup" 的检查（SQLite + AI 模型），AllowAnonymous
    - 配置每个检查的超时时间（从 HealthCheckOptions 读取）
    - _Requirements: 1.1, 1.2, 1.3, 1.4, 1.7, 6.1, 6.2_

  - [x] 4.2 在 `Program.cs` 中注册健康检查服务和端点
    - 使用 `builder.Services.AddHealthChecks()` 注册所有自定义健康检查
    - 为每个检查添加适当的 tags（ready/live/startup）
    - 配置全局超时
    - 调用 `app.MapHealthCheckEndpoints()`
    - 移除现有的简单 `/api/health` 和 `/api/health/db` 端点（被新的健康检查框架替代）
    - _Requirements: 1.1, 1.2, 1.3, 1.4, 1.5_

  - [x] 4.3 编写健康检查端点的集成测试
    - 使用 `WebApplicationFactory` 测试所有 4 个端点的 HTTP 响应格式和状态码
    - 测试 `/health/live` 匿名访问返回 200
    - 测试 `/health` 和 `/health/ready` 未认证返回 401
    - 测试 `/health` 认证后返回完整组件状态
    - **Property 9: 受保护端点认证强制** — 使用 FsCheck 生成受保护端点路径列表，验证未认证请求返回 401
    - **Validates: Requirements 6.4**
    - _Requirements: 1.1, 1.2, 1.3, 1.4, 6.1, 6.2, 6.4_

- [x] 5. 检查点 - 确保健康检查端点测试全部通过
  - 确保所有测试通过，如有问题请向用户确认。

- [x] 6. Prometheus 指标导出
  - [x] 6.1 实现 `IMetricsService` 接口和 `MetricsService` 实现
    - 在 `Nexus.Core/Interfaces/` 下创建 `IMetricsService.cs`
    - 在 `Nexus.Infrastructure/Observability/` 下创建 `MetricsService.cs`
    - 使用 `System.Diagnostics.Metrics.Meter` 创建自定义指标：
      - `nexus_http_requests_total` (Counter)
      - `nexus_http_request_duration_seconds` (Histogram)
      - `nexus_http_requests_in_progress` (UpDownCounter)
      - `nexus_file_operations_total` (Counter)
      - `nexus_active_user_sessions` (Gauge/ObservableGauge)
      - `nexus_storage_used_bytes` (Gauge/ObservableGauge)
      - `nexus_hangfire_queue_depth` (Gauge/ObservableGauge)
      - `nexus_hangfire_jobs` (Gauge/ObservableGauge)
      - `nexus_signalr_connections` (Gauge/ObservableGauge)
      - `nexus_signalr_messages_total` (Counter)
    - _Requirements: 2.2, 2.3, 2.4, 2.5_

  - [x] 6.2 实现指标收集中间件 `MetricsMiddleware`
    - 在 `Nexus.API/Middleware/` 下创建 `MetricsMiddleware.cs`
    - 在请求开始时递增 `in_progress`，请求结束时递减
    - 记录请求方法、路径模板（非具体路径，避免高基数）、状态码、耗时
    - 调用 `IMetricsService.RecordHttpRequest()` 更新指标
    - _Requirements: 2.2, 2.6_

  - [x] 6.3 实现 Metrics 端点 API Key 认证中间件
    - 在 `Nexus.API/Middleware/` 下创建 `MetricsApiKeyMiddleware.cs`
    - 仅对 `/metrics` 路径生效
    - 支持 `Authorization: Bearer <api-key>` 和 `?api_key=<key>` 两种认证方式
    - 也接受有效的管理员 JWT Token
    - API Key 未配置时仅接受管理员 JWT
    - 未认证返回 401
    - _Requirements: 6.3, 6.4_

  - [x] 6.4 在 `Program.cs` 中注册 OpenTelemetry Metrics 和 Prometheus 导出
    - 创建 `Nexus.API/Extensions/OpenTelemetryExtensions.cs` 扩展方法
    - 注册 `OpenTelemetry` Meter Provider，包含 ASP.NET Core、Runtime、Process instrumentation
    - 注册自定义 Meter（`MetricsService` 使用的 Meter）
    - 配置 Prometheus exporter，映射 `/metrics` 端点
    - 注册 `MetricsMiddleware` 和 `MetricsApiKeyMiddleware`
    - 注册 `IMetricsService` 为 Singleton
    - _Requirements: 2.1, 2.2, 2.3_

  - [x] 6.5 在现有业务代码中集成指标收集
    - 在 `FileEndpoints` 的上传、下载、删除操作中调用 `IMetricsService.IncrementFileOperation()`
    - 在 `AuthService` 登录成功/失败时更新会话计数
    - 在 SignalR Hub 的 `OnConnectedAsync`/`OnDisconnectedAsync` 中更新连接计数
    - _Requirements: 2.4, 2.5_

  - [x] 6.6 编写指标服务的单元测试和 Property 测试
    - 单元测试：`MetricsService` 各方法的基本功能
    - 单元测试：`MetricsMiddleware` 的请求记录逻辑
    - 单元测试：`MetricsApiKeyMiddleware` 的认证逻辑（正确 Key、错误 Key、无 Key、JWT）
    - **Property 3: HTTP 请求指标一致性** — 使用 FsCheck 生成随机的 HTTP 方法/路径/状态码组合，调用 RecordHttpRequest N 次，验证计数器值为 N
    - **Validates: Requirements 2.2**
    - **Property 4: 业务指标递增正确性** — 使用 FsCheck 生成随机的操作类型和次数 N，调用 IncrementFileOperation N 次，验证计数器递增 N
    - **Validates: Requirements 2.4**
    - _Requirements: 2.2, 2.4, 6.3_

- [x] 7. 检查点 - 确保指标导出测试全部通过
  - 确保所有测试通过，如有问题请向用户确认。

- [x] 8. OpenTelemetry APM 集成
  - [x] 8.1 实现 OpenTelemetry Tracing 配置
    - 在 `Nexus.API/Extensions/OpenTelemetryExtensions.cs` 中扩展追踪配置
    - 注册 ASP.NET Core、EF Core、HTTP Client 自动 instrumentation
    - 配置 OTLP 导出器（支持 gRPC 和 HTTP 协议，从 `ObservabilityOptions` 读取）
    - 设置 `ServiceName` 和 `ServiceVersion` 资源属性
    - _Requirements: 3.1, 3.2, 3.5_

  - [x] 8.2 实现慢请求标记处理器 `SlowRequestEnricher`
    - 在 `Nexus.Infrastructure/Observability/` 下创建 `SlowRequestEnricher.cs`
    - 继承 `BaseProcessor<Activity>`
    - 在 `OnEnd` 中检查 Activity 持续时间是否超过阈值
    - 超过阈值时添加 `slow_request=true` 标签和 `slow_request.threshold_ms` 标签
    - 阈值从 `ObservabilityOptions.SlowRequestThresholdMs` 读取
    - _Requirements: 3.4_

  - [x] 8.3 配置 Serilog 与 OpenTelemetry Trace 关联
    - 在 `Program.cs` 的 Serilog 配置中添加 `Enrich.WithSpanId()` 和 `Enrich.WithTraceId()`（通过 `Serilog.Enrichers.Span` 或手动从 `Activity.Current` 读取）
    - 确保日志输出模板包含 `{TraceId}` 和 `{SpanId}` 字段
    - 配置 `Serilog.Sinks.OpenTelemetry` 将日志发送到 OTLP 端点（可选，当 OtlpEndpoint 配置时启用）
    - _Requirements: 3.3_

  - [x] 8.4 编写 APM 集成的单元测试和 Property 测试
    - 单元测试：`SlowRequestEnricher` 的阈值判断逻辑
    - 单元测试：OpenTelemetry 配置扩展方法的服务注册验证
    - **Property 5: 慢请求标记正确性** — 使用 FsCheck 生成随机的持续时间（0-5000ms）和阈值（100-3000ms），创建 Activity 并设置持续时间，验证 SlowRequestEnricher 的标记行为
    - **Validates: Requirements 3.4**
    - _Requirements: 3.1, 3.4_

- [x] 9. 检查点 - 确保 APM 集成测试全部通过
  - 确保所有测试通过，如有问题请向用户确认。

- [x] 10. 前端健康检查仪表盘
  - [x] 10.1 创建前端类型定义和 API Hook
    - 在 `frontend/src/types/` 下创建 `health.ts`，定义 `HealthCheckData`、`HealthCheckEntry`、`HealthStatus` 类型
    - 在 `frontend/src/hooks/` 下创建 `useHealth.ts`，使用 TanStack Query 封装健康检查 API 调用
    - 配置 `refetchInterval: 30000`（30 秒自动刷新）
    - 实现状态颜色映射函数 `getStatusColor(status: HealthStatus): string`
    - 实现状态变更检测函数 `detectStatusChanges(prev, current): StatusChange[]`
    - _Requirements: 5.1, 5.2, 5.3_

  - [x] 10.2 创建健康检查仪表盘页面
    - 在 `frontend/src/app/[locale]/(dashboard)/health/page.tsx` 创建页面
    - 实现组件健康状态卡片（颜色编码：绿/黄/红）
    - 实现状态变更 toast 通知（使用 sonner 或项目现有的通知组件）
    - 实现关键性能指标趋势图（CPU、内存、请求延迟，使用 Recharts）
    - 使用 shadcn/ui 组件库，遵循项目现有的 UI 风格
    - 添加页面到侧边栏导航
    - _Requirements: 5.1, 5.2, 5.3, 5.4_

  - [x] 10.3 编写前端单元测试和 Property 测试
    - 单元测试：`useHealth` hook 的数据获取和自动刷新
    - 单元测试：健康检查仪表盘页面的渲染和交互
    - **Property 7: 健康状态颜色映射正确性** — 使用 fast-check 生成随机的状态值（Healthy/Degraded/Unhealthy），验证 `getStatusColor` 返回正确的颜色
    - **Validates: Requirements 5.1**
    - **Property 8: 状态变更通知检测** — 使用 fast-check 生成随机的前后状态快照对，验证 `detectStatusChanges` 正确识别恶化的组件
    - **Validates: Requirements 5.3**
    - _Requirements: 5.1, 5.3_

- [x] 11. 检查点 - 确保前端测试全部通过
  - 确保所有测试通过，如有问题请向用户确认。

- [x] 12. 集成联调与端到端验证
  - [x] 12.1 编写后端集成测试
    - 使用 `WebApplicationFactory` 测试完整的健康检查流程
    - 测试 `/metrics` 端点返回 Prometheus 格式数据，包含自定义指标名称
    - 测试 OpenTelemetry 追踪 Span 创建（使用 InMemory Exporter）
    - 测试 Serilog 日志中包含 TraceId
    - 测试端点认证和授权的完整流程
    - _Requirements: 1.1, 2.1, 3.1, 3.3, 6.1, 6.2, 6.3_

  - [x] 12.2 更新 Scalar API 文档
    - 确保新增的健康检查端点在 Scalar 文档中正确显示
    - 添加端点描述和响应示例
    - _Requirements: 1.1, 2.1_

- [x] 13. 最终检查点 - 确保所有测试通过
  - 确保所有后端和前端测试通过，如有问题请向用户确认。

## 备注

- 所有任务均为必需，确保代码质量和测试覆盖
- 每个任务引用具体的需求编号，确保需求可追溯
- Property 测试使用 FsCheck（后端）和 fast-check（前端），每个至少 100 次迭代
- 检查点任务确保增量验证，及时发现问题
- 集成测试使用 `WebApplicationFactory`，无需启动真实服务器
