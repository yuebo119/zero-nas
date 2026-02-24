using Nexus.Core.DTOs;
using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 角色仓储接口
/// 提供角色数据的持久化操作
/// </summary>
public interface IRoleRepository
{
    /// <summary>
    /// 获取所有角色定义
    /// </summary>
    /// <returns>角色定义列表</returns>
    Task<IEnumerable<Role>> GetAllAsync(CancellationToken ct = default);
    /// <summary>
    /// 根据 ID 获取角色
    /// </summary>
    /// <param name="id">角色 ID</param>
    /// <returns>角色实体，不存在时返回 null</returns>
    Task<Role?> GetByIdAsync(string id, CancellationToken ct = default);
    /// <summary>
    /// 根据名称获取角色
    /// </summary>
    /// <param name="name">角色名称</param>
    /// <returns>角色实体，不存在时返回 null</returns>
    Task<Role?> GetByNameAsync(string name, CancellationToken ct = default);
    /// <summary>
    /// 根据枚举获取角色
    /// </summary>
    /// <param name="role">角色枚举</param>
    /// <returns>角色实体，不存在时返回 null</returns>
    Task<Role?> GetByEnumAsync(UserRole role, CancellationToken ct = default);
    /// <summary>
    /// 创建角色
    /// </summary>
    /// <param name="role">角色实体</param>
    /// <returns>创建的角色</returns>
    Task<Role> CreateAsync(Role role, CancellationToken ct = default);
    /// <summary>
    /// 更新角色
    /// </summary>
    /// <param name="role">角色实体</param>
    Task UpdateAsync(Role role, CancellationToken ct = default);
    /// <summary>
    /// 删除角色
    /// </summary>
    /// <param name="id">角色 ID</param>
    /// <returns>是否删除成功</returns>
    Task<bool> DeleteAsync(string id, CancellationToken ct = default);
    /// <summary>
    /// 检查角色是否存在
    /// </summary>
    /// <param name="id">角色 ID</param>
    /// <returns>是否存在</returns>
    Task<bool> ExistsAsync(string id, CancellationToken ct = default);
    /// <summary>
    /// 检查角色名称是否已存在
    /// </summary>
    /// <param name="name">角色名称</param>
    /// <param name="excludeId">排除的角色 ID（用于更新时检查）</param>
    /// <returns>是否存在</returns>
    Task<bool> NameExistsAsync(string name, string? excludeId = null, CancellationToken ct = default);
    /// <summary>
    /// 获取系统角色列表
    /// </summary>
    /// <returns>系统角色列表</returns>
    Task<IEnumerable<Role>> GetSystemRolesAsync(CancellationToken ct = default);
    /// <summary>
    /// 初始化系统角色（如果不存在则创建）
    /// </summary>
    Task InitializeSystemRolesAsync(CancellationToken ct = default);
}
