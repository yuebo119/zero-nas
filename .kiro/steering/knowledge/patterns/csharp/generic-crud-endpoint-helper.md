---
inclusion: manual
title: "泛型 CRUD 端点辅助方法 - 消除 Minimal API 重复端点映射代码"
category: "patterns"
tags: ["minimal-api", "generic-endpoint", "CRUD", "DRY", "端点映射", "MapGroup"]
tech_stack: "csharp"
scope: "universal"
steering_mode: "manual"
file_match: ""
confidence: 2
created: "2026-02-09"
updated: "2026-02-09"
---

## 模式名称

泛型 CRUD 端点辅助方法 — 通过泛型扩展方法 `MapExtensionEndpoints<T>()` 为任意资源类型自动映射标准 REST 端点（GET/POST/PUT/DELETE），消除重复代码。

## 适用场景

多种资源类型共享相同的 CRUD 端点结构（列表、获取、创建、更新、删除），仅资源类型和授权策略不同。适用于基于 Minimal API 的 RESTful 服务。

## 实现方式

1. 定义 `MapExtensionEndpoints<T>()` 泛型扩展方法，接收 `RouteGroupBuilder`
2. 内部映射 GET（列表+单个）、POST、PUT、DELETE 五个端点
3. 通过 `EndpointAuthOptions` 配置读/写操作的授权策略
4. 端点方法通过参数注入 `IExtensionClient`，不直接操作数据库
5. 创建成功返回 201 + Location Header，删除返回 204

## 代码

```csharp
// 一行代码映射完整 CRUD 端点
app.MapGroup("/api/v1/posts")
   .MapExtensionEndpoints<Post>(new EndpointAuthOptions
   {
       ReadPolicy = null, // 匿名可读
       WritePolicy = AuthorizationPolicies.RequireAuthor
   });

// 泛型方法签名
public static RouteGroupBuilder MapExtensionEndpoints<T>(
    this RouteGroupBuilder group,
    EndpointAuthOptions? authOptions = null) where T : class
```

## 更新历史
- 2026-02-09: 从 Flavor CMS 项目导入
