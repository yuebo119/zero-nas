using System.Security.Claims;
using Microsoft.Data.Sqlite;
using Nexus.Core.Configuration;
using Nexus.Core.Data;
using Nexus.Core.DTOs;
using Nexus.Infrastructure.Configuration;

namespace Nexus.API.Endpoints;

/// <summary>
/// 数据库配置 API 端点（管理员）。
/// 统一管理 nexus.db 与 hangfire.db 两个 SQLite 库的连接串与 PRAGMA 优化项，
/// 配置持久化于数据目录 database.json。
/// </summary>
public static class DatabaseConfigEndpoints
{
    /// <summary>
    /// 注册数据库配置相关的 API 端点
    /// </summary>
    public static IEndpointRouteBuilder MapDatabaseConfigEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/system/database")
            .WithTags("数据库配置")
            .WithDescription("SQLite 数据库连接串与性能优化配置接口（管理员）")
            .RequireAuthorization();

        // GET /api/v1/system/database - 获取数据库配置与状态
        group.MapGet("/", GetDatabaseConfigAsync)
            .WithName("GetDatabaseConfig")
            .WithSummary("获取数据库配置")
            .WithDescription("获取两个 SQLite 库的生效连接串、来源、文件状态、日志模式及 PRAGMA 优化配置")
            .Produces<ApiResponse<DatabaseConfigResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status403Forbidden);

        // PUT /api/v1/system/database - 更新数据库配置
        group.MapPut("/", UpdateDatabaseConfigAsync)
            .WithName("UpdateDatabaseConfig")
            .WithSummary("更新数据库配置")
            .WithDescription("修改数据库连接串或 PRAGMA 优化配置，保存到数据目录 database.json；连接串变更需重启生效")
            .Produces<ApiResponse<UpdateDatabaseConfigResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object>>(StatusCodes.Status403Forbidden);

        // POST /api/v1/system/database/validate-connection - 验证连接串
        group.MapPost("/validate-connection", ValidateConnectionAsync)
            .WithName("ValidateDatabaseConnection")
            .WithSummary("验证数据库连接串")
            .WithDescription("保存前验证候选连接串：解析路径、检查目录可写性与目标文件类型")
            .Produces<ApiResponse<ValidateConnectionStringResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized);

        return app;
    }

    /// <summary>
    /// 获取数据库配置与运行状态
    /// </summary>
    private static async Task<IResult> GetDatabaseConfigAsync(
        DatabaseOptionsStore store,
        ClaimsPrincipal user)
    {
        if (!IsAdmin(user))
            return Results.Json(
                ApiResponse<object>.Fail("PERMISSION_DENIED", "需要管理员权限"),
                statusCode: StatusCodes.Status403Forbidden);

        var response = await BuildResponseAsync(store);
        return Results.Ok(ApiResponse<DatabaseConfigResponse>.Ok(response, "获取数据库配置成功"));
    }

    /// <summary>
    /// 更新数据库配置
    /// </summary>
    private static async Task<IResult> UpdateDatabaseConfigAsync(
        UpdateDatabaseConfigRequest request,
        DatabaseOptionsStore store,
        ClaimsPrincipal user)
    {
        if (!IsAdmin(user))
            return Results.Json(
                ApiResponse<object>.Fail("PERMISSION_DENIED", "需要管理员权限"),
                statusCode: StatusCodes.Status403Forbidden);

        // 连接串先验证后保存
        foreach (var candidate in new[] { request.NexusConnectionString, request.HangfireConnectionString })
        {
            if (candidate is null) continue;
            var (isValid, _, _, error, _) = store.ValidateConnectionString(candidate);
            if (!isValid)
                return Results.Json(
                    ApiResponse<object>.Fail("INVALID_CONNECTION_STRING", error ?? "连接串不合法"),
                    statusCode: StatusCodes.Status400BadRequest);
        }

        // PRAGMA 值域校验
        var pragmaError = ValidatePragmas(request.Pragmas);
        if (pragmaError is not null)
            return Results.Json(
                ApiResponse<object>.Fail("INVALID_PRAGMA", pragmaError),
                statusCode: StatusCodes.Status400BadRequest);

        // 合并到现有配置（null 字段不修改）
        var current = store.Load() ?? new DatabaseOptions();
        if (request.NexusConnectionString is not null)
            current.NexusConnectionString = string.IsNullOrWhiteSpace(request.NexusConnectionString)
                ? null
                : request.NexusConnectionString;
        if (request.HangfireConnectionString is not null)
            current.HangfireConnectionString = string.IsNullOrWhiteSpace(request.HangfireConnectionString)
                ? null
                : request.HangfireConnectionString;
        if (request.Pragmas is not null)
            current.Pragmas = request.Pragmas;

        store.Save(current);

        var response = await BuildResponseAsync(store);
        var connectionChanged = request.NexusConnectionString is not null
            || request.HangfireConnectionString is not null;

        return Results.Ok(ApiResponse<UpdateDatabaseConfigResponse>.Ok(
            new UpdateDatabaseConfigResponse(
                response,
                RequiresRestart: connectionChanged,
                Message: connectionChanged
                    ? "连接串已保存，重启服务端后生效；PRAGMA 调整对新连接生效，重启后全量生效"
                    : "PRAGMA 配置已保存，对新连接生效，重启后全量生效"),
            "数据库配置已更新"));
    }

    /// <summary>
    /// 验证候选连接串
    /// </summary>
    private static async Task<IResult> ValidateConnectionAsync(
        ValidateConnectionStringRequest request,
        DatabaseOptionsStore store,
        ClaimsPrincipal user)
    {
        if (!IsAdmin(user))
            return Results.Json(
                ApiResponse<object>.Fail("PERMISSION_DENIED", "需要管理员权限"),
                statusCode: StatusCodes.Status403Forbidden);

        var (isValid, resolvedPath, fileExists, error, warning) =
            store.ValidateConnectionString(request.ConnectionString);

        // 合法时再实测打开一次，确认当前进程的 SQLite 提供程序能读
        if (isValid && resolvedPath is not null)
        {
            try
            {
                await using var connection = new SqliteConnection(request.ConnectionString);
                await connection.OpenAsync();
                await using var cmd = connection.CreateCommand();
                cmd.CommandText = "PRAGMA journal_mode;";
                await cmd.ExecuteScalarAsync();
            }
            catch (Exception ex)
            {
                return Results.Ok(ApiResponse<ValidateConnectionStringResponse>.Ok(
                    new ValidateConnectionStringResponse(false, resolvedPath, fileExists,
                        $"连接可用性测试失败: {ex.Message}", null),
                    "连接串验证完成"));
            }
        }

        return Results.Ok(ApiResponse<ValidateConnectionStringResponse>.Ok(
            new ValidateConnectionStringResponse(isValid, resolvedPath, fileExists, error, warning),
            "连接串验证完成"));
    }

    #region 辅助方法

    private static bool IsAdmin(ClaimsPrincipal user)
        => string.Equals(user.FindFirst(ClaimTypes.Role)?.Value, "admin", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// PRAGMA 值域校验，返回错误信息或 null。
    /// </summary>
    private static string? ValidatePragmas(Core.Configuration.PragmaSettings? p)
    {
        if (p is null) return null;

        if (p.BusyTimeoutMs is < 0 or > 60000)
            return "busy_timeout 应在 0 到 60000 毫秒之间";
        if (p.CacheSizeKb is < -1048576 or > 1048576)
            return "cache_size 应在 -1048576 到 1048576 KB 之间";
        if (p.MmapSizeBytes is < 0 or > 1099511627776)
            return "mmap_size 应在 0 到 1TB 之间";

        var synchronousAllowed = new[] { "OFF", "NORMAL", "FULL", "EXTRA" };
        if (!synchronousAllowed.Contains(p.Synchronous?.ToUpperInvariant()))
            return "synchronous 仅支持 OFF / NORMAL / FULL / EXTRA";

        var tempStoreAllowed = new[] { "DEFAULT", "FILE", "MEMORY" };
        if (!tempStoreAllowed.Contains(p.TempStore?.ToUpperInvariant()))
            return "temp_store 仅支持 DEFAULT / FILE / MEMORY";

        return null;
    }

    /// <summary>
    /// 组装配置响应：生效值、来源、文件状态与实测日志模式。
    /// </summary>
    private static async Task<DatabaseConfigResponse> BuildResponseAsync(DatabaseOptionsStore store)
    {
        var (nexusCs, nexusSource) = store.ResolveNexus();
        var (hangfireCs, hangfireSource) = store.ResolveHangfire();

        var nexusInfo = await BuildInstanceInfoAsync(nexusCs, nexusSource);
        var hangfireInfo = await BuildInstanceInfoAsync(hangfireCs, hangfireSource);

        var configFile = File.Exists(store.FilePath) ? store.FilePath : null;

        var message = nexusSource == ConfigSource.Environment || hangfireSource == ConfigSource.Environment
            ? "当前存在被环境变量覆盖的连接串，界面保存的值需移除对应环境变量并重启后生效"
            : null;

        return new DatabaseConfigResponse(
            nexusInfo,
            hangfireInfo,
            store.GetEffectivePragmas(),
            configFile,
            message);
    }

    private static async Task<DatabaseInstanceInfo> BuildInstanceInfoAsync(
        string connectionString, ConfigSource source)
    {
        var databasePath = SqliteConnectionPaths.ExtractDatabasePath(connectionString);
        var fileExists = File.Exists(databasePath);
        var fileSize = fileExists ? new FileInfo(databasePath).Length : 0;

        string? journalMode = null;
        if (fileExists)
        {
            try
            {
                await using var connection = new SqliteConnection(connectionString);
                await connection.OpenAsync();
                await using var cmd = connection.CreateCommand();
                cmd.CommandText = "PRAGMA journal_mode;";
                journalMode = (await cmd.ExecuteScalarAsync()) as string;
            }
            catch
            {
                journalMode = null; // 读取失败不阻塞配置展示
            }
        }

        return new DatabaseInstanceInfo(
            connectionString,
            source switch
            {
                ConfigSource.Environment => "environment",
                ConfigSource.File => "file",
                _ => "appsettings"
            },
            databasePath,
            fileExists,
            fileSize,
            journalMode,
            source == ConfigSource.Environment);
    }

    #endregion
}
