using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 分享服务接口
/// </summary>
public interface IShareService
{
    /// <summary>
    /// 创建分享链接
    /// </summary>
    Task<ShareLinkDto> CreateShareLinkAsync(CreateShareRequest request);

    /// <summary>
    /// 创建批量分享链接（多文件打包为 ZIP）
    /// </summary>
    Task<ShareLinkDto> CreateBatchShareLinkAsync(CreateBatchShareRequest request);

    /// <summary>
    /// 通过 Token 获取分享信息。
    /// 密码保护/已过期/次数用尽时只返回最小元数据，不返回文件名、大小和文件清单。
    /// </summary>
    Task<ShareInfoDto> GetShareByTokenAsync(string token, string? password = null);

    /// <summary>
    /// 验证分享密码
    /// </summary>
    Task<bool> ValidateSharePasswordAsync(string token, string password);

    /// <summary>
    /// 通过分享链接下载文件
    /// </summary>
    Task<FileDownloadResult> DownloadByShareAsync(string token, string? password = null, CancellationToken ct = default);

    /// <summary>验证密码后签发两分钟有效的一次性下载票据。</summary>
    Task<string> CreateDownloadTicketAsync(string token, string? password, CancellationToken ct = default);

    /// <summary>使用一次性票据下载，供浏览器直接导航实现流式落盘。</summary>
    Task<FileDownloadResult> DownloadByTicketAsync(string token, string ticket, CancellationToken ct = default);

    /// <summary>
    /// 获取用户的分享列表
    /// </summary>
    Task<PagedResult<ShareLinkDto>> GetUserSharesAsync(int page = 1, int pageSize = 20);

    /// <summary>
    /// 删除分享链接
    /// </summary>
    Task DeleteShareAsync(string shareId);

    /// <summary>
    /// 更新分享链接设置
    /// </summary>
    Task<ShareLinkDto> UpdateShareAsync(string shareId, UpdateShareRequest request);
}
