using Microsoft.EntityFrameworkCore;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// Docker Compose 项目数据仓储实现
/// </summary>
public class ComposeRepository : IComposeRepository
{
    private readonly AppDbContext _dbContext;

    public ComposeRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<ComposeProject>> GetAllProjectsAsync()
    {
        return await _dbContext.ComposeProjects
            .AsNoTracking()
            .OrderByDescending(p => p.UpdatedAt)
            .ToListAsync();
    }

    public async Task<ComposeProject?> GetProjectByIdAsync(string projectId)
    {
        return await _dbContext.ComposeProjects
            .FirstOrDefaultAsync(p => p.Id == projectId);
    }

    public async Task<ComposeProject?> GetProjectByNameAsync(string name)
    {
        return await _dbContext.ComposeProjects
            .FirstOrDefaultAsync(p => p.Name == name);
    }

    public async Task<ComposeProject?> GetProjectByNameExcludingAsync(string name, string excludeProjectId)
    {
        return await _dbContext.ComposeProjects
            .FirstOrDefaultAsync(p => p.Name == name && p.Id != excludeProjectId);
    }

    public async Task AddProjectAsync(ComposeProject project)
    {
        await _dbContext.ComposeProjects.AddAsync(project);
        await _dbContext.SaveChangesAsync();
    }

    public async Task UpdateProjectAsync(ComposeProject project)
    {
        _dbContext.ComposeProjects.Update(project);
        await _dbContext.SaveChangesAsync();
    }

    public async Task DeleteProjectAsync(ComposeProject project)
    {
        _dbContext.ComposeProjects.Remove(project);
        await _dbContext.SaveChangesAsync();
    }

    public async Task<List<ComposeVersion>> GetVersionsByProjectIdAsync(string projectId)
    {
        return await _dbContext.ComposeVersions
            .AsNoTracking()
            .Where(v => v.ProjectId == projectId)
            .OrderByDescending(v => v.VersionNumber)
            .ToListAsync();
    }

    public async Task<ComposeVersion?> GetVersionByIdAsync(string versionId, string projectId)
    {
        return await _dbContext.ComposeVersions
            .FirstOrDefaultAsync(v => v.Id == versionId && v.ProjectId == projectId);
    }

    public async Task AddVersionAsync(ComposeVersion version)
    {
        await _dbContext.ComposeVersions.AddAsync(version);
        await _dbContext.SaveChangesAsync();
    }

    public async Task RemoveVersionsAsync(IEnumerable<ComposeVersion> versions)
    {
        _dbContext.ComposeVersions.RemoveRange(versions);
        await _dbContext.SaveChangesAsync();
    }

    public async Task<List<ComposeVersion>> GetOldVersionsAsync(string projectId, int keepCount)
    {
        return await _dbContext.ComposeVersions
            .Where(v => v.ProjectId == projectId)
            .OrderByDescending(v => v.VersionNumber)
            .Skip(keepCount)
            .ToListAsync();
    }

    // ============ 环境变量 ============

    public async Task<List<ComposeEnvironment>> GetEnvironmentsByProjectIdAsync(string projectId)
    {
        return await _dbContext.ComposeEnvironments
            .AsNoTracking()
            .Where(e => e.ProjectId == projectId)
            .OrderBy(e => e.Key)
            .ToListAsync();
    }

    public async Task<ComposeEnvironment?> GetEnvironmentByKeyAsync(string projectId, string key)
    {
        return await _dbContext.ComposeEnvironments
            .FirstOrDefaultAsync(e => e.ProjectId == projectId && e.Key == key);
    }

    public async Task SetEnvironmentsAsync(string projectId, IEnumerable<ComposeEnvironment> entities)
    {
        var existing = await _dbContext.ComposeEnvironments
            .Where(e => e.ProjectId == projectId)
            .ToListAsync();

        _dbContext.ComposeEnvironments.RemoveRange(existing);
        await _dbContext.ComposeEnvironments.AddRangeAsync(entities);
        await _dbContext.SaveChangesAsync();
    }

    public async Task AddEnvironmentAsync(ComposeEnvironment entity)
    {
        await _dbContext.ComposeEnvironments.AddAsync(entity);
        await _dbContext.SaveChangesAsync();
    }

    public async Task RemoveEnvironmentAsync(ComposeEnvironment entity)
    {
        _dbContext.ComposeEnvironments.Remove(entity);
        await _dbContext.SaveChangesAsync();
    }

    public async Task RemoveEnvironmentsByProjectIdAsync(string projectId)
    {
        var entities = await _dbContext.ComposeEnvironments
            .Where(e => e.ProjectId == projectId)
            .ToListAsync();

        if (entities.Count > 0)
        {
            _dbContext.ComposeEnvironments.RemoveRange(entities);
            await _dbContext.SaveChangesAsync();
        }
    }

    // ============ 模板 ============

    public async Task<List<ComposeTemplate>> GetAllTemplatesAsync()
    {
        return await _dbContext.ComposeTemplates
            .AsNoTracking()
            .OrderBy(t => t.Category)
            .ThenBy(t => t.Name)
            .ToListAsync();
    }

    public async Task<List<ComposeTemplate>> GetTemplatesByCategoryAsync(string category)
    {
        return await _dbContext.ComposeTemplates
            .AsNoTracking()
            .Where(t => t.Category == category)
            .OrderBy(t => t.Name)
            .ToListAsync();
    }

    public async Task<ComposeTemplate?> GetTemplateByIdAsync(string templateId)
    {
        return await _dbContext.ComposeTemplates
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == templateId);
    }

    public async Task SaveChangesAsync()
    {
        await _dbContext.SaveChangesAsync();
    }
}
