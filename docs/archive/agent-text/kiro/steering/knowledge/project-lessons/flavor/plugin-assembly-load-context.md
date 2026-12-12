---
inclusion: manual
title: "插件系统 AssemblyLoadContext 隔离 - 托管插件的加载、扫描与卸载"
category: "project-lessons"
tags: ["plugin", "AssemblyLoadContext", "隔离加载", "插件系统", "GVK注册", "热卸载"]
tech_stack: "csharp"
scope: "project"
steering_mode: "manual"
file_match: ""
confidence: 2
created: "2026-02-09"
updated: "2026-02-09"
---

## 项目背景

Flavor CMS 插件系统支持三层架构：脚本插件（Jint）、托管插件（AssemblyLoadContext）、外部插件（HTTP/gRPC）。托管插件需要隔离加载 .NET 程序集，避免插件间的类型冲突。

## 教训描述

使用 `AssemblyLoadContext` 实现托管插件隔离加载的关键经验：
1. 每个插件创建独立的 `AssemblyLoadContext`，实现类型隔离
2. 加载后扫描三类接口：`IPlugin`（生命周期）、`IPluginStartup`（DI + 端点）、`[Extension]`（GVK 注册）
3. 插件端点自动添加路由前缀 `/api/v1/plugins/{plugin-name}/`
4. 卸载时先调用 `IPlugin.ShutdownAsync()` 清理资源，再 `Unload()` 释放 AssemblyLoadContext
5. GVK 冲突（`SchemeException`）需包装为 `PluginLoadException` 并回滚加载
6. 使用 `ConcurrentDictionary` 跟踪已加载插件，支持并发安全的查询和卸载

## 改进建议

```csharp
// 加载流程
var loadContext = new PluginAssemblyLoadContext(assemblyPath, pluginName);
var assembly = loadContext.LoadFromAssemblyPath(assemblyPath);
var plugins = ScanAndCreateInstances<IPlugin>(assembly);
var registeredGvks = RegisterExtensionTypes(assembly);
foreach (var plugin in plugins)
    await plugin.InitializeAsync(context, ct);

// 卸载流程
foreach (var plugin in loadedPlugin.Plugins)
    await plugin.ShutdownAsync(ct);
loadedPlugin.LoadContext.Unload();
```

## 适用场景

需要运行时加载/卸载第三方 .NET 程序集的系统，如 CMS 插件、游戏 Mod、IDE 扩展。要求插件间类型隔离且支持热卸载。

## 更新历史
- 2026-02-09: 从 Flavor CMS 项目导入
