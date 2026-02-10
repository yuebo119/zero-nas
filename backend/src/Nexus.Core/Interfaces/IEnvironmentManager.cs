// Nexus.Core/Interfaces/IEnvironmentManager.cs
// 环境变量管理器接口定义

using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 环境变量管理器接口
/// 负责 .env 文件的解析、生成和环境变量的 CRUD 操作
/// </summary>
public interface IEnvironmentManager
{
    #region .env 文件解析与生成

    /// <summary>
    /// 解析 .env 文件内容为键值对列表
    /// </summary>
    /// <param name="envFileContent">.env 文件内容</param>
    /// <returns>环境变量列表</returns>
    IReadOnlyList<ComposeEnvVarDto> ParseEnvFile(string envFileContent);

    /// <summary>
    /// 将环境变量列表生成为 .env 文件内容
    /// </summary>
    /// <param name="variables">环境变量列表</param>
    /// <returns>.env 文件内容</returns>
    string GenerateEnvFile(IReadOnlyList<ComposeEnvVarDto> variables);

    #endregion

    #region 环境变量 CRUD

    /// <summary>
    /// 获取项目的所有环境变量
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <returns>环境变量列表</returns>
    Task<IReadOnlyList<ComposeEnvVarDto>> GetEnvironmentVariablesAsync(string projectId);

    /// <summary>
    /// 设置项目的环境变量（覆盖现有变量）
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <param name="variables">环境变量列表</param>
    Task SetEnvironmentVariablesAsync(string projectId, IReadOnlyList<ComposeEnvVarDto> variables);

    /// <summary>
    /// 添加或更新单个环境变量
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <param name="key">变量名</param>
    /// <param name="value">变量值</param>
    /// <param name="isSensitive">是否敏感变量</param>
    Task UpsertEnvironmentVariableAsync(string projectId, string key, string value, bool isSensitive);

    /// <summary>
    /// 删除单个环境变量
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <param name="key">变量名</param>
    Task DeleteEnvironmentVariableAsync(string projectId, string key);

    /// <summary>
    /// 删除项目的所有环境变量
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    Task DeleteAllEnvironmentVariablesAsync(string projectId);

    #endregion

    #region 敏感变量处理

    /// <summary>
    /// 检测变量名是否为敏感变量
    /// </summary>
    /// <param name="key">变量名</param>
    /// <returns>是否敏感</returns>
    bool IsSensitiveKey(string key);

    /// <summary>
    /// 对敏感变量值进行掩码处理
    /// </summary>
    /// <param name="value">原始值</param>
    /// <returns>掩码后的值</returns>
    string MaskSensitiveValue(string value);

    /// <summary>
    /// 获取带掩码的环境变量列表（用于 UI 显示）
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <returns>带掩码的环境变量列表</returns>
    Task<IReadOnlyList<ComposeEnvVarDto>> GetMaskedEnvironmentVariablesAsync(string projectId);

    #endregion

    #region 环境变量快照

    /// <summary>
    /// 创建环境变量快照（用于版本历史）
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <returns>JSON 格式的快照</returns>
    Task<string> CreateSnapshotAsync(string projectId);

    /// <summary>
    /// 从快照恢复环境变量
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <param name="snapshot">JSON 格式的快照</param>
    Task RestoreFromSnapshotAsync(string projectId, string snapshot);

    #endregion
}
