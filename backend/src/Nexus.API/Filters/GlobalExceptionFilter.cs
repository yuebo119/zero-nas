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
            return Results.NotFound(new { error = "NOT_FOUND", message = ex.Message });
        }
        catch (InvalidOperationException ex) when (
            ex.Message.Contains("已存在", StringComparison.Ordinal) ||
            ex.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Conflict(new { error = "CONFLICT", message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { error = "INVALID_OPERATION", message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = "INVALID_ARGUMENT", message = ex.Message });
        }
        catch (OperationCanceledException)
        {
            return Results.StatusCode(StatusCodes.Status499ClientClosedRequest);
        }
        // 其余异常交由 ErrorMiddleware 处理
    }
}
