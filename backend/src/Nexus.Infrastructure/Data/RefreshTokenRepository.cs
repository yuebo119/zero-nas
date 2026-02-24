using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using SqlSugar;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// Refresh Token 仓储实现
/// </summary>
public class RefreshTokenRepository : IRefreshTokenRepository
{
    private readonly ISqlSugarClient _db;

    public RefreshTokenRepository(ISqlSugarClient db)
    {
        _db = db;
    }

    public async Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default)
    {
        return await _db.Queryable<RefreshToken>()
            .Mapper(t => t.User, t => t.UserId, t => t.User!.Id)
            .FirstAsync(t => t.TokenHash == tokenHash);
    }

    public async Task CreateAsync(RefreshToken refreshToken, CancellationToken ct = default)
    {
        await _db.Insertable(refreshToken).ExecuteCommandAsync();
    }

    public async Task UpdateAsync(RefreshToken refreshToken, CancellationToken ct = default)
    {
        await _db.Updateable(refreshToken).ExecuteCommandAsync();
    }

    public async Task RevokeTokenFamilyAsync(string familyId, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        await _db.Updateable<RefreshToken>()
            .SetColumns(t => t.RevokedAt == now)
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteCommandAsync();
    }

    public async Task RevokeAllUserTokensAsync(string userId, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        await _db.Updateable<RefreshToken>()
            .SetColumns(t => t.RevokedAt == now)
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteCommandAsync();
    }

    public async Task<int> CleanupExpiredTokensAsync(DateTime cutoff, CancellationToken ct = default)
    {
        return await _db.Deleteable<RefreshToken>()
            .Where(t => t.ExpiresAt < cutoff || (t.RevokedAt != null && t.RevokedAt < cutoff))
            .ExecuteCommandAsync();
    }
}
