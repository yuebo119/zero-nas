using System.Runtime.CompilerServices;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 站内通知仓储实现（PalORM）
/// </summary>
public class NotificationRepository(DataSessionPool<SqliteProvider> pool) : INotificationRepository
{
    private readonly DataSessionPool<SqliteProvider> _pool = pool;

    public async Task<Notification> CreateAsync(Notification notification, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(notification, ct);
        return notification;
    }

    public async Task<(List<Notification> Items, int Total)> GetByUserPagedAsync(
        string userId, bool unreadOnly, int page, int pageSize, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);

        // 本人的 + 广播的（UserId IS NULL）
        var where = unreadOnly
            ? "(UserId = {0} OR UserId IS NULL) AND IsRead = 0"
            : "(UserId = {0} OR UserId IS NULL)";

        var total = await db.CountAsync<Notification>(
            FormattableStringFactory.Create(where, userId));

        var items = await db.From<Notification>()
            .Where(FormattableStringFactory.Create(where, userId))
            .OrderByDescending(n => n.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, (int)total);
    }

    public async Task<int> GetUnreadCountAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return (int)await db.CountAsync<Notification>(
            FormattableStringFactory.Create(
                "(UserId = {0} OR UserId IS NULL) AND IsRead = 0", userId));
    }

    public async Task<int> MarkReadAsync(string id, string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.ExecuteAsync(
            FormattableStringFactory.Create(
                "UPDATE Notifications SET IsRead = 1, ReadAt = {0} WHERE Id = {1} AND (UserId = {2} OR UserId IS NULL)",
                DateTime.UtcNow, id, userId),
            ct);
    }

    public async Task<int> MarkAllReadAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.ExecuteAsync(
            FormattableStringFactory.Create(
                "UPDATE Notifications SET IsRead = 1, ReadAt = {0} WHERE IsRead = 0 AND (UserId = {1} OR UserId IS NULL)",
                DateTime.UtcNow, userId),
            ct);
    }

    public async Task<int> DeleteAsync(string id, string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.ExecuteAsync(
            FormattableStringFactory.Create(
                "DELETE FROM Notifications WHERE Id = {0} AND (UserId = {1} OR UserId IS NULL)",
                id, userId),
            ct);
    }
}
