using System.Collections.Concurrent;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 分片临时文件的配额预留。首个分片一次预留总大小，合并成功后释放；
/// 超期未合并的分片由清理作业释放，避免临时目录长期绕过配额。
/// </summary>
public static class ChunkQuotaReservations
{
    private static readonly ConcurrentDictionary<string, Reservation> Reservations = new();

    private sealed record Reservation(string UserId, long Bytes, DateTime CreatedAt);

    private static string Key(string userId, string fileId) => $"{userId}:{fileId}";

    public static async Task<bool> TryReserveAsync(
        string fileId, string userId, long bytes, IQuotaService quotaService)
    {
        var key = Key(userId, fileId);
        if (Reservations.TryGetValue(key, out var existing))
        {
            if (string.Equals(existing.UserId, userId, StringComparison.Ordinal) && existing.Bytes == bytes)
            {
                return true;
            }

            await ReleaseAsync(fileId, userId, quotaService);
        }

        if (!await quotaService.TryReserveStorageAsync(userId, bytes))
        {
            return false;
        }

        Reservations[key] = new Reservation(userId, bytes, DateTime.UtcNow);
        return true;
    }

    public static async Task ReleaseAsync(string fileId, string userId, IQuotaService quotaService)
    {
        if (Reservations.TryRemove(Key(userId, fileId), out var reservation))
        {
            await quotaService.ReleaseStorageReservationAsync(reservation.UserId, reservation.Bytes);
        }
    }

    public static async Task CleanupExpiredAsync(IQuotaService quotaService, TimeSpan maxAge)
    {
        var cutoff = DateTime.UtcNow - maxAge;
        foreach (var pair in Reservations)
        {
            if (pair.Value.CreatedAt > cutoff || !Reservations.TryRemove(pair.Key, out var reservation))
            {
                continue;
            }

            await quotaService.ReleaseStorageReservationAsync(reservation.UserId, reservation.Bytes);
        }
    }
}
