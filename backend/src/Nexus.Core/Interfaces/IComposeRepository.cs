using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// Docker Compose 项目数据仓储接口
/// </summary>
public interface IComposeRepository
{
    Task<List<ComposeProject>> GetAllProjectsAsync(CancellationToken ct = default);
    Task<ComposeProject?> GetProjectByIdAsync(string projectId, CancellationToken ct = default);
    Task<ComposeProject?> GetProjectByNameAsync(string name, CancellationToken ct = default);
    Task<ComposeProject?> GetProjectByNameExcludingAsync(string name, string excludeProjectId, CancellationToken ct = default);
    Task AddProjectAsync(ComposeProject project, CancellationToken ct = default);
    Task UpdateProjectAsync(ComposeProject project, CancellationToken ct = default);
    Task DeleteProjectAsync(ComposeProject project, CancellationToken ct = default);
    Task<List<ComposeVersion>> GetVersionsByProjectIdAsync(string projectId, CancellationToken ct = default);
    Task<ComposeVersion?> GetVersionByIdAsync(string versionId, string projectId, CancellationToken ct = default);
    Task AddVersionAsync(ComposeVersion version, CancellationToken ct = default);
    Task RemoveVersionsAsync(IEnumerable<ComposeVersion> versions, CancellationToken ct = default);
    Task<List<ComposeVersion>> GetOldVersionsAsync(string projectId, int keepCount, CancellationToken ct = default);
    // ============ 环境变量 ============

    Task<List<ComposeEnvironment>> GetEnvironmentsByProjectIdAsync(string projectId, CancellationToken ct = default);
    Task<ComposeEnvironment?> GetEnvironmentByKeyAsync(string projectId, string key, CancellationToken ct = default);
    Task SetEnvironmentsAsync(string projectId, IEnumerable<ComposeEnvironment> entities, CancellationToken ct = default);
    Task AddEnvironmentAsync(ComposeEnvironment entity, CancellationToken ct = default);
    Task RemoveEnvironmentAsync(ComposeEnvironment entity, CancellationToken ct = default);
    Task RemoveEnvironmentsByProjectIdAsync(string projectId, CancellationToken ct = default);
    // ============ 模板 ============

    Task<List<ComposeTemplate>> GetAllTemplatesAsync(CancellationToken ct = default);
    Task<List<ComposeTemplate>> GetTemplatesByCategoryAsync(string category, CancellationToken ct = default);
    Task<ComposeTemplate?> GetTemplateByIdAsync(string templateId, CancellationToken ct = default);

    /// <summary>更新单个环境变量（PalORM 无变更跟踪，改属性后必须显式调用）</summary>
    Task UpdateEnvironmentAsync(ComposeEnvironment entity, CancellationToken ct = default);
}
