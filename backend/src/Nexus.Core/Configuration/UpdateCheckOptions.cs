namespace Nexus.Core.Configuration;

/// <summary>
/// 升级检测与升级包下载配置（配置节 <c>UpdateCheck</c>，可用环境变量 <c>UpdateCheck__*</c> 覆盖）。
/// </summary>
public sealed class UpdateCheckOptions
{
    public const string SectionName = "UpdateCheck";

    /// <summary>是否启用 GitHub 发布版本检查与升级包下载</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>GitHub 仓库（<c>owner/repo</c>）</summary>
    public string Repository { get; set; } = "yuebo119/zero-nas";

    /// <summary>是否把预发布（prerelease）纳入候选版本</summary>
    public bool IncludePrereleases { get; set; }

    /// <summary>后台自动检查间隔（分钟），最小 1</summary>
    public int CheckIntervalMinutes { get; set; } = 360;

    /// <summary>启动后是否自动检查一次</summary>
    public bool AutoCheckOnStartup { get; set; } = true;

    /// <summary>GitHub API 基址（GitHub Enterprise 可改为企业域名 API）</summary>
    public string ApiBaseUrl { get; set; } = "https://api.github.com";

    /// <summary>可选 GitHub Token（提高 API 限流额度，不写入日志）</summary>
    public string? GitHubToken { get; set; }

    /// <summary>单次 GitHub API 请求超时（秒）</summary>
    public int RequestTimeoutSeconds { get; set; } = 15;

    /// <summary>升级包最大允许下载字节数（默认 512MB）</summary>
    public long MaxDownloadBytes { get; set; } = 512L * 1024 * 1024;

    /// <summary>升级包保存目录；留空时为 <c>{NEXUS_DATA_PATH}/updates</c></summary>
    public string? DownloadDirectory { get; set; }
}
