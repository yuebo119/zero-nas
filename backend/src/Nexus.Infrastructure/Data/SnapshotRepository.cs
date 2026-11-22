using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 快照仓储实现（PalORM）
/// </summary>
public class SnapshotRepository(DataSessionPool<SqliteProvider> pool) : ISnapshotRepository
{
    private readonly DataSessionPool<SqliteProvider> _pool = pool;

    public async Task<Snapshot> CreateAsync(Snapshot snapshot, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(snapshot, ct);
        return snapshot;
    }

    public async Task<Snapshot?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<Snapshot>().Where($"Id = {id}").ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    public async Task<(List<Snapshot> Items, int Total)> GetPagedAsync(int page, int pageSize, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var total = await db.CountAsync<Snapshot>($"1 = 1");

        var items = await db.From<Snapshot>()
            .OrderByDescending(s => s.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, (int)total);
    }

    public async Task<(List<Snapshot> Items, int Total)> GetPagedByCreatorAsync(
        int page, int pageSize, string createdBy, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var total = await db.CountAsync<Snapshot>($"CreatedBy = {createdBy}");

        var items = await db.From<Snapshot>()
            .Where($"CreatedBy = {createdBy}")
            .OrderByDescending(s => s.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, (int)total);
    }

    public async Task<List<Snapshot>> GetBySourcePathAsync(string sourcePath, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<Snapshot>()
            .Where($"SourcePath = {sourcePath}")
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<List<Snapshot>> GetExpiredAsync(DateTime now, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<Snapshot>()
            .Where($"ExpiresAt < {now}")
            .ToListAsync(ct);
    }

    public async Task<Snapshot> UpdateAsync(Snapshot snapshot, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.UpdateAsync(snapshot, ct);
        return snapshot;
    }

    public async Task DeleteAsync(string id, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.DeleteAsync<Snapshot>(id, ct);
    }

    public async Task<int> GetCountAsync(CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return (int)await db.CountAsync<Snapshot>($"1 = 1");
    }
}
