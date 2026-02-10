---
inclusion: fileMatch
fileMatchPattern: "**/*.cs,**/*.csproj"
---
# 最佳实践 - C# 知识汇总

- **分层 DI 注册**: 各层提供 Add{Layer}Services() 扩展方法，集中注册服务
- **乐观并发控制**: Extension 资源通过 version 字段实现乐观并发，冲突抛出异常
- **健康检查端点**: IHealthCheck 接口检查数据库连接，/healthz 返回 JSON 格式状态
- **ONNX 模型懒加载**: Task.Run 后台加载模型，IsInitialized 属性供业务层检查，双重检查锁定
- **SQLite PRAGMA 优化**: WAL 模式并发读写，256MB mmap，8MB 缓存，NoTracking 默认行为
- **路径-权限映射中间件**: 读/写权限双字典，最长路径前缀匹配，Admin 直接放行
