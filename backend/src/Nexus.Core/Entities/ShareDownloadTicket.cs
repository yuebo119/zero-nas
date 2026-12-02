using PalORM;

namespace Nexus.Core.Entities;

/// <summary>
/// 分享下载的一次性票据。用于让浏览器直接导航下载，避免前端把大文件读入内存，
/// 同时不让分享密码进入 URL。
/// </summary>
[Table("ShareDownloadTickets")]
[Index("IX_ShareDownloadTickets_ExpiresAt", nameof(ExpiresAt))]
public partial class ShareDownloadTicket
{
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string TicketHash { get; set; } = string.Empty;
    public string ShareToken { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime? ConsumedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
