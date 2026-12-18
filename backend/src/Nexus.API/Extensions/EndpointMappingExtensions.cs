using Nexus.API.Endpoints;
using Nexus.API.Frontend;
using Nexus.API.Hubs;
using Nexus.API.Middleware;
using Nexus.Core.DTOs;
using Nexus.Core.Exceptions;

namespace Nexus.API.Extensions;

/// <summary>
/// 端点映射扩展方法
/// 从 Program.cs 提取，集中管理所有 API 端点和 SignalR Hub 的注册
/// </summary>
public static class EndpointMappingExtensions
{
    /// <summary>
    /// 映射所有 API 端点和 SignalR Hub
    /// </summary>
    public static async Task<WebApplication> MapNexusEndpoints(this WebApplication app)
    {
        // ========================================
        // SignalR Hub 端点
        // ========================================
        app.MapHub<NotificationHub>("/hubs/notification");
        app.MapHub<BackupHub>("/hubs/backup");
        app.MapHub<AIProcessingHub>("/hubs/ai-processing");
        app.MapHub<ComposeHub>("/hubs/compose");
        app.MapHub<TerminalHub>("/hubs/terminal");

        // ========================================
        // 业务 API 端点
        // ========================================
        app.MapAuthEndpoints();
        app.MapFileEndpoints();
        app.MapShareEndpoints();
        app.MapMediaEndpoints();
        app.MapSearchEndpoints();
        app.MapUserEndpoints();
        app.MapPermissionEndpoints();
        app.MapQuotaEndpoints();
        app.MapSystemEndpoints();
        app.MapAIEndpoints();
        app.MapAiAssistantEndpoints();
        app.MapFfmpegEndpoints();
        app.MapUpdateEndpoints();
        app.MapStorageEndpoints();
        app.MapSettingsEndpoints();
        app.MapDatabaseConfigEndpoints();
        app.MapAuditEndpoints();
        app.MapDockerEndpoints();
        app.MapComposeEndpoints();
        app.MapDownloadEndpoints();
        app.MapBackupEndpoints();
        app.MapSecurityEndpoints();
        app.MapSchedulerEndpoints();
        app.MapSnapshotEndpoints();
        app.MapNotificationEndpoints();
        await app.MapWebDavEndpoints();
        app.MapWebAuthnEndpoints();
        app.MapFullTextSearchEndpoints();
        app.MapMediaScrapeEndpoints();
        app.MapRemoteAccessEndpoints();
        app.MapTorrentEndpoints();

        // ========================================
        // 基础设施端点
        // ========================================
        app.MapHealthCheckEndpoints();
        app.MapNexusOpenTelemetryEndpoints();

        // API 版本信息（带缓存）
        app.MapGet("/api/v1", () => ApiResponse<object>.Ok(new
        {
            Name = "Nexus NAS API",
            Version = "1.0.0",
            Description = "现代化个人云存储系统 API"
        }))
        .WithName("ApiInfo")
        .WithTags("System")
        .WithDescription("API 版本信息")
        .CacheOutput(policy => policy.Expire(TimeSpan.FromMinutes(5)));

        // ========================================
        // 开发环境测试端点
        // ========================================
        if (app.Environment.IsDevelopment())
        {
            MapTestEndpoints(app);
        }

        // 前端 SPA fallback（单文件 exe / Frontend:StaticPath 时启用；必须最后注册）
        app.MapFrontendFallback();

        return app;
    }

    /// <summary>
    /// 异常处理测试端点（仅开发环境）
    /// </summary>
    private static void MapTestEndpoints(WebApplication app)
    {
        var testGroup = app.MapGroup("/api/test/errors")
            .WithTags("Test")
            .WithDescription("异常处理测试端点（仅开发环境）");

        testGroup.MapGet("/unauthorized", () =>
        {
            throw new UnauthorizedException("测试未授权异常");
        }).WithName("TestUnauthorized").WithDescription("测试未授权异常");

        testGroup.MapGet("/file-not-found", () =>
        {
            throw new FileItemNotFoundException("test-file-id");
        }).WithName("TestFileNotFound").WithDescription("测试文件未找到异常");

        testGroup.MapGet("/quota-exceeded", () =>
        {
            throw new QuotaExceededException(10737418240, 10737418240);
        }).WithName("TestQuotaExceeded").WithDescription("测试配额超限异常");

        testGroup.MapGet("/path-traversal", () =>
        {
            throw new PathTraversalException("../../../etc/passwd");
        }).WithName("TestPathTraversal").WithDescription("测试路径遍历攻击异常");

        testGroup.MapGet("/internal-error", () =>
        {
            throw new InvalidOperationException("测试内部错误");
        }).WithName("TestInternalError").WithDescription("测试内部错误");
    }
}
