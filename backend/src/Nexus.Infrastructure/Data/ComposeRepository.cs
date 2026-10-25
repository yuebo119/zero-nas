using System.Runtime.CompilerServices;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// Docker Compose 项目数据仓储实现（PalORM）
/// </summary>
public class ComposeRepository(DataSessionPool<SqliteProvider> pool) : IComposeRepository
{
    private readonly DataSessionPool<SqliteProvider> _pool = pool;

    public async Task<List<ComposeProject>> GetAllProjectsAsync(CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<ComposeProject>()
            .OrderByDescending(p => p.UpdatedAt)
            .ToListAsync(ct);
    }

    public async Task<ComposeProject?> GetProjectByIdAsync(string projectId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<ComposeProject>().Where($"Id = {projectId}").ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    public async Task<ComposeProject?> GetProjectByNameAsync(string name, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<ComposeProject>().Where($"Name = {name}").ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    public async Task<ComposeProject?> GetProjectByNameExcludingAsync(string name, string excludeProjectId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<ComposeProject>()
            .Where($"Name = {name} AND Id != {excludeProjectId}")
            .ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    public async Task AddProjectAsync(ComposeProject project, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(project, ct);
    }

    public async Task UpdateProjectAsync(ComposeProject project, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.UpdateAsync(project, ct);
    }

    public async Task DeleteProjectAsync(ComposeProject project, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        // 连带删版本与环境变量（SQLite 无外键；环境变量含加密敏感值，不能留孤儿）
        await db.ExecuteAsync(FormattableStringFactory.Create(
            "DELETE FROM ComposeVersions WHERE ProjectId = {0}", project.Id), ct);
        await db.ExecuteAsync(FormattableStringFactory.Create(
            "DELETE FROM ComposeEnvironments WHERE ProjectId = {0}", project.Id), ct);
        await db.DeleteAsync<ComposeProject>(project.Id, ct);
    }

    public async Task<List<ComposeVersion>> GetVersionsByProjectIdAsync(string projectId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<ComposeVersion>()
            .Where($"ProjectId = {projectId}")
            .OrderByDescending(v => v.VersionNumber)
            .ToListAsync(ct);
    }

    public async Task<ComposeVersion?> GetVersionByIdAsync(string versionId, string projectId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<ComposeVersion>()
            .Where($"Id = {versionId} AND ProjectId = {projectId}")
            .ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    public async Task AddVersionAsync(ComposeVersion version, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(version, ct);
    }

    public async Task RemoveVersionsAsync(IEnumerable<ComposeVersion> versions, CancellationToken ct = default)
    {
        var versionList = versions.ToList();
        if (versionList.Count == 0) return;

        await using var db = await _pool.RentAsync(ct);

        // 版本保留裁剪一次可能删多条：用一条 IN 语句而不是逐条 DeleteAsync
        var placeholders = string.Join(",", Enumerable.Range(0, versionList.Count).Select(i => $"{{{i}}}"));
        await db.ExecuteAsync(
            FormattableStringFactory.Create(
                $"DELETE FROM ComposeVersions WHERE Id IN ({placeholders})",
                [.. versionList.Select(v => (object?)v.Id)]));
    }

    public async Task<List<ComposeVersion>> GetOldVersionsAsync(string projectId, int keepCount, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<ComposeVersion>()
            .Where($"ProjectId = {projectId}")
            .OrderByDescending(v => v.VersionNumber)
            .Skip(keepCount)
            .ToListAsync(ct);
    }

    // ============ 环境变量 ============

    public async Task<List<ComposeEnvironment>> GetEnvironmentsByProjectIdAsync(string projectId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<ComposeEnvironment>()
            .Where($"ProjectId = {projectId}")
            .OrderBy(e => e.Key)
            .ToListAsync(ct);
    }

    public async Task<ComposeEnvironment?> GetEnvironmentByKeyAsync(string projectId, string key, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<ComposeEnvironment>()
            .Where($"ProjectId = {projectId} AND Key = {key}")
            .ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    public async Task SetEnvironmentsAsync(string projectId, IEnumerable<ComposeEnvironment> entities, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync($"DELETE FROM ComposeEnvironments WHERE ProjectId = {projectId}", ct);

        var entityList = entities.ToList();
        if (entityList.Count > 0)
        {
            await db.BulkInsertAsync(entityList, 500, ct);
        }
    }

    public async Task AddEnvironmentAsync(ComposeEnvironment entity, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(entity, ct);
    }

    public async Task RemoveEnvironmentAsync(ComposeEnvironment entity, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.DeleteAsync<ComposeEnvironment>(entity.Id, ct);
    }

    public async Task RemoveEnvironmentsByProjectIdAsync(string projectId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync($"DELETE FROM ComposeEnvironments WHERE ProjectId = {projectId}", ct);
    }

    // ============ 模板 ============

    public async Task<List<ComposeTemplate>> GetAllTemplatesAsync(CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<ComposeTemplate>()
            .OrderBy(t => t.Category)
            .OrderBy(t => t.Name)
            .ToListAsync(ct);
    }

    public async Task<List<ComposeTemplate>> GetTemplatesByCategoryAsync(string category, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<ComposeTemplate>()
            .Where($"Category = {category}")
            .OrderBy(t => t.Name)
            .ToListAsync(ct);
    }

    public async Task<ComposeTemplate?> GetTemplateByIdAsync(string templateId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<ComposeTemplate>().Where($"Id = {templateId}").ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    public async Task UpdateEnvironmentAsync(ComposeEnvironment entity, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.UpdateAsync(entity, ct);
    }
}
