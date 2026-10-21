using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;
namespace Nexus.Infrastructure.Data;

/// <summary>
/// 用户数据清理器。
/// 删用户时必须把该用户的全部数据一次性清干净——SQLite 只有 UserPreferences 声明了
/// 外键，其余关系全靠应用层。历史上删用户只删 Users 一行，FileItems/UserQuotas/
/// RefreshTokens/ShareLinks 等十几类子表全部留孤儿，且已删用户的分享链接仍可下载
/// （公开 token 不校验用户存在性，属数据泄漏）。
/// 清理在单事务内完成：要么全清要么全不清，不留半途状态。
/// </summary>
public class UserDataCleaner(
    DataSessionPool<SqliteProvider> pool,
    IStorageProvider storageProvider,
    ILogger<UserDataCleaner> logger) : IUserDataCleaner
{
    /// <summary>
    /// 删除用户的全部数据：DB 行（单事务）+ 物理文件（事务后 best-effort）。
    /// 返回被删除的物理路径数，供调用方记账。
    /// 刻意保留：AuditLogs（审计留痕设计，按保留策略清理）、SystemSettings（系统级）、
    /// ComposeProjects（无用户列，系统级）、BackupPlans（系统级调度，CreatedBy 作留痕）。
    /// </summary>
    public async Task<int> DeleteAllUserDataAsync(string userId, CancellationToken ct = default)
    {
        // 1. 事务外只读收集物理路径（删行后就拿不到了）
        var physicalPaths = await CollectPhysicalPathsAsync(userId, ct);

        // 2. 单事务清完全部 DB 数据（WithTransaction 自动 commit/rollback）
        await using var session = await pool.RentAsync(ct);
        await session.WithTransaction(async _ =>
        {
            // AI 数据（按用户的文件与人物两条线）
            await Exec(session, "DELETE FROM ImageEmbeddings WHERE FileId IN (SELECT Id FROM FileItems WHERE OwnerId = {0})", userId);
            await Exec(session, "DELETE FROM Faces WHERE PhotoId IN (SELECT Id FROM FileItems WHERE OwnerId = {0})", userId);
            await Exec(session, "DELETE FROM Faces WHERE PersonId IN (SELECT Id FROM Persons WHERE OwnerId = {0})", userId);
            await Exec(session, "DELETE FROM Persons WHERE OwnerId = {0}", userId);

            // 相册（AlbumPhotos 双边：用户的相册 + 用户文件被引用的关联）
            await Exec(session, "DELETE FROM AlbumPhotos WHERE AlbumId IN (SELECT Id FROM Albums WHERE OwnerId = {0})", userId);
            await Exec(session, "DELETE FROM AlbumPhotos WHERE PhotoId IN (SELECT Id FROM FileItems WHERE OwnerId = {0})", userId);
            await Exec(session, "DELETE FROM Albums WHERE OwnerId = {0}", userId);

            // 分享（ShareLinkFiles 死表现在顺带清理；ShareLinks 按创建者与文件两条线，
            // 修掉"删用户后分享链接仍可下载"的泄漏）
            await Exec(session, "DELETE FROM ShareLinkFiles WHERE ShareLinkId IN (SELECT Id FROM ShareLinks WHERE CreatedBy = {0})", userId);
            await Exec(session, "DELETE FROM ShareLinkFiles WHERE FileId IN (SELECT Id FROM FileItems WHERE OwnerId = {0})", userId);
            await Exec(session, "DELETE FROM ShareLinks WHERE CreatedBy = {0}", userId);
            await Exec(session, "DELETE FROM ShareLinks WHERE FileId IN (SELECT Id FROM FileItems WHERE OwnerId = {0})", userId);

            // 媒体元数据与文件本体（FileItems 全删，自引用 ParentId 无需先解除）
            await Exec(session, "DELETE FROM MediaMetadata WHERE FileId IN (SELECT Id FROM FileItems WHERE OwnerId = {0})", userId);
            await Exec(session, "DELETE FROM FileItems WHERE OwnerId = {0}", userId);

            // 权限、配额、偏好、历史、令牌、凭据、通知、目录、下载
            await Exec(session, "DELETE FROM FolderPermissions WHERE UserId = {0}", userId);
            await Exec(session, "DELETE FROM UserQuotas WHERE UserId = {0}", userId);
            await Exec(session, "DELETE FROM UserPreferences WHERE UserId = {0}", userId);
            await Exec(session, "DELETE FROM SearchHistories WHERE UserId = {0}", userId);
            await Exec(session, "DELETE FROM StorageUsageHistories WHERE UserId = {0}", userId);
            await Exec(session, "DELETE FROM RefreshTokens WHERE UserId = {0}", userId);
            await Exec(session, "DELETE FROM WebAuthnCredentials WHERE UserId = {0}", userId);
            await Exec(session, "DELETE FROM Notifications WHERE UserId = {0}", userId);
            await Exec(session, "DELETE FROM MediaDirectories WHERE OwnerId = {0}", userId);
            await Exec(session, "DELETE FROM DownloadTasks WHERE OwnerId = {0}", userId);
            // 2FA 凭据与会话：前者含 TOTP 密钥与未用备份码，后者是登录态，
            // 都属于用户私有敏感数据，删用户必须一并清除
            await Exec(session, "DELETE FROM TwoFactorCredentials WHERE UserId = {0}", userId);
            await Exec(session, "DELETE FROM ActiveSessions WHERE UserId = {0}", userId);
        }, null, ct);

        // 3. 事务提交后再删物理文件（先 DB 后磁盘：DB 失败则不碰磁盘；
        //    磁盘失败只留垃圾文件，不影响数据一致性）
        var deleted = 0;
        foreach (var path in physicalPaths)
        {
            try
            {
                await storageProvider.DeleteAsync(path);
                deleted++;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "删除用户物理文件失败（DB 记录已清除）: Path={Path}", path);
            }
        }

        logger.LogInformation(
            "用户数据清理完成: UserId={UserId}, 物理文件={Deleted}/{Total}",
            userId, deleted, physicalPaths.Count);
        return deleted;
    }

    /// <summary>
    /// 收集用户全部文件与文件夹的物理路径，按路径长度降序（先叶子后根，
    /// 避免父目录先删导致子路径消失）。
    /// </summary>
    private async Task<List<string>> CollectPhysicalPathsAsync(string userId, CancellationToken ct)
    {
        await using var session = await pool.RentAsync(ct);
        var rows = await session.QueryAsync<PhysicalPathProjection>(
            FormattableStringFactory.Create(
                "SELECT PhysicalPath AS Path FROM FileItems WHERE OwnerId = {0} " +
                "AND PhysicalPath IS NOT NULL AND PhysicalPath != '' " +
                "ORDER BY LENGTH(PhysicalPath) DESC", userId));
        return [.. rows.Select(r => r.Path)];
    }

    private static async Task Exec(DataSession<SqliteProvider> session, string sql, string userId)
    {
        await session.ExecuteAsync(FormattableStringFactory.Create(sql, userId));
    }
}

/// <summary>
/// 物理路径投影
/// </summary>
[Projection]
public partial class PhysicalPathProjection
{
    public string Path { get; set; } = "";
}
