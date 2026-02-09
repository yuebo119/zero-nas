using Nexus.Core.DTOs;
using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 权限服务接口
/// 提供功能权限和资源权限的检查与管理
/// </summary>
public interface IPermissionService
{
    #region 功能权限检查

    /// <summary>
    /// 检查用户是否拥有指定的功能权限
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="permission">要检查的功能权限</param>
    /// <returns>是否拥有该权限</returns>
    Task<bool> HasFeaturePermissionAsync(string userId, FeaturePermission permission);

    /// <summary>
    /// 检查用户是否拥有任意一个指定的功能权限
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="permissions">要检查的功能权限列表</param>
    /// <returns>是否拥有任意一个权限</returns>
    Task<bool> HasAnyFeaturePermissionAsync(string userId, params FeaturePermission[] permissions);

    /// <summary>
    /// 检查用户是否拥有所有指定的功能权限
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="permissions">要检查的功能权限列表</param>
    /// <returns>是否拥有所有权限</returns>
    Task<bool> HasAllFeaturePermissionsAsync(string userId, params FeaturePermission[] permissions);

    /// <summary>
    /// 获取用户的所有功能权限
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>用户的功能权限（位标志）</returns>
    Task<FeaturePermission> GetUserFeaturePermissionsAsync(string userId);

    #endregion

    #region 资源权限检查

    /// <summary>
    /// 检查用户是否拥有指定资源的操作权限
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="resourceId">资源 ID（文件或文件夹）</param>
    /// <param name="permission">要检查的资源权限</param>
    /// <returns>是否拥有该权限</returns>
    Task<bool> HasResourcePermissionAsync(string userId, string resourceId, ResourcePermission permission);

    /// <summary>
    /// 获取用户对指定资源的权限
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="resourceId">资源 ID（文件或文件夹）</param>
    /// <returns>用户对该资源的权限（位标志）</returns>
    Task<ResourcePermission> GetResourcePermissionAsync(string userId, string resourceId);

    /// <summary>
    /// 检查用户是否为资源的所有者
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="resourceId">资源 ID</param>
    /// <returns>是否为所有者</returns>
    Task<bool> IsResourceOwnerAsync(string userId, string resourceId);

    #endregion

    #region 文件夹权限管理

    /// <summary>
    /// 设置用户对指定文件夹的权限
    /// </summary>
    /// <param name="ownerId">操作者 ID（必须是文件夹所有者或拥有 Admin 权限）</param>
    /// <param name="folderId">文件夹 ID</param>
    /// <param name="targetUserId">目标用户 ID</param>
    /// <param name="permission">要授予的权限</param>
    /// <exception cref="Exceptions.FolderNotFoundException">文件夹不存在时抛出</exception>
    /// <exception cref="Exceptions.PermissionDeniedException">操作者无权限时抛出</exception>
    /// <exception cref="Exceptions.UserNotFoundException">目标用户不存在时抛出</exception>
    Task SetFolderPermissionAsync(string ownerId, string folderId, string targetUserId, ResourcePermission permission);

    /// <summary>
    /// 移除用户对指定文件夹的权限
    /// </summary>
    /// <param name="ownerId">操作者 ID（必须是文件夹所有者或拥有 Admin 权限）</param>
    /// <param name="folderId">文件夹 ID</param>
    /// <param name="targetUserId">目标用户 ID</param>
    /// <exception cref="Exceptions.FolderNotFoundException">文件夹不存在时抛出</exception>
    /// <exception cref="Exceptions.PermissionDeniedException">操作者无权限时抛出</exception>
    /// <exception cref="Exceptions.CannotRevokeOwnerPermissionException">尝试撤销所有者权限时抛出</exception>
    Task RemoveFolderPermissionAsync(string ownerId, string folderId, string targetUserId);

    /// <summary>
    /// 获取文件夹的所有权限设置
    /// </summary>
    /// <param name="folderId">文件夹 ID</param>
    /// <returns>文件夹的所有权限设置列表</returns>
    Task<IEnumerable<FolderPermissionDto>> GetFolderPermissionsAsync(string folderId);

    /// <summary>
    /// 批量设置文件夹权限
    /// </summary>
    /// <param name="ownerId">操作者 ID</param>
    /// <param name="requests">权限设置请求列表</param>
    /// <exception cref="Exceptions.PermissionDeniedException">操作者无权限时抛出</exception>
    Task BatchSetFolderPermissionsAsync(string ownerId, IEnumerable<FolderPermissionRequest> requests);

    /// <summary>
    /// 批量移除文件夹权限
    /// </summary>
    /// <param name="ownerId">操作者 ID</param>
    /// <param name="requests">要移除的权限列表（FolderId, UserId）</param>
    Task BatchRemoveFolderPermissionsAsync(string ownerId, IEnumerable<(string FolderId, string UserId)> requests);

    #endregion

    #region 权限继承

    /// <summary>
    /// 获取文件夹的有效权限（考虑继承）
    /// 如果文件夹没有设置独立权限，则继承父文件夹的权限
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="folderId">文件夹 ID</param>
    /// <returns>有效的资源权限</returns>
    Task<ResourcePermission> GetEffectiveFolderPermissionAsync(string userId, string folderId);

    /// <summary>
    /// 检查文件夹是否有独立的权限设置（非继承）
    /// </summary>
    /// <param name="folderId">文件夹 ID</param>
    /// <returns>是否有独立权限设置</returns>
    Task<bool> HasIndependentPermissionAsync(string folderId);

    #endregion

    #region 用户权限信息

    /// <summary>
    /// 获取用户的完整权限信息
    /// 用于登录响应
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>用户权限信息 DTO</returns>
    Task<UserPermissionInfoDto> GetUserPermissionInfoAsync(string userId);

    #endregion

    #region 缓存管理

    /// <summary>
    /// 刷新用户权限缓存
    /// 当用户角色变更时调用
    /// </summary>
    /// <param name="userId">用户 ID</param>
    Task RefreshUserPermissionCacheAsync(string userId);

    /// <summary>
    /// 刷新文件夹权限缓存
    /// 当文件夹权限变更时调用
    /// </summary>
    /// <param name="folderId">文件夹 ID</param>
    Task RefreshFolderPermissionCacheAsync(string folderId);

    /// <summary>
    /// 清除所有权限缓存
    /// </summary>
    Task ClearAllPermissionCacheAsync();

    #endregion
}
