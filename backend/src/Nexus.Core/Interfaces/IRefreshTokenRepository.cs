using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// Refresh Token 仓储接口
/// 管理 Refresh Token 的存储、查询和撤销
/// </summary>
public interface IRefreshTokenRepository
{
    /// <summary>
    /// 根据 Token 哈希查找 Refresh Token
    /// </summary>
    Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default);
    /// <summary>
    /// 创建新的 Refresh Token
    /// </summary>
    Task CreateAsync(RefreshToken refreshToken, CancellationToken ct = default);
    /// <summary>
    /// 更新 Refresh Token
    /// </summary>
    Task UpdateAsync(RefreshToken refreshToken, CancellationToken ct = default);
    /// <summary>
    /// 条件撤销：仅当 RevokedAt 仍为空时成功（并发刷新时只有一个赢家）
    /// </summary>
    Task<bool> TryRevokeAsync(string id, DateTime revokedAt, string? replacedByTokenId, CancellationToken ct = default);
    /// <summary>
    /// 撤销某个 Token 家族的所有 Token（重放检测时调用）
    /// </summary>
    Task RevokeTokenFamilyAsync(string familyId, CancellationToken ct = default);
    /// <summary>
    /// 撤销用户的所有 Refresh Token（登出时调用）
    /// </summary>
    Task RevokeAllUserTokensAsync(string userId, CancellationToken ct = default);
    /// <summary>
    /// 清理过期的 Refresh Token（定期维护）
    /// </summary>
    Task<int> CleanupExpiredTokensAsync(DateTime cutoff, CancellationToken ct = default);
}
