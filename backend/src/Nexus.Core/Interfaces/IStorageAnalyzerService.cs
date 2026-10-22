using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 存储分析服务接口
/// 提供磁盘健康检测、大文件扫描、重复文件检测、临时文件识别和清理功能
/// </summary>
public interface IStorageAnalyzerService
{
    /// <summary>
    /// 获取存储状态
    /// 包含磁盘健康状态、容量、温度、读写速度等信息
    /// </summary>
    /// <returns>存储状态响应</returns>
    Task<StorageStatusResponse> GetStorageStatusAsync();

    /// <summary>
    /// 获取大文件列表
    /// </summary>
    /// <param name="minSize">最小文件大小（字节），默认 100MB</param>
    /// <param name="limit">返回数量限制，默认 50</param>
    /// <param name="userId">用户 ID（可选，管理员可查看所有用户）</param>
    /// <returns>大文件列表响应</returns>
    Task<LargeFilesResponse> GetLargeFilesAsync(long minSize = 100 * 1024 * 1024, int limit = 50, string? userId = null, CancellationToken ct = default);

    /// <summary>
    /// 检测重复文件
    /// 基于文件哈希值检测重复文件
    /// </summary>
    /// <param name="userId">用户 ID（可选，管理员可查看所有用户）</param>
    /// <returns>重复文件检测响应</returns>
    Task<DuplicatesResponse> GetDuplicateFilesAsync(string? userId = null, CancellationToken ct = default);

    /// <summary>
    /// 获取临时文件列表
    /// 识别临时文件、缓存文件、日志文件等
    /// </summary>
    /// <param name="userId">用户 ID；null 表示管理员查看全局（含系统临时目录）</param>
    Task<TempFilesResponse> GetTempFilesAsync(string? userId = null, CancellationToken ct = default);

    /// <summary>
    /// 执行清理操作
    /// </summary>
    /// <param name="request">清理请求</param>
    /// <param name="userId">执行清理的用户 ID</param>
    /// <returns>清理结果响应</returns>
    Task<CleanupResponse> CleanupAsync(CleanupRequest request, string userId, CancellationToken ct = default);

    /// <summary>
    /// 计算文件哈希值
    /// </summary>
    /// <param name="filePath">文件物理路径</param>
    /// <returns>SHA256 哈希值</returns>
    Task<string> ComputeFileHashAsync(string filePath, CancellationToken ct = default);

    /// <summary>
    /// 存储冷热分布报告（按最后访问时间，未访问退化为创建时间）
    /// </summary>
    Task<StorageTemperatureResponse> GetTemperatureReportAsync(string? userId, CancellationToken ct = default);
}
