---
inclusion: manual
title: "分层 DI 注册 - 每层通过 ServiceCollectionExtensions 集中注册服务"
category: "best-practices"
tags: ["dependency-injection", "ServiceCollection", "分层架构", "扩展方法", "服务注册"]
tech_stack: "csharp"
scope: "universal"
steering_mode: "manual"
file_match: ""
confidence: 2
created: "2026-02-09"
updated: "2026-02-09"
---

## 实践名称

分层 DI 注册（Layered DI Registration）— 每个架构层提供独立的 `ServiceCollectionExtensions` 扩展方法，在 `Program.cs` 中按层调用。

## 适用场景

多层架构项目（Api → Application → Infrastructure → Web），需要清晰的服务注册边界。避免所有服务注册堆积在 `Program.cs` 中，保持启动代码简洁。

## 实现方式

1. 每层创建 `ServiceCollectionExtensions` 静态类
2. 提供 `Add{Layer}Services()` 扩展方法（如 `AddApiServices()`、`AddInfrastructureServices()`）
3. 每层只注册自己负责的服务，不越界注册其他层的服务
4. `Program.cs` 中按依赖顺序调用
5. 需要配置的层接收 `IConfiguration` 参数

## 代码

```csharp
// Program.cs — 简洁的启动代码
builder.Services.AddApiServices();
builder.Services.AddApplicationServices(builder.Configuration);
builder.Services.AddInfrastructureServices(builder.Configuration);

// 各层扩展方法
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApiServices(this IServiceCollection services)
    {
        services.AddSingleton<SchemeManager>(sp => { /* 注册内建类型 */ });
        return services;
    }
}
```

## 收益说明

服务注册与架构层一一对应，职责清晰。新增服务时只需修改对应层的扩展方法，不影响其他层。`Program.cs` 保持 3-5 行注册代码，可读性极高。

## 更新历史
- 2026-02-09: 从 Flavor CMS 项目导入
