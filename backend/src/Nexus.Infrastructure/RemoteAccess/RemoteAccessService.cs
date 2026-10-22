using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Nexus.Core.Interfaces;

namespace Nexus.Infrastructure.RemoteAccess;

/// <summary>
/// 外网访问服务（frpc 管理）
/// 配置存系统设置（remoteAccess.config JSON），frpc.toml 生成到 &lt;data&gt;/frpc/ 目录
/// </summary>
public class RemoteAccessService(
    ISettingsService settingsService,
    ILogger<RemoteAccessService> logger) : IRemoteAccessService
{
    private const string ConfigSettingKey = "remoteAccess.config";
    private const string ProxyName = "nexus-web";

    private static readonly Lock ProcessLock = new();
    private static Process? _frpcProcess;
    private static string? _lastError;

    private readonly ISettingsService _settingsService = settingsService;
    private readonly ILogger<RemoteAccessService> _logger = logger;

    public async Task<RemoteAccessStatus> GetStatusAsync(CancellationToken ct = default)
    {
        var config = await LoadConfigAsync(ct);
        var configPath = GetConfigPath();

        return new RemoteAccessStatus(
            Configured: config != null,
            Running: IsRunning(),
            ConfigPath: configPath,
            LastError: _lastError,
            Config: config);
    }

    public async Task SaveConfigAsync(RemoteAccessConfig config, CancellationToken ct = default)
    {
        ValidateConfig(config);
        await _settingsService.SetSettingAsync(ConfigSettingKey, JsonSerializer.Serialize(config));

        // 配置变更后立即重写 frpc.toml（运行中的 frpc 需重启生效）
        var toml = GenerateConfigToml(config);
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(GetConfigPath())!);
        await File.WriteAllTextAsync(GetConfigPath(), toml, ct);

        _logger.LogInformation("frpc 配置已保存: {ServerAddr}:{ServerPort}", config.ServerAddr, config.ServerPort);
    }

    public string GenerateConfigToml(RemoteAccessConfig config)
    {
        // frpc v0.53+ TOML 格式（已对照 fatedier/frp 官方示例核实）
        var builder = new StringBuilder();
        builder.AppendLine("# Nexus NAS 外网访问配置（由系统自动生成，请勿手改）");
        builder.AppendLine($"serverAddr = \"{EscapeToml(config.ServerAddr)}\"");
        builder.AppendLine($"serverPort = {config.ServerPort}");
        builder.AppendLine();
        builder.AppendLine("auth.method = \"token\"");
        builder.AppendLine($"auth.token = \"{EscapeToml(config.Token)}\"");
        builder.AppendLine();
        builder.AppendLine("[[proxies]]");
        builder.AppendLine($"name = \"{ProxyName}\"");
        builder.AppendLine("type = \"tcp\"");
        builder.AppendLine("localIP = \"127.0.0.1\"");
        builder.AppendLine($"localPort = {config.LocalPort}");
        builder.AppendLine($"remotePort = {config.RemotePort}");

        return builder.ToString();
    }

    public async Task StartAsync(CancellationToken ct = default)
    {
        var config = await LoadConfigAsync(ct)
            ?? throw new InvalidOperationException("frpc 配置不存在，请先保存配置");

        ValidateConfig(config);

        if (IsRunning())
        {
            throw new InvalidOperationException("frpc 已在运行");
        }

        var configPath = GetConfigPath();
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(configPath)!);
        await File.WriteAllTextAsync(configPath, GenerateConfigToml(config), ct);

        var startInfo = CreateStartInfo(config.FrpcPath, configPath);

        try
        {
            var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("frpc 启动失败（进程未创建）");

            lock (ProcessLock)
            {
                _frpcProcess = process;
            }

            _lastError = null;

            // 异步读取输出到日志（防止管道缓冲打满）
            _ = Task.Run(async () =>
            {
                var output = await process.StandardOutput.ReadToEndAsync();
                var error = await process.StandardError.ReadToEndAsync();
                if (!string.IsNullOrWhiteSpace(output))
                {
                    _logger.LogInformation("frpc 输出: {Output}", output);
                }
                if (!string.IsNullOrWhiteSpace(error))
                {
                    _logger.LogWarning("frpc 错误输出: {Error}", error);
                    _lastError = error;
                }
            }, ct);

            _logger.LogInformation("frpc 已启动: PID={ProcessId}", process.Id);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            _lastError = ex.Message;
            _logger.LogError(ex, "frpc 启动失败（是否已安装 frpc 并在 PATH 中？）");
            throw new InvalidOperationException(
                $"frpc 启动失败：{ex.Message}。请确认已安装 frp 客户端并在设置中配置了正确的可执行文件路径。");
        }
    }

    public Task StopAsync(CancellationToken ct = default)
    {
        Process? process;
        lock (ProcessLock)
        {
            process = _frpcProcess;
            _frpcProcess = null;
        }

        if (process is { HasExited: false })
        {
            try
            {
                process.Kill(entireProcessTree: true);
                _logger.LogInformation("frpc 已停止: PID={ProcessId}", process.Id);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "停止 frpc 失败");
            }
        }

        return Task.CompletedTask;
    }

    private async Task<RemoteAccessConfig?> LoadConfigAsync(CancellationToken ct)
    {
        var json = await _settingsService.GetSettingAsync(ConfigSettingKey, string.Empty);
        if (string.IsNullOrWhiteSpace(json)) return null;

        try
        {
            return JsonSerializer.Deserialize<RemoteAccessConfig>(json);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "frpc 配置解析失败");
            return null;
        }
    }

    private static bool IsRunning()
    {
        lock (ProcessLock)
        {
            return _frpcProcess is { HasExited: false };
        }
    }

    private static string GetConfigPath() =>
        Path.Combine(
            Environment.GetEnvironmentVariable("NEXUS_DATA_PATH")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "NexusData"),
            "frpc", "frpc.toml");

    /// <summary>
    /// 构造 frpc 启动信息。
    /// 用 ArgumentList 而不是手拼 `-c "路径"`：手拼时路径里出现引号或空格就会破坏
    /// 参数边界（数据目录来自环境变量，不能假定不含特殊字符）。
    /// </summary>
    internal static ProcessStartInfo CreateStartInfo(string frpcPath, string configPath)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = frpcPath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add(configPath);
        return startInfo;
    }

    private static void ValidateConfig(RemoteAccessConfig config)
    {
        if (string.IsNullOrWhiteSpace(config.ServerAddr))
        {
            throw new ArgumentException("frps 服务器地址不能为空");
        }

        if (config.ServerPort is < 1 or > 65535)
        {
            throw new ArgumentException("服务器端口必须在 1 到 65535 之间");
        }

        if (string.IsNullOrWhiteSpace(config.Token))
        {
            throw new ArgumentException("认证令牌不能为空");
        }

        if (config.LocalPort is < 1 or > 65535 || config.RemotePort is < 1 or > 65535)
        {
            throw new ArgumentException("本地/远端端口必须在 1 到 65535 之间");
        }
    }

    private static string EscapeToml(string value) =>
        value.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
