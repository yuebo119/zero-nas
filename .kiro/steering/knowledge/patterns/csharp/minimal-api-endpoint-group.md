---
title: "Minimal API 端点分组 - 静态类 + MapGroup 扩展方法模式"
category: "patterns"
tags: ["Minimal API", "端点分组", "扩展方法", "REST", "MapGroup"]
tech_stack: "csharp"
scope: "universal"
inclusion: "manual"
file_match: ""
confidence: 2
created: "2026-02-09-23-05-10"
updated: "2026-02-09-23-05-10"
---

## 模式名称
Minimal API 端点分组模式（Endpoint Group Pattern）

## 适用场景
ASP.NET Core Minimal API 项目中，需要按功能模块组织大量端点，避免 Program.cs 膨胀。

## 实现方式
1. 每个功能模块一个静态类（如 `FileEndpoints`、`AuthEndpoints`）
2. 提供 `IEndpointRouteBuilder` 扩展方法 `Map{Module}Endpoints()`
3. 内部使用 `MapGroup()` 设置公共前缀、标签、授权策略
4. 端点处理方法为 `private static async Task<IResult>` 方法
5. Program.cs 中链式调用 `app.MapXxxEndpoints()`

## 代码
```csharp
public static class FileEndpoints
{
    public static IEndpointRouteBuilder MapFileEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/files")
            .WithTags("文件管理")
            .RequireAuthorization();
        group.MapGet("/", GetFilesAsync)
            .WithName("GetFiles")
            .Produces<ApiResponse<FileListResponse>>();
        return app;
    }
    private static async Task<IResult> GetFilesAsync(...) { }
}
```

## 更新历史
- 2026-02-09-23-05-10: 从 Nexus NAS 项目导入（FileEndpoints.cs 等 17 个端点文件）
