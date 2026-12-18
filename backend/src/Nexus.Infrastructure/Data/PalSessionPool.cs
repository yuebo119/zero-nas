using System.Data.Common;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Infrastructure.Data;

/// <summary>
/// PalORM 会话池的 PRAGMA 适配包装（单一事实源：所有数据访问经此租出会话）。
/// <para>
/// 回归背景（PalORM 7.1.0 实测，7.8.0 复测仍存在）：<c>DataSessionPool.RentAsync</c> 在租出时无条件调用
/// Provider 初始化（PrepareForRentAsync），而 <c>DbOptions.SessionSetupSql</c> 只在会话自身
/// 被标脏时执行。新建会话路径 CreateAsync 先执行 SessionSetupSql、随后 PrepareForRentAsync
/// 重新完整初始化，把 cache_size 等连接级 PRAGMA 覆盖回 Provider 默认值（-65536），
/// 导致 database.json 的调优配置在池化形态下不生效（PragmaPerSessionTests 锁定）。
/// </para>
/// <para>
/// 本包装在每次租出后重新执行同一组 SessionSetupSql。执行走
/// <see cref="DataSession{TProvider}.GetRawConnection"/>（逃生舱，绕过查询管线与拦截器），
/// 该调用会把句柄标脏，下次租出由 PalORM 自身再执行一次 SessionSetupSql——幂等，
/// 多一次实测 ~8.6µs 的 PRAGMA 往返，换取配置确定生效。
/// </para>
/// </summary>
public sealed class PalSessionPool : IAsyncDisposable
{
    private readonly DataSessionPool<SqliteProvider> _inner;
    private readonly string? _sessionSetupSql;
    private readonly int _commandTimeoutSeconds;

    private PalSessionPool(DataSessionPool<SqliteProvider> inner, string? sessionSetupSql, int commandTimeoutSeconds)
    {
        _inner = inner;
        _sessionSetupSql = sessionSetupSql;
        _commandTimeoutSeconds = commandTimeoutSeconds;
    }

    /// <summary>创建会话池。签名与 <c>DataSessionPool.Create</c> 对齐，
    /// SessionSetupSql 取自 <paramref name="options"/>。</summary>
    public static PalSessionPool Create(DbOptions options, int maxIdleSize = 16)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new PalSessionPool(
            DataSessionPool<SqliteProvider>.Create(options, maxIdleSize),
            options.SessionSetupSql,
            Math.Max(1, (int)options.CommandTimeout.TotalSeconds));
    }

    /// <summary>空闲会话数——诊断观测点（瞬时值）。</summary>
    public int IdleCount => _inner.IdleCount;

    /// <summary>租出会话；配置过 SessionSetupSql 时在返回前重新应用（连接级 PRAGMA 每租期生效）。</summary>
    public async ValueTask<DataSession<SqliteProvider>> RentAsync(CancellationToken ct = default)
    {
        var session = await _inner.RentAsync(ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(_sessionSetupSql))
        {
            return session;
        }

        try
        {
            DbConnection connection = session.GetRawConnection();
            await using DbCommand command = connection.CreateCommand();
            command.CommandTimeout = _commandTimeoutSeconds;
            command.CommandText = _sessionSetupSql;
            await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
        catch
        {
            // 初始化失败：关闭物理连接。池化会话的 DisposeAsync 是归还而非销毁，
            // 直接 Dispose 会把未应用 PRAGMA 的半初始化会话带回池；关闭连接后
            // 下次租出时 PalORM 的 IsConnectionHealthyForRent 判定不健康并丢弃重建。
            try
            {
                session.GetRawConnection().Close();
            }
            catch
            {
                // 关闭失败不覆盖原始异常。
            }

            throw;
        }

        return session;
    }

    public ValueTask DisposeAsync() => _inner.DisposeAsync();
}
