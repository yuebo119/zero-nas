namespace Nexus.Core.Interfaces;

/// <summary>
/// 存储布局迁移：把历史遗留的全局根物理路径迁移到 users/{ownerId} 子树。
/// 幂等：已有标记文件时直接跳过；单条失败只记录，不阻断启动。
/// </summary>
public interface IStorageLayoutMigrator
{
    Task<int> MigrateAsync(CancellationToken ct = default);
}
