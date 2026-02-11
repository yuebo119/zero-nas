# 需求文档：健康检查与可观测性

## 简介

为 Nexus NAS 系统添加全面的健康检查与可观测性功能，包括 ASP.NET Core 内置健康检查框架集成、Prometheus 指标导出和结构化 APM 集成。该功能旨在提升系统的运维能力，使管理员能够实时监控系统各组件的健康状态、性能指标和运行趋势，及时发现和定位问题。

## 术语表

- **Health_Check_System**：基于 ASP.NET Core 内置健康检查框架的健康检查系统，负责检测各组件的运行状态
- **Metrics_Exporter**：Prometheus 指标导出器，负责收集和暴露系统运行指标
- **APM_Integration**：应用性能监控集成模块，基于 OpenTelemetry 提供分布式追踪和结构化遥测数据
- **Health_Check_Endpoint**：健康检查 HTTP 端点，对外暴露系统健康状态
- **Health_Check_UI**：前端健康检查仪表盘，可视化展示系统健康状态和指标数据
- **Readiness_Probe**：就绪探针，指示系统是否准备好接受请求
- **Liveness_Probe**：存活探针，指示系统进程是否正常运行
- **Startup_Probe**：启动探针，指示系统是否完成初始化

## 需求

### 需求 1：健康检查端点

**用户故事：** 作为系统管理员，我希望通过标准化的健康检查端点监控系统各组件的运行状态，以便及时发现故障并采取措施。

#### 验收标准

1. WHEN 客户端请求 `/health` 端点，THE Health_Check_System SHALL 返回包含所有组件健康状态的聚合结果，响应格式符合 ASP.NET Core 健康检查标准
2. WHEN 客户端请求 `/health/ready` 端点，THE Health_Check_System SHALL 返回就绪状态，指示系统是否准备好处理业务请求
3. WHEN 客户端请求 `/health/live` 端点，THE Health_Check_System SHALL 返回存活状态，指示系统进程是否正常运行
4. WHEN 客户端请求 `/health/startup` 端点，THE Health_Check_System SHALL 返回启动状态，指示系统是否完成初始化
5. THE Health_Check_System SHALL 对以下组件执行独立的健康检查：SQLite 数据库连接、Hangfire 后台任务服务、SignalR 连接、磁盘存储空间、ONNX AI 模型服务
6. WHEN 任一组件健康检查失败，THE Health_Check_System SHALL 将整体状态标记为 Degraded 或 Unhealthy，并在响应中包含失败组件的详细信息
7. IF 健康检查执行超过 5 秒，THEN THE Health_Check_System SHALL 超时并返回 Unhealthy 状态，同时记录超时日志

### 需求 2：Prometheus 指标导出

**用户故事：** 作为系统管理员，我希望系统能够以 Prometheus 格式导出运行指标，以便使用 Grafana 等工具进行可视化监控和告警。

#### 验收标准

1. WHEN 客户端请求 `/metrics` 端点，THE Metrics_Exporter SHALL 以 Prometheus 文本格式返回所有系统指标
2. THE Metrics_Exporter SHALL 导出以下 HTTP 请求指标：请求总数（按方法、路径、状态码分组）、请求持续时间直方图、当前活跃请求数
3. THE Metrics_Exporter SHALL 导出以下系统资源指标：进程 CPU 使用率、进程内存使用量、GC 回收次数和暂停时间、线程池使用情况
4. THE Metrics_Exporter SHALL 导出以下业务指标：活跃用户会话数、文件操作计数（上传、下载、删除）、存储使用量、Hangfire 任务队列深度和执行状态
5. THE Metrics_Exporter SHALL 导出以下 SignalR 指标：当前连接数（按 Hub 分组）、消息发送和接收计数
6. WHEN 新的 HTTP 请求完成时，THE Metrics_Exporter SHALL 在 100 毫秒内更新对应的指标计数器

### 需求 3：结构化 APM 集成

**用户故事：** 作为系统管理员，我希望系统集成 OpenTelemetry 标准的分布式追踪，以便追踪请求链路、定位性能瓶颈。

#### 验收标准

1. THE APM_Integration SHALL 基于 OpenTelemetry SDK 实现分布式追踪，自动为每个 HTTP 请求创建 Trace 和 Span
2. THE APM_Integration SHALL 为以下操作自动创建子 Span：EF Core 数据库查询、HTTP 出站请求、SignalR 消息处理
3. THE APM_Integration SHALL 将 Serilog 结构化日志与 OpenTelemetry Trace 关联，在日志中包含 TraceId 和 SpanId
4. WHEN 请求处理时间超过配置的阈值（默认 1 秒），THE APM_Integration SHALL 在 Span 中标记该请求为慢请求
5. THE APM_Integration SHALL 支持通过配置文件指定 OTLP 导出端点，支持 gRPC 和 HTTP 协议

### 需求 4：健康检查配置管理

**用户故事：** 作为系统管理员，我希望能够通过配置文件灵活调整健康检查的行为参数，以便适应不同的部署环境。

#### 验收标准

1. THE Health_Check_System SHALL 支持通过 `appsettings.json` 配置以下参数：各组件检查的超时时间、检查间隔、磁盘空间告警阈值
2. WHEN 配置文件中缺少健康检查配置节，THE Health_Check_System SHALL 使用合理的默认值正常运行
3. IF 配置值不合法（如负数超时时间），THEN THE Health_Check_System SHALL 记录警告日志并回退到默认值

### 需求 5：前端健康检查仪表盘

**用户故事：** 作为系统管理员，我希望在前端管理界面中查看系统健康状态和关键指标，以便直观地了解系统运行情况。

#### 验收标准

1. WHEN 管理员访问健康检查仪表盘页面，THE Health_Check_UI SHALL 展示所有组件的健康状态，使用颜色编码区分 Healthy（绿色）、Degraded（黄色）和 Unhealthy（红色）
2. THE Health_Check_UI SHALL 每 30 秒自动刷新健康状态数据，无需手动刷新页面
3. WHEN 组件状态从 Healthy 变为 Degraded 或 Unhealthy，THE Health_Check_UI SHALL 显示状态变更通知
4. THE Health_Check_UI SHALL 展示关键性能指标的实时趋势图，包括 CPU 使用率、内存使用量、请求延迟

### 需求 6：安全与访问控制

**用户故事：** 作为系统管理员，我希望健康检查和指标端点具有适当的访问控制，以防止敏感运维信息泄露。

#### 验收标准

1. THE Health_Check_Endpoint `/health/live` SHALL 允许匿名访问，用于容器编排平台的存活探测
2. THE Health_Check_Endpoint `/health/ready` 和 `/health` SHALL 要求管理员身份认证后才能访问详细的组件状态信息
3. THE Metrics_Exporter `/metrics` 端点 SHALL 要求管理员身份认证或配置的 API Key 才能访问
4. WHEN 未认证用户访问受保护的健康检查端点，THE Health_Check_System SHALL 返回 401 状态码
