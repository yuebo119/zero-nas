using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 文件资源的统一 ACL 入口。所有者与系统管理员直接放行，其他用户复用
/// FolderPermissions 的显式拒绝与继承语义，避免各业务方法复制 OwnerId 判断。
/// </summary>
public sealed class FileAccessPolicy(
    IFileRepository fileRepository,
    IPermissionService permissionService,
    IUserRepository userRepository,
    IFolderPermissionRepository folderPermissionRepository)
{
    public async Task<FileItem?> RequireByIdAsync(
        string userId, string fileId, ResourcePermission required, CancellationToken ct = default)
    {
        if (required == ResourcePermission.None)
        {
            throw new UnauthorizedAccessException("未指定所需的资源权限");
        }

        var file = await fileRepository.GetByIdAsync(fileId);
        if (file == null)
        {
            return null;
        }

        await RequireAsync(userId, file, required, ct);
        return file;
    }

    public async Task RequireAsync(
        string userId, FileItem file, ResourcePermission required, CancellationToken ct = default)
    {
        if (required == ResourcePermission.None)
        {
            throw new UnauthorizedAccessException("未指定所需的资源权限");
        }

        if (file.OwnerId == userId || await IsAdminAsync(userId))
        {
            return;
        }

        var permission = await permissionService.GetEffectiveFolderPermissionAsync(userId, file.Id);
        if (!permission.HasFlag(required))
        {
            throw new UnauthorizedAccessException("无权访问该文件或文件夹");
        }
    }

    public async Task RequireParentWriteAsync(string userId, string? folderId, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(folderId))
        {
            return;
        }

        var folder = await fileRepository.GetByIdAsync(folderId)
            ?? throw new FileNotFoundException("目标文件夹不存在");
        await RequireAsync(userId, folder, ResourcePermission.Write, ct);
    }

    public async Task RequireSubtreeAsync(
        string userId, FileItem root, ResourcePermission required, CancellationToken ct = default)
    {
        await RequireAsync(userId, root, required, ct);
        if (!root.IsDirectory)
        {
            return;
        }

        var descendants = await fileRepository.GetAllChildrenAsync(root.Id);
        foreach (var descendant in descendants)
        {
            await RequireAsync(userId, descendant, required, ct);
        }
    }

    public async Task<bool> CanReadAsync(string userId, FileItem file, CancellationToken ct = default)
    {
        try
        {
            await RequireAsync(userId, file, ResourcePermission.Read, ct);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// 返回应出现在根目录的共享入口。若上层目录也已显式授权，则只保留上层入口。
    /// </summary>
    public async Task<List<FileItem>> GetSharedRootsAsync(string userId, CancellationToken ct = default)
    {
        var permissions = await folderPermissionRepository.GetByUserIdAsync(userId, ct);
        var result = new List<FileItem>();
        foreach (var permission in permissions.Where(p => p.Permission.HasFlag(ResourcePermission.Read)))
        {
            var folder = await fileRepository.GetByIdAsync(permission.FolderId);
            if (folder == null || folder.IsDeleted || !folder.IsDirectory || !await CanReadAsync(userId, folder, ct))
            {
                continue;
            }

            var parentId = folder.ParentId;
            var coveredByAncestor = false;
            while (!string.IsNullOrEmpty(parentId))
            {
                if (await folderPermissionRepository.GetByFolderAndUserAsync(parentId, userId, ct) != null)
                {
                    coveredByAncestor = true;
                    break;
                }
                parentId = (await fileRepository.GetByIdAsync(parentId))?.ParentId;
            }

            if (!coveredByAncestor)
            {
                result.Add(folder);
            }
        }
        return result;
    }

    private async Task<bool> IsAdminAsync(string userId)
    {
        var user = await userRepository.GetByIdAsync(userId);
        return user?.Role == UserRole.Admin;
    }
}
