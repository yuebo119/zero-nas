using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 系统设置服务接口
/// 提供系统配置和用户偏好设置的管理功能
/// </summary>
public interface ISettingsService
{
    #region 系统设置

    /// <summary>
    /// 获取所有系统设置
    /// </summary>
    /// <returns>系统设置响应</returns>
    Task<SystemSettingsResponse> GetSystemSettingsAsync();

    /// <summary>
    /// 更新系统设置
    /// </summary>
    /// <param name="request">更新请求</param>
    /// <returns>更新后的系统设置</returns>
    Task<SystemSettingsResponse> UpdateSystemSettingsAsync(UpdateSystemSettingsRequest request);

    /// <summary>
    /// 获取单个系统设置值
    /// </summary>
    /// <typeparam name="T">值类型</typeparam>
    /// <param name="key">设置键名</param>
    /// <param name="defaultValue">默认值</param>
    /// <returns>设置值</returns>
    Task<T> GetSettingAsync<T>(string key, T defaultValue);

    /// <summary>
    /// 设置单个系统设置值
    /// </summary>
    /// <typeparam name="T">值类型</typeparam>
    /// <param name="key">设置键名</param>
    /// <param name="value">设置值</param>
    Task SetSettingAsync<T>(string key, T value);

    /// <summary>
    /// 检查是否处于维护模式
    /// </summary>
    /// <returns>是否维护模式</returns>
    Task<bool> IsMaintenanceModeAsync();

    /// <summary>
    /// 获取维护模式消息
    /// </summary>
    /// <returns>维护消息</returns>
    Task<string?> GetMaintenanceMessageAsync();

    /// <summary>
    /// 检查是否允许注册
    /// </summary>
    /// <returns>是否允许注册</returns>
    Task<bool> IsRegistrationAllowedAsync();

    /// <summary>
    /// 获取默认存储配额
    /// </summary>
    /// <returns>默认配额（字节）</returns>
    Task<long> GetDefaultStorageQuotaAsync();

    /// <summary>
    /// 获取最大文件大小限制
    /// </summary>
    /// <returns>最大文件大小（字节）</returns>
    Task<long> GetMaxFileSizeAsync();

    /// <summary>
    /// 获取允许的文件类型
    /// </summary>
    /// <returns>允许的文件类型列表</returns>
    Task<string[]> GetAllowedFileTypesAsync();

    /// <summary>
    /// 检查文件类型是否允许
    /// </summary>
    /// <param name="extension">文件扩展名</param>
    /// <returns>是否允许</returns>
    Task<bool> IsFileTypeAllowedAsync(string extension);

    #endregion

    #region 用户偏好设置

    /// <summary>
    /// 获取用户偏好设置
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>用户偏好设置</returns>
    Task<UserPreferencesResponse> GetUserPreferencesAsync(string userId);

    /// <summary>
    /// 更新用户偏好设置
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="request">更新请求</param>
    /// <returns>更新后的偏好设置</returns>
    Task<UserPreferencesResponse> UpdateUserPreferencesAsync(string userId, UpdateUserPreferencesRequest request);

    /// <summary>
    /// 创建默认用户偏好设置
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>创建的偏好设置</returns>
    Task<UserPreferencesResponse> CreateDefaultUserPreferencesAsync(string userId);

    #endregion

    #region 根目录配置

    /// <summary>
    /// 获取根目录配置
    /// </summary>
    /// <returns>根目录配置响应</returns>
    Task<RootDirectoryResponse> GetRootDirectoryAsync();

    /// <summary>
    /// 设置根目录
    /// </summary>
    /// <param name="path">根目录路径</param>
    /// <returns>根目录配置响应</returns>
    Task<RootDirectoryResponse> SetRootDirectoryAsync(string path);

    /// <summary>
    /// 验证路径有效性和可访问性
    /// </summary>
    /// <param name="path">要验证的路径</param>
    /// <returns>验证结果</returns>
    Task<ValidatePathResponse> ValidatePathAsync(string path);

    /// <summary>
    /// 获取各模块目录配置（存储/下载/备份/AI 模型）
    /// </summary>
    Task<DirectorySettingsResponse> GetDirectorySettingsAsync();

    /// <summary>
    /// 更新各模块目录配置（null 字段保持原值，空字符串清除）
    /// </summary>
    Task<DirectorySettingsResponse> UpdateDirectorySettingsAsync(UpdateDirectorySettingsRequest request);

    #endregion
}
