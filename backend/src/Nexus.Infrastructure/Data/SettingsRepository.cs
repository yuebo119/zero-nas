using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 系统设置仓储实现
/// 提供系统设置和用户偏好的数据访问
/// </summary>
public class SettingsRepository : ISettingsRepository
{
    private readonly AppDbContext _context;
    private readonly ILogger<SettingsRepository> _logger;

    public SettingsRepository(AppDbContext context, ILogger<SettingsRepository> logger)
    {
        _context = context;
        _logger = logger;
    }

    #region 系统设置

    /// <summary>
    /// 获取所有系统设置
    /// </summary>
    public async Task<IEnumerable<SystemSetting>> GetAllSettingsAsync()
    {
        return await _context.SystemSettings
            .AsNoTracking()
            .OrderBy(s => s.Category)
            .ThenBy(s => s.Key)
            .ToListAsync();
    }

    /// <summary>
    /// 根据分类获取系统设置
    /// </summary>
    public async Task<IEnumerable<SystemSetting>> GetSettingsByCategoryAsync(string category)
    {
        return await _context.SystemSettings
            .AsNoTracking()
            .Where(s => s.Category == category)
            .OrderBy(s => s.Key)
            .ToListAsync();
    }

    /// <summary>
    /// 根据键名获取系统设置
    /// </summary>
    public async Task<SystemSetting?> GetSettingByKeyAsync(string key)
    {
        return await _context.SystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == key);
    }

    /// <summary>
    /// 批量获取系统设置
    /// </summary>
    public async Task<Dictionary<string, SystemSetting>> GetSettingsByKeysAsync(IEnumerable<string> keys)
    {
        var keyList = keys.ToList();
        var settings = await _context.SystemSettings
            .AsNoTracking()
            .Where(s => keyList.Contains(s.Key))
            .ToListAsync();

        return settings.ToDictionary(s => s.Key, s => s);
    }

    /// <summary>
    /// 创建或更新系统设置
    /// </summary>
    public async Task<SystemSetting> UpsertSettingAsync(SystemSetting setting)
    {
        var existing = await _context.SystemSettings
            .FirstOrDefaultAsync(s => s.Key == setting.Key);

        if (existing != null)
        {
            // 更新现有设置
            existing.Value = setting.Value;
            existing.ValueType = setting.ValueType;
            existing.Description = setting.Description;
            existing.Category = setting.Category;
            existing.IsSensitive = setting.IsSensitive;
            existing.UpdatedAt = DateTime.UtcNow;

            _context.SystemSettings.Update(existing);
            await _context.SaveChangesAsync();

            _logger.LogDebug("更新系统设置: {Key}", setting.Key);
            return existing;
        }
        else
        {
            // 创建新设置
            setting.CreatedAt = DateTime.UtcNow;
            setting.UpdatedAt = DateTime.UtcNow;

            _context.SystemSettings.Add(setting);
            await _context.SaveChangesAsync();

            _logger.LogDebug("创建系统设置: {Key}", setting.Key);
            return setting;
        }
    }

    /// <summary>
    /// 批量创建或更新系统设置
    /// </summary>
    public async Task UpsertSettingsAsync(IEnumerable<SystemSetting> settings)
    {
        var settingsList = settings.ToList();
        var keys = settingsList.Select(s => s.Key).ToList();

        var existingSettings = await _context.SystemSettings
            .Where(s => keys.Contains(s.Key))
            .ToDictionaryAsync(s => s.Key, s => s);

        foreach (var setting in settingsList)
        {
            if (existingSettings.TryGetValue(setting.Key, out var existing))
            {
                // 更新现有设置
                existing.Value = setting.Value;
                existing.ValueType = setting.ValueType;
                existing.Description = setting.Description;
                existing.Category = setting.Category;
                existing.IsSensitive = setting.IsSensitive;
                existing.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                // 创建新设置
                setting.CreatedAt = DateTime.UtcNow;
                setting.UpdatedAt = DateTime.UtcNow;
                _context.SystemSettings.Add(setting);
            }
        }

        await _context.SaveChangesAsync();
        _logger.LogDebug("批量更新系统设置: {Count} 项", settingsList.Count);
    }

    /// <summary>
    /// 删除系统设置
    /// </summary>
    public async Task DeleteSettingAsync(string key)
    {
        var setting = await _context.SystemSettings
            .FirstOrDefaultAsync(s => s.Key == key);

        if (setting != null)
        {
            _context.SystemSettings.Remove(setting);
            await _context.SaveChangesAsync();
            _logger.LogDebug("删除系统设置: {Key}", key);
        }
    }

    #endregion

    #region 用户偏好设置

    /// <summary>
    /// 获取用户偏好设置
    /// </summary>
    public async Task<UserPreference?> GetUserPreferenceAsync(string userId)
    {
        return await _context.UserPreferences
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId);
    }

    /// <summary>
    /// 创建用户偏好设置
    /// </summary>
    public async Task<UserPreference> CreateUserPreferenceAsync(UserPreference preference)
    {
        preference.CreatedAt = DateTime.UtcNow;
        preference.UpdatedAt = DateTime.UtcNow;

        _context.UserPreferences.Add(preference);
        await _context.SaveChangesAsync();

        _logger.LogDebug("创建用户偏好设置: UserId={UserId}", preference.UserId);
        return preference;
    }

    /// <summary>
    /// 更新用户偏好设置
    /// </summary>
    public async Task<UserPreference> UpdateUserPreferenceAsync(UserPreference preference)
    {
        preference.UpdatedAt = DateTime.UtcNow;

        _context.UserPreferences.Update(preference);
        await _context.SaveChangesAsync();

        _logger.LogDebug("更新用户偏好设置: UserId={UserId}", preference.UserId);
        return preference;
    }

    /// <summary>
    /// 删除用户偏好设置
    /// </summary>
    public async Task DeleteUserPreferenceAsync(string userId)
    {
        var preference = await _context.UserPreferences
            .FirstOrDefaultAsync(p => p.UserId == userId);

        if (preference != null)
        {
            _context.UserPreferences.Remove(preference);
            await _context.SaveChangesAsync();
            _logger.LogDebug("删除用户偏好设置: UserId={UserId}", userId);
        }
    }

    #endregion
}
