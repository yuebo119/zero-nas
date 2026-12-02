namespace Nexus.Core.Interfaces;

/// <summary>
/// 回收站接口
/// 封装操作系统回收站功能
/// </summary>
public interface IRecycleBin
{
    /// <summary>
    /// 将文件移动到回收站
    /// </summary>
    /// <param name="physicalPath">文件的物理路径</param>
    Task MoveToRecycleBinAsync(string physicalPath);

    /// <summary>
    /// 从回收站恢复文件
    /// </summary>
    /// <param name="originalPath">文件的原始路径</param>
    Task RestoreFromRecycleBinAsync(string originalPath);

    /// <summary>
    /// 获取回收站中的文件列表
    /// </summary>
    Task<IEnumerable<RecycleBinItem>> GetRecycleBinItemsAsync();

    /// <summary>
    /// 清空回收站
    /// </summary>
    Task EmptyRecycleBinAsync();

    /// <summary>
    /// 永久删除回收站中的指定文件
    /// </summary>
    /// <param name="itemId">回收站项目 ID</param>
    Task DeletePermanentlyAsync(string itemId);

    /// <summary>
    /// 按原始路径查找并永久删除回收站项目。
    /// </summary>
    Task DeletePermanentlyByOriginalPathAsync(string originalPath);
}

/// <summary>
/// 回收站项目
/// </summary>
public record RecycleBinItem(
    string Id,
    string OriginalPath,
    string Name,
    long Size,
    DateTime DeletedAt,
    bool IsDirectory
);
