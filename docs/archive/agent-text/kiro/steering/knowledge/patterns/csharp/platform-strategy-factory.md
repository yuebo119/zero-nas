---
title: "跨平台策略工厂 - 基于 RuntimeInformation 的平台适配模式"
category: "patterns"
tags: ["策略模式", "工厂模式", "跨平台", "DI", "RuntimeInformation"]
tech_stack: "csharp"
scope: "universal"
inclusion: "manual"
file_match: ""
confidence: 2
created: "2026-02-09-23-05-10"
updated: "2026-02-09-23-05-10"
---

## 模式名称
跨平台策略工厂（Platform Strategy Factory）

## 适用场景
需要根据操作系统提供不同实现时（如文件回收站、系统通知、原生 API 调用），使用工厂 + 策略模式自动选择平台实现。

## 实现方式
1. 定义统一接口（如 `IRecycleBin`）
2. 为每个平台提供具体实现（`WindowsRecycleBin`、`LinuxRecycleBin`）
3. 工厂类通过 `RuntimeInformation.IsOSPlatform()` 判断平台
4. 提供 `IServiceCollection` 扩展方法一键注册

## 代码
```csharp
public static class RecycleBinFactory
{
    public static IServiceCollection AddRecycleBin(
        this IServiceCollection services)
    {
        services.AddSingleton<IRecycleBin>(sp =>
            RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? new WindowsRecycleBin(sp.GetRequiredService<ILogger<WindowsRecycleBin>>())
                : new LinuxRecycleBin(sp.GetRequiredService<ILogger<LinuxRecycleBin>>()));
        return services;
    }
}
```

## 更新历史
- 2026-02-09-23-05-10: 从 Nexus NAS 项目导入（RecycleBinFactory.cs）
