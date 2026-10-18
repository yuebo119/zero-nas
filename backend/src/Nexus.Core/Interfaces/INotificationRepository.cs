using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 站内通知仓储接口
/// </summary>
public interface INotificationRepository
{
    Task<Notification> CreateAsync(Notification notification, CancellationToken ct = default);

    /// <summary>
    /// 分页获取用户通知（含广播通知），按创建时间倒序
    /// </summary>
    Task<(List<Notification> Items, int Total)> GetByUserPagedAsync(
        string userId, bool unreadOnly, int page, int pageSize, CancellationToken ct = default);

    Task<int> GetUnreadCountAsync(string userId, CancellationToken ct = default);

    /// <summary>标记单条已读（校验归属：本人的或广播的）</summary>
    Task<int> MarkReadAsync(string id, string userId, CancellationToken ct = default);

    /// <summary>全部标记已读（本人的 + 广播的）</summary>
    Task<int> MarkAllReadAsync(string userId, CancellationToken ct = default);

    Task<int> DeleteAsync(string id, string userId, CancellationToken ct = default);
}
