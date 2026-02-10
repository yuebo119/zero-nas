// Nexus.Core/Interfaces/IComposeService.cs
// Docker Compose 服务接口定义

using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// Docker Compose 管理服务接口
/// 提供 Compose 项目的完整生命周期管理功能
/// </summary>
public interface IComposeService
{
    #region 项目 CRUD

    /// <summary>
    /// 获取所有 Compose 项目列表
    /// </summary>
    /// <returns>项目列表</returns>
    Task<IReadOnlyList<ComposeProjectDto>> GetProjectsAsync();

    /// <summary>
    /// 根据 ID 获取项目详情
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <returns>项目详情，不存在时返回 null</returns>
    Task<ComposeProjectDetailDto?> GetProjectAsync(string projectId);

    /// <summary>
    /// 创建新的 Compose 项目
    /// </summary>
    /// <param name="request">创建请求</param>
    /// <returns>创建的项目信息</returns>
    Task<ComposeProjectDto> CreateProjectAsync(CreateComposeProjectRequest request);

    /// <summary>
    /// 更新 Compose 项目
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <param name="request">更新请求</param>
    /// <returns>更新后的项目信息</returns>
    Task<ComposeProjectDto> UpdateProjectAsync(string projectId, UpdateComposeProjectRequest request);

    /// <summary>
    /// 删除 Compose 项目
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <returns>操作结果</returns>
    Task<DockerOperationResult> DeleteProjectAsync(string projectId);

    #endregion

    #region 生命周期管理

    /// <summary>
    /// 部署 Compose 项目（等效于 docker compose up -d）
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <param name="onProgress">部署进度回调</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>操作结果</returns>
    Task<DockerOperationResult> DeployProjectAsync(
        string projectId,
        Action<ComposeDeployProgressDto>? onProgress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 停止 Compose 项目（等效于 docker compose down）
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <returns>操作结果</returns>
    Task<DockerOperationResult> StopProjectAsync(string projectId);

    /// <summary>
    /// 重启 Compose 项目
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <param name="onProgress">部署进度回调</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>操作结果</returns>
    Task<DockerOperationResult> RestartProjectAsync(
        string projectId,
        Action<ComposeDeployProgressDto>? onProgress = null,
        CancellationToken cancellationToken = default);

    #endregion

    #region 服务管理

    /// <summary>
    /// 获取项目中所有服务的状态
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <returns>服务状态列表</returns>
    Task<IReadOnlyList<ComposeServiceDto>> GetServicesAsync(string projectId);

    /// <summary>
    /// 获取服务日志
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <param name="serviceName">服务名称</param>
    /// <param name="tail">获取最后多少行日志</param>
    /// <returns>服务日志</returns>
    Task<ComposeServiceLogsDto> GetServiceLogsAsync(string projectId, string serviceName, int tail = 100);

    /// <summary>
    /// 扩缩容服务
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <param name="serviceName">服务名称</param>
    /// <param name="replicas">目标副本数（0-10）</param>
    /// <returns>操作结果</returns>
    Task<DockerOperationResult> ScaleServiceAsync(string projectId, string serviceName, int replicas);

    #endregion

    #region 验证

    /// <summary>
    /// 验证 Compose 文件内容
    /// </summary>
    /// <param name="composeContent">Compose 文件内容（YAML）</param>
    /// <returns>验证结果，包含错误信息和服务预览</returns>
    Task<ComposeValidationResult> ValidateAsync(string composeContent);

    #endregion

    #region 环境变量

    /// <summary>
    /// 获取项目的环境变量列表
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <returns>环境变量列表</returns>
    Task<IReadOnlyList<ComposeEnvVarDto>> GetEnvironmentAsync(string projectId);

    /// <summary>
    /// 更新项目的环境变量
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <param name="variables">环境变量列表</param>
    Task UpdateEnvironmentAsync(string projectId, IReadOnlyList<ComposeEnvVarDto> variables);

    /// <summary>
    /// 从 .env 文件内容导入环境变量
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <param name="envFileContent">.env 文件内容</param>
    Task ImportEnvironmentAsync(string projectId, string envFileContent);

    /// <summary>
    /// 导出环境变量为 .env 文件格式
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <returns>.env 文件内容</returns>
    Task<string> ExportEnvironmentAsync(string projectId);

    #endregion

    #region 版本管理

    /// <summary>
    /// 获取项目的版本历史
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <returns>版本历史列表</returns>
    Task<IReadOnlyList<ComposeVersionDto>> GetVersionsAsync(string projectId);

    /// <summary>
    /// 回滚到指定版本
    /// </summary>
    /// <param name="projectId">项目 ID</param>
    /// <param name="versionId">版本 ID</param>
    /// <param name="onProgress">部署进度回调</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>操作结果</returns>
    Task<DockerOperationResult> RollbackAsync(
        string projectId,
        string versionId,
        Action<ComposeDeployProgressDto>? onProgress = null,
        CancellationToken cancellationToken = default);

    #endregion
}
