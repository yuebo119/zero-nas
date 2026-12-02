namespace Nexus.Core.Interfaces;

/// <summary>
/// 存储提供者接口
/// </summary>
public interface IStorageProvider
{
    /// <summary>
    /// 保存文件
    /// </summary>
    Task SaveAsync(string physicalPath, Stream content);

    /// <summary>
    /// 读取文件
    /// </summary>
    Task<Stream> ReadAsync(string physicalPath);

    /// <summary>
    /// 复制文件（支持进度回调）
    /// </summary>
    Task CopyAsync(string source, string dest, IProgress<double>? progress = null);

    /// <summary>
    /// 移动文件
    /// </summary>
    Task MoveAsync(string source, string dest);

    /// <summary>
    /// 删除文件
    /// </summary>
    Task DeleteAsync(string physicalPath);

    /// <summary>
    /// 移动到回收站
    /// </summary>
    Task MoveToRecycleBinAsync(string physicalPath);

    /// <summary>
    /// 从回收站恢复
    /// </summary>
    Task RestoreFromRecycleBinAsync(string originalPath);

    /// <summary>
    /// 按原始路径永久删除回收站中的文件或目录。
    /// </summary>
    Task DeleteFromRecycleBinAsync(string originalPath);

    /// <summary>
    /// 创建符号链接
    /// </summary>
    Task CreateSymbolicLinkAsync(string source, string target, LinkType type);

    /// <summary>
    /// 获取可用空间
    /// </summary>
    long GetAvailableFreeSpace(string path);

    /// <summary>
    /// 获取总空间
    /// </summary>
    long GetTotalSpace(string path);
}

/// <summary>
/// 链接类型枚举
/// </summary>
public enum LinkType
{
    /// <summary>
    /// 软链接
    /// </summary>
    SoftLink,

    /// <summary>
    /// 硬链接
    /// </summary>
    HardLink
}
