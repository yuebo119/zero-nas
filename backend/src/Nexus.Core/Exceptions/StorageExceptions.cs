using Nexus.Shared.Constants;

namespace Nexus.Core.Exceptions;

/// <summary>
/// 存储相关异常基类
/// </summary>
public class StorageException : NexusException
{
    public StorageException(string errorCode, string message, int statusCode = 500, object? details = null)
        : base(errorCode, message, statusCode, details)
    {
    }
}

/// <summary>
/// 存储配额超限异常
/// </summary>
public class QuotaExceededException : StorageException
{
    public QuotaExceededException(long used, long quota)
        : base(ErrorCodes.StorageQuotaExceeded, 
               "存储空间不足", 
               507,
               new { Used = used, Quota = quota, Available = quota - used })
    {
    }

    public QuotaExceededException(string message = "存储空间不足")
        : base(ErrorCodes.StorageQuotaExceeded, message, 507)
    {
    }
}
