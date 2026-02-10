// Nexus.Infrastructure/Docker/ComposeService.cs
// Docker Compose 服务实现

using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Data;

namespace Nexus.Infrastructure.Docker;

/// <summary>
/// Docker Compose 服务实现
/// 提供 Compose 项目的完整生命周期管理功能
/// </summary>
public class ComposeService : IComposeService
{
    private readonly AppDbContext _dbContext;
    private readonly IComposeExecutor _executor;
    private readonly IComposeFileValidator _validator;
    private readonly IEnvironmentManager _envManager;
    private readonly ILogger<ComposeService> _logger;

    // Compose 项目工作目录基础路径
    private readonly string _composeWorkDir;

    // 版本历史最大保留数量
    private const int MaxVersionHistory = 20;

    public ComposeService(
        AppDbContext dbContext,
        IComposeExecutor executor,
        IComposeFileValidator validator,
        IEnvironmentManager envManager,
        ILogger<ComposeService> logger)
    {
        _dbContext = dbContext;
        _executor = executor;
        _validator = validator;
        _envManager = envManager;
        _logger = logger;

        // 设置 Compose 工作目录
        _composeWorkDir = Path.Combine(Path.GetTempPath(), "nexus-compose");
        Directory.CreateDirectory(_composeWorkDir);
    }

    #region 项目 CRUD

    /// <inheritdoc />
    public async Task<IReadOnlyList<ComposeProjectDto>> GetProjectsAsync()
    {
        var projects = await _dbContext.ComposeProjects
            .OrderByDescending(p => p.UpdatedAt)
            .ToListAsync();

        var result = new List<ComposeProjectDto>();

        foreach (var project in projects)
        {
            var serviceNames = _validator.GetServiceNames(project.ComposeContent);
            result.Add(new ComposeProjectDto(
                Id: project.Id,
                Name: project.Name,
                Description: project.Description,
                Status: project.Status,
                ServiceCount: serviceNames.Count,
                RunningServiceCount: 0, // 需要实时查询
                CurrentVersion: project.CurrentVersion,
                CreatedAt: project.CreatedAt,
                UpdatedAt: project.UpdatedAt,
                LastDeployedAt: project.LastDeployedAt
            ));
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<ComposeProjectDetailDto?> GetProjectAsync(string projectId)
    {
        var project = await _dbContext.ComposeProjects
            .FirstOrDefaultAsync(p => p.Id == projectId);

        if (project == null)
        {
            return null;
        }

        // 获取服务状态
        var services = await GetServicesAsync(projectId);

        return new ComposeProjectDetailDto(
            Id: project.Id,
            Name: project.Name,
            Description: project.Description,
            ComposeContent: project.ComposeContent,
            Status: project.Status,
            CurrentVersion: project.CurrentVersion,
            Services: services,
            CreatedAt: project.CreatedAt,
            UpdatedAt: project.UpdatedAt,
            LastDeployedAt: project.LastDeployedAt
        );
    }

    /// <inheritdoc />
    public async Task<ComposeProjectDto> CreateProjectAsync(CreateComposeProjectRequest request)
    {
        // 验证 Compose 文件
        var validationResult = _validator.Validate(request.ComposeContent);
        if (!validationResult.IsValid)
        {
            var errorMessages = string.Join("; ", validationResult.Errors.Select(e => $"行 {e.Line}: {e.Message}"));
            throw new InvalidOperationException($"Compose 文件验证失败: {errorMessages}");
        }

        // 生成项目名称（如果未指定）
        var projectName = request.Name;
        if (string.IsNullOrWhiteSpace(projectName))
        {
            var firstServiceName = _validator.GetFirstServiceName(request.ComposeContent);
            projectName = ComposeExecutor.NormalizeProjectName(firstServiceName ?? "compose-project");
        }
        else
        {
            projectName = ComposeExecutor.NormalizeProjectName(projectName);
        }

        // 检查名称是否重复
        var existingProject = await _dbContext.ComposeProjects
            .FirstOrDefaultAsync(p => p.Name == projectName);

        if (existingProject != null)
        {
            // 添加随机后缀
            projectName = $"{projectName}-{Guid.NewGuid().ToString("N")[..6]}";
        }

        // 创建项目
        var project = new ComposeProject
        {
            Name = projectName,
            Description = request.Description,
            ComposeContent = request.ComposeContent,
            Status = "stopped",
            CurrentVersion = 1,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _dbContext.ComposeProjects.AddAsync(project);
        await _dbContext.SaveChangesAsync();

        // 保存环境变量
        if (request.Environment != null && request.Environment.Count > 0)
        {
            await _envManager.SetEnvironmentVariablesAsync(project.Id, request.Environment);
        }

        _logger.LogInformation("创建 Compose 项目: {ProjectName} (ID: {ProjectId})", projectName, project.Id);

        var serviceNames = _validator.GetServiceNames(project.ComposeContent);
        return new ComposeProjectDto(
            Id: project.Id,
            Name: project.Name,
            Description: project.Description,
            Status: project.Status,
            ServiceCount: serviceNames.Count,
            RunningServiceCount: 0,
            CurrentVersion: project.CurrentVersion,
            CreatedAt: project.CreatedAt,
            UpdatedAt: project.UpdatedAt,
            LastDeployedAt: project.LastDeployedAt
        );
    }

    /// <inheritdoc />
    public async Task<ComposeProjectDto> UpdateProjectAsync(string projectId, UpdateComposeProjectRequest request)
    {
        var project = await _dbContext.ComposeProjects
            .FirstOrDefaultAsync(p => p.Id == projectId);

        if (project == null)
        {
            throw new KeyNotFoundException($"项目不存在: {projectId}");
        }

        // 更新名称
        if (!string.IsNullOrWhiteSpace(request.Name))
        {
            var normalizedName = ComposeExecutor.NormalizeProjectName(request.Name);
            var existingProject = await _dbContext.ComposeProjects
                .FirstOrDefaultAsync(p => p.Name == normalizedName && p.Id != projectId);

            if (existingProject != null)
            {
                throw new InvalidOperationException($"项目名称已存在: {normalizedName}");
            }

            project.Name = normalizedName;
        }

        // 更新描述
        if (request.Description != null)
        {
            project.Description = request.Description;
        }

        // 更新 Compose 文件内容
        if (!string.IsNullOrWhiteSpace(request.ComposeContent))
        {
            var validationResult = _validator.Validate(request.ComposeContent);
            if (!validationResult.IsValid)
            {
                var errorMessages = string.Join("; ", validationResult.Errors.Select(e => $"行 {e.Line}: {e.Message}"));
                throw new InvalidOperationException($"Compose 文件验证失败: {errorMessages}");
            }

            project.ComposeContent = request.ComposeContent;
        }

        project.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("更新 Compose 项目: {ProjectName} (ID: {ProjectId})", project.Name, project.Id);

        var serviceNames = _validator.GetServiceNames(project.ComposeContent);
        return new ComposeProjectDto(
            Id: project.Id,
            Name: project.Name,
            Description: project.Description,
            Status: project.Status,
            ServiceCount: serviceNames.Count,
            RunningServiceCount: 0,
            CurrentVersion: project.CurrentVersion,
            CreatedAt: project.CreatedAt,
            UpdatedAt: project.UpdatedAt,
            LastDeployedAt: project.LastDeployedAt
        );
    }

    /// <inheritdoc />
    public async Task<DockerOperationResult> DeleteProjectAsync(string projectId)
    {
        var project = await _dbContext.ComposeProjects
            .FirstOrDefaultAsync(p => p.Id == projectId);

        if (project == null)
        {
            return new DockerOperationResult(false, "项目不存在");
        }

        // 检查项目状态
        if (project.Status == "running" || project.Status == "partial")
        {
            return new DockerOperationResult(false, "无法删除运行中的项目，请先停止项目");
        }

        // 删除关联数据（EF Core 会级联删除 Versions 和 Environments）
        _dbContext.ComposeProjects.Remove(project);
        await _dbContext.SaveChangesAsync();

        // 清理工作目录
        var projectDir = GetProjectWorkDir(projectId);
        if (Directory.Exists(projectDir))
        {
            try
            {
                Directory.Delete(projectDir, recursive: true);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "清理项目工作目录失败: {ProjectDir}", projectDir);
            }
        }

        _logger.LogInformation("删除 Compose 项目: {ProjectName} (ID: {ProjectId})", project.Name, projectId);

        return new DockerOperationResult(true, "项目已删除");
    }

    #endregion

    #region 生命周期管理

    /// <inheritdoc />
    public async Task<DockerOperationResult> DeployProjectAsync(
        string projectId,
        Action<ComposeDeployProgressDto>? onProgress = null,
        CancellationToken cancellationToken = default)
    {
        var project = await _dbContext.ComposeProjects
            .FirstOrDefaultAsync(p => p.Id == projectId, cancellationToken);

        if (project == null)
        {
            return new DockerOperationResult(false, "项目不存在");
        }

        try
        {
            // 报告进度：准备中
            onProgress?.Invoke(new ComposeDeployProgressDto(projectId, "preparing", "准备部署环境...", 10));

            // 保存当前版本到历史记录
            await SaveVersionHistoryAsync(project);

            // 准备工作目录
            var workDir = await PrepareWorkDirectoryAsync(project, cancellationToken);

            // 报告进度：拉取镜像
            onProgress?.Invoke(new ComposeDeployProgressDto(projectId, "pulling", "拉取镜像...", 30));

            // 执行部署
            var result = await _executor.UpAsync(
                workDir,
                project.Name,
                output => onProgress?.Invoke(new ComposeDeployProgressDto(projectId, "starting", output, 60)),
                cancellationToken);

            if (result.Success)
            {
                // 更新项目状态
                project.Status = "running";
                project.LastDeployedAt = DateTime.UtcNow;
                project.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync(cancellationToken);

                onProgress?.Invoke(new ComposeDeployProgressDto(projectId, "completed", "部署完成", 100));
                _logger.LogInformation("Compose 项目部署成功: {ProjectName}", project.Name);

                return new DockerOperationResult(true, "部署成功");
            }
            else
            {
                project.Status = "error";
                project.UpdatedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync(cancellationToken);

                onProgress?.Invoke(new ComposeDeployProgressDto(projectId, "failed", result.Error, 100));
                _logger.LogWarning("Compose 项目部署失败: {ProjectName}, 错误: {Error}", project.Name, result.Error);

                return new DockerOperationResult(false, result.Error);
            }
        }
        catch (OperationCanceledException)
        {
            onProgress?.Invoke(new ComposeDeployProgressDto(projectId, "failed", "部署被取消", 100));
            return new DockerOperationResult(false, "部署被取消");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "部署 Compose 项目时发生异常: {ProjectId}", projectId);
            onProgress?.Invoke(new ComposeDeployProgressDto(projectId, "failed", ex.Message, 100));
            return new DockerOperationResult(false, ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task<DockerOperationResult> StopProjectAsync(string projectId)
    {
        var project = await _dbContext.ComposeProjects
            .FirstOrDefaultAsync(p => p.Id == projectId);

        if (project == null)
        {
            return new DockerOperationResult(false, "项目不存在");
        }

        var workDir = GetProjectWorkDir(projectId);
        if (!Directory.Exists(workDir))
        {
            // 工作目录不存在，直接更新状态
            project.Status = "stopped";
            project.UpdatedAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync();
            return new DockerOperationResult(true, "项目已停止");
        }

        var result = await _executor.DownAsync(workDir, project.Name);

        if (result.Success)
        {
            project.Status = "stopped";
            project.UpdatedAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync();

            _logger.LogInformation("Compose 项目已停止: {ProjectName}", project.Name);
            return new DockerOperationResult(true, "项目已停止");
        }
        else
        {
            _logger.LogWarning("停止 Compose 项目失败: {ProjectName}, 错误: {Error}", project.Name, result.Error);
            return new DockerOperationResult(false, result.Error);
        }
    }

    /// <inheritdoc />
    public async Task<DockerOperationResult> RestartProjectAsync(
        string projectId,
        Action<ComposeDeployProgressDto>? onProgress = null,
        CancellationToken cancellationToken = default)
    {
        // 先停止
        onProgress?.Invoke(new ComposeDeployProgressDto(projectId, "stopping", "停止项目...", 20));
        var stopResult = await StopProjectAsync(projectId);

        if (!stopResult.Success)
        {
            return stopResult;
        }

        // 再启动
        return await DeployProjectAsync(projectId, onProgress, cancellationToken);
    }

    #endregion

    #region 服务管理

    /// <inheritdoc />
    public async Task<IReadOnlyList<ComposeServiceDto>> GetServicesAsync(string projectId)
    {
        var project = await _dbContext.ComposeProjects
            .FirstOrDefaultAsync(p => p.Id == projectId);

        if (project == null)
        {
            return Array.Empty<ComposeServiceDto>();
        }

        // 从 Compose 文件解析服务定义
        var servicePreviews = _validator.ParseServicePreviews(project.ComposeContent);
        if (servicePreviews == null)
        {
            return Array.Empty<ComposeServiceDto>();
        }

        // 如果项目未部署，返回基本信息
        if (project.Status == "stopped")
        {
            return servicePreviews.Select(s => new ComposeServiceDto(
                Name: s.Name,
                Image: s.Image,
                Status: "stopped",
                Replicas: 1,
                RunningReplicas: 0,
                Ports: s.Ports,
                CpuPercent: null,
                MemoryUsage: null
            )).ToList();
        }

        // 获取实时状态
        var workDir = GetProjectWorkDir(projectId);
        if (!Directory.Exists(workDir))
        {
            return servicePreviews.Select(s => new ComposeServiceDto(
                Name: s.Name,
                Image: s.Image,
                Status: "unknown",
                Replicas: 1,
                RunningReplicas: 0,
                Ports: s.Ports,
                CpuPercent: null,
                MemoryUsage: null
            )).ToList();
        }

        var psResult = await _executor.PsAsync(workDir, project.Name);
        if (!psResult.Success)
        {
            return servicePreviews.Select(s => new ComposeServiceDto(
                Name: s.Name,
                Image: s.Image,
                Status: "unknown",
                Replicas: 1,
                RunningReplicas: 0,
                Ports: s.Ports,
                CpuPercent: null,
                MemoryUsage: null
            )).ToList();
        }

        // 解析 JSON 输出
        var services = new List<ComposeServiceDto>();
        try
        {
            var containers = ParsePsOutput(psResult.Output);
            
            foreach (var preview in servicePreviews)
            {
                var container = containers.FirstOrDefault(c => c.Service == preview.Name);
                services.Add(new ComposeServiceDto(
                    Name: preview.Name,
                    Image: preview.Image,
                    Status: container?.State ?? "stopped",
                    Replicas: 1,
                    RunningReplicas: container?.State == "running" ? 1 : 0,
                    Ports: preview.Ports,
                    CpuPercent: null,
                    MemoryUsage: null
                ));
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "解析 docker compose ps 输出失败");
            return servicePreviews.Select(s => new ComposeServiceDto(
                Name: s.Name,
                Image: s.Image,
                Status: "unknown",
                Replicas: 1,
                RunningReplicas: 0,
                Ports: s.Ports,
                CpuPercent: null,
                MemoryUsage: null
            )).ToList();
        }

        return services;
    }

    /// <inheritdoc />
    public async Task<ComposeServiceLogsDto> GetServiceLogsAsync(string projectId, string serviceName, int tail = 100)
    {
        var project = await _dbContext.ComposeProjects
            .FirstOrDefaultAsync(p => p.Id == projectId);

        if (project == null)
        {
            return new ComposeServiceLogsDto(projectId, serviceName, "项目不存在", DateTime.UtcNow);
        }

        var workDir = GetProjectWorkDir(projectId);
        if (!Directory.Exists(workDir))
        {
            return new ComposeServiceLogsDto(projectId, serviceName, "项目未部署", DateTime.UtcNow);
        }

        var result = await _executor.LogsAsync(workDir, project.Name, serviceName, tail);

        return new ComposeServiceLogsDto(
            ProjectId: projectId,
            ServiceName: serviceName,
            Logs: result.Success ? result.Output : result.Error,
            Timestamp: DateTime.UtcNow
        );
    }

    /// <inheritdoc />
    public async Task<DockerOperationResult> ScaleServiceAsync(string projectId, string serviceName, int replicas)
    {
        // 验证副本数量范围
        if (replicas < 0 || replicas > 10)
        {
            return new DockerOperationResult(false, "副本数量必须在 0-10 之间");
        }

        var project = await _dbContext.ComposeProjects
            .FirstOrDefaultAsync(p => p.Id == projectId);

        if (project == null)
        {
            return new DockerOperationResult(false, "项目不存在");
        }

        if (project.Status != "running" && project.Status != "partial")
        {
            return new DockerOperationResult(false, "项目未运行，无法扩缩容");
        }

        var workDir = GetProjectWorkDir(projectId);
        if (!Directory.Exists(workDir))
        {
            return new DockerOperationResult(false, "项目工作目录不存在");
        }

        var result = await _executor.ScaleAsync(workDir, project.Name, serviceName, replicas);

        if (result.Success)
        {
            _logger.LogInformation("服务扩缩容成功: {ProjectName}/{ServiceName} -> {Replicas}", 
                project.Name, serviceName, replicas);
            return new DockerOperationResult(true, $"服务 {serviceName} 已扩缩容到 {replicas} 个副本");
        }
        else
        {
            return new DockerOperationResult(false, result.Error);
        }
    }

    #endregion

    #region 验证

    /// <inheritdoc />
    public Task<ComposeValidationResult> ValidateAsync(string composeContent)
    {
        var result = _validator.Validate(composeContent);
        return Task.FromResult(result);
    }

    #endregion

    #region 环境变量

    /// <inheritdoc />
    public async Task<IReadOnlyList<ComposeEnvVarDto>> GetEnvironmentAsync(string projectId)
    {
        return await _envManager.GetMaskedEnvironmentVariablesAsync(projectId);
    }

    /// <inheritdoc />
    public async Task UpdateEnvironmentAsync(string projectId, IReadOnlyList<ComposeEnvVarDto> variables)
    {
        var project = await _dbContext.ComposeProjects
            .FirstOrDefaultAsync(p => p.Id == projectId);

        if (project == null)
        {
            throw new KeyNotFoundException($"项目不存在: {projectId}");
        }

        await _envManager.SetEnvironmentVariablesAsync(projectId, variables);

        project.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();
    }

    /// <inheritdoc />
    public async Task ImportEnvironmentAsync(string projectId, string envFileContent)
    {
        var project = await _dbContext.ComposeProjects
            .FirstOrDefaultAsync(p => p.Id == projectId);

        if (project == null)
        {
            throw new KeyNotFoundException($"项目不存在: {projectId}");
        }

        var variables = _envManager.ParseEnvFile(envFileContent);
        await _envManager.SetEnvironmentVariablesAsync(projectId, variables);

        project.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();
    }

    /// <inheritdoc />
    public async Task<string> ExportEnvironmentAsync(string projectId)
    {
        var variables = await _envManager.GetEnvironmentVariablesAsync(projectId);
        return _envManager.GenerateEnvFile(variables);
    }

    #endregion

    #region 版本管理

    /// <inheritdoc />
    public async Task<IReadOnlyList<ComposeVersionDto>> GetVersionsAsync(string projectId)
    {
        var versions = await _dbContext.ComposeVersions
            .Where(v => v.ProjectId == projectId)
            .OrderByDescending(v => v.VersionNumber)
            .ToListAsync();

        return versions.Select(v => new ComposeVersionDto(
            Id: v.Id,
            VersionNumber: v.VersionNumber,
            ChangeSummary: v.ChangeSummary,
            CreatedAt: v.CreatedAt
        )).ToList();
    }

    /// <inheritdoc />
    public async Task<DockerOperationResult> RollbackAsync(
        string projectId,
        string versionId,
        Action<ComposeDeployProgressDto>? onProgress = null,
        CancellationToken cancellationToken = default)
    {
        var project = await _dbContext.ComposeProjects
            .FirstOrDefaultAsync(p => p.Id == projectId, cancellationToken);

        if (project == null)
        {
            return new DockerOperationResult(false, "项目不存在");
        }

        var version = await _dbContext.ComposeVersions
            .FirstOrDefaultAsync(v => v.Id == versionId && v.ProjectId == projectId, cancellationToken);

        if (version == null)
        {
            return new DockerOperationResult(false, "版本不存在");
        }

        try
        {
            onProgress?.Invoke(new ComposeDeployProgressDto(projectId, "preparing", "准备回滚...", 10));

            // 恢复 Compose 文件内容
            project.ComposeContent = version.ComposeContent;
            project.UpdatedAt = DateTime.UtcNow;

            // 恢复环境变量
            if (!string.IsNullOrEmpty(version.EnvSnapshot))
            {
                await _envManager.RestoreFromSnapshotAsync(projectId, version.EnvSnapshot);
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            // 重新部署
            return await DeployProjectAsync(projectId, onProgress, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "回滚 Compose 项目失败: {ProjectId} -> {VersionId}", projectId, versionId);
            return new DockerOperationResult(false, ex.Message);
        }
    }

    #endregion

    #region 辅助方法

    /// <summary>
    /// 获取项目工作目录
    /// </summary>
    private string GetProjectWorkDir(string projectId)
    {
        return Path.Combine(_composeWorkDir, projectId);
    }

    /// <summary>
    /// 准备项目工作目录
    /// </summary>
    private async Task<string> PrepareWorkDirectoryAsync(ComposeProject project, CancellationToken cancellationToken)
    {
        var workDir = GetProjectWorkDir(project.Id);
        Directory.CreateDirectory(workDir);

        // 写入 compose.yaml 文件
        var composeFilePath = Path.Combine(workDir, "compose.yaml");
        await File.WriteAllTextAsync(composeFilePath, project.ComposeContent, cancellationToken);

        // 写入 .env 文件
        var envContent = await ExportEnvironmentAsync(project.Id);
        if (!string.IsNullOrEmpty(envContent))
        {
            var envFilePath = Path.Combine(workDir, ".env");
            await File.WriteAllTextAsync(envFilePath, envContent, cancellationToken);
        }

        return workDir;
    }

    /// <summary>
    /// 保存版本历史
    /// </summary>
    private async Task SaveVersionHistoryAsync(ComposeProject project)
    {
        // 创建新版本记录
        var envSnapshot = await _envManager.CreateSnapshotAsync(project.Id);

        var version = new ComposeVersion
        {
            ProjectId = project.Id,
            VersionNumber = project.CurrentVersion,
            ComposeContent = project.ComposeContent,
            EnvSnapshot = envSnapshot,
            ChangeSummary = $"版本 {project.CurrentVersion}",
            CreatedAt = DateTime.UtcNow
        };

        await _dbContext.ComposeVersions.AddAsync(version);

        // 更新项目版本号
        project.CurrentVersion++;

        // 先保存新版本，确保后续清理查询能包含它
        await _dbContext.SaveChangesAsync();

        // 清理旧版本（保留最近 20 个）
        var oldVersions = await _dbContext.ComposeVersions
            .Where(v => v.ProjectId == project.Id)
            .OrderByDescending(v => v.VersionNumber)
            .Skip(MaxVersionHistory)
            .ToListAsync();

        if (oldVersions.Count > 0)
        {
            _dbContext.ComposeVersions.RemoveRange(oldVersions);
            _logger.LogDebug("清理旧版本: {Count} 个", oldVersions.Count);
            await _dbContext.SaveChangesAsync();
        }
    }


    /// <summary>
    /// 解析 docker compose ps 输出
    /// </summary>
    private static List<ContainerInfo> ParsePsOutput(string output)
    {
        var containers = new List<ContainerInfo>();
        
        if (string.IsNullOrWhiteSpace(output))
        {
            return containers;
        }

        // docker compose ps --format json 输出每行一个 JSON 对象
        var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        
        foreach (var line in lines)
        {
            try
            {
                var container = JsonSerializer.Deserialize<ContainerInfo>(line, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                
                if (container != null)
                {
                    containers.Add(container);
                }
            }
            catch
            {
                // 忽略解析失败的行
            }
        }

        return containers;
    }

    /// <summary>
    /// 容器信息（用于解析 docker compose ps 输出）
    /// </summary>
    private sealed class ContainerInfo
    {
        public string Name { get; set; } = string.Empty;
        public string Service { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
    }

    #endregion
}
