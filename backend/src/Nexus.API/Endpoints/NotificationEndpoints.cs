using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.API.Endpoints;

/// <summary>
/// 站内通知 API 端点（持久化通知，含广播通知）
/// </summary>
public static class NotificationEndpoints
{
    /// <summary>
    /// 注册站内通知相关的 API 端点
    /// </summary>
    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/notifications")
            .WithTags("站内通知")
            .WithDescription("站内通知管理接口（列表、未读数量、已读、删除）")
            .RequireAuthorization();

        group.MapGet("/", GetNotificationsAsync)
            .WithName("GetNotifications")
            .WithSummary("获取通知列表")
            .WithDescription("分页获取当前用户的通知（含广播），支持仅看未读")
            .Produces<ApiResponse<PagedResult<NotificationDto>>>(StatusCodes.Status200OK);

        group.MapGet("/unread-count", GetUnreadCountAsync)
            .WithName("GetUnreadNotificationCount")
            .WithSummary("获取未读数量")
            .Produces<ApiResponse<UnreadCountDto>>(StatusCodes.Status200OK);

        group.MapPost("/{id}/read", MarkReadAsync)
            .WithName("MarkNotificationRead")
            .WithSummary("标记单条已读")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK);

        group.MapPost("/read-all", MarkAllReadAsync)
            .WithName("MarkAllNotificationsRead")
            .WithSummary("全部标记已读")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK);

        group.MapDelete("/{id}", DeleteNotificationAsync)
            .WithName("DeleteNotification")
            .WithSummary("删除通知")
            .Produces<ApiResponse<object>>(StatusCodes.Status200OK);

        return app;
    }

    private static async Task<IResult> GetNotificationsAsync(
        HttpContext context,
        INotificationRepository repository,
        [FromQuery] bool? unreadOnly,
        [FromQuery] int? page,
        [FromQuery] int? pageSize)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var effectiveUnreadOnly = unreadOnly ?? false;
        var effectivePage = page is null or < 1 ? 1 : page.Value;
        var effectivePageSize = pageSize is null or < 1 or > 100 ? 20 : pageSize.Value;

        var (items, total) = await repository.GetByUserPagedAsync(
            userId, effectiveUnreadOnly, effectivePage, effectivePageSize);

        var result = new PagedResult<NotificationDto>(
            items.Select(n => new NotificationDto
            {
                Id = n.Id,
                UserId = n.UserId,
                Title = n.Title,
                Message = n.Message,
                Level = n.Level,
                Category = n.Category,
                IsRead = n.IsRead,
                CreatedAt = n.CreatedAt
            }).ToList(),
            new PaginationDto(effectivePage, effectivePageSize, total,
                (int)Math.Ceiling(total / (double)effectivePageSize)));

        return Results.Ok(ApiResponse<PagedResult<NotificationDto>>.Ok(result));
    }

    private static async Task<IResult> GetUnreadCountAsync(
        HttpContext context,
        INotificationRepository repository)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var count = await repository.GetUnreadCountAsync(userId);
        return Results.Ok(ApiResponse<UnreadCountDto>.Ok(new UnreadCountDto(count)));
    }

    private static async Task<IResult> MarkReadAsync(
        string id,
        HttpContext context,
        INotificationRepository repository)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        await repository.MarkReadAsync(id, userId);
        return Results.Ok(ApiResponse<object>.Ok(null, "已标记为已读"));
    }

    private static async Task<IResult> MarkAllReadAsync(
        HttpContext context,
        INotificationRepository repository)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        var count = await repository.MarkAllReadAsync(userId);
        return Results.Ok(ApiResponse<object>.Ok(new { MarkedCount = count }, "已全部标记为已读"));
    }

    private static async Task<IResult> DeleteNotificationAsync(
        string id,
        HttpContext context,
        INotificationRepository repository)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Results.Unauthorized();
        }

        await repository.DeleteAsync(id, userId);
        return Results.Ok(ApiResponse<object>.Ok(null, "通知已删除"));
    }
}
