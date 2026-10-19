namespace Nexus.Core.DTOs;

/// <summary>
/// 分页结果
/// </summary>
public record PagedResult<T>(
    IEnumerable<T> Items,
    PaginationDto Pagination
);

/// <summary>
/// 分页信息
/// </summary>
public record PaginationDto(
    int Page,
    int PageSize,
    int Total,
    int TotalPages
)
{
    /// <summary>
    /// 创建分页信息
    /// </summary>
    public static PaginationDto Create(int page, int pageSize, int total)
    {
        var totalPages = (int)Math.Ceiling((double)total / pageSize);
        return new PaginationDto(page, pageSize, total, totalPages);
    }
}

/// <summary>
/// API 统一响应格式
/// </summary>
public class ApiResponse<T>
{
    /// <summary>
    /// 是否成功
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// 响应数据
    /// </summary>
    public T? Data { get; set; }

    /// <summary>
    /// 消息
    /// </summary>
    public string? Message { get; set; }

    /// <summary>
    /// 错误信息
    /// </summary>
    public ApiError? Error { get; set; }

    /// <summary>
    /// 时间戳
    /// </summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// 创建成功响应
    /// data 允许为 null：删除、启停等只回消息不带数据的响应用 object 占位
    /// </summary>
    public static ApiResponse<T> Ok(T? data, string? message = null) => new()
    {
        Success = true,
        Data = data,
        Message = message
    };

    /// <summary>
    /// 创建失败响应
    /// </summary>
    public static ApiResponse<T> Fail(string code, string message, object? details = null) => new()
    {
        Success = false,
        Error = new ApiError(code, message, details)
    };
}

/// <summary>
/// API 错误信息
/// </summary>
public record ApiError(
    string Code,
    string Message,
    object? Details = null
);
