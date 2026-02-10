---
title: "ONNX 模型懒加载 - 后台异步初始化不阻塞应用启动"
category: "best-practices"
tags: ["ONNX", "AI", "懒加载", "后台初始化", "InferenceSession"]
tech_stack: "csharp"
scope: "universal"
inclusion: "manual"
file_match: ""
confidence: 2
created: "2026-02-09-23-05-10"
updated: "2026-02-09-23-05-10"
---

## 实践名称
ONNX 模型懒加载与后台初始化

## 适用场景
Web API 集成 AI 推理模型（ONNX Runtime），模型加载耗时较长，不应阻塞应用启动。

## 实现方式
1. `OnnxModelManager` 注册为 Singleton，持有多个 `InferenceSession`
2. 启动时通过 `Task.Run()` 后台异步初始化，不阻塞 HTTP 请求处理
3. `IsInitialized` 属性和各模型可用性属性供业务层检查
4. 使用 `lock` + 双重检查锁定防止并发初始化
5. 支持 `forceReload` 参数强制重新加载模型
6. 实现 `IDisposable` 释放 InferenceSession 资源

## 代码
```csharp
// 后台异步初始化，不阻塞启动
_ = Task.Run(async () => {
    try {
        await modelManager.InitializeAsync();
        Log.Information("AI 模型初始化完成（后台）");
    } catch (Exception ex) {
        Log.Warning(ex, "AI 模型初始化失败，AI 功能将不可用");
    }
});
```

## 收益说明
应用启动时间不受 AI 模型加载影响，AI 功能在后台准备就绪后自动可用，优雅降级。

## 更新历史
- 2026-02-09-23-05-10: 从 Nexus NAS 项目导入（OnnxModelManager.cs + Program.cs）
