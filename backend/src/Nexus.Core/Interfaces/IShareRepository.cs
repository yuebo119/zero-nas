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
    Task<ShareLink?> GetByIdAsync(string id, CancellationToken ct = default);
    /// <summary>
    /// 根据 Token 获取分享链接
    /// </summary>
    Task<ShareLink?> GetByTokenAsync(string token, CancellationToken ct = default);
    /// <summary>
    /// 根据 Token 获取分享链接（包含文件信息）
    /// </summary>
    Task<ShareLink?> GetByTokenWithFileAsync(string token, CancellationToken ct = default);
    /// <summary>
    /// 获取用户的分享列表
    /// </summary>
    Task<(IEnumerable<ShareLink> Items, int Total)> GetUserSharesAsync(
        string userId, int page, int pageSize);

    /// <summary>
    /// 获取文件的分享列表
    /// </summary>
    Task<IEnumerable<ShareLink>> GetByFileIdAsync(string fileId, CancellationToken ct = default);
    /// <summary>
    /// 创建分享链接
    /// </summary>
    Task<ShareLink> CreateAsync(ShareLink shareLink, CancellationToken ct = default);
    /// <summary>
    /// 更新分享链接
    /// </summary>
    Task UpdateAsync(ShareLink shareLink, CancellationToken ct = default);
    /// <summary>
    /// 删除分享链接
    /// </summary>
    Task DeleteAsync(string id, CancellationToken ct = default);
    /// <summary>
    /// 原子地「占用一次下载配额」：计数自增并判断是否仍在上限内。
    /// 返回 false 表示已达 MaxDownloads（或链接不存在），调用方应拒绝本次下载。
    /// 必须在一条 SQL 里完成读-改-写，否则并发下载会突破上限。
    /// </summary>
    Task<bool> TryConsumeDownloadAsync(string id, CancellationToken ct = default);

    Task CreateDownloadTicketAsync(ShareDownloadTicket ticket, CancellationToken ct = default);
    Task<ShareDownloadTicket?> GetDownloadTicketByHashAsync(string ticketHash, CancellationToken ct = default);
    Task<bool> ConsumeDownloadTicketAsync(string id, CancellationToken ct = default);
    Task DeleteExpiredDownloadTicketsAsync(DateTime cutoff, CancellationToken ct = default);
}
