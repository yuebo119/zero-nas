---
inclusion: manual
---
> 知识库 > 最佳实践 > csharp

# 最佳实践 - C# 索引

> 该目录下所有知识条目的索引。

| 文件名 | 标题 | 创建时间 | 简要描述 |
|--------|------|---------|---------|
| layered-di-registration.md | 分层 DI 注册 - 每层独立的 ServiceCollectionExtensions | 2026-02-09 | 各层提供 Add{Layer}Services() 扩展方法，集中注册服务，保持依赖方向清晰 |
| optimistic-concurrency-control.md | 乐观并发控制 - 基于 Version 字段的冲突检测 | 2026-02-09 | Extension 资源通过 version 字段实现乐观并发，更新时比较版本号，冲突抛出 ConcurrencyConflictException |
| health-check-endpoint.md | 健康检查端点 - IHealthCheck + /healthz JSON 响应 | 2026-02-09 | 实现 IHealthCheck 接口检查数据库连接，/healthz 端点返回 JSON 格式健康状态 |
| onnx-model-lazy-init.md | ONNX 模型懒加载 - 后台异步初始化不阻塞应用启动 | 2026-02-09 | Task.Run 后台加载模型，IsInitialized 属性供业务层检查，双重检查锁定防并发 |
| sqlite-pragma-optimization.md | SQLite PRAGMA 性能优化 - WAL 模式 + 内存映射 + 缓存调优 | 2026-02-09 | WAL 模式并发读写，256MB mmap，8MB 缓存，NoTracking 默认行为 |
| permission-middleware-path-map.md | 路径-权限映射中间件 - 基于字典的声明式权限验证 | 2026-02-09 | 读/写权限双字典，最长路径前缀匹配，Admin 直接放行，拒绝时记录审计日志 |
