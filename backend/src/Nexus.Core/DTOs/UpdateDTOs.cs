namespace Nexus.Core.DTOs;

/// <summary>GitHub Release 附件</summary>
public record UpdateReleaseAssetDto(
    string Name,
    long Size,
    string? DownloadUrl,
    string? Digest);

/// <summary>GitHub Release 信息（含升级包选择结果）</summary>
public record UpdateReleaseDto(
    /// <summary>规范化的 SemVer 版本号（不带 v 前缀）</summary>
    string Version,
    string TagName,
    string Name,
    /// <summary>Release 正文（Markdown 文本）</summary>
    string? Notes,
    DateTime? PublishedAt,
    string HtmlUrl,
    bool Prerelease,
    /// <summary>升级包文件名；优先使用发布附件，其次 GitHub 源码归档</summary>
    string? PackageName,
    /// <summary>升级包下载地址</summary>
    string? PackageUrl,
    long? PackageSize,
    /// <summary>发布附件的 GitHub 摘要（形如 <c>sha256:...</c>；源码归档为 null）</summary>
    string? PackageDigest,
    /// <summary>asset（发布附件）或 source-archive（GitHub 源码归档）</summary>
    string? PackageSource,
    IReadOnlyList<UpdateReleaseAssetDto> Assets);

/// <summary>升级包下载/校验进度</summary>
public record UpdateDownloadProgressDto(
    /// <summary>idle/downloading/verifying/completed/failed/cancelled</summary>
    string State,
    string? Version,
    string? FileName,
    long DownloadedBytes,
    long TotalBytes,
    double Percent,
    string Message,
    string? Error,
    string? SavedPath,
    /// <summary>下载完成后计算的 SHA-256（十六进制小写）</summary>
    string? Sha256,
    /// <summary>是否与发布摘要（GitHub asset digest）比对一致</summary>
    bool Verified,
    /// <summary>release-digest（与发布摘要比对）或 computed（仅计算校验值）</summary>
    string? ChecksumSource,
    DateTime? StartedAt,
    DateTime? CompletedAt);

/// <summary>升级步骤（id 由前端映射本地化标题与说明，Commands 为可执行命令）</summary>
public record UpdateUpgradeStepDto(string Id, IReadOnlyList<string> Commands);

/// <summary>运行环境与升级目录信息</summary>
public record UpdateEnvironmentDto(
    /// <summary>docker 或 native</summary>
    string DeploymentMode,
    /// <summary>windows/linux/macos/unknown</summary>
    string OperatingSystem,
    string Architecture,
    string DataDirectory,
    string UpdateDirectory);

/// <summary>更新检测状态（状态查询与手动检查共用）</summary>
public record UpdateStatusDto(
    string CurrentVersion,
    bool Enabled,
    bool UpdateAvailable,
    bool Checking,
    DateTime? CheckedAt,
    string Repository,
    bool IncludePrereleases,
    int CheckIntervalMinutes,
    UpdateReleaseDto? LatestRelease,
    string? Error,
    UpdateEnvironmentDto Environment,
    IReadOnlyList<UpdateUpgradeStepDto> UpgradeSteps,
    UpdateDownloadProgressDto Download);

/// <summary>升级脚本（按当前部署环境与平台生成）</summary>
public record UpdateUpgradeScriptDto(string FileName, string Content, string DeploymentMode, string Version);
