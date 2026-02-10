// Nexus.API/Endpoints/ComposeEndpoints.cs
// Docker Compose 管理 API 端点

using Microsoft.AspNetCore.Mvc;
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
            .WithTags("Docker Compose")
            .RequireAuthorization("AdminOnly");

        // ============================================
        // 项目 CRUD 端点
        // ============================================

        group.MapGet("/projects", GetProjects)
            .WithName("GetComposeProjects")
            .WithSummary("获取所有 Compose 项目列表");

        group.MapPost("/projects", CreateProject)
            .WithName("CreateComposeProject")
            .WithSummary("创建 Compose 项目");

        group.MapGet("/projects/{id}", GetProject)
            .WithName("GetComposeProject")
            .WithSummary("获取项目详情（含服务状态）");

        group.MapPut("/projects/{id}", UpdateProject)
            .WithName("UpdateComposeProject")
            .WithSummary("更新项目（Compose 文件内容）");

        group.MapDelete("/projects/{id}", DeleteProject)
            .WithName("DeleteComposeProject")
            .WithSummary("删除项目");

        // ============================================
        // 生命周期管理端点
        // ============================================

        group.MapPost("/projects/{id}/deploy", DeployProject)
            .WithName("DeployComposeProject")
            .WithSummary("部署项目（docker compose up -d）");

        group.MapPost("/projects/{id}/stop", StopProject)
            .WithName("StopComposeProject")
            .WithSummary("停止项目（docker compose down）");

        group.MapPost("/projects/{id}/restart", RestartProject)
            .WithName("RestartComposeProject")
            .WithSummary("重启项目");

        // ============================================
        // 服务管理端点
        // ============================================

        group.MapGet("/projects/{id}/services", GetServices)
            .WithName("GetComposeServices")
            .WithSummary("获取项目服务列表及状态");

        group.MapGet("/projects/{id}/services/{name}/logs", GetServiceLogs)
            .WithName("GetComposeServiceLogs")
            .WithSummary("获取服务日志");

        group.MapPost("/projects/{id}/services/{name}/scale", ScaleService)
            .WithName("ScaleComposeService")
            .WithSummary("扩缩容服务");

        // ============================================
        // 验证端点
        // ============================================

        group.MapPost("/projects/{id}/validate", ValidateComposeFile)
            .WithName("ValidateComposeFile")
            .WithSummary("验证 Compose 文件");

        // ============================================
        // 环境变量管理端点
        // ============================================

        group.MapGet("/projects/{id}/env", GetEnvironment)
            .WithName("GetComposeEnvironment")
            .WithSummary("获取环境变量");

        group.MapPut("/projects/{id}/env", UpdateEnvironment)
            .WithName("UpdateComposeEnvironment")
            .WithSummary("更新环境变量");

        group.MapPost("/projects/{id}/env/import", ImportEnvironment)
            .WithName("ImportComposeEnvironment")
            .WithSummary("导入 .env 文件");

        group.MapGet("/projects/{id}/env/export", ExportEnvironment)
            .WithName("ExportComposeEnvironment")
            .WithSummary("导出 .env 文件");

        // ============================================
        // 版本历史端点
        // ============================================

        group.MapGet("/projects/{id}/versions", GetVersions)
            .WithName("GetComposeVersions")
            .WithSummary("获取版本历史");

        group.MapPost("/projects/{id}/versions/{versionId}/rollback", RollbackVersion)
            .WithName("RollbackComposeVersion")
            .WithSummary("回滚到指定版本");

        // ============================================
        // 模板端点
        // ============================================

        group.MapGet("/templates", GetTemplates)
            .WithName("GetComposeTemplates")
            .WithSummary("获取模板列表");

        group.MapPost("/templates/{id}/deploy", DeployFromTemplate)
            .WithName("DeployFromComposeTemplate")
            .WithSummary("从模板部署");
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
        [FromQuery] string? search = null)
    {
        try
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

            return Results.Ok(projects);
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"获取 Compose 项目列表失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// 创建新的 Compose 项目
    /// </summary>
    private static async Task<IResult> CreateProject(
        CreateComposeProjectRequest request,
        IComposeService composeService)
    {
        try
        {
            // 验证请求参数：Compose 文件内容不能为空
            if (string.IsNullOrWhiteSpace(request.ComposeContent))
            {
                return Results.BadRequest(new { error = "COMPOSE_INVALID_YAML", message = "Compose 文件内容不能为空" });
            }

            var project = await composeService.CreateProjectAsync(request);
            return Results.Created($"/api/v1/docker/compose/projects/{project.Id}", project);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("名称已存在") || ex.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Conflict(new { error = "COMPOSE_NAME_DUPLICATE", message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = "COMPOSE_INVALID_YAML", message = ex.Message });
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"创建 Compose 项目失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// 获取项目详情（含服务状态）
    /// </summary>
    private static async Task<IResult> GetProject(
        string id,
        IComposeService composeService)
    {
        try
        {
            var project = await composeService.GetProjectAsync(id);
            return project is not null
                ? Results.Ok(project)
                : Results.NotFound(new { error = "COMPOSE_PROJECT_NOT_FOUND", message = $"Compose 项目 '{id}' 不存在" });
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"获取 Compose 项目详情失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// 更新 Compose 项目（名称、描述、Compose 文件内容）
    /// </summary>
    private static async Task<IResult> UpdateProject(
        string id,
        UpdateComposeProjectRequest request,
        IComposeService composeService)
    {
        try
        {
            var project = await composeService.UpdateProjectAsync(id, request);
            return Results.Ok(project);
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(new { error = "COMPOSE_PROJECT_NOT_FOUND", message = $"Compose 项目 '{id}' 不存在" });
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("名称已存在") || ex.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Conflict(new { error = "COMPOSE_NAME_DUPLICATE", message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = "COMPOSE_INVALID_YAML", message = ex.Message });
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"更新 Compose 项目失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// 删除 Compose 项目
    /// 运行中的项目不允许删除，需先停止
    /// </summary>
    private static async Task<IResult> DeleteProject(
        string id,
        IComposeService composeService)
    {
        try
        {
            var result = await composeService.DeleteProjectAsync(id);

            if (!result.Success)
            {
                // 判断失败原因：项目不存在 vs 项目运行中
                if (result.Message?.Contains("不存在") == true || result.Message?.Contains("not found", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return Results.NotFound(new { error = "COMPOSE_PROJECT_NOT_FOUND", message = result.Message });
                }

                // 项目正在运行，拒绝删除（HTTP 409 Conflict）
                return Results.Conflict(new { error = "COMPOSE_PROJECT_RUNNING", message = result.Message ?? "无法删除运行中的项目，请先停止项目" });
            }

            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"删除 Compose 项目失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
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
        try
        {
            var result = await composeService.DeployProjectAsync(id, cancellationToken: cancellationToken);
            return result.Success
                ? Results.Ok(result)
                : Results.BadRequest(new { error = "COMPOSE_DEPLOY_FAILED", message = result.Message });
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(new { error = "COMPOSE_PROJECT_NOT_FOUND", message = $"Compose 项目 '{id}' 不存在" });
        }
        catch (OperationCanceledException)
        {
            return Results.StatusCode(StatusCodes.Status499ClientClosedRequest);
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"部署 Compose 项目失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// 停止 Compose 项目（等效于 docker compose down）
    /// </summary>
    private static async Task<IResult> StopProject(
        string id,
        IComposeService composeService)
    {
        try
        {
            var result = await composeService.StopProjectAsync(id);
            return result.Success
                ? Results.Ok(result)
                : Results.BadRequest(new { error = "COMPOSE_DEPLOY_FAILED", message = result.Message });
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(new { error = "COMPOSE_PROJECT_NOT_FOUND", message = $"Compose 项目 '{id}' 不存在" });
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"停止 Compose 项目失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// 重启 Compose 项目（先停止再启动）
    /// </summary>
    private static async Task<IResult> RestartProject(
        string id,
        IComposeService composeService,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await composeService.RestartProjectAsync(id, cancellationToken: cancellationToken);
            return result.Success
                ? Results.Ok(result)
                : Results.BadRequest(new { error = "COMPOSE_DEPLOY_FAILED", message = result.Message });
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(new { error = "COMPOSE_PROJECT_NOT_FOUND", message = $"Compose 项目 '{id}' 不存在" });
        }
        catch (OperationCanceledException)
        {
            return Results.StatusCode(StatusCodes.Status499ClientClosedRequest);
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"重启 Compose 项目失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    // ============================================
    // 服务管理端点处理方法
    // ============================================

    /// <summary>
    /// 获取项目中所有服务的状态列表
    /// </summary>
    private static async Task<IResult> GetServices(
        string id,
        IComposeService composeService)
    {
        try
        {
            var services = await composeService.GetServicesAsync(id);
            return Results.Ok(services);
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(new { error = "COMPOSE_PROJECT_NOT_FOUND", message = $"Compose 项目 '{id}' 不存在" });
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"获取服务列表失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// 获取指定服务的日志
    /// </summary>
    private static async Task<IResult> GetServiceLogs(
        string id,
        string name,
        IComposeService composeService,
        [FromQuery] int tail = 100)
    {
        try
        {
            var logs = await composeService.GetServiceLogsAsync(id, name, tail);
            return Results.Ok(logs);
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(new { error = "COMPOSE_PROJECT_NOT_FOUND", message = $"Compose 项目 '{id}' 或服务 '{name}' 不存在" });
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"获取服务日志失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// 扩缩容服务（调整副本数量，范围 0-10）
    /// </summary>
    private static async Task<IResult> ScaleService(
        string id,
        string name,
        ScaleServiceRequest request,
        IComposeService composeService)
    {
        try
        {
            // 参数范围验证
            if (request.Replicas < 0 || request.Replicas > 10)
            {
                return Results.BadRequest(new
                {
                    error = "COMPOSE_SCALE_OUT_OF_RANGE",
                    message = $"副本数量必须在 0-10 之间，当前值: {request.Replicas}"
                });
            }

            var result = await composeService.ScaleServiceAsync(id, name, request.Replicas);
            return result.Success
                ? Results.Ok(result)
                : Results.BadRequest(new { error = "COMPOSE_SCALE_OUT_OF_RANGE", message = result.Message });
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(new { error = "COMPOSE_PROJECT_NOT_FOUND", message = $"Compose 项目 '{id}' 或服务 '{name}' 不存在" });
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"扩缩容服务失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    // ============================================
    // 验证端点处理方法
    // ============================================

    /// <summary>
    /// 验证 Compose 文件的 YAML 语法和 Docker Compose 规范合规性
    /// </summary>
    private static async Task<IResult> ValidateComposeFile(
        string id,
        IComposeService composeService)
    {
        try
        {
            // 先获取项目以获取 Compose 文件内容
            var project = await composeService.GetProjectAsync(id);
            if (project is null)
            {
                return Results.NotFound(new { error = "COMPOSE_PROJECT_NOT_FOUND", message = $"Compose 项目 '{id}' 不存在" });
            }

            var validationResult = await composeService.ValidateAsync(project.ComposeContent);
            return Results.Ok(validationResult);
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"验证 Compose 文件失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    // ============================================
    // 环境变量管理端点处理方法
    // ============================================

    /// <summary>
    /// 获取项目的环境变量列表
    /// </summary>
    private static async Task<IResult> GetEnvironment(
        string id,
        IComposeService composeService)
    {
        try
        {
            var envVars = await composeService.GetEnvironmentAsync(id);
            return Results.Ok(envVars);
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(new { error = "COMPOSE_PROJECT_NOT_FOUND", message = $"Compose 项目 '{id}' 不存在" });
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"获取环境变量失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// 更新项目的环境变量（全量替换）
    /// </summary>
    private static async Task<IResult> UpdateEnvironment(
        string id,
        List<ComposeEnvVarDto> variables,
        IComposeService composeService)
    {
        try
        {
            await composeService.UpdateEnvironmentAsync(id, variables.AsReadOnly());
            return Results.Ok(new { message = "环境变量更新成功" });
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(new { error = "COMPOSE_PROJECT_NOT_FOUND", message = $"Compose 项目 '{id}' 不存在" });
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"更新环境变量失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// 导入 .env 文件内容到项目环境变量
    /// </summary>
    private static async Task<IResult> ImportEnvironment(
        string id,
        ImportEnvRequest request,
        IComposeService composeService)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Content))
            {
                return Results.BadRequest(new { error = "COMPOSE_INVALID_YAML", message = ".env 文件内容不能为空" });
            }

            await composeService.ImportEnvironmentAsync(id, request.Content);
            return Results.Ok(new { message = ".env 文件导入成功" });
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(new { error = "COMPOSE_PROJECT_NOT_FOUND", message = $"Compose 项目 '{id}' 不存在" });
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"导入 .env 文件失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// 导出项目环境变量为 .env 文件格式
    /// </summary>
    private static async Task<IResult> ExportEnvironment(
        string id,
        IComposeService composeService)
    {
        try
        {
            var envContent = await composeService.ExportEnvironmentAsync(id);
            return Results.Text(envContent, "text/plain");
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(new { error = "COMPOSE_PROJECT_NOT_FOUND", message = $"Compose 项目 '{id}' 不存在" });
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"导出环境变量失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    // ============================================
    // 版本历史端点处理方法
    // ============================================

    /// <summary>
    /// 获取项目的版本历史列表
    /// </summary>
    private static async Task<IResult> GetVersions(
        string id,
        IComposeService composeService)
    {
        try
        {
            var versions = await composeService.GetVersionsAsync(id);
            return Results.Ok(versions);
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(new { error = "COMPOSE_PROJECT_NOT_FOUND", message = $"Compose 项目 '{id}' 不存在" });
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"获取版本历史失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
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
        try
        {
            var result = await composeService.RollbackAsync(id, versionId, cancellationToken: cancellationToken);

            if (!result.Success)
            {
                // 判断失败原因：版本不存在 vs 回滚部署失败
                if (result.Message?.Contains("版本") == true && result.Message?.Contains("不存在") == true)
                {
                    return Results.NotFound(new { error = "COMPOSE_VERSION_NOT_FOUND", message = result.Message });
                }

                return Results.BadRequest(new { error = "COMPOSE_ROLLBACK_FAILED", message = result.Message });
            }

            return Results.Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            // 区分项目不存在和版本不存在
            var errorCode = ex.Message.Contains("版本") ? "COMPOSE_VERSION_NOT_FOUND" : "COMPOSE_PROJECT_NOT_FOUND";
            return Results.NotFound(new { error = errorCode, message = ex.Message });
        }
        catch (OperationCanceledException)
        {
            return Results.StatusCode(StatusCodes.Status499ClientClosedRequest);
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"回滚版本失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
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
        [FromQuery] string? category = null)
    {
        try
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

            return Results.Ok(templates);
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"获取模板列表失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// 从模板部署新的 Compose 项目
    /// </summary>
    private static async Task<IResult> DeployFromTemplate(
        string id,
        DeployFromTemplateRequest request,
        ITemplateService templateService)
    {
        try
        {
            // 验证请求参数
            if (string.IsNullOrWhiteSpace(request.ProjectName))
            {
                return Results.BadRequest(new { error = "COMPOSE_INVALID_YAML", message = "项目名称不能为空" });
            }

            var project = await templateService.DeployFromTemplateAsync(id, request);
            return Results.Created($"/api/v1/docker/compose/projects/{project.Id}", project);
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(new { error = "COMPOSE_TEMPLATE_NOT_FOUND", message = $"模板 '{id}' 不存在" });
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("名称已存在") || ex.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Conflict(new { error = "COMPOSE_NAME_DUPLICATE", message = ex.Message });
        }
        catch (Exception ex)
        {
            return Results.Problem(
                detail: $"从模板部署失败: {ex.Message}",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}

// ============================================
// 辅助请求 DTO（端点层专用）
// ============================================

/// <summary>
/// 导入 .env 文件请求
/// </summary>
public record ImportEnvRequest(string Content);
