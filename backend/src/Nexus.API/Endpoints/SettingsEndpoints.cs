using System.Security.Claims;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 系统设置 API 端点
/// 提供系统配置和用户偏好设置的管理接口
/// </summary>
public static class SettingsEndpoints
{
    /// <summary>
    /// 注册系统设置相关的 API 端点
    /// </summary>
    public static IEndpointRouteBuilder MapSettingsEndpoints(this IEndpointRouteBuilder app)
    {
        // 系统设置端点组（需要管理员权限）
        var systemGroup = app.MapGroup("/api/v1/system/settings")
            .WithTags("系统设置")
            .WithDescription("系统配置管理接口（管理员）")
            .RequireAuthorization();

        // GET /api/v1/system/settings - 获取系统设置
        systemGroup.MapGet("/", GetSystemSettingsAsync)
            .WithName("GetSystemSettings")
            .WithSummary("获取系统设置")
            .WithDescription("获取所有系统级别的配置项，包括站点设置、注册设置、存储设置、安全设置、维护设置和通知设置")
            .Produces<ApiResponse<SystemSettingsResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status403Forbidden);

        // PUT /api/v1/system/settings - 更新系统设置
        systemGroup.MapPut("/", UpdateSystemSettingsAsync)
            .WithName("UpdateSystemSettings")
            .WithSummary("更新系统设置")
            .WithDescription("更新系统级别的配置项，仅管理员可操作")
            .Produces<ApiResponse<SystemSettingsResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status403Forbidden)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        // 用户偏好设置端点组
        var preferencesGroup = app.MapGroup("/api/v1/users/me/preferences")
            .WithTags("用户偏好")
            .WithDescription("用户个人偏好设置接口")
            .RequireAuthorization();

        // GET /api/v1/users/me/preferences - 获取当前用户偏好设置
        preferencesGroup.MapGet("/", GetUserPreferencesAsync)
            .WithName("GetUserPreferences")
            .WithSummary("获取用户偏好设置")
            .WithDescription("获取当前登录用户的个人偏好设置，包括主题、语言、通知设置等")
            .Produces<ApiResponse<UserPreferencesResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized);

        // PUT /api/v1/users/me/preferences - 更新当前用户偏好设置
        preferencesGroup.MapPut("/", UpdateUserPreferencesAsync)
            .WithName("UpdateUserPreferences")
            .WithSummary("更新用户偏好设置")
            .WithDescription("更新当前登录用户的个人偏好设置")
            .Produces<ApiResponse<UserPreferencesResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest);

        // 公开端点（无需认证）
        var publicGroup = app.MapGroup("/api/v1/public/settings")
            .WithTags("公开设置")
            .WithDescription("公开的系统设置接口");

        // GET /api/v1/public/settings/site - 获取站点公开信息
        publicGroup.MapGet("/site", GetPublicSiteSettingsAsync)
            .WithName("GetPublicSiteSettings")
            .WithSummary("获取站点公开信息")
            .WithDescription("获取站点名称、描述等公开信息，无需认证")
            .Produces<ApiResponse<PublicSiteSettingsResponse>>(StatusCodes.Status200OK);

        // GET /api/v1/public/settings/maintenance - 获取维护状态
        publicGroup.MapGet("/maintenance", GetMaintenanceStatusAsync)
            .WithName("GetMaintenanceStatus")
            .WithSummary("获取维护状态")
            .WithDescription("检查系统是否处于维护模式")
            .Produces<ApiResponse<MaintenanceStatusResponse>>(StatusCodes.Status200OK);

        // 根目录配置端点组
        var rootDirGroup = app.MapGroup("/api/v1/settings")
            .WithTags("根目录配置")
            .WithDescription("文件管理根目录配置接口")
            .RequireAuthorization();

        // GET /api/v1/settings/root-directory - 获取根目录配置
        rootDirGroup.MapGet("/root-directory", GetRootDirectoryAsync)
            .WithName("GetRootDirectory")
            .WithSummary("获取根目录配置")
            .WithDescription("获取当前配置的文件管理根目录")
            .Produces<ApiResponse<RootDirectoryResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized);

        // POST /api/v1/settings/root-directory - 设置根目录（管理员：改的是全局存储落点）
        rootDirGroup.MapPost("/root-directory", SetRootDirectoryAsync)
            .WithName("SetRootDirectory")
            .WithSummary("设置根目录")
            .WithDescription("配置文件管理的根目录路径")
            .Produces<ApiResponse<RootDirectoryResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("AdminOnly");

        // POST /api/v1/settings/validate-path - 验证路径（管理员：会探测宿主机路径）
        rootDirGroup.MapPost("/validate-path", ValidatePathAsync)
            .WithName("ValidatePath")
            .WithSummary("验证路径")
            .WithDescription("验证指定路径的有效性和可访问性")
            .Produces<ApiResponse<ValidatePathResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("AdminOnly");

        // POST /api/v1/settings/browse-directory - 浏览目录（管理员：返回宿主机目录结构）
        rootDirGroup.MapPost("/browse-directory", BrowseDirectoryAsync)
            .WithName("BrowseDirectory")
            .WithSummary("浏览目录")
            .WithDescription("浏览服务器上的目录结构，用于目录选择器")
            .Produces<ApiResponse<BrowseDirectoryResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("AdminOnly");

        // GET /api/v1/settings/directories - 获取各模块目录配置
        rootDirGroup.MapGet("/directories", GetDirectorySettingsAsync)
            .WithName("GetDirectorySettings")
            .WithSummary("获取各模块目录配置")
            .WithDescription("获取存储/下载/备份/AI 模型的目录配置")
            .Produces<ApiResponse<DirectorySettingsResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized);

        // PUT /api/v1/settings/directories - 更新各模块目录配置（管理员）
        rootDirGroup.MapPut("/directories", UpdateDirectorySettingsAsync)
            .WithName("UpdateDirectorySettings")
            .WithSummary("更新各模块目录配置")
            .WithDescription("更新存储/下载/备份/AI 模型的目录配置，null 字段保持原值")
            .Produces<ApiResponse<DirectorySettingsResponse>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object>>(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("AdminOnly");

        return app;
    }

    #region 系统设置端点

    /// <summary>
    /// 获取系统设置
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 14.1: 能够获取站点名称和基本信息
    /// - 14.2: 能够获取用户注册开关状态
    /// - 14.3: 能够获取默认存储配额和最大文件大小限制
    /// - 14.4: 能够获取允许上传的文件类型
    /// - 14.5: 能够获取维护模式状态
    /// </remarks>
    private static async Task<IResult> GetSystemSettingsAsync(
        ISettingsService settingsService,
        ClaimsPrincipal user)
    {
        // 检查管理员权限
        var role = user.FindFirst(ClaimTypes.Role)?.Value;
        if (role?.ToLower() != "admin")
        {
            return Results.Json(
                ApiResponse<object>.Fail("PERMISSION_DENIED", "需要管理员权限"),
                statusCode: StatusCodes.Status403Forbidden);
        }

        var settings = await settingsService.GetSystemSettingsAsync();
        return Results.Ok(ApiResponse<SystemSettingsResponse>.Ok(settings, "获取系统设置成功"));
    }

    /// <summary>
    /// 更新系统设置
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 14.1: 能够配置站点名称和基本信息
    /// - 14.2: 能够开启或关闭用户注册功能
    /// - 14.3: 能够设置默认存储配额和最大文件大小限制
    /// - 14.4: 能够配置允许上传的文件类型
    /// - 14.5: 能够开启维护模式
    /// </remarks>
    private static async Task<IResult> UpdateSystemSettingsAsync(
        UpdateSystemSettingsRequest request,
        ISettingsService settingsService,
        ClaimsPrincipal user)
    {
        // 检查管理员权限
        var role = user.FindFirst(ClaimTypes.Role)?.Value;
        if (role?.ToLower() != "admin")
        {
            return Results.Json(
                ApiResponse<object>.Fail("PERMISSION_DENIED", "需要管理员权限"),
                statusCode: StatusCodes.Status403Forbidden);
        }

        // 验证请求
        var validationErrors = ValidateUpdateRequest(request);
        if (validationErrors.Count > 0)
        {
            return Results.Json(
                ApiResponse<object>.Fail("VALIDATION_ERROR", "请求参数验证失败", validationErrors),
                statusCode: StatusCodes.Status400BadRequest);
        }

        var settings = await settingsService.UpdateSystemSettingsAsync(request);
        return Results.Ok(ApiResponse<SystemSettingsResponse>.Ok(settings, "更新系统设置成功"));
    }

    #endregion

    #region 用户偏好设置端点

    /// <summary>
    /// 获取用户偏好设置
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 14.6: 能够获取个人偏好：主题、语言、通知设置
    /// </remarks>
    private static async Task<IResult> GetUserPreferencesAsync(
        ISettingsService settingsService,
        ClaimsPrincipal user)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Json(
                ApiResponse<object>.Fail("AUTH_REQUIRED", "需要登录"),
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var preferences = await settingsService.GetUserPreferencesAsync(userId);
        return Results.Ok(ApiResponse<UserPreferencesResponse>.Ok(preferences, "获取用户偏好设置成功"));
    }

    /// <summary>
    /// 更新用户偏好设置
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 14.6: 能够配置个人偏好：主题、语言、通知设置
    /// </remarks>
    private static async Task<IResult> UpdateUserPreferencesAsync(
        UpdateUserPreferencesRequest request,
        ISettingsService settingsService,
        ClaimsPrincipal user)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Json(
                ApiResponse<object>.Fail("AUTH_REQUIRED", "需要登录"),
                statusCode: StatusCodes.Status401Unauthorized);
        }

        // 验证请求
        var validationErrors = ValidatePreferencesRequest(request);
        if (validationErrors.Count > 0)
        {
            return Results.Json(
                ApiResponse<object>.Fail("VALIDATION_ERROR", "请求参数验证失败", validationErrors),
                statusCode: StatusCodes.Status400BadRequest);
        }

        var preferences = await settingsService.UpdateUserPreferencesAsync(userId, request);
        return Results.Ok(ApiResponse<UserPreferencesResponse>.Ok(preferences, "更新用户偏好设置成功"));
    }

    #endregion

    #region 公开端点

    /// <summary>
    /// 获取站点公开信息
    /// </summary>
    private static async Task<IResult> GetPublicSiteSettingsAsync(ISettingsService settingsService)
    {
        var settings = await settingsService.GetSystemSettingsAsync();
        
        var response = new PublicSiteSettingsResponse(
            Name: settings.Site.Name,
            Description: settings.Site.Description,
            Logo: settings.Site.Logo,
            AllowRegistration: settings.Registration.AllowRegistration
        );

        return Results.Ok(ApiResponse<PublicSiteSettingsResponse>.Ok(response, "获取站点信息成功"));
    }

    /// <summary>
    /// 获取维护状态
    /// </summary>
    private static async Task<IResult> GetMaintenanceStatusAsync(ISettingsService settingsService)
    {
        var isMaintenanceMode = await settingsService.IsMaintenanceModeAsync();
        var message = isMaintenanceMode ? await settingsService.GetMaintenanceMessageAsync() : null;

        var response = new MaintenanceStatusResponse(
            IsEnabled: isMaintenanceMode,
            Message: message
        );

        return Results.Ok(ApiResponse<MaintenanceStatusResponse>.Ok(response, "获取维护状态成功"));
    }

    #endregion

    #region 根目录配置端点

    /// <summary>
    /// 获取根目录配置
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 4.1: 后端提供根目录配置的 CRUD API
    /// </remarks>
    private static async Task<IResult> GetRootDirectoryAsync(
        ISettingsService settingsService,
        ClaimsPrincipal user)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Json(
                ApiResponse<object>.Fail("AUTH_REQUIRED", "需要登录"),
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var response = await settingsService.GetRootDirectoryAsync();
        return Results.Ok(ApiResponse<RootDirectoryResponse>.Ok(response, "获取根目录配置成功"));
    }

    /// <summary>
    /// 设置根目录
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 4.3: 配置持久化到用户设置
    /// - 4.4: 路径验证检查存在性和可访问性
    /// </remarks>
    private static async Task<IResult> SetRootDirectoryAsync(
        SetRootDirectoryRequest request,
        ISettingsService settingsService,
        ClaimsPrincipal user)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Json(
                ApiResponse<object>.Fail("AUTH_REQUIRED", "需要登录"),
                statusCode: StatusCodes.Status401Unauthorized);
        }

        // 验证请求
        if (string.IsNullOrWhiteSpace(request.Path))
        {
            return Results.Json(
                ApiResponse<object>.Fail("VALIDATION_ERROR", "路径不能为空"),
                statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            var response = await settingsService.SetRootDirectoryAsync(request.Path);
            return Results.Ok(ApiResponse<RootDirectoryResponse>.Ok(response, "设置根目录成功"));
        }
        catch (InvalidOperationException ex)
        {
            return Results.Json(
                ApiResponse<object>.Fail("PATH_INVALID", ex.Message),
                statusCode: StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>
    /// 验证路径
    /// </summary>
    /// <remarks>
    /// 验收标准:
    /// - 4.2: 路径验证检查存在性和可访问性
    /// </remarks>
    private static async Task<IResult> ValidatePathAsync(
        ValidatePathRequest request,
        ISettingsService settingsService,
        ClaimsPrincipal user)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Json(
                ApiResponse<object>.Fail("AUTH_REQUIRED", "需要登录"),
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var response = await settingsService.ValidatePathAsync(request.Path);
        return Results.Ok(ApiResponse<ValidatePathResponse>.Ok(response, "路径验证完成"));
    }

    /// <summary>
    /// 获取各模块目录配置
    /// </summary>
    private static async Task<IResult> GetDirectorySettingsAsync(
        ISettingsService settingsService,
        ClaimsPrincipal user)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Json(
                ApiResponse<object>.Fail("AUTH_REQUIRED", "需要登录"),
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var response = await settingsService.GetDirectorySettingsAsync();
        return Results.Ok(ApiResponse<DirectorySettingsResponse>.Ok(response, "获取目录配置成功"));
    }

    /// <summary>
    /// 更新各模块目录配置
    /// </summary>
    private static async Task<IResult> UpdateDirectorySettingsAsync(
        UpdateDirectorySettingsRequest request,
        ISettingsService settingsService,
        ClaimsPrincipal user)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Json(
                ApiResponse<object>.Fail("AUTH_REQUIRED", "需要登录"),
                statusCode: StatusCodes.Status401Unauthorized);
        }

        try
        {
            var response = await settingsService.UpdateDirectorySettingsAsync(request);
            return Results.Ok(ApiResponse<DirectorySettingsResponse>.Ok(response, "目录配置已更新"));
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail("INVALID_PATH", ex.Message));
        }
    }

    /// <summary>
    /// 浏览目录
    /// </summary>
    /// <remarks>
    /// 用于目录选择器，浏览服务器上的目录结构
    /// </remarks>
    private static Task<IResult> BrowseDirectoryAsync(
        BrowseDirectoryRequest request,
        ClaimsPrincipal user)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Task.FromResult(Results.Json(
                ApiResponse<object>.Fail("AUTH_REQUIRED", "需要登录"),
                statusCode: StatusCodes.Status401Unauthorized));
        }

        try
        {
            // 如果没有指定路径，返回根目录列表
            if (string.IsNullOrWhiteSpace(request.Path))
            {
                return Task.FromResult(GetRootDirectories());
            }

            // 规范化路径
            var normalizedPath = Path.GetFullPath(request.Path);
            
            // 检查路径是否存在
            if (!Directory.Exists(normalizedPath))
            {
                return Task.FromResult(Results.Json(
                    ApiResponse<object>.Fail("PATH_NOT_FOUND", "指定的路径不存在"),
                    statusCode: StatusCodes.Status400BadRequest));
            }

            // 获取父目录
            var parentPath = Directory.GetParent(normalizedPath)?.FullName;
            
            // 获取子目录列表
            var directories = new List<DirectoryItem>();
            try
            {
                var subDirs = Directory.GetDirectories(normalizedPath);
                foreach (var dir in subDirs)
                {
                    var dirInfo = new DirectoryInfo(dir);
                    // 跳过隐藏目录和系统目录
                    if ((dirInfo.Attributes & FileAttributes.Hidden) != 0 ||
                        (dirInfo.Attributes & FileAttributes.System) != 0)
                    {
                        continue;
                    }

                    var isAccessible = true;
                    try
                    {
                        // 尝试访问目录以检查权限
                        Directory.GetDirectories(dir);
                    }
                    catch
                    {
                        isAccessible = false;
                    }

                    directories.Add(new DirectoryItem(
                        Name: dirInfo.Name,
                        Path: dir,
                        IsAccessible: isAccessible
                    ));
                }
            }
            catch (UnauthorizedAccessException)
            {
                // 无权访问该目录
            }

            // 按名称排序
            directories.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));

            var response = new BrowseDirectoryResponse(
                CurrentPath: normalizedPath,
                ParentPath: parentPath,
                Directories: [.. directories],
                IsRoot: false
            );

            return Task.FromResult(Results.Ok(ApiResponse<BrowseDirectoryResponse>.Ok(response, "获取目录列表成功")));
        }
        catch (Exception ex)
        {
            return Task.FromResult(Results.Json(
                ApiResponse<object>.Fail("BROWSE_ERROR", $"浏览目录失败: {ex.Message}"),
                statusCode: StatusCodes.Status400BadRequest));
        }
    }

    /// <summary>
    /// 获取根目录列表（Windows 驱动器或 Unix 根目录）
    /// </summary>
    private static IResult GetRootDirectories()
    {
        var directories = new List<DirectoryItem>();

        if (OperatingSystem.IsWindows())
        {
            // Windows: 返回所有驱动器
            var drives = DriveInfo.GetDrives();
            foreach (var drive in drives)
            {
                if (drive.IsReady)
                {
                    var isAccessible = true;
                    try
                    {
                        Directory.GetDirectories(drive.RootDirectory.FullName);
                    }
                    catch
                    {
                        isAccessible = false;
                    }

                    var name = string.IsNullOrEmpty(drive.VolumeLabel)
                        ? $"{drive.Name.TrimEnd('\\')} ({drive.DriveType})"
                        : $"{drive.Name.TrimEnd('\\')} ({drive.VolumeLabel})";

                    directories.Add(new DirectoryItem(
                        Name: name,
                        Path: drive.RootDirectory.FullName,
                        IsAccessible: isAccessible
                    ));
                }
            }
        }
        else
        {
            // Unix/Linux/macOS: 返回常用目录
            var commonPaths = new[]
            {
                "/",
                "/home",
                "/mnt",
                "/media",
                "/opt",
                "/var",
                "/tmp"
            };

            foreach (var path in commonPaths)
            {
                if (Directory.Exists(path))
                {
                    var isAccessible = true;
                    try
                    {
                        Directory.GetDirectories(path);
                    }
                    catch
                    {
                        isAccessible = false;
                    }

                    directories.Add(new DirectoryItem(
                        Name: path == "/" ? "根目录 (/)" : path,
                        Path: path,
                        IsAccessible: isAccessible
                    ));
                }
            }
        }

        var response = new BrowseDirectoryResponse(
            CurrentPath: "",
            ParentPath: null,
            Directories: [.. directories],
            IsRoot: true
        );

        return Results.Ok(ApiResponse<BrowseDirectoryResponse>.Ok(response, "获取根目录列表成功"));
    }

    #endregion

    #region 验证方法

    /// <summary>
    /// 验证系统设置更新请求
    /// </summary>
    private static Dictionary<string, string> ValidateUpdateRequest(UpdateSystemSettingsRequest request)
    {
        var errors = new Dictionary<string, string>();

        // 验证站点设置
        if (request.Site != null)
        {
            if (request.Site.Name != null && string.IsNullOrWhiteSpace(request.Site.Name))
            {
                errors["site.name"] = "站点名称不能为空";
            }
            if (request.Site.Name != null && request.Site.Name.Length > 100)
            {
                errors["site.name"] = "站点名称不能超过 100 个字符";
            }
        }

        // 验证存储设置
        if (request.Storage != null)
        {
            if (request.Storage.DefaultQuota.HasValue && request.Storage.DefaultQuota.Value < 0)
            {
                errors["storage.defaultQuota"] = "默认存储配额不能为负数";
            }
            if (request.Storage.MaxFileSize.HasValue && request.Storage.MaxFileSize.Value < 0)
            {
                errors["storage.maxFileSize"] = "最大文件大小不能为负数";
            }
            if (request.Storage.MaxFileSize.HasValue && request.Storage.MaxFileSize.Value > 10L * 1024 * 1024 * 1024)
            {
                errors["storage.maxFileSize"] = "最大文件大小不能超过 10GB";
            }
        }

        // 验证安全设置
        if (request.Security != null)
        {
            if (request.Security.MaxLoginAttempts.HasValue && request.Security.MaxLoginAttempts.Value < 1)
            {
                errors["security.maxLoginAttempts"] = "最大登录尝试次数至少为 1";
            }
            if (request.Security.LockoutDurationMinutes.HasValue && request.Security.LockoutDurationMinutes.Value < 1)
            {
                errors["security.lockoutDurationMinutes"] = "锁定时长至少为 1 分钟";
            }
            if (request.Security.SessionTimeoutMinutes.HasValue && request.Security.SessionTimeoutMinutes.Value < 5)
            {
                errors["security.sessionTimeoutMinutes"] = "会话超时时间至少为 5 分钟";
            }
        }

        // 验证通知设置
        if (request.Notification != null)
        {
            if (request.Notification.SmtpPort.HasValue && 
                (request.Notification.SmtpPort.Value < 1 || request.Notification.SmtpPort.Value > 65535))
            {
                errors["notification.smtpPort"] = "SMTP 端口必须在 1-65535 之间";
            }
        }

        return errors;
    }

    /// <summary>
    /// 验证用户偏好设置请求
    /// </summary>
    private static Dictionary<string, string> ValidatePreferencesRequest(UpdateUserPreferencesRequest request)
    {
        var errors = new Dictionary<string, string>();

        // 验证主题
        if (request.Theme != null)
        {
            var validThemes = new[] { "spaceos", "apple", "minimal" };
            if (!validThemes.Contains(request.Theme.ToLower()))
            {
                errors["theme"] = "无效的主题类型，可选值：spaceos, apple, minimal";
            }
        }

        // 验证颜色模式
        if (request.ColorMode != null)
        {
            var validModes = new[] { "light", "dark", "system" };
            if (!validModes.Contains(request.ColorMode.ToLower()))
            {
                errors["colorMode"] = "无效的颜色模式，可选值：light, dark, system";
            }
        }

        // 验证语言
        if (request.Language != null)
        {
            var validLanguages = new[] { "zh-CN", "en" };
            if (!validLanguages.Contains(request.Language))
            {
                errors["language"] = "无效的语言设置";
            }
        }

        // 验证文件视图
        if (request.DefaultFileView != null)
        {
            var validViews = new[] { "list", "grid" };
            if (!validViews.Contains(request.DefaultFileView.ToLower()))
            {
                errors["defaultFileView"] = "无效的文件视图，可选值：list, grid";
            }
        }

        // 验证排序字段
        if (request.DefaultSortBy != null)
        {
            var validSortFields = new[] { "name", "size", "type", "createdAt", "updatedAt" };
            if (!validSortFields.Contains(request.DefaultSortBy.ToLower()))
            {
                errors["defaultSortBy"] = "无效的排序字段";
            }
        }

        // 验证排序方向
        if (request.DefaultSortOrder != null)
        {
            var validOrders = new[] { "asc", "desc" };
            if (!validOrders.Contains(request.DefaultSortOrder.ToLower()))
            {
                errors["defaultSortOrder"] = "无效的排序方向，可选值：asc, desc";
            }
        }

        return errors;
    }

    #endregion
}

/// <summary>
/// 公开站点设置响应
/// </summary>
public record PublicSiteSettingsResponse(
    string Name,
    string? Description,
    string? Logo,
    bool AllowRegistration
);

/// <summary>
/// 维护状态响应
/// </summary>
public record MaintenanceStatusResponse(
    bool IsEnabled,
    string? Message
);
