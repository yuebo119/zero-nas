using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Nexus.Core.DTOs;
using Nexus.Core.Exceptions;
using Nexus.Shared.Constants;

namespace Nexus.API.Middleware;

/// <summary>
/// 全局异常处理中间件
/// 捕获所有未处理的异常，转换为统一的 API 响应格式
/// </summary>
public class ErrorMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ErrorMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    // JSON 序列化选项
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };

    /// <summary>
    /// 创建异常处理中间件实例
    /// </summary>
    /// <param name="next">下一个中间件</param>
    /// <param name="logger">日志记录器</param>
    /// <param name="environment">环境信息</param>
    public ErrorMiddleware(
        RequestDelegate next,
        ILogger<ErrorMiddleware> logger,
        IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    /// <summary>
    /// 中间件执行方法
    /// </summary>
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    /// <summary>
    /// 处理异常并返回统一格式的错误响应
    /// </summary>
    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        // 获取请求信息用于日志
        var requestPath = context.Request.Path;
        var requestMethod = context.Request.Method;
        var traceId = context.TraceIdentifier;

        // 根据异常类型获取错误信息
        var (statusCode, errorCode, message, details) = MapException(exception);

        // 记录日志
        LogException(exception, statusCode, errorCode, requestMethod, requestPath, traceId);

        // 设置响应
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";

        // 构建错误详情（开发环境包含堆栈信息）
        var errorDetails = BuildErrorDetails(exception, details);

        // 创建统一响应
        var response = ApiResponse<object>.Fail(errorCode, message, errorDetails);

        // 写入响应
        var json = JsonSerializer.Serialize(response, JsonOptions);
        await context.Response.WriteAsync(json);
    }

    /// <summary>
    /// 将异常映射为错误码和 HTTP 状态码
    /// </summary>
    private static (int StatusCode, string ErrorCode, string Message, object? Details) MapException(Exception exception)
    {
        // Nexus 自定义异常 - 直接使用异常中的信息
        if (exception is NexusException nexusEx)
        {
            return (nexusEx.StatusCode, nexusEx.ErrorCode, nexusEx.Message, nexusEx.Details);
        }

        // .NET 内置异常映射
        return exception switch
        {
            UnauthorizedAccessException => (
                (int)HttpStatusCode.Forbidden,
                ErrorCodes.PermissionDenied,
                "权限不足",
                null
            ),

            FileNotFoundException => (
                (int)HttpStatusCode.NotFound,
                ErrorCodes.FileNotFound,
                "文件不存在",
                null
            ),

            DirectoryNotFoundException => (
                (int)HttpStatusCode.NotFound,
                ErrorCodes.FileNotFound,
                "目录不存在",
                null
            ),

            ArgumentNullException argNullEx => (
                (int)HttpStatusCode.BadRequest,
                "ARGUMENT_NULL",
                $"参数不能为空: {argNullEx.ParamName}",
                null
            ),

            ArgumentException argEx => (
                (int)HttpStatusCode.BadRequest,
                "INVALID_ARGUMENT",
                argEx.Message,
                null
            ),

            InvalidOperationException invalidOpEx => (
                (int)HttpStatusCode.BadRequest,
                "INVALID_OPERATION",
                invalidOpEx.Message,
                null
            ),

            NotImplementedException => (
                (int)HttpStatusCode.NotImplemented,
                "NOT_IMPLEMENTED",
                "功能尚未实现",
                null
            ),

            TimeoutException => (
                (int)HttpStatusCode.RequestTimeout,
                "REQUEST_TIMEOUT",
                "请求超时",
                null
            ),

            OperationCanceledException => (
                499, // Client Closed Request
                "REQUEST_CANCELLED",
                "请求已取消",
                null
            ),

            // 数据库相关异常
            Microsoft.EntityFrameworkCore.DbUpdateException => (
                (int)HttpStatusCode.Conflict,
                "DATABASE_ERROR",
                "数据库操作失败",
                null
            ),

            // 默认：服务器内部错误
            _ => (
                (int)HttpStatusCode.InternalServerError,
                ErrorCodes.InternalError,
                "服务器内部错误",
                null
            )
        };
    }

    /// <summary>
    /// 构建错误详情
    /// </summary>
    private object? BuildErrorDetails(Exception exception, object? originalDetails)
    {
        // 生产环境不暴露详细错误信息
        if (!_environment.IsDevelopment())
        {
            return originalDetails;
        }

        // 开发环境返回详细信息
        return new
        {
            Original = originalDetails,
            ExceptionType = exception.GetType().Name,
            StackTrace = exception.StackTrace,
            InnerException = exception.InnerException?.Message
        };
    }

    /// <summary>
    /// 记录异常日志
    /// </summary>
    private void LogException(
        Exception exception,
        int statusCode,
        string errorCode,
        string method,
        string path,
        string traceId)
    {
        // 根据状态码决定日志级别
        if (statusCode >= 500)
        {
            _logger.LogError(
                exception,
                "服务器错误 [{ErrorCode}] {Method} {Path} - TraceId: {TraceId}",
                errorCode, method, path, traceId);
        }
        else if (statusCode >= 400)
        {
            _logger.LogWarning(
                "客户端错误 [{ErrorCode}] {Method} {Path} - {Message} - TraceId: {TraceId}",
                errorCode, method, path, exception.Message, traceId);
        }
        else
        {
            _logger.LogInformation(
                "请求异常 [{ErrorCode}] {Method} {Path} - {Message}",
                errorCode, method, path, exception.Message);
        }
    }
}

/// <summary>
/// ErrorMiddleware 扩展方法
/// </summary>
public static class ErrorMiddlewareExtensions
{
    /// <summary>
    /// 注册全局异常处理中间件
    /// </summary>
    /// <param name="app">应用程序构建器</param>
    /// <returns>应用程序构建器</returns>
    public static IApplicationBuilder UseErrorHandling(this IApplicationBuilder app)
    {
        return app.UseMiddleware<ErrorMiddleware>();
    }
}
