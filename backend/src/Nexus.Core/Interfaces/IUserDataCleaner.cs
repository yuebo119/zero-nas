namespace Nexus.Core.Interfaces;

/// <summary>
/// 用户数据清理器（删用户时级联清除该用户全部数据）
/// </summary>
public interface IUserDataCleaner
{
    /// <summary>
    /// 删除用户的全部数据：DB 行（单事务）+ 物理文件（事务后 best-effort）。
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>成功删除的物理文件数</returns>
    Task<int> DeleteAllUserDataAsync(string userId, CancellationToken ct = default);
}
