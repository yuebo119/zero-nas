namespace Nexus.Core.DTOs;

/// <summary>
/// 站内通知 DTO
/// </summary>
public record NotificationDto
{
    public string Id { get; init; } = string.Empty;
    public string? UserId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string Level { get; init; } = "Info";
    public string Category { get; init; } = "System";
    public bool IsRead { get; init; }
    public DateTime CreatedAt { get; init; }
}

/// <summary>
/// 未读数量 DTO
/// </summary>
public record UnreadCountDto(int Count);
