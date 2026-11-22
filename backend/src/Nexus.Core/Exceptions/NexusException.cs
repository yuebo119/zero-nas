namespace Nexus.Core.Exceptions;

/// <summary>
/// Nexus 系统基础异常类
/// 所有业务异常都应继承此类
/// </summary>
/// <remarks>
/// 创建 Nexus 异常
/// </remarks>
/// <param name="errorCode">错误码</param>
/// <param name="message">错误消息</param>
/// <param name="statusCode">HTTP 状态码</param>
/// <param name="details">错误详情</param>
/// <param name="innerException">内部异常</param>
public class NexusException(
    string errorCode,
    string message,
    int statusCode = 500,
    object? details = null,
    Exception? innerException = null) : Exception(message, innerException)
{
    /// <summary>
    /// 错误码
    /// </summary>
    public string ErrorCode { get; } = errorCode;

    /// <summary>
    /// HTTP 状态码
    /// </summary>
    public int StatusCode { get; } = statusCode;

    /// <summary>
    /// 错误详情
    /// </summary>
    public object? Details { get; } = details;
}
