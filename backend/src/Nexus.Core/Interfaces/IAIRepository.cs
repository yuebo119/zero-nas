using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// AI 数据仓储接口
/// 封装 Faces、Persons、ImageEmbeddings 的数据访问
/// </summary>
public interface IAIRepository
{
    // ============ 文件/照片查询 ============

    /// <summary>
    /// 获取文件及其媒体元数据（用于 AI 处理）
    /// </summary>
    Task<FileItem?> GetFileWithMetadataAsync(string fileId, CancellationToken ct = default);
    /// <summary>
    /// 根据文件ID和所有者获取未删除文件
    /// </summary>
    Task<FileItem?> GetFileByIdAndOwnerAsync(string fileId, string userId, CancellationToken ct = default);
    /// <summary>
    /// 根据文件ID和所有者获取未删除文件（含媒体元数据）
    /// </summary>
    Task<FileItem?> GetFileWithMetadataByIdAndOwnerAsync(string fileId, string userId, CancellationToken ct = default);
    /// <summary>
    /// 根据文件ID列表分页获取照片（含媒体元数据）
    /// </summary>
    Task<List<FileItem>> GetPhotosByIdsPagedAsync(List<string> photoIds, int page, int pageSize, CancellationToken ct = default);
    /// <summary>
    /// 根据标签搜索用户照片
    /// </summary>
    Task<List<FileItem>> SearchPhotosByTagAsync(string userId, string query, int limit, CancellationToken ct = default);
    // ============ 人物查询 ============

    /// <summary>
    /// 获取用户的人物列表（分页）
    /// </summary>
    Task<(List<Person> Items, int Total)> GetPersonsByOwnerPagedAsync(string userId, int page, int pageSize);

    /// <summary>
    /// 获取用户的所有人物（含代表性嵌入向量）
    /// </summary>
    Task<List<Person>> GetPersonsByOwnerWithEmbeddingAsync(string ownerId, CancellationToken ct = default);
    /// <summary>
    /// 获取所有有嵌入向量的人物
    /// </summary>
    Task<List<Person>> GetAllPersonsWithEmbeddingAsync(CancellationToken ct = default);
    /// <summary>
    /// 根据 ID 和所有者获取人物
    /// </summary>
    Task<Person?> GetPersonByIdAndOwnerAsync(string personId, string userId, CancellationToken ct = default);
    /// <summary>
    /// 根据 ID 列表和所有者获取多个人物
    /// </summary>
    Task<List<Person>> GetPersonsByIdsAndOwnerAsync(string[] personIds, string userId, CancellationToken ct = default);
    /// <summary>
    /// 添加人物记录
    /// </summary>
    Task AddPersonAsync(Person person, CancellationToken ct = default);
    /// <summary>
    /// 批量删除人物
    /// </summary>
    Task RemovePersonsAsync(IEnumerable<Person> persons, CancellationToken ct = default);
    /// <summary>
    /// 获取用户人物数量
    /// </summary>
    Task<int> GetPersonCountByOwnerAsync(string userId, CancellationToken ct = default);
    // ============ 人脸查询 ============

    /// <summary>
    /// 添加人脸记录
    /// </summary>
    Task AddFaceAsync(Face face, CancellationToken ct = default);

    /// <summary>
    /// 删除某张照片的全部人脸记录（重新分析前清理旧结果，保证幂等）
    /// </summary>
    Task<int> DeleteFacesByPhotoIdAsync(string photoId, CancellationToken ct = default);
    /// <summary>
    /// 获取人物的人脸数量
    /// </summary>
    Task<int> GetFaceCountByPersonIdAsync(string personId, CancellationToken ct = default);
    /// <summary>
    /// 获取人物关联的照片ID列表
    /// </summary>
    Task<List<string>> GetPhotoIdsByPersonIdAsync(string personId, CancellationToken ct = default);
    /// <summary>
    /// 获取指定人物ID列表的所有人脸
    /// </summary>
    Task<List<Face>> GetFacesByPersonIdsAsync(string[] personIds, CancellationToken ct = default);
    /// <summary>
    /// 获取照片的人脸列表
    /// </summary>
    Task<List<Face>> GetFacesByPhotoIdAsync(string photoId, CancellationToken ct = default);
    /// <summary>
    /// 获取用户的人脸总数
    /// </summary>
    Task<int> GetFaceCountByOwnerAsync(string userId, CancellationToken ct = default);
    // ============ 图像嵌入 ============

    /// <summary>
    /// 根据文件 ID 获取图像嵌入
    /// </summary>
    Task<ImageEmbedding?> GetImageEmbeddingByFileIdAsync(string fileId, CancellationToken ct = default);
    /// <summary>
    /// 添加图像嵌入
    /// </summary>
    Task AddImageEmbeddingAsync(ImageEmbedding embedding, CancellationToken ct = default);
    /// <summary>
    /// 更新已存在的图像嵌入（重新处理照片时必须显式落库：PalORM 无变更跟踪）
    /// </summary>
    Task UpdateImageEmbeddingAsync(ImageEmbedding embedding, CancellationToken ct = default);
    /// <summary>
    /// 获取用户名下所有未删除照片的图像嵌入（语义搜索用）
    /// </summary>
    Task<List<ImageEmbedding>> GetImageEmbeddingsByOwnerAsync(string userId, CancellationToken ct = default);
    // ============ AI 状态查询 ============

    /// <summary>
    /// 获取用户照片总数
    /// </summary>
    Task<int> GetPhotoCountByOwnerAsync(string userId, CancellationToken ct = default);
    /// <summary>
    /// 获取用户已处理照片数
    /// </summary>
    Task<int> GetProcessedPhotoCountByOwnerAsync(string userId, CancellationToken ct = default);
    // ============ 批量处理/后台任务 ============

    /// <summary>
    /// 获取未处理的照片（用于批量处理任务）
    /// </summary>
    Task<List<FileItem>> GetPendingPhotosAsync(int batchSize, CancellationToken ct = default);
    /// <summary>
    /// 获取用户所有带嵌入向量的人脸（用于重新聚类）
    /// </summary>
    Task<List<Face>> GetFacesByOwnerWithEmbeddingAsync(string userId, CancellationToken ct = default);
    /// <summary>
    /// 根据 ID 获取人物（无所有者过滤）
    /// </summary>
    Task<Person?> GetPersonByIdAsync(string personId, CancellationToken ct = default);
    /// <summary>
    /// 获取没有关联人脸的孤立人物
    /// </summary>
    Task<List<Person>> GetOrphanedPersonsAsync(CancellationToken ct = default);
    // ============ 重置操作 ============

    /// <summary>
    /// 重置用户的所有 AI 处理状态
    /// </summary>
    Task<int> ResetAIStatusForUserAsync(string userId, CancellationToken ct = default);
    /// <summary>
    /// 更新人物（PalORM 无变更跟踪，修改属性后必须显式调用）
    /// </summary>
    Task UpdatePersonAsync(Person person, CancellationToken ct = default);

    /// <summary>
    /// 批量更新人脸（聚类回写 PersonId 用）
    /// </summary>
    Task UpdateFacesAsync(IEnumerable<Face> faces, CancellationToken ct = default);

    /// <summary>
    /// 更新媒体元数据（PalORM 每次操作自动提交，改实体属性后必须显式调用才会落库）
    /// </summary>
    Task UpdateMediaMetadataAsync(MediaMetadata metadata, CancellationToken ct = default);
}
