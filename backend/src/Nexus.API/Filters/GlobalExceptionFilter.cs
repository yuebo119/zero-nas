using Nexus.Core.DTOs;
using Nexus.Shared.Constants;

namespace Nexus.API.Filters;

/// <summary>
/// 全局端点异常过滤器
/// 统一捕获 Endpoint handler 中的异常，转换为标准 IResult 响应
/// 消除各 Endpoints 文件中重复的 try/catch 样板代码
/// </summary>
public class GlobalExceptionFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        try
        {
            return await next(context);
        }
        catch (KeyNotFoundException ex)
        {
            return Results.NotFound(ApiResponse<object>.Fail(ErrorCodes.NotFound, ex.Message));
        }
        catch (InvalidOperationException ex) when (
            ex.Message.Contains("已存在", StringComparison.Ordinal) ||
            ex.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Conflict(ApiResponse<object>.Fail(ErrorCodes.Conflict, ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail(ErrorCodes.InvalidOperation, ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(ApiResponse<object>.Fail(ErrorCodes.InvalidArgument, ex.Message));
        }
        catch (OperationCanceledException)
        {
            return Results.StatusCode(StatusCodes.Status499ClientClosedRequest);
        }
        // 其余异常交由 ErrorMiddleware 处理
    }
}
