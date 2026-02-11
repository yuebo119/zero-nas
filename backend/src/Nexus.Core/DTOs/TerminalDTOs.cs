// Nexus.Core/DTOs/TerminalDTOs.cs
// 容器终端相关数据传输对象

namespace Nexus.Core.DTOs;

/// <summary>
/// 创建终端会话请求
/// </summary>
public record CreateTerminalSessionRequest(
    string ContainerId,
    string? Shell = null,
    int Cols = 120,
    int Rows = 30,
    string? UserId = null,
    string? UserName = null,
    string? ConnectionId = null
);

/// <summary>
/// 终端会话信息
/// </summary>
public record TerminalSessionDto(
    string SessionId,
    string ContainerId,
    string ContainerName,
    string Shell,
    string Status,
    DateTime CreatedAt,
    string UserId,
    string UserName
);
