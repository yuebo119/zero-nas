using Nexus.Core.DTOs;
using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 角色服务接口
/// 提供角色定义和默认配额的管理
/// </summary>
public interface IRoleService
{
    #region 角色默认配置查询

    /// <summary>
    /// 获取角色的默认功能权限
    /// </summary>
    /// <param name="role">用户角色</param>
    /// <returns>角色的默认功能权限（位标志）</returns>
    Task<FeaturePermission> GetRoleDefaultPermissionsAsync(UserRole role);

    /// <summary>
    /// 获取角色的默认配额设置
    /// </summary>
    /// <param name="role">用户角色</param>
    /// <returns>角色的默认配额设置</returns>
    Task<RoleQuotaDefaults> GetRoleQuotaDefaultsAsync(UserRole role);

    #endregion

    #region 角色定义 CRUD

    /// <summary>
    /// 获取所有角色定义
    /// </summary>
    /// <returns>所有角色定义列表</returns>
    Task<IEnumerable<RoleDefinitionDto>> GetAllRolesAsync();

    /// <summary>
    /// 根据角色枚举获取角色定义
    /// </summary>
    /// <param name="role">用户角色</param>
    /// <returns>角色定义 DTO</returns>
    Task<RoleDefinitionDto?> GetRoleByEnumAsync(UserRole role);

    /// <summary>
    /// 根据角色 ID 获取角色定义
    /// </summary>
    /// <param name="roleId">角色 ID</param>
    /// <returns>角色定义 DTO</returns>
    Task<RoleDefinitionDto?> GetRoleByIdAsync(string roleId);

    /// <summary>
    /// 更新角色定义（仅管理员）
    /// </summary>
    /// <param name="role">要更新的角色</param>
    /// <param name="request">更新请求</param>
    /// <exception cref="Exceptions.InvalidRoleException">角色不存在时抛出</exception>
    /// <exception cref="Exceptions.PermissionDeniedException">尝试修改系统角色的受保护属性时抛出</exception>
    Task UpdateRoleDefinitionAsync(UserRole role, UpdateRoleRequest request);

    #endregion

    #region 辅助方法

    /// <summary>
    /// 将 FeaturePermission 枚举值转换为字符串列表
    /// 用于前端展示
    /// </summary>
    /// <param name="permissions">功能权限（位标志）</param>
    /// <returns>权限名称字符串列表</returns>
    List<string> ConvertPermissionsToStringList(FeaturePermission permissions);

    /// <summary>
    /// 将字符串列表转换为 FeaturePermission 枚举值
    /// </summary>
    /// <param name="permissionNames">权限名称字符串列表</param>
    /// <returns>功能权限（位标志）</returns>
    FeaturePermission ConvertStringListToPermissions(IEnumerable<string> permissionNames);

    /// <summary>
    /// 检查角色是否为系统内置角色
    /// </summary>
    /// <param name="role">用户角色</param>
    /// <returns>是否为系统角色</returns>
    Task<bool> IsSystemRoleAsync(UserRole role);

    /// <summary>
    /// 刷新角色缓存
    /// 当角色定义更新后调用
    /// </summary>
    Task RefreshCacheAsync();

    #endregion
}
