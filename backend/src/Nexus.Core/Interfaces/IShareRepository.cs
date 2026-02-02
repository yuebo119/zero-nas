using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 分享链接仓储接口
/// </summary>
public interface IShareRepository
{
    /// <summary>
    /// 根据 ID 获取分享链接
    /// </summary>
    Task<ShareLink?> GetByIdAsync(string id);

    /// <summary>
    /// 根据 Token 获取分享链接
    /// </summary>
    Task<ShareLink?> GetByTokenAsync(string token);

    /// <summary>
    /// 根据 Token 获取分享链接（包含文件信息）
    /// </summary>
    Task<ShareLink?> GetByTokenWithFileAsync(string token);

    /// <summary>
    /// 获取用户的分享列表
    /// </summary>
    Task<(IEnumerable<ShareLink> Items, int Total)> GetUserSharesAsync(
        string userId, int page, int pageSize);

    /// <summary>
    /// 获取文件的分享列表
    /// </summary>
    Task<IEnumerable<ShareLink>> GetByFileIdAsync(string fileId);

    /// <summary>
    /// 创建分享链接
    /// </summary>
    Task<ShareLink> CreateAsync(ShareLink shareLink);

    /// <summary>
    /// 更新分享链接
    /// </summary>
    Task UpdateAsync(ShareLink shareLink);

    /// <summary>
    /// 删除分享链接
    /// </summary>
    Task DeleteAsync(string id);

    /// <summary>
    /// 增加访问计数
    /// </summary>
    Task IncrementAccessCountAsync(string id);
}
