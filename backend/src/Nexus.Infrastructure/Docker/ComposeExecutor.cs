// Nexus.Infrastructure/Docker/ComposeExecutor.cs
// Docker Compose CLI 执行器实现

using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.Docker;

/// <summary>
/// Docker Compose CLI 执行器实现
/// 封装 docker compose 命令行调用
/// </summary>
public class ComposeExecutor(ILogger<ComposeExecutor> logger) : IComposeExecutor
{
    private readonly ILogger<ComposeExecutor> _logger = logger;
    
    // docker compose 命令（新版 Docker 使用 docker compose，旧版使用 docker-compose）
    private const string DockerComposeCommand = "docker";
    private static readonly string[] ComposeSubCommand = ["compose"];

    /// <inheritdoc />
    public async Task<bool> IsAvailableAsync()
    {
        try
        {
            var result = await ExecuteAsync(".", ["version"], cancellationToken: default);
            return result.Success && result.Output.Contains("Docker Compose");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "检查 docker compose 可用性失败");
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<string> GetVersionAsync()
    {
        var result = await ExecuteAsync(".", ["version", "--short"], cancellationToken: default);
        return result.Success ? result.Output.Trim() : "unknown";
    }

    /// <inheritdoc />
    public async Task<ComposeExecutionResult> UpAsync(
        string workingDirectory,
        string projectName,
        Action<string>? onOutput = null,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "-p", projectName, "up", "-d", "--remove-orphans" };
        return await ExecuteAsync(workingDirectory, [.. args], onOutput, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ComposeExecutionResult> DownAsync(
        string workingDirectory,
        string projectName,
        Action<string>? onOutput = null,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "-p", projectName, "down", "--remove-orphans" };
        return await ExecuteAsync(workingDirectory, [.. args], onOutput, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ComposeExecutionResult> PsAsync(string workingDirectory, string projectName)
    {
        var args = new List<string> { "-p", projectName, "ps", "--format", "json" };
        return await ExecuteAsync(workingDirectory, [.. args]);
    }

    /// <inheritdoc />
    public async Task<ComposeExecutionResult> LogsAsync(
        string workingDirectory,
        string projectName,
        string serviceName,
        int tail = 100)
    {
        var args = new List<string> { "-p", projectName, "logs", "--tail", tail.ToString(), serviceName };
        return await ExecuteAsync(workingDirectory, [.. args]);
    }

    /// <inheritdoc />
    public async Task<ComposeExecutionResult> ScaleAsync(
        string workingDirectory,
        string projectName,
        string serviceName,
        int replicas,
        Action<string>? onOutput = null,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "-p", projectName, "up", "-d", "--scale", $"{serviceName}={replicas}" };
        return await ExecuteAsync(workingDirectory, [.. args], onOutput, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ComposeExecutionResult> ConfigAsync(string workingDirectory)
    {
        var args = new List<string> { "config", "--quiet" };
        return await ExecuteAsync(workingDirectory, [.. args]);
    }

    /// <inheritdoc />
    // 默认超时时间：防止 Docker 进程挂起导致永久等待
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(5);

    public async Task<ComposeExecutionResult> ExecuteAsync(
        string workingDirectory,
        string[] arguments,
        Action<string>? onOutput = null,
        CancellationToken cancellationToken = default)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(DefaultTimeout);
        var linkedToken = timeoutCts.Token;

        var stopwatch = Stopwatch.StartNew();
        var outputBuilder = new StringBuilder();
        var errorBuilder = new StringBuilder();

        // 构建完整的命令参数：docker compose [arguments]
        var fullArgs = ComposeSubCommand.Concat(arguments).ToArray();
        var argsForLog = FormatArgsForLog(fullArgs);

        _logger.LogDebug("执行命令: {Command} {Args} 在目录: {WorkingDirectory}", 
            DockerComposeCommand, argsForLog, workingDirectory);

        try
        {
            using var process = new Process
            {
                StartInfo = CreateStartInfo(workingDirectory, fullArgs),
                EnableRaisingEvents = true
            };

            // 异步读取输出
            process.OutputDataReceived += (sender, e) =>
            {
                if (e.Data != null)
                {
                    outputBuilder.AppendLine(e.Data);
                    onOutput?.Invoke(e.Data);
                }
            };

            process.ErrorDataReceived += (sender, e) =>
            {
                if (e.Data != null)
                {
                    errorBuilder.AppendLine(e.Data);
                    // 某些 docker compose 输出会写入 stderr，也通过回调传递
                    onOutput?.Invoke(e.Data);
                }
            };

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            // 等待进程完成或取消
            try
            {
                await process.WaitForExitAsync(linkedToken);
            }
            catch (OperationCanceledException)
            {
                // 取消时尝试终止进程
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch
                {
                    // 忽略终止进程时的错误
                }
                throw;
            }

            stopwatch.Stop();

            var exitCode = process.ExitCode;
            var output = outputBuilder.ToString();
            var error = errorBuilder.ToString();
            var success = exitCode == 0;

            if (!success)
            {
                _logger.LogWarning("命令执行失败: {Command} {Args}, 退出码: {ExitCode}, 错误: {Error}",
                    DockerComposeCommand, argsForLog, exitCode, error);
            }
            else
            {
                _logger.LogDebug("命令执行成功: {Command} {Args}, 耗时: {Duration}ms",
                    DockerComposeCommand, argsForLog, stopwatch.ElapsedMilliseconds);
            }

            return new ComposeExecutionResult(
                Success: success,
                ExitCode: exitCode,
                Output: output,
                Error: error,
                Duration: stopwatch.Elapsed
            );
        }
        catch (OperationCanceledException)
        {
            stopwatch.Stop();
            _logger.LogInformation("命令被取消: {Command} {Args}", DockerComposeCommand, argsForLog);
            
            return new ComposeExecutionResult(
                Success: false,
                ExitCode: -1,
                Output: outputBuilder.ToString(),
                Error: "操作被取消",
                Duration: stopwatch.Elapsed
            );
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "执行命令时发生异常: {Command} {Args}", DockerComposeCommand, argsForLog);
            
            return new ComposeExecutionResult(
                Success: false,
                ExitCode: -1,
                Output: outputBuilder.ToString(),
                Error: ex.Message,
                Duration: stopwatch.Elapsed
            );
        }
    }

    #region 辅助方法

    /// <summary>
    /// 构造进程启动信息。
    ///
    /// 必须用 <see cref="ProcessStartInfo.ArgumentList"/> 逐个传参，不能把参数拼成一个
    /// 字符串塞进 <see cref="ProcessStartInfo.Arguments"/>：后者由运行时按空格重新切分，
    /// 服务名/项目名里出现空格就能注入额外的 docker compose 参数
    /// （例如 serviceName="web --remove-orphans"）。
    /// ArgumentList 会按系统规则逐参数转义，传入值原样成为一个 argv 元素。
    /// </summary>
    internal static ProcessStartInfo CreateStartInfo(string workingDirectory, IReadOnlyList<string> fullArgs)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = DockerComposeCommand,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        // 确保 docker 输出不使用颜色代码
        startInfo.Environment["DOCKER_CLI_HINTS"] = "false";
        startInfo.Environment["COMPOSE_ANSI"] = "never";

        foreach (var arg in fullArgs)
        {
            startInfo.ArgumentList.Add(arg);
        }

        return startInfo;
    }

    /// <summary>
    /// 生成用于日志的参数串：控制字符（换行、回车等）替换为空格，
    /// 含空白的参数加引号，整体截断到 300 字符，避免日志被注入换行或被超长参数淹没。
    /// </summary>
    internal static string FormatArgsForLog(IReadOnlyList<string> fullArgs)
    {
        var parts = fullArgs.Select(arg =>
        {
            var cleaned = new string([.. arg.Select(c => char.IsControl(c) ? ' ' : c)]);
            return cleaned.Any(char.IsWhiteSpace) ? $"\"{cleaned}\"" : cleaned;
        });

        var text = string.Join(' ', parts);
        return text.Length <= 300 ? text : text[..300] + "...";
    }

    /// <summary>
    /// 构建项目特定的命令参数
    /// </summary>
    /// <param name="projectName">项目名称</param>
    /// <param name="command">子命令</param>
    /// <param name="additionalArgs">额外参数</param>
    /// <returns>完整的参数数组</returns>
    public static string[] BuildProjectArgs(string projectName, string command, params string[] additionalArgs)
    {
        var args = new List<string> { "-p", projectName, command };
        args.AddRange(additionalArgs);
        return [.. args];
    }

    /// <summary>
    /// 验证项目名称是否有效
    /// </summary>
    /// <param name="projectName">项目名称</param>
    /// <returns>是否有效</returns>
    public static bool IsValidProjectName(string projectName)
    {
        if (string.IsNullOrWhiteSpace(projectName))
            return false;

        // Docker Compose 项目名称只能包含小写字母、数字和连字符
        return projectName.All(c => char.IsLetterOrDigit(c) || c == '-' || c == '_');
    }

    /// <summary>
    /// 规范化项目名称
    /// </summary>
    /// <param name="name">原始名称</param>
    /// <returns>规范化后的名称</returns>
    public static string NormalizeProjectName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "project";

        // 转换为小写，替换空格和特殊字符为连字符
        var normalized = name.ToLowerInvariant()
            .Replace(' ', '-')
            .Replace('_', '-');

        // 移除非法字符
        normalized = new string([.. normalized.Where(c => char.IsLetterOrDigit(c) || c == '-')]);

        // 移除连续的连字符
        while (normalized.Contains("--"))
        {
            normalized = normalized.Replace("--", "-");
        }

        // 移除首尾的连字符
        normalized = normalized.Trim('-');

        return string.IsNullOrEmpty(normalized) ? "project" : normalized;
    }

    #endregion
}
