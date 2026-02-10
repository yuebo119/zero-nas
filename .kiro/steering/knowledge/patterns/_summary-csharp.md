---
inclusion: fileMatch
fileMatchPattern: "**/*.cs,**/*.csproj"
---
# 设计模式与架构模式 - C# 知识汇总

- **Extension 资源模型**: 借鉴 K8s GVK 体系，泛型基类 + SchemeManager 统一管理领域实体
- **Reconciler 最终一致性**: BackgroundService + Channel 工作队列 + 指数退避重试，声明式状态协调
- **全局异常中间件**: 中间件捕获 FlavorException/NexusException，pattern matching 映射到 HTTP 状态码
- **泛型 CRUD 端点**: MapExtensionEndpoints<T>() 自动映射标准 REST 端点
- **自定义异常体系**: NexusException 基类携带 ErrorCode/StatusCode/Details，配合 IStringLocalizer 国际化
- **跨平台策略工厂**: RuntimeInformation 判断平台，工厂自动选择 Windows/Linux 实现并注册到 DI
- **Minimal API 端点分组**: 每个功能模块一个静态类，MapGroup 设置公共前缀/标签/授权
- **中间件管道模式**: 异常处理（最外层）→ 压缩 → 认证 → 审计 → 权限，每层职责单一
