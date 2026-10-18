using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 外网访问服务接口（frpc 反向代理管理）
/// 解决无公网 IP 场景的外网访问（市场第一购买动因）
/// </summary>
public interface IRemoteAccessService
{
    /// <summary>当前状态（是否配置/是否运行/配置文件路径）</summary>
    Task<RemoteAccessStatus> GetStatusAsync(CancellationToken ct = default);

    /// <summary>保存 frpc 配置（不自动启动）</summary>
    Task SaveConfigAsync(RemoteAccessConfig config, CancellationToken ct = default);

    /// <summary>生成 frpc.toml 内容（纯函数，便于测试）</summary>
    string GenerateConfigToml(RemoteAccessConfig config);

    /// <summary>启动 frpc（配置缺失或已运行时抛异常）</summary>
    Task StartAsync(CancellationToken ct = default);

    /// <summary>停止 frpc（进程树杀掉）</summary>
    Task StopAsync(CancellationToken ct = default);
}

/// <summary>
/// frpc 配置
/// </summary>
public record RemoteAccessConfig
{
    /// <summary>frps 服务器地址</summary>
    public string ServerAddr { get; init; } = string.Empty;

    /// <summary>frps 通信端口（默认 7000）</summary>
    public int ServerPort { get; init; } = 7000;

    /// <summary>认证令牌</summary>
    public string Token { get; init; } = string.Empty;

    /// <summary>暴露的本地端口（Nexus 后端，默认 5000）</summary>
    public int LocalPort { get; init; } = 5000;

    /// <summary>远端端口（frps 上映射的端口）</summary>
    public int RemotePort { get; init; } = 5000;

    /// <summary>frpc 可执行文件路径（默认在 PATH 中找 frpc）</summary>
    public string FrpcPath { get; init; } = "frpc";
}

/// <summary>
/// 外网访问状态
/// </summary>
public record RemoteAccessStatus(
    bool Configured,
    bool Running,
    string ConfigPath,
    string? LastError,
    RemoteAccessConfig? Config);
