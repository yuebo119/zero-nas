namespace Nexus.Core.Exceptions;

/// <summary>
/// Nexus 系统基础异常类
/// 所有业务异常都应继承此类
/// </summary>
public class NexusException : Exception
{
    /// <summary>
    /// 错误码
    /// </summary>
    public string ErrorCode { get; }

    /// <summary>
    /// HTTP 状态码
    /// </summary>
    public int StatusCode { get; }

    /// <summary>
    /// 错误详情
    /// </summary>
    public object? Details { get; }

    /// <summary>
    /// 创建 Nexus 异常
    /// </summary>
    /// <param name="errorCode">错误码</param>
    /// <param name="message">错误消息</param>
    /// <param name="statusCode">HTTP 状态码</param>
    /// <param name="details">错误详情</param>
    /// <param name="innerException">内部异常</param>
    public NexusException(
        string errorCode,
        string message,
        int statusCode = 500,
        object? details = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        ErrorCode = errorCode;
        StatusCode = statusCode;
        Details = details;
    }
}
