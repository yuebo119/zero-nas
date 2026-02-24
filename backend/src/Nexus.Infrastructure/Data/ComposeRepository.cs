using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using SqlSugar;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// Docker Compose 项目数据仓储实现
/// </summary>
public class ComposeRepository : IComposeRepository
{
    private readonly ISqlSugarClient _db;

    public ComposeRepository(ISqlSugarClient db)
    {
        _db = db;
    }

    public async Task<List<ComposeProject>> GetAllProjectsAsync(CancellationToken ct = default)
    {
        return await _db.Queryable<ComposeProject>()
            .OrderByDescending(p => p.UpdatedAt)
            .ToListAsync();
    }

    public async Task<ComposeProject?> GetProjectByIdAsync(string projectId, CancellationToken ct = default)
    {
        return await _db.Queryable<ComposeProject>()
            .FirstAsync(p => p.Id == projectId);
    }

    public async Task<ComposeProject?> GetProjectByNameAsync(string name, CancellationToken ct = default)
    {
        return await _db.Queryable<ComposeProject>()
            .FirstAsync(p => p.Name == name);
    }

    public async Task<ComposeProject?> GetProjectByNameExcludingAsync(string name, string excludeProjectId, CancellationToken ct = default)
    {
        return await _db.Queryable<ComposeProject>()
            .FirstAsync(p => p.Name == name && p.Id != excludeProjectId);
    }

    public async Task AddProjectAsync(ComposeProject project, CancellationToken ct = default)
    {
        await _db.Insertable(project).ExecuteCommandAsync();
    }

    public async Task UpdateProjectAsync(ComposeProject project, CancellationToken ct = default)
    {
        await _db.Updateable(project).ExecuteCommandAsync();
    }

    public async Task DeleteProjectAsync(ComposeProject project, CancellationToken ct = default)
    {
        await _db.Deleteable(project).ExecuteCommandAsync();
    }

    public async Task<List<ComposeVersion>> GetVersionsByProjectIdAsync(string projectId, CancellationToken ct = default)
    {
        return await _db.Queryable<ComposeVersion>()
            .Where(v => v.ProjectId == projectId)
            .OrderByDescending(v => v.VersionNumber)
            .ToListAsync();
    }

    public async Task<ComposeVersion?> GetVersionByIdAsync(string versionId, string projectId, CancellationToken ct = default)
    {
        return await _db.Queryable<ComposeVersion>()
            .FirstAsync(v => v.Id == versionId && v.ProjectId == projectId);
    }

    public async Task AddVersionAsync(ComposeVersion version, CancellationToken ct = default)
    {
        await _db.Insertable(version).ExecuteCommandAsync();
    }

    public async Task RemoveVersionsAsync(IEnumerable<ComposeVersion> versions, CancellationToken ct = default)
    {
        var versionList = versions.ToList();
        if (versionList.Count > 0)
        {
            await _db.Deleteable(versionList).ExecuteCommandAsync();
        }
    }

    public async Task<List<ComposeVersion>> GetOldVersionsAsync(string projectId, int keepCount, CancellationToken ct = default)
    {
        return await _db.Queryable<ComposeVersion>()
            .Where(v => v.ProjectId == projectId)
            .OrderByDescending(v => v.VersionNumber)
            .Skip(keepCount)
            .ToListAsync();
    }

    // ============ 环境变量 ============

    public async Task<List<ComposeEnvironment>> GetEnvironmentsByProjectIdAsync(string projectId, CancellationToken ct = default)
    {
        return await _db.Queryable<ComposeEnvironment>()
            .Where(e => e.ProjectId == projectId)
            .OrderBy(e => e.Key)
            .ToListAsync();
    }

    public async Task<ComposeEnvironment?> GetEnvironmentByKeyAsync(string projectId, string key, CancellationToken ct = default)
    {
        return await _db.Queryable<ComposeEnvironment>()
            .FirstAsync(e => e.ProjectId == projectId && e.Key == key);
    }

    public async Task SetEnvironmentsAsync(string projectId, IEnumerable<ComposeEnvironment> entities, CancellationToken ct = default)
    {
        await _db.Deleteable<ComposeEnvironment>()
            .Where(e => e.ProjectId == projectId)
            .ExecuteCommandAsync();

        var entityList = entities.ToList();
        if (entityList.Count > 0)
        {
            await _db.Insertable(entityList).ExecuteCommandAsync();
        }
    }

    public async Task AddEnvironmentAsync(ComposeEnvironment entity, CancellationToken ct = default)
    {
        await _db.Insertable(entity).ExecuteCommandAsync();
    }

    public async Task RemoveEnvironmentAsync(ComposeEnvironment entity, CancellationToken ct = default)
    {
        await _db.Deleteable(entity).ExecuteCommandAsync();
    }

    public async Task RemoveEnvironmentsByProjectIdAsync(string projectId, CancellationToken ct = default)
    {
        await _db.Deleteable<ComposeEnvironment>()
            .Where(e => e.ProjectId == projectId)
            .ExecuteCommandAsync();
    }

    // ============ 模板 ============

    public async Task<List<ComposeTemplate>> GetAllTemplatesAsync(CancellationToken ct = default)
    {
        return await _db.Queryable<ComposeTemplate>()
            .OrderBy(t => t.Category)
            .OrderBy(t => t.Name)
            .ToListAsync();
    }

    public async Task<List<ComposeTemplate>> GetTemplatesByCategoryAsync(string category, CancellationToken ct = default)
    {
        return await _db.Queryable<ComposeTemplate>()
            .Where(t => t.Category == category)
            .OrderBy(t => t.Name)
            .ToListAsync();
    }

    public async Task<ComposeTemplate?> GetTemplateByIdAsync(string templateId, CancellationToken ct = default)
    {
        return await _db.Queryable<ComposeTemplate>()
            .FirstAsync(t => t.Id == templateId);
    }

    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        // SqlSugar 每次操作自动提交，无需显式 SaveChanges
    }
}
