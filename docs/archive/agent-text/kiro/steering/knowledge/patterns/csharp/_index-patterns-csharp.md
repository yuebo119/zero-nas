---
inclusion: manual
---
> 知识库 > 设计模式与架构模式 > csharp

# 设计模式与架构模式 - C# 索引

> 该目录下所有知识条目的索引。

| 文件名 | 标题 | 创建时间 | 简要描述 |
|--------|------|---------|---------|
| extension-resource-model.md | Extension 资源模型 - 基于 GVK 标识的统一实体抽象 | 2026-02-09 | 借鉴 Kubernetes GVK 体系，通过泛型基类和 SchemeManager 统一管理所有领域实体 |
| reconciler-eventual-consistency.md | Reconciler 最终一致性模式 - 基于 Channel 工作队列的声明式状态协调 | 2026-02-09 | BackgroundService + Channel 工作队列 + 指数退避重试，实现资源状态的最终一致性 |
| global-exception-middleware.md | 全局异常中间件 - 领域异常到 RFC 7807 Problem Details 的统一映射 | 2026-02-09 | 中间件统一捕获 FlavorException，通过 pattern matching 映射到 HTTP 状态码和 ProblemDetails |
| generic-crud-endpoint-helper.md | 泛型 CRUD 端点辅助方法 - 消除 Minimal API 重复端点映射代码 | 2026-02-09 | 泛型扩展方法 MapExtensionEndpoints<T>() 自动映射标准 REST 端点，支持授权策略配置 |
| custom-exception-hierarchy.md | 自定义异常体系 - 基类携带 ErrorCode + StatusCode 的领域异常 | 2026-02-09 | NexusException 基类携带 ErrorCode/StatusCode/Details，全局中间件统一映射为 API 响应 |
| platform-strategy-factory.md | 跨平台策略工厂 - 基于 RuntimeInformation 的平台适配模式 | 2026-02-09 | 工厂通过 RuntimeInformation 判断平台，自动选择 Windows/Linux 实现并注册到 DI |
| minimal-api-endpoint-group.md | Minimal API 端点分组 - 静态类 + MapGroup 扩展方法模式 | 2026-02-09 | 每个功能模块一个静态类，MapGroup 设置公共前缀/标签/授权，处理方法为 private static |
| middleware-pipeline-pattern.md | 中间件管道模式 - 审计 + 权限 + 异常处理的有序管道 | 2026-02-09 | 异常处理（最外层）→ 压缩 → 认证 → 审计 → 权限，每层职责单一 |
