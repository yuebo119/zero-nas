using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using SqlSugar;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 系统设置仓储实现
/// 提供系统设置和用户偏好的数据访问
/// </summary>
public class SettingsRepository : ISettingsRepository
{
    private readonly ISqlSugarClient _db;
    private readonly ILogger<SettingsRepository> _logger;

    public SettingsRepository(ISqlSugarClient db, ILogger<SettingsRepository> logger)
    {
        _db = db;
        _logger = logger;
    }

    #region 系统设置

    /// <summary>
    /// 获取所有系统设置
    /// </summary>
    public async Task<IEnumerable<SystemSetting>> GetAllSettingsAsync(CancellationToken ct = default)
    {
        return await _db.Queryable<SystemSetting>()
            .OrderBy(s => s.Category)
            .OrderBy(s => s.Key)
            .ToListAsync();
    }

    /// <summary>
    /// 根据分类获取系统设置
    /// </summary>
    public async Task<IEnumerable<SystemSetting>> GetSettingsByCategoryAsync(string category, CancellationToken ct = default)
    {
        return await _db.Queryable<SystemSetting>()
            .Where(s => s.Category == category)
            .OrderBy(s => s.Key)
            .ToListAsync();
    }

    /// <summary>
    /// 根据键名获取系统设置
    /// </summary>
    public async Task<SystemSetting?> GetSettingByKeyAsync(string key, CancellationToken ct = default)
    {
        return await _db.Queryable<SystemSetting>()
            .FirstAsync(s => s.Key == key);
    }

    /// <summary>
    /// 批量获取系统设置
    /// </summary>
    public async Task<Dictionary<string, SystemSetting>> GetSettingsByKeysAsync(IEnumerable<string> keys)
    {
        var keyList = keys.ToList();
        var settings = await _db.Queryable<SystemSetting>()
            .Where(s => keyList.Contains(s.Key))
            .ToListAsync();

        return settings.ToDictionary(s => s.Key, s => s);
    }

    /// <summary>
    /// 创建或更新系统设置
    /// </summary>
    public async Task<SystemSetting> UpsertSettingAsync(SystemSetting setting, CancellationToken ct = default)
    {
        var existing = await _db.Queryable<SystemSetting>()
            .FirstAsync(s => s.Key == setting.Key);

        if (existing != null)
        {
            existing.Value = setting.Value;
            existing.ValueType = setting.ValueType;
            existing.Description = setting.Description;
            existing.Category = setting.Category;
            existing.IsSensitive = setting.IsSensitive;
            existing.UpdatedAt = DateTime.UtcNow;

            await _db.Updateable(existing).ExecuteCommandAsync();

            _logger.LogDebug("更新系统设置: {Key}", setting.Key);
            return existing;
        }
        else
        {
            setting.CreatedAt = DateTime.UtcNow;
            setting.UpdatedAt = DateTime.UtcNow;

            await _db.Insertable(setting).ExecuteCommandAsync();

            _logger.LogDebug("创建系统设置: {Key}", setting.Key);
            return setting;
        }
    }

    /// <summary>
    /// 批量创建或更新系统设置
    /// </summary>
    public async Task UpsertSettingsAsync(IEnumerable<SystemSetting> settings, CancellationToken ct = default)
    {
        var settingsList = settings.ToList();
        var keys = settingsList.Select(s => s.Key).ToList();

        var existingSettings = await _db.Queryable<SystemSetting>()
            .Where(s => keys.Contains(s.Key))
            .ToListAsync();

        var existingDict = existingSettings.ToDictionary(s => s.Key, s => s);

        var toInsert = new List<SystemSetting>();
        var toUpdate = new List<SystemSetting>();

        foreach (var setting in settingsList)
        {
            if (existingDict.TryGetValue(setting.Key, out var existing))
            {
                existing.Value = setting.Value;
                existing.ValueType = setting.ValueType;
                existing.Description = setting.Description;
                existing.Category = setting.Category;
                existing.IsSensitive = setting.IsSensitive;
                existing.UpdatedAt = DateTime.UtcNow;
                toUpdate.Add(existing);
            }
            else
            {
                setting.CreatedAt = DateTime.UtcNow;
                setting.UpdatedAt = DateTime.UtcNow;
                toInsert.Add(setting);
            }
        }

        if (toUpdate.Count > 0)
            await _db.Updateable(toUpdate).ExecuteCommandAsync();

        if (toInsert.Count > 0)
            await _db.Insertable(toInsert).ExecuteCommandAsync();

        _logger.LogDebug("批量更新系统设置: {Count} 项", settingsList.Count);
    }

    /// <summary>
    /// 删除系统设置
    /// </summary>
    public async Task DeleteSettingAsync(string key, CancellationToken ct = default)
    {
        await _db.Deleteable<SystemSetting>()
            .Where(s => s.Key == key)
            .ExecuteCommandAsync();

        _logger.LogDebug("删除系统设置: {Key}", key);
    }

    #endregion

    #region 用户偏好设置

    /// <summary>
    /// 获取用户偏好设置
    /// </summary>
    public async Task<UserPreference?> GetUserPreferenceAsync(string userId, CancellationToken ct = default)
    {
        return await _db.Queryable<UserPreference>()
            .FirstAsync(p => p.UserId == userId);
    }

    /// <summary>
    /// 创建用户偏好设置
    /// </summary>
    public async Task<UserPreference> CreateUserPreferenceAsync(UserPreference preference, CancellationToken ct = default)
    {
        preference.CreatedAt = DateTime.UtcNow;
        preference.UpdatedAt = DateTime.UtcNow;

        await _db.Insertable(preference).ExecuteCommandAsync();

        _logger.LogDebug("创建用户偏好设置: UserId={UserId}", preference.UserId);
        return preference;
    }

    /// <summary>
    /// 更新用户偏好设置
    /// </summary>
    public async Task<UserPreference> UpdateUserPreferenceAsync(UserPreference preference, CancellationToken ct = default)
    {
        preference.UpdatedAt = DateTime.UtcNow;

        await _db.Updateable(preference).ExecuteCommandAsync();

        _logger.LogDebug("更新用户偏好设置: UserId={UserId}", preference.UserId);
        return preference;
    }

    /// <summary>
    /// 删除用户偏好设置
    /// </summary>
    public async Task DeleteUserPreferenceAsync(string userId, CancellationToken ct = default)
    {
        await _db.Deleteable<UserPreference>()
            .Where(p => p.UserId == userId)
            .ExecuteCommandAsync();

        _logger.LogDebug("删除用户偏好设置: UserId={UserId}", userId);
    }

    #endregion
}
