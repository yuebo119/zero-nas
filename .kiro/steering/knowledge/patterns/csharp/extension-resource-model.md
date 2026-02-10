---
inclusion: manual
title: "Extension 资源模型 - 基于 GVK 标识的统一实体抽象"
category: "patterns"
tags: ["extension", "GVK", "resource-model", "泛型基类", "统一CRUD", "Kubernetes风格"]
tech_stack: "csharp"
scope: "project"
steering_mode: "manual"
file_match: ""
confidence: 2
created: "2026-02-09"
updated: "2026-02-09"
---

## 模式名称

Extension 资源模型（Extension Resource Model）— 借鉴 Kubernetes 的 GVK（Group, Version, Kind）标识体系，将所有领域实体统一为"扩展资源"。

## 适用场景

需要统一管理多种领域实体（文章、分类、标签、用户、插件等），且希望通过单一接口 `IExtensionClient` 完成所有类型的 CRUD 操作。适用于 CMS、PaaS 平台等需要动态扩展实体类型的系统。

## 实现方式

1. 定义 `Extension<TSpec, TStatus>` 泛型基类，包含 `Metadata`、`Spec`、`Status` 三部分
2. 通过 `[Extension]` 特性标注 GVK（Group, Version, Kind）唯一标识
3. `SchemeManager` 维护 GVK → CLR 类型的注册表（Singleton）
4. `IExtensionClient` 提供泛型 CRUD，内部通过 GVK 路由到正确的存储
5. Spec/Status 序列化为 JSON 存储，支持动态 Schema

## 代码

```csharp
// GVK 标识（record 不可变）
public record GroupVersionKind(string Group, string Version, string Kind);

// 泛型基类
public abstract class Extension<TSpec, TStatus> : IExtension
    where TSpec : class, new()
    where TStatus : class, new()
{
    public ExtensionMetadata Metadata { get; set; } = new();
    public TSpec Spec { get; set; } = new();
    public TStatus Status { get; set; } = new();
}

// 具体资源类型
[Extension(Group = "content.flavor", Version = "v1", Kind = "Post")]
public class Post : Extension<PostSpec, PostStatus> { }
```

## 更新历史
- 2026-02-09: 从 Flavor CMS 项目导入
