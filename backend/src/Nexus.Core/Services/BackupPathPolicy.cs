using Microsoft.Extensions.Logging;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 备份路径策略：源、目标、恢复目标与归档文件只能位于受管存储根或配置的备份目录内。
/// 此前备份计划可指向任意服务器路径，被授予 BackupCreate 的委托角色即可借备份读取
/// 任意目录、或把归档恢复到任意可写位置。
/// ownerId 非空时允许根进一步收窄为该用户的存储子树，委托角色不能读写他人目录。
/// </summary>
public interface IBackupPathPolicy
{
    /// <summary>
    /// 源与目标都必须在允许根内，且目标不能位于源目录内部（避免递归自包含）。
    /// </summary>
    /// <param name="ownerId">非空时把允许根收窄为该用户存储子树（委托角色场景）</param>
    Task EnsureBackupLayoutAsync(
        string sourcePath, string destinationPath, string? ownerId = null, CancellationToken ct = default);

    /// <summary>单路径必须在允许根内（恢复目标、归档文件读取）</summary>
    /// <param name="ownerId">非空时把允许根收窄为该用户存储子树（委托角色场景）</param>
    Task EnsureAllowedAsync(
        string path, string label, string? ownerId = null, CancellationToken ct = default);
}

/// <summary>
/// 默认策略：允许根 = 配置的存储根（未配置时 StorageRoot）+ 已配置的备份目录。
/// 备份到外接盘时，管理员需先把「备份目录」配置为该盘路径。
/// </summary>
public class BackupPathPolicy(
    ISettingsService settingsService,
    ILogger<BackupPathPolicy> logger) : IBackupPathPolicy
{
    private readonly ISettingsService _settingsService = settingsService;
    private readonly ILogger<BackupPathPolicy> _logger = logger;

    public async Task EnsureBackupLayoutAsync(
        string sourcePath, string destinationPath, string? ownerId = null, CancellationToken ct = default)
    {
        var source = Path.GetFullPath(sourcePath);
        var destination = Path.GetFullPath(destinationPath);

        await EnsureAllowedAsync(source, "备份源目录", ownerId, ct);
        await EnsureAllowedAsync(destination, "备份目标目录", ownerId, ct);

        if (PathHelper.IsWithinRoot(destination, source))
        {
            throw new InvalidOperationException("备份目标目录不能位于源目录内部（会造成递归备份）");
        }
    }

    public async Task EnsureAllowedAsync(
        string path, string label, string? ownerId = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException($"{label}不能为空");
        }

        var roots = await GetAllowedRootsAsync(ownerId, ct);
        var fullPath = Path.GetFullPath(path);

        if (!roots.Any(root => PathHelper.IsWithinRoot(fullPath, root)))
        {
            _logger.LogWarning("备份路径越界: Label={Label}, Path={Path}, Owner={OwnerId}, Allowed={Allowed}",
                label, fullPath, ownerId ?? "<admin>", string.Join(";", roots));

            var scopeHint = ownerId == null
                ? "必须位于存储根或已配置的备份目录内"
                : "必须位于自己的用户存储目录内";
            throw new InvalidOperationException($"{label}{scopeHint}: {fullPath}");
        }
    }

    /// <summary>
    /// 允许根：管理员为整棵存储根 + 已配置备份目录；
    /// 委托角色（ownerId 非空）只允许自己的用户子树，避免借备份读他人目录。
    /// </summary>
    private async Task<List<string>> GetAllowedRootsAsync(string? ownerId, CancellationToken ct)
    {
        var rootConfig = await _settingsService.GetRootDirectoryAsync();
        var storageRoot = string.IsNullOrWhiteSpace(rootConfig.Path)
            ? PathHelper.StorageRoot
            : rootConfig.Path;

        if (!string.IsNullOrWhiteSpace(ownerId))
        {
            return [PathHelper.ResolveUserRoot(storageRoot, ownerId)];
        }

        var roots = new List<string> { Path.GetFullPath(storageRoot) };

        var directories = await _settingsService.GetDirectorySettingsAsync();
        if (!string.IsNullOrWhiteSpace(directories.BackupDirectory))
        {
            roots.Add(Path.GetFullPath(directories.BackupDirectory));
        }

        _ = ct;
        return roots
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}