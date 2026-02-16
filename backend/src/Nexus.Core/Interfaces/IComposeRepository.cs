using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// Docker Compose 项目数据仓储接口
/// </summary>
public interface IComposeRepository
{
    Task<List<ComposeProject>> GetAllProjectsAsync();
    Task<ComposeProject?> GetProjectByIdAsync(string projectId);
    Task<ComposeProject?> GetProjectByNameAsync(string name);
    Task<ComposeProject?> GetProjectByNameExcludingAsync(string name, string excludeProjectId);
    Task AddProjectAsync(ComposeProject project);
    Task UpdateProjectAsync(ComposeProject project);
    Task DeleteProjectAsync(ComposeProject project);

    Task<List<ComposeVersion>> GetVersionsByProjectIdAsync(string projectId);
    Task<ComposeVersion?> GetVersionByIdAsync(string versionId, string projectId);
    Task AddVersionAsync(ComposeVersion version);
    Task RemoveVersionsAsync(IEnumerable<ComposeVersion> versions);
    Task<List<ComposeVersion>> GetOldVersionsAsync(string projectId, int keepCount);

    // ============ 环境变量 ============

    Task<List<ComposeEnvironment>> GetEnvironmentsByProjectIdAsync(string projectId);
    Task<ComposeEnvironment?> GetEnvironmentByKeyAsync(string projectId, string key);
    Task SetEnvironmentsAsync(string projectId, IEnumerable<ComposeEnvironment> entities);
    Task AddEnvironmentAsync(ComposeEnvironment entity);
    Task RemoveEnvironmentAsync(ComposeEnvironment entity);
    Task RemoveEnvironmentsByProjectIdAsync(string projectId);

    // ============ 模板 ============

    Task<List<ComposeTemplate>> GetAllTemplatesAsync();
    Task<List<ComposeTemplate>> GetTemplatesByCategoryAsync(string category);
    Task<ComposeTemplate?> GetTemplateByIdAsync(string templateId);

    Task SaveChangesAsync();
}
