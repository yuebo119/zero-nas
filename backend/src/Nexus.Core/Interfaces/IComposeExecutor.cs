// Nexus.Core/Interfaces/IComposeExecutor.cs
// Docker Compose CLI 执行器接口定义

using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// Docker Compose CLI 执行器接口
/// 封装 docker compose 命令行调用
/// </summary>
public interface IComposeExecutor
{
    /// <summary>
    /// 检查 docker compose CLI 是否可用
    /// </summary>
    /// <returns>是否可用</returns>
    Task<bool> IsAvailableAsync();

    /// <summary>
    /// 获取 docker compose 版本信息
    /// </summary>
    /// <returns>版本字符串</returns>
    Task<string> GetVersionAsync();

    /// <summary>
    /// 执行 docker compose up -d 命令
    /// </summary>
    /// <param name="workingDirectory">工作目录（包含 compose 文件）</param>
    /// <param name="projectName">项目名称</param>
    /// <param name="onOutput">输出回调</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>执行结果</returns>
    Task<ComposeExecutionResult> UpAsync(
        string workingDirectory,
        string projectName,
        Action<string>? onOutput = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 执行 docker compose down 命令
    /// </summary>
    /// <param name="workingDirectory">工作目录</param>
    /// <param name="projectName">项目名称</param>
    /// <param name="onOutput">输出回调</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>执行结果</returns>
    Task<ComposeExecutionResult> DownAsync(
        string workingDirectory,
        string projectName,
        Action<string>? onOutput = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 执行 docker compose ps 命令获取服务状态
    /// </summary>
    /// <param name="workingDirectory">工作目录</param>
    /// <param name="projectName">项目名称</param>
    /// <returns>执行结果（JSON 格式输出）</returns>
    Task<ComposeExecutionResult> PsAsync(string workingDirectory, string projectName);

    /// <summary>
    /// 执行 docker compose logs 命令获取服务日志
    /// </summary>
    /// <param name="workingDirectory">工作目录</param>
    /// <param name="projectName">项目名称</param>
    /// <param name="serviceName">服务名称</param>
    /// <param name="tail">获取最后多少行</param>
    /// <returns>执行结果</returns>
    Task<ComposeExecutionResult> LogsAsync(
        string workingDirectory,
        string projectName,
        string serviceName,
        int tail = 100);

    /// <summary>
    /// 执行 docker compose up --scale 命令扩缩容服务
    /// </summary>
    /// <param name="workingDirectory">工作目录</param>
    /// <param name="projectName">项目名称</param>
    /// <param name="serviceName">服务名称</param>
    /// <param name="replicas">目标副本数</param>
    /// <param name="onOutput">输出回调</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>执行结果</returns>
    Task<ComposeExecutionResult> ScaleAsync(
        string workingDirectory,
        string projectName,
        string serviceName,
        int replicas,
        Action<string>? onOutput = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 执行 docker compose config 命令验证配置
    /// </summary>
    /// <param name="workingDirectory">工作目录</param>
    /// <returns>执行结果</returns>
    Task<ComposeExecutionResult> ConfigAsync(string workingDirectory);

    /// <summary>
    /// 执行任意 docker compose 命令
    /// </summary>
    /// <param name="workingDirectory">工作目录</param>
    /// <param name="arguments">命令参数</param>
    /// <param name="onOutput">输出回调</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>执行结果</returns>
    Task<ComposeExecutionResult> ExecuteAsync(
        string workingDirectory,
        string[] arguments,
        Action<string>? onOutput = null,
        CancellationToken cancellationToken = default);
}
