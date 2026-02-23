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
    Task<RefreshToken?> GetByTokenHashAsync(string tokenHash);

    /// <summary>
    /// 创建新的 Refresh Token
    /// </summary>
    Task CreateAsync(RefreshToken refreshToken);

    /// <summary>
    /// 更新 Refresh Token
    /// </summary>
    Task UpdateAsync(RefreshToken refreshToken);

    /// <summary>
    /// 撤销某个 Token 家族的所有 Token（重放检测时调用）
    /// </summary>
    Task RevokeTokenFamilyAsync(string familyId);

    /// <summary>
    /// 撤销用户的所有 Refresh Token（登出时调用）
    /// </summary>
    Task RevokeAllUserTokensAsync(string userId);

    /// <summary>
    /// 清理过期的 Refresh Token（定期维护）
    /// </summary>
    Task<int> CleanupExpiredTokensAsync(DateTime cutoff);
}
