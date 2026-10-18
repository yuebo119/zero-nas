using PalORM;

namespace Nexus.Core.Entities;

/// <summary>
/// WebAuthn/FIDO2 凭据实体（Passkey）
/// </summary>
[Table("WebAuthnCredentials")]
[Index("IX_WebAuthnCredentials_UserId", nameof(UserId))]
public partial class WebAuthnCredential
{
    [Key(AutoIncrement = false)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>所属用户 ID</summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>凭据 ID（Base64Url，WebAuthn 规范编码）</summary>
    public string CredentialId { get; set; } = string.Empty;

    /// <summary>公钥（Base64，Fido2 MakeNewCredential 返回的 COSE 公钥）</summary>
    public string PublicKey { get; set; } = string.Empty;

    /// <summary>签名计数器（防克隆；0 表示认证器不支持）</summary>
    public long SignCount { get; set; }

    /// <summary>用户昵称（如「YubiKey 5」）</summary>
    public string? Nickname { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastUsedAt { get; set; }
}
