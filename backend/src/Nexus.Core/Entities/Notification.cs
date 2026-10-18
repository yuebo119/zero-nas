using PalORM;

namespace Nexus.Core.Entities;

/// <summary>
/// 通知实体（站内通知，持久化）
/// UserId 为 null 表示广播通知（所有用户可见）
/// </summary>
[Table("Notifications")]
[Index("IX_Notifications_UserId_IsRead", nameof(UserId), nameof(IsRead))]
[Index("IX_Notifications_CreatedAt", nameof(CreatedAt))]
public partial class Notification
{
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>接收用户 ID（null 为广播）</summary>
    public string? UserId { get; set; }

    /// <summary>标题</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>内容</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>级别：Info/Success/Warning/Error</summary>
    public string Level { get; set; } = "Info";

    /// <summary>分类：System/Backup/AI/Security/File 等</summary>
    public string Category { get; set; } = "System";

    /// <summary>是否已读</summary>
    public bool IsRead { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
}

/// <summary>
/// 通知级别常量
/// </summary>
public static class NotificationLevels
{
    public const string Info = "Info";
    public const string Success = "Success";
    public const string Warning = "Warning";
    public const string Error = "Error";
}
