using System.Runtime.CompilerServices;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// WebAuthn 凭据仓储实现（PalORM）
/// </summary>
public class WebAuthnRepository(DataSessionPool<SqliteProvider> pool) : IWebAuthnRepository
{
    private readonly DataSessionPool<SqliteProvider> _pool = pool;

    public async Task<WebAuthnCredential> CreateAsync(WebAuthnCredential credential, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.InsertAsync(credential, ct);
        return credential;
    }

    public async Task<List<WebAuthnCredential>> GetByUserAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        return await db.From<WebAuthnCredential>()
            .Where($"UserId = {userId}")
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<WebAuthnCredential?> GetByCredentialIdAsync(string credentialIdBase64Url, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var rows = await db.From<WebAuthnCredential>()
            .Where($"CredentialId = {credentialIdBase64Url}")
            .ToListAsync(ct);
        return rows.FirstOrDefault();
    }

    public async Task<bool> ExistsByCredentialIdAsync(string credentialIdBase64Url, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        var count = await db.CountAsync<WebAuthnCredential>(
            FormattableStringFactory.Create("CredentialId = {0}", credentialIdBase64Url));
        return count > 0;
    }

    public async Task<WebAuthnCredential> UpdateAsync(WebAuthnCredential credential, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.UpdateAsync(credential, ct);
        return credential;
    }

    public async Task DeleteAsync(string id, string userId, CancellationToken ct = default)
    {
        await using var db = await _pool.RentAsync(ct);
        await db.ExecuteAsync(
            FormattableStringFactory.Create(
                "DELETE FROM WebAuthnCredentials WHERE Id = {0} AND UserId = {1}", id, userId),
            ct);
    }
}
