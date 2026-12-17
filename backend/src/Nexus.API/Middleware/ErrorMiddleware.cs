using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Localization;
using Nexus.Core.DTOs;
using Nexus.Core.Exceptions;
using Nexus.Shared.Constants;
using Nexus.Shared.Resources;

namespace Nexus.API.Middleware;

/// <summary>
/// 全局异常处理中间件
/// 捕获所有未处理的异常，转换为统一的 API 响应格式
/// </summary>
/// <remarks>
/// 创建异常处理中间件实例
/// </remarks>
/// <param name="next">下一个中间件</param>
/// <param name="logger">日志记录器</param>
/// <param name="environment">环境信息</param>
/// <param name="localizer">错误消息本地化服务</param>
public class ErrorMiddleware(
    RequestDelegate next,
    ILogger<ErrorMiddleware> logger,
    IHostEnvironment environment,
    IStringLocalizer<ErrorMessages> localizer)
{
    private readonly RequestDelegate _next = next;
    private readonly ILogger<ErrorMiddleware> _logger = logger;
    private readonly IHostEnvironment _environment = environment;
    private readonly IStringLocalizer<ErrorMessages> _localizer = localizer;

    // JSON 序列化选项
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };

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
        // 确保当前线程的文化信息与请求的 Accept-Language 一致。
        // 虽然 RequestLocalizationMiddleware 已在管道中设置了 CultureInfo，
        // 但在某些异步场景下（如 TestServer），文化信息可能未正确传播到异常处理上下文。
        // 因此这里从 HttpContext.Features 中显式恢复文化设置。
        var requestCultureFeature = context.Features.Get<Microsoft.AspNetCore.Localization.IRequestCultureFeature>();
        if (requestCultureFeature != null)
        {
            System.Globalization.CultureInfo.CurrentCulture = requestCultureFeature.RequestCulture.Culture;
            System.Globalization.CultureInfo.CurrentUICulture = requestCultureFeature.RequestCulture.UICulture;
        }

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
    /// 使用 IStringLocalizer 获取本地化错误消息，
    /// 如果找不到对应翻译则回退到原始消息
    /// </summary>
    private (int StatusCode, string ErrorCode, string Message, object? Details) MapException(Exception exception)
    {
        // Nexus 自定义异常 - 使用异常中的错误码查找本地化消息
        if (exception is NexusException nexusEx)
        {
            var localizedMessage = GetLocalizedMessage(nexusEx.ErrorCode, nexusEx.Message);
            return (nexusEx.StatusCode, nexusEx.ErrorCode, localizedMessage, nexusEx.Details);
        }

        // .NET 内置异常映射
        return exception switch
        {
            UnauthorizedAccessException => (
                (int)HttpStatusCode.Forbidden,
                ErrorCodes.PermissionDenied,
                GetLocalizedMessage(ErrorCodes.PermissionDenied, "权限不足"),
                null
            ),

            FileNotFoundException => (
                (int)HttpStatusCode.NotFound,
                ErrorCodes.FileNotFound,
                GetLocalizedMessage(ErrorCodes.FileNotFound, "文件不存在"),
                null
            ),

            DirectoryNotFoundException => (
                (int)HttpStatusCode.NotFound,
                ErrorCodes.FileNotFound,
                GetLocalizedMessage(ErrorCodes.FileNotFound, "目录不存在"),
                null
            ),

            // 缺少必填查询/路由参数或请求体 JSON 格式错误时，Minimal API 绑定层抛
            // BadHttpRequestException；此前落入兜底 500，现按客户端参数错误返回 400。
            Microsoft.AspNetCore.Http.BadHttpRequestException => (
                (int)HttpStatusCode.BadRequest,
                ErrorCodes.InvalidArgument,
                GetLocalizedMessage(ErrorCodes.InvalidArgument, "请求参数无效"),
                null
            ),

            ArgumentNullException argNullEx => (
                (int)HttpStatusCode.BadRequest,
                "ARGUMENT_NULL",
                GetLocalizedMessage("ARGUMENT_NULL", $"参数不能为空: {argNullEx.ParamName}"),
                null
            ),

            ArgumentException argEx => (
                (int)HttpStatusCode.BadRequest,
                "INVALID_ARGUMENT",
                GetLocalizedMessage("INVALID_ARGUMENT", argEx.Message),
                null
            ),

            InvalidOperationException invalidOpEx => (
                (int)HttpStatusCode.BadRequest,
                "INVALID_OPERATION",
                GetLocalizedMessage("INVALID_OPERATION", invalidOpEx.Message),
                null
            ),

            NotImplementedException => (
                (int)HttpStatusCode.NotImplemented,
                "NOT_IMPLEMENTED",
                GetLocalizedMessage("NOT_IMPLEMENTED", "功能尚未实现"),
                null
            ),

            TimeoutException => (
                (int)HttpStatusCode.RequestTimeout,
                "REQUEST_TIMEOUT",
                GetLocalizedMessage("REQUEST_TIMEOUT", "请求超时"),
                null
            ),

            OperationCanceledException => (
                499, // Client Closed Request
                "REQUEST_CANCELLED",
                GetLocalizedMessage("REQUEST_CANCELLED", "请求已取消"),
                null
            ),

            // 数据库相关异常（PalORM 数据库操作异常，含唯一约束冲突）
            _ when exception.GetType().FullName?.StartsWith("PalORM.") == true => (
                (int)HttpStatusCode.Conflict,
                "DATABASE_ERROR",
                GetLocalizedMessage("DATABASE_ERROR", "数据库操作失败"),
                null
            ),

            // 默认：服务器内部错误
            _ => (
                (int)HttpStatusCode.InternalServerError,
                ErrorCodes.InternalError,
                GetLocalizedMessage(ErrorCodes.InternalError, "服务器内部错误"),
                null
            )
        };
    }

    /// <summary>
    /// 获取本地化错误消息。
    /// 根据当前请求的 Accept-Language 头部（由 UseRequestLocalization 中间件设置的 CultureInfo.CurrentUICulture）
    /// 从 .resx 资源文件中查找对应语言的翻译。
    /// 如果找不到翻译（localizer 返回的值与键名相同），则回退到提供的默认消息。
    /// </summary>
    /// <param name="errorCode">错误码（对应 .resx 资源文件中的键名）</param>
    /// <param name="fallbackMessage">回退消息（当找不到翻译时使用）</param>
    /// <returns>本地化后的错误消息</returns>
    private string GetLocalizedMessage(string errorCode, string fallbackMessage)
    {
        var localizedString = _localizer[errorCode];

        // ResourceNotFound 为 true 表示在资源文件中未找到对应的翻译
        // 此时回退到原始的默认消息
        if (localizedString.ResourceNotFound)
        {
            return fallbackMessage;
        }

        return localizedString.Value;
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
            exception.StackTrace,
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
