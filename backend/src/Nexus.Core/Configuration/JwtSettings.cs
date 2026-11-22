namespace Nexus.Core.Configuration;

using System.ComponentModel.DataAnnotations;

/// <summary>
/// JWT 配置选项
/// </summary>
public class JwtSettings
{
    /// <summary>
    /// 配置节名称
    /// </summary>
    public const string SectionName = "Jwt";

    /// <summary>
    /// 随仓库分发的示例密钥。生产环境若仍使用它，等于所有部署共享同一签名密钥。
    /// Program.cs 会在非开发环境显式拒绝启动。
    /// </summary>
    public const string InsecureDefaultSecret =
        "NexusNAS-Super-Secret-Key-For-JWT-Token-Generation-2024-Must-Be-At-Least-256-Bits";

    /// <summary>
    /// JWT 密钥（HMAC-SHA256 签名密钥）。
    /// 必须至少 32 字节：ValidateDataAnnotations 只有在属性上标了特性才会真正校验，
    /// 之前没有任何标注，所以 ValidateOnStart 实际上什么都不检查。
    /// </summary>
    [Required(ErrorMessage = "Jwt:Secret 未配置")]
    [MinLength(32, ErrorMessage = "Jwt:Secret 长度必须不少于 32 个字符")]
    public string Secret { get; set; } = string.Empty;

    /// <summary>
    /// 签发者
    /// </summary>
    [Required(ErrorMessage = "Jwt:Issuer 未配置")]
    public string Issuer { get; set; } = string.Empty;

    /// <summary>
    /// 受众
    /// </summary>
    [Required(ErrorMessage = "Jwt:Audience 未配置")]
    public string Audience { get; set; } = string.Empty;

    /// <summary>
    /// Access Token 过期时间（分钟）
    /// </summary>
    public int AccessTokenExpirationMinutes { get; set; } = 60;

    /// <summary>
    /// Refresh Token 过期时间（天）
    /// </summary>
    public int RefreshTokenExpirationDays { get; set; } = 7;

    /// <summary>
    /// 登录勾选"记住我"时 Refresh Token 的过期时间（天）。
    /// 默认 14 天，为此前硬编码的 RefreshTokenExpirationDays * 2 的等价配置化
    /// </summary>
    public int RememberMeRefreshTokenExpirationDays { get; set; } = 14;
}
