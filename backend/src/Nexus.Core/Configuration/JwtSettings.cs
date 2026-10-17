namespace Nexus.Core.Configuration;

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
    /// JWT 密钥
    /// </summary>
    public string Secret { get; set; } = string.Empty;

    /// <summary>
    /// 签发者
    /// </summary>
    public string Issuer { get; set; } = string.Empty;

    /// <summary>
    /// 受众
    /// </summary>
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
