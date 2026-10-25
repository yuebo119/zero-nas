using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// 系统设置仓储实现（PalORM）
/// 提供系统设置和用户偏好的数据访问。
/// 注：原 SqlSugar 的 Storageable(WhereColumns(Key)) 按 Key 列 upsert；
/// PalORM 的 SaveAsync 按主键 upsert（探针二实证），这里用先查后写等价实现。
/// </summary>
public class SettingsRepository(DataSessionPool<SqliteProvider> pool, ILogger<SettingsRepository> logger) : ISettingsRepository
{
    private readonly DataSessionPool<SqliteProvider> _pool = pool;
    private readonly ILogger<SettingsRepository> _logger = logger;

    #region 系统设置

    /// <summary>
    /// 获取所有系统设置
    /// </summary>
    public async Task<IEnumerable<SystemSetting>> GetAllSettingsAsync(CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<SystemSetting>()
            .OrderBy(s => s.Category)
            .OrderBy(s => s.Key)
            .ToListAsync(ct);
    }

    /// <summary>
    /// 根据分类获取系统设置
    /// </summary>
    public async Task<IEnumerable<SystemSetting>> GetSettingsByCategoryAsync(string category, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<SystemSetting>()
            .Where($"Category = {category}")
            .OrderBy(s => s.Key)
            .ToListAsync(ct);
    }

    /// <summary>
    /// 根据键名获取系统设置
    /// </summary>
    public async Task<SystemSetting?> GetSettingByKeyAsync(string key, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<SystemSetting>().Where($"Key = {key}").ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    /// <summary>
    /// 批量获取系统设置
    /// </summary>
    public async Task<Dictionary<string, SystemSetting>> GetSettingsByKeysAsync(IEnumerable<string> keys)
    {
        var keyList = keys.ToList();
        if (keyList.Count == 0) return [];

        await using var db = await _pool.RentAsync();
        var settings = await db.From<SystemSetting>()
            .WhereIn(s => s.Key, keyList)
            .ToListAsync();

        return settings.ToDictionary(s => s.Key);
    }

    /// <summary>
    /// 创建或更新系统设置（按 Key 判重）
    /// </summary>
    public async Task<SystemSetting> UpsertSettingAsync(SystemSetting setting, CancellationToken ct = default)
    {
        setting.UpdatedAt = DateTime.UtcNow;
        if (string.IsNullOrEmpty(setting.Id))
            setting.CreatedAt = DateTime.UtcNow;

        await using var db = await _pool.RentAsync(ct);
        var existing = await db.From<SystemSetting>().Where($"Key = {setting.Key}").ToListAsync(ct);

        if (existing.Count > 0)
        {
            // 命中存量行：保留原 Id 与 CreatedAt，更新业务字段
            var row = existing[0];
            row.Value = setting.Value;
            row.ValueType = setting.ValueType;
            row.Description = setting.Description;
            row.Category = setting.Category;
            row.IsSensitive = setting.IsSensitive;
            row.UpdatedAt = setting.UpdatedAt;
            await db.UpdateAsync(row, ct);
            setting.Id = row.Id;
        }
        else
        {
            await db.InsertAsync(setting, ct);
        }

        _logger.LogDebug("Upsert 系统设置: {Key}", setting.Key);
        return setting;
    }

    /// <summary>
    /// 批量创建或更新系统设置（按 Key 判重）
    /// </summary>
    public async Task UpsertSettingsAsync(IEnumerable<SystemSetting> settings, CancellationToken ct = default)
    {
        var settingsList = settings.ToList();
        var now = DateTime.UtcNow;

        foreach (var setting in settingsList)
        {
            setting.UpdatedAt = now;
            if (string.IsNullOrEmpty(setting.Id))
                setting.CreatedAt = now;
        }

        await using var db = await _pool.RentAsync(ct);

        // 批量写入包在一个事务里：逐条自动提交在设置项多时会产生大量 WAL 往返，
        // 中途失败还会留下“一半已写入”的配置状态
        await db.WithTransaction(async token =>
        {
            foreach (var setting in settingsList)
            {
                var existing = await db.From<SystemSetting>().Where($"Key = {setting.Key}").ToListAsync(token);
                if (existing.Count > 0)
                {
                    var row = existing[0];
                    row.Value = setting.Value;
                    row.ValueType = setting.ValueType;
                    row.Description = setting.Description;
                    row.Category = setting.Category;
                    row.IsSensitive = setting.IsSensitive;
                    row.UpdatedAt = now;
                    await db.UpdateAsync(row, token);
                    setting.Id = row.Id;
                }
                else
                {
                    await db.InsertAsync(setting, token);
                }
            }
        }, null, ct);

        _logger.LogDebug("批量更新系统设置: {Count} 项", settingsList.Count);
    }

    /// <summary>
    /// 删除系统设置
    /// </summary>
    public async Task DeleteSettingAsync(string key, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync($"DELETE FROM SystemSettings WHERE Key = {key}", ct);
    }

    #endregion

    #region 用户偏好设置

    /// <summary>
    /// 获取用户偏好设置
    /// </summary>
    public async Task<UserPreference?> GetUserPreferenceAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<UserPreference>().Where($"UserId = {userId}").ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    /// <summary>
    /// 创建用户偏好设置
    /// </summary>
    public async Task<UserPreference> CreateUserPreferenceAsync(UserPreference preference, CancellationToken ct = default)
    {
        preference.CreatedAt = DateTime.UtcNow;
        preference.UpdatedAt = DateTime.UtcNow;

        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(preference, ct);

        return preference;
    }

    /// <summary>
    /// 更新用户偏好设置
    /// </summary>
    public async Task<UserPreference> UpdateUserPreferenceAsync(UserPreference preference, CancellationToken ct = default)
    {
        preference.UpdatedAt = DateTime.UtcNow;

        await using var db = await _pool.RentAsync(ct);
        await db.UpdateAsync(preference, ct);

        return preference;
    }

    /// <summary>
    /// 删除用户偏好设置
    /// </summary>
    public async Task DeleteUserPreferenceAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync($"DELETE FROM UserPreferences WHERE UserId = {userId}", ct);
    }

    #endregion
}
