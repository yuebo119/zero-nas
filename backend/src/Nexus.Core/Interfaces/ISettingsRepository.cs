using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 系统设置仓储接口
/// 提供系统设置和用户偏好的数据访问
/// </summary>
public interface ISettingsRepository
{
    #region 系统设置

    /// <summary>
    /// 获取所有系统设置
    /// </summary>
    /// <returns>系统设置列表</returns>
    Task<IEnumerable<SystemSetting>> GetAllSettingsAsync(CancellationToken ct = default);
    /// <summary>
    /// 根据分类获取系统设置
    /// </summary>
    /// <param name="category">分类名称</param>
    /// <returns>系统设置列表</returns>
    Task<IEnumerable<SystemSetting>> GetSettingsByCategoryAsync(string category, CancellationToken ct = default);
    /// <summary>
    /// 根据键名获取系统设置
    /// </summary>
    /// <param name="key">设置键名</param>
    /// <returns>系统设置，不存在返回 null</returns>
    Task<SystemSetting?> GetSettingByKeyAsync(string key, CancellationToken ct = default);
    /// <summary>
    /// 批量获取系统设置
    /// </summary>
    /// <param name="keys">设置键名列表</param>
    /// <returns>系统设置字典</returns>
    Task<Dictionary<string, SystemSetting>> GetSettingsByKeysAsync(IEnumerable<string> keys);

    /// <summary>
    /// 创建或更新系统设置
    /// </summary>
    /// <param name="setting">系统设置</param>
    /// <returns>保存后的设置</returns>
    Task<SystemSetting> UpsertSettingAsync(SystemSetting setting, CancellationToken ct = default);
    /// <summary>
    /// 批量创建或更新系统设置
    /// </summary>
    /// <param name="settings">系统设置列表</param>
    Task UpsertSettingsAsync(IEnumerable<SystemSetting> settings, CancellationToken ct = default);
    /// <summary>
    /// 删除系统设置
    /// </summary>
    /// <param name="key">设置键名</param>
    Task DeleteSettingAsync(string key, CancellationToken ct = default);
    #endregion

    #region 用户偏好设置

    /// <summary>
    /// 获取用户偏好设置
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>用户偏好设置，不存在返回 null</returns>
    Task<UserPreference?> GetUserPreferenceAsync(string userId, CancellationToken ct = default);
    /// <summary>
    /// 创建用户偏好设置
    /// </summary>
    /// <param name="preference">用户偏好设置</param>
    /// <returns>创建的偏好设置</returns>
    Task<UserPreference> CreateUserPreferenceAsync(UserPreference preference, CancellationToken ct = default);
    /// <summary>
    /// 更新用户偏好设置
    /// </summary>
    /// <param name="preference">用户偏好设置</param>
    /// <returns>更新后的偏好设置</returns>
    Task<UserPreference> UpdateUserPreferenceAsync(UserPreference preference, CancellationToken ct = default);
    /// <summary>
    /// 删除用户偏好设置
    /// </summary>
    /// <param name="userId">用户 ID</param>
    Task DeleteUserPreferenceAsync(string userId, CancellationToken ct = default);
    #endregion
}
