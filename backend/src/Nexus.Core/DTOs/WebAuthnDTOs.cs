namespace Nexus.Core.DTOs;

/// <summary>
/// Passkey 凭据 DTO
/// </summary>
public record PasskeyCredentialDto
{
    public string Id { get; init; } = string.Empty;
    public string CredentialId { get; init; } = string.Empty;
    public string? Nickname { get; init; }
    public long SignCount { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? LastUsedAt { get; init; }
}
