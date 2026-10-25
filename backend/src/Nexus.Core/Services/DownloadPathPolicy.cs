namespace Nexus.Core.Services;

/// <summary>
/// 下载落点命名策略。
///
/// 下载写盘用 FileMode.Create，目标路径只要有内容就会被静默截断，
/// 而 DB 里对应记录的大小/MIME 不会跟着变。判定“被占用”必须同时看两处：
/// 物理文件（可能是上次失败的残留、WebDAV 放入但未同步的内容）
/// 与活跃文件记录（可能是同名上传）。
/// </summary>
public static class DownloadPathPolicy
{
    private const int MaxSuffixAttempts = 100;

    /// <summary>
    /// 返回可安全写入的路径：期望路径空闲时原样返回，否则追加 (1)、(2)…
    /// 极端情况下（连续 100 个占用）回退为带时间戳的名字。
    /// </summary>
    /// <param name="desiredPath">期望的完整保存路径</param>
    /// <param name="isRegisteredAsync">查询该物理路径是否已有活跃记录</param>
    public static async Task<string> ResolveUniquePathAsync(
        string desiredPath,
        Func<string, CancellationToken, Task<bool>> isRegisteredAsync,
        CancellationToken ct = default)
    {
        if (!await IsTakenAsync(desiredPath, isRegisteredAsync, ct))
        {
            return desiredPath;
        }

        var directory = Path.GetDirectoryName(desiredPath) ?? string.Empty;
        var baseName = Path.GetFileNameWithoutExtension(desiredPath);
        var extension = Path.GetExtension(desiredPath);

        for (var counter = 1; counter <= MaxSuffixAttempts; counter++)
        {
            var candidate = Path.Combine(directory, $"{baseName} ({counter}){extension}");
            if (!await IsTakenAsync(candidate, isRegisteredAsync, ct))
            {
                return candidate;
            }
        }

        return Path.Combine(
            directory,
            $"{baseName}_{DateTime.UtcNow:yyyyMMddHHmmssfff}{extension}");
    }

    private static async Task<bool> IsTakenAsync(
        string path,
        Func<string, CancellationToken, Task<bool>> isRegisteredAsync,
        CancellationToken ct)
    {
        if (File.Exists(path) || Directory.Exists(path))
        {
            return true;
        }

        return await isRegisteredAsync(path, ct);
    }
}