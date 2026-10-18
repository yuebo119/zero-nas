// Nexus.API/Endpoints/ComposeEndpoints.cs
// Docker Compose 管理 API 端点

using Microsoft.AspNetCore.Mvc;
using Nexus.API.Filters;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// Docker Compose 管理 API 端点
/// 提供 Compose 项目的完整生命周期管理功能，包括：
/// - 项目 CRUD（创建、查询、更新、删除）
/// - 生命周期管理（部署、停止、重启）
/// - 服务管理（状态查询、日志、扩缩容）
/// - Compose 文件验证
/// - 环境变量管理（CRUD、导入、导出）
/// - 版本历史与回滚
/// - 模板库（查询、从模板部署）
/// </summary>
public static class ComposeEndpoints
{
    /// <summary>
    /// 注册所有 Compose API 路由
    /// </summary>
    public static void MapComposeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/docker/compose")
            .WithTags("Docker 编排")
            .WithDescription("Docker Compose 项目的创建、部署、管理和模板库")
            .RequireAuthorization("AdminOnly")
            .AddEndpointFilter<GlobalExceptionFilter>();

        // ============================================
        // 项目 CRUD 端点
        // ============================================

        group.MapGet("/projects", GetProjects)
            .WithName("GetComposeProjects")
            .WithSummary("获取所有 Compose 项目列表")
            .WithDescription("获取所有已创建的 Docker Compose 项目及其部署状态");

        group.MapPost("/projects", CreateProject)
            .WithName("CreateComposeProject")
            .WithSummary("创建 Compose 项目")
            .WithDescription("创建新的 Docker Compose 项目，包括 YAML 配置和环境变量");

        group.MapGet("/projects/{id}", GetProject)
            .WithName("GetComposeProject")
            .WithSummary("获取项目详情")
            .WithDescription("获取指定 Compose 项目的详细信息，包括服务状态");

        group.MapPut("/projects/{id}", UpdateProject)
            .WithName("UpdateComposeProject")
            .WithSummary("更新项目")
            .WithDescription("更新 Compose 项目的 YAML 配置文件内容");

        group.MapDelete("/projects/{id}", DeleteProject)
            .WithName("DeleteComposeProject")
            .WithSummary("删除项目")
            .WithDescription("删除指定的 Compose 项目及其配置文件");

        // ============================================
        // 生命周期管理端点
        // ============================================

        group.MapPost("/projects/{id}/deploy", DeployProject)
            .WithName("DeployComposeProject")
            .WithSummary("部署项目")
            .WithDescription("执行 docker compose up -d 部署项目的所有服务");

        group.MapPost("/projects/{id}/stop", StopProject)
            .WithName("StopComposeProject")
            .WithSummary("停止项目")
            .WithDescription("执行 docker compose down 停止并移除项目容器");

        group.MapPost("/projects/{id}/restart", RestartProject)
            .WithName("RestartComposeProject")
            .WithSummary("重启项目")
            .WithDescription("重新启动项目的所有服务容器");

        // ============================================
        // 服务管理端点
        // ============================================

        group.MapGet("/projects/{id}/services", GetServices)
            .WithName("GetComposeServices")
            .WithSummary("获取项目服务列表")
            .WithDescription("获取项目中所有服务的运行状态和容器信息");

        group.MapGet("/projects/{id}/services/{name}/logs", GetServiceLogs)
            .WithName("GetComposeServiceLogs")
            .WithSummary("获取服务日志")
            .WithDescription("获取指定服务容器的标准输出和错误日志");

        group.MapPost("/projects/{id}/services/{name}/scale", ScaleService)
            .WithName("ScaleComposeService")
            .WithSummary("扩缩容服务")
            .WithDescription("调整指定服务的容器副本数量");

        // ============================================
        // 验证端点
        // ============================================

        group.MapPost("/projects/{id}/validate", ValidateComposeFile)
            .WithName("ValidateComposeFile")
            .WithSummary("验证 Compose 文件")
            .WithDescription("验证项目的 docker-compose.yml 语法和配置正确性");

        // ============================================
        // 环境变量管理端点
        // ============================================

        group.MapGet("/projects/{id}/env", GetEnvironment)
            .WithName("GetComposeEnvironment")
            .WithSummary("获取环境变量")
            .WithDescription("获取项目的环境变量配置列表");

        group.MapPut("/projects/{id}/env", UpdateEnvironment)
            .WithName("UpdateComposeEnvironment")
            .WithSummary("更新环境变量")
            .WithDescription("更新项目的环境变量配置");

        group.MapPost("/projects/{id}/env/import", ImportEnvironment)
            .WithName("ImportComposeEnvironment")
            .WithSummary("导入 .env 文件")
            .WithDescription("从上传的 .env 文件导入环境变量");

        group.MapGet("/projects/{id}/env/export", ExportEnvironment)
            .WithName("ExportComposeEnvironment")
            .WithSummary("导出 .env 文件")
            .WithDescription("将项目环境变量导出为 .env 文件下载");

        // ============================================
        // 版本历史端点
        // ============================================

        group.MapGet("/projects/{id}/versions", GetVersions)
            .WithName("GetComposeVersions")
            .WithSummary("获取版本历史")
            .WithDescription("获取项目配置文件的版本变更历史");

        group.MapPost("/projects/{id}/versions/{versionId}/rollback", RollbackVersion)
            .WithName("RollbackComposeVersion")
            .WithSummary("回滚到指定版本")
            .WithDescription("将项目配置回滚到指定的历史版本");

        // ============================================
        // 模板端点
        // ============================================

        group.MapGet("/templates", GetTemplates)
            .WithName("GetComposeTemplates")
            .WithSummary("获取模板列表")
            .WithDescription("获取可用的 Compose 项目模板库");

        group.MapGet("/templates/{id}", GetTemplate)
            .WithName("GetComposeTemplate")
            .WithSummary("获取模板详情")
            .WithDescription("根据模板 ID 获取模板完整信息（前端 useComposeTemplate 依赖此端点）")
            .Produces<ApiResponse<ComposeTemplateDto>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<object>>(StatusCodes.Status404NotFound);

        group.MapPost("/templates/{id}/deploy", DeployFromTemplate)
            .WithName("DeployFromComposeTemplate")
            .WithSummary("从模板部署")
            .WithDescription("基于选定的模板创建并部署新的 Compose 项目");
    }

    // ============================================
    // 项目 CRUD 端点处理方法
    // ============================================

    /// <summary>
    /// 获取所有 Compose 项目列表
    /// 支持按名称模糊搜索过滤
    /// </summary>
    private static async Task<IResult> GetProjects(
        IComposeService composeService,
        CancellationToken cancellationToken,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var projects = await composeService.GetProjectsAsync();

        // 按名称模糊搜索过滤
        if (!string.IsNullOrWhiteSpace(search))
        {
            projects = projects
                .Where(p => p.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
                .ToList()
                .AsReadOnly();
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var items = projects.Skip((page - 1) * pageSize).Take(pageSize);
        return Results.Ok(new ApiResponse<object>
        {
            Data = new PagedResult<ComposeProjectDto>(items, PaginationDto.Create(page, pageSize, projects.Count)),
        });
    }

    /// <summary>
    /// 创建新的 Compose 项目
    /// </summary>
    private static async Task<IResult> CreateProject(
        CreateComposeProjectRequest request,
        IComposeService composeService,
        CancellationToken cancellationToken)
    {
        // 验证请求参数：Compose 文件内容不能为空
        if (string.IsNullOrWhiteSpace(request.ComposeContent))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("COMPOSE_INVALID_YAML", "Compose 文件内容不能为空"));
        }

        var project = await composeService.CreateProjectAsync(request);
        return Results.Created($"/api/v1/docker/compose/projects/{project.Id}", new ApiResponse<object> { Data = project });
    }

    /// <summary>
    /// 获取项目详情（含服务状态）
    /// </summary>
    private static async Task<IResult> GetProject(
        string id,
        IComposeService composeService,
        CancellationToken cancellationToken)
    {
        var project = await composeService.GetProjectAsync(id);
        return project is not null
            ? Results.Ok(new ApiResponse<object> { Data = project })
            : Results.NotFound(ApiResponse<object>.Fail("COMPOSE_PROJECT_NOT_FOUND", $"Compose 项目 '{id}' 不存在"));
    }

    /// <summary>
    /// 更新 Compose 项目（名称、描述、Compose 文件内容）
    /// </summary>
    private static async Task<IResult> UpdateProject(
        string id,
        UpdateComposeProjectRequest request,
        IComposeService composeService,
        CancellationToken cancellationToken)
    {
        var project = await composeService.UpdateProjectAsync(id, request);
        return Results.Ok(new ApiResponse<object> { Data = project });
    }

    /// <summary>
    /// 删除 Compose 项目
    /// 运行中的项目不允许删除，需先停止
    /// </summary>
    private static async Task<IResult> DeleteProject(
        string id,
        IComposeService composeService,
        CancellationToken cancellationToken)
    {
        var result = await composeService.DeleteProjectAsync(id);

        if (!result.Success)
        {
            // 判断失败原因：项目不存在 vs 项目运行中
            if (result.Message?.Contains("不存在") == true || result.Message?.Contains("not found", StringComparison.OrdinalIgnoreCase) == true)
            {
                return Results.NotFound(ApiResponse<object>.Fail("COMPOSE_PROJECT_NOT_FOUND", result.Message ?? "项目不存在"));
            }

            // 项目正在运行，拒绝删除（HTTP 409 Conflict）
            return Results.Conflict(ApiResponse<object>.Fail("COMPOSE_PROJECT_RUNNING", result.Message ?? "无法删除运行中的项目，请先停止项目"));
        }

        return Results.Ok(new ApiResponse<object> { Data = result });
    }

    // ============================================
    // 生命周期管理端点处理方法
    // ============================================

    /// <summary>
    /// 部署 Compose 项目（等效于 docker compose up -d）
    /// </summary>
    private static async Task<IResult> DeployProject(
        string id,
        IComposeService composeService,
        CancellationToken cancellationToken)
    {
        var result = await composeService.DeployProjectAsync(id, cancellationToken: cancellationToken);
        return result.Success
            ? Results.Ok(new ApiResponse<object> { Data = result })
            : Results.BadRequest(ApiResponse<object>.Fail("COMPOSE_DEPLOY_FAILED", result.Message ?? "部署失败"));
    }

    /// <summary>
    /// 停止 Compose 项目（等效于 docker compose down）
    /// </summary>
    private static async Task<IResult> StopProject(
        string id,
        IComposeService composeService,
        CancellationToken cancellationToken)
    {
        var result = await composeService.StopProjectAsync(id);
        return result.Success
            ? Results.Ok(new ApiResponse<object> { Data = result })
            : Results.BadRequest(ApiResponse<object>.Fail("COMPOSE_STOP_FAILED", result.Message ?? "停止失败"));
    }

    /// <summary>
    /// 重启 Compose 项目（先停止再启动）
    /// </summary>
    private static async Task<IResult> RestartProject(
        string id,
        IComposeService composeService,
        CancellationToken cancellationToken)
    {
        var result = await composeService.RestartProjectAsync(id, cancellationToken: cancellationToken);
        return result.Success
            ? Results.Ok(new ApiResponse<object> { Data = result })
            : Results.BadRequest(ApiResponse<object>.Fail("COMPOSE_RESTART_FAILED", result.Message ?? "重启失败"));
    }

    // ============================================
    // 服务管理端点处理方法
    // ============================================

    /// <summary>
    /// 获取项目中所有服务的状态列表
    /// </summary>
    private static async Task<IResult> GetServices(
        string id,
        IComposeService composeService,
        CancellationToken cancellationToken)
    {
        var services = await composeService.GetServicesAsync(id);
        return Results.Ok(new ApiResponse<object> { Data = services });
    }

    /// <summary>
    /// 获取指定服务的日志
    /// </summary>
    private static async Task<IResult> GetServiceLogs(
        string id,
        string name,
        IComposeService composeService,
        CancellationToken cancellationToken,
        [FromQuery] int tail = 100)
    {
        var logs = await composeService.GetServiceLogsAsync(id, name, tail);
        return Results.Ok(new ApiResponse<object> { Data = logs });
    }

    /// <summary>
    /// 扩缩容服务（调整副本数量，范围 0-10）
    /// </summary>
    private static async Task<IResult> ScaleService(
        string id,
        string name,
        ScaleServiceRequest request,
        IComposeService composeService,
        CancellationToken cancellationToken)
    {
        // 参数范围验证
        if (request.Replicas < 0 || request.Replicas > 10)
        {
            return Results.BadRequest(ApiResponse<object>.Fail(
                "COMPOSE_SCALE_OUT_OF_RANGE",
                $"副本数量必须在 0-10 之间，当前值: {request.Replicas}"));
        }

        var result = await composeService.ScaleServiceAsync(id, name, request.Replicas);
        return result.Success
            ? Results.Ok(new ApiResponse<object> { Data = result })
            : Results.BadRequest(ApiResponse<object>.Fail("COMPOSE_SCALE_FAILED", result.Message ?? "扩缩容失败"));
    }

    // ============================================
    // 验证端点处理方法
    // ============================================

    /// <summary>
    /// 验证 Compose 文件的 YAML 语法和 Docker Compose 规范合规性
    /// </summary>
    private static async Task<IResult> ValidateComposeFile(
        string id,
        IComposeService composeService,
        CancellationToken cancellationToken)
    {
        var project = await composeService.GetProjectAsync(id);
        if (project is null)
        {
            return Results.NotFound(ApiResponse<object>.Fail("COMPOSE_PROJECT_NOT_FOUND", $"Compose 项目 '{id}' 不存在"));
        }

        var validationResult = await composeService.ValidateAsync(project.ComposeContent);
        return Results.Ok(new ApiResponse<object> { Data = validationResult });
    }

    // ============================================
    // 环境变量管理端点处理方法
    // ============================================

    /// <summary>
    /// 获取项目的环境变量列表
    /// </summary>
    private static async Task<IResult> GetEnvironment(
        string id,
        IComposeService composeService,
        CancellationToken cancellationToken)
    {
        var envVars = await composeService.GetEnvironmentAsync(id);
        return Results.Ok(new ApiResponse<object> { Data = envVars });
    }

    /// <summary>
    /// 更新项目的环境变量（全量替换）
    /// </summary>
    private static async Task<IResult> UpdateEnvironment(
        string id,
        List<ComposeEnvVarDto> variables,
        IComposeService composeService,
        CancellationToken cancellationToken)
    {
        await composeService.UpdateEnvironmentAsync(id, variables.AsReadOnly());
        return Results.Ok(ApiResponse<object>.Ok(null!, "环境变量更新成功"));
    }

    /// <summary>
    /// 导入 .env 文件内容到项目环境变量
    /// </summary>
    private static async Task<IResult> ImportEnvironment(
        string id,
        ImportEnvRequest request,
        IComposeService composeService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Content))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("COMPOSE_INVALID_YAML", ".env 文件内容不能为空"));
        }

        await composeService.ImportEnvironmentAsync(id, request.Content);
        return Results.Ok(ApiResponse<object>.Ok(null!, ".env 文件导入成功"));
    }

    /// <summary>
    /// 导出项目环境变量为 .env 文件格式
    /// </summary>
    private static async Task<IResult> ExportEnvironment(
        string id,
        IComposeService composeService,
        CancellationToken cancellationToken)
    {
        var envContent = await composeService.ExportEnvironmentAsync(id);
        return Results.Text(envContent, "text/plain");
    }

    // ============================================
    // 版本历史端点处理方法
    // ============================================

    /// <summary>
    /// 获取项目的版本历史列表
    /// </summary>
    private static async Task<IResult> GetVersions(
        string id,
        IComposeService composeService,
        CancellationToken cancellationToken)
    {
        var versions = await composeService.GetVersionsAsync(id);
        return Results.Ok(new ApiResponse<object> { Data = versions });
    }

    /// <summary>
    /// 回滚到指定版本
    /// 使用历史版本的 Compose 文件和环境变量快照重新部署
    /// </summary>
    private static async Task<IResult> RollbackVersion(
        string id,
        string versionId,
        IComposeService composeService,
        CancellationToken cancellationToken)
    {
        var result = await composeService.RollbackAsync(id, versionId, cancellationToken: cancellationToken);

        if (!result.Success)
        {
            if (result.Message?.Contains("版本") == true && result.Message?.Contains("不存在") == true)
            {
                return Results.NotFound(ApiResponse<object>.Fail("COMPOSE_VERSION_NOT_FOUND", result.Message ?? "版本不存在"));
            }

            return Results.BadRequest(ApiResponse<object>.Fail("COMPOSE_ROLLBACK_FAILED", result.Message ?? "回滚失败"));
        }

        return Results.Ok(new ApiResponse<object> { Data = result });
    }

    // ============================================
    // 模板端点处理方法
    // ============================================

    /// <summary>
    /// 获取所有可用的 Compose 模板列表
    /// 支持按分类筛选
    /// </summary>
    private static async Task<IResult> GetTemplates(
        ITemplateService templateService,
        CancellationToken cancellationToken,
        [FromQuery] string? category = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        IReadOnlyList<ComposeTemplateDto> templates;

        if (!string.IsNullOrWhiteSpace(category))
        {
            templates = await templateService.GetTemplatesByCategoryAsync(category);
        }
        else
        {
            templates = await templateService.GetTemplatesAsync();
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var items = templates.Skip((page - 1) * pageSize).Take(pageSize);
        return Results.Ok(new ApiResponse<object>
        {
            Data = new PagedResult<ComposeTemplateDto>(items, PaginationDto.Create(page, pageSize, templates.Count)),
        });
    }

    /// <summary>
    /// 根据 ID 获取模板详情
    /// </summary>
    private static async Task<IResult> GetTemplate(
        string id,
        ITemplateService templateService,
        CancellationToken cancellationToken)
    {
        var template = await templateService.GetTemplateAsync(id);
        return template is not null
            ? Results.Ok(new ApiResponse<object> { Data = template })
            : Results.NotFound(ApiResponse<object>.Fail("COMPOSE_TEMPLATE_NOT_FOUND", $"模板 '{id}' 不存在"));
    }

    /// <summary>
    /// 从模板部署新的 Compose 项目
    /// </summary>
    private static async Task<IResult> DeployFromTemplate(
        string id,
        DeployFromTemplateRequest request,
        ITemplateService templateService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ProjectName))
        {
            return Results.BadRequest(ApiResponse<object>.Fail("COMPOSE_INVALID_YAML", "项目名称不能为空"));
        }

        var project = await templateService.DeployFromTemplateAsync(id, request);
        return Results.Created($"/api/v1/docker/compose/projects/{project.Id}", new ApiResponse<object> { Data = project });
    }
}

// ============================================
// 辅助请求 DTO（端点层专用）
// ============================================

/// <summary>
/// 导入 .env 文件请求
/// </summary>
public record ImportEnvRequest(string Content);
