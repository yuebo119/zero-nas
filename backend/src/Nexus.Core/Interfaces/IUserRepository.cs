using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 用户仓储接口
/// </summary>
public interface IUserRepository
{
    /// <summary>
    /// 根据 ID 获取用户
    /// </summary>
    Task<User?> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// 根据用户名获取用户
    /// </summary>
    Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default);

    /// <summary>
    /// 根据邮箱获取用户
    /// </summary>
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>
    /// 根据 Refresh Token 获取用户
    /// </summary>
    Task<User?> GetByRefreshTokenAsync(string refreshToken, CancellationToken cancellationToken = default);

    /// <summary>
    /// 检查用户名是否存在
    /// </summary>
    Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default);

    /// <summary>
    /// 检查邮箱是否存在
    /// </summary>
    Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>
    /// 创建用户
    /// </summary>
    Task<User> CreateAsync(User user, CancellationToken cancellationToken = default);

    /// <summary>
    /// 更新用户
    /// </summary>
    Task UpdateAsync(User user, CancellationToken cancellationToken = default);

    /// <summary>
    /// 删除用户
    /// </summary>
    Task DeleteAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取所有用户（分页，支持搜索、角色和状态过滤）
    /// </summary>
    Task<(IEnumerable<User> Users, int Total)> GetAllAsync(int page, int pageSize, string? search = null, UserRole? role = null, bool? isActive = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取用户总数
    /// </summary>
    Task<int> CountAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取活跃用户数
    /// </summary>
    Task<int> CountActiveAsync(TimeSpan period, CancellationToken cancellationToken = default);

    /// <summary>
    /// 按角色获取用户数
    /// </summary>
    Task<int> CountByRoleAsync(string role, CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取所有活跃用户
    /// </summary>
    /// <returns>活跃用户列表</returns>
    Task<IEnumerable<User>> GetAllActiveUsersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 根据 ID 获取用户（包含 Quota 导航属性）
    /// </summary>
    Task<User?> GetByIdWithQuotaAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取所有活跃用户（包含 Quota 导航属性）
    /// </summary>
    Task<List<User>> GetAllActiveWithQuotaAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 根据多个 ID 批量获取用户
    /// </summary>
    Task<List<User>> GetByIdsAsync(IEnumerable<string> ids, CancellationToken cancellationToken = default);

    /// <summary>
    /// 直接更新用户存储使用量（单字段 ExecuteUpdate，避免全量 UPDATE）
    /// </summary>
    Task UpdateStorageUsedAsync(string userId, long storageUsed, CancellationToken cancellationToken = default);
}
