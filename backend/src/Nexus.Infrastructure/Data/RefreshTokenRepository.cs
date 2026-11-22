using System.Runtime.CompilerServices;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// Refresh Token 仓储实现（PalORM）
/// 注：原 SqlSugar 版的 Mapper 自动填充 User 导航已去除，
/// 调用方（AuthService.RefreshTokenViaTableAsync）只使用 token 自身字段。
/// </summary>
public class RefreshTokenRepository(DataSessionPool<SqliteProvider> pool) : IRefreshTokenRepository
{
    private readonly DataSessionPool<SqliteProvider> _pool = pool;

    public async Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<RefreshToken>().Where($"TokenHash = {tokenHash}").ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    public async Task CreateAsync(RefreshToken refreshToken, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(refreshToken, ct);
    }

    public async Task UpdateAsync(RefreshToken refreshToken, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.UpdateAsync(refreshToken, ct);
    }

    public async Task<bool> TryRevokeAsync(string id, DateTime revokedAt, string? replacedByTokenId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        // 单条条件 UPDATE：并发刷新时只有一个请求能把 RevokedAt 从未空改为非空
        return await db.ExecuteAsync(
            FormattableStringFactory.Create(
                "UPDATE RefreshTokens SET RevokedAt = {0}, ReplacedByTokenId = {1} WHERE Id = {2} AND RevokedAt IS NULL",
                revokedAt, replacedByTokenId, id),
            ct) > 0;
    }

    public async Task RevokeTokenFamilyAsync(string familyId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync(
            $"UPDATE RefreshTokens SET RevokedAt = {DateTime.UtcNow} WHERE FamilyId = {familyId} AND RevokedAt IS NULL",
            ct);
    }

    public async Task RevokeAllUserTokensAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync(
            $"UPDATE RefreshTokens SET RevokedAt = {DateTime.UtcNow} WHERE UserId = {userId} AND RevokedAt IS NULL",
            ct);
    }

    public async Task<int> CleanupExpiredTokensAsync(DateTime cutoff, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.ExecuteAsync(
            $"DELETE FROM RefreshTokens WHERE ExpiresAt < {cutoff} OR (RevokedAt IS NOT NULL AND RevokedAt < {cutoff})",
            ct);
    }
}
