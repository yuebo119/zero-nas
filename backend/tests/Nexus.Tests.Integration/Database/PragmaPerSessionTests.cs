using System.Runtime.CompilerServices;
using FluentAssertions;
using Nexus.Core.Configuration;
using Nexus.Core.Data;
using Nexus.Infrastructure.Data;
using PalORM;
using PalORM.Sqlite;

namespace Nexus.Tests.Integration.Database;

/// <summary>
/// 每会话 PRAGMA：database.json 的连接级设置必须对连接池里每个物理连接生效，
/// 而不是只作用于启动时那一个会话。
/// <para>
/// 回归背景（PalORM 7.1.0 实测，7.8.0 复测仍存在）：<c>DataSessionPool.RentAsync</c> 在租出时无条件重跑
/// Provider 初始化，把 <c>SessionSetupSql</c> 应用的连接级 PRAGMA 覆盖为 Provider 默认值。
/// 生产与测试统一经 <see cref="PalSessionPool"/> 租出会话，本测试锁定该适配层：
/// 新建连接与复用连接（归还后再租）都必须带自定义 PRAGMA。
/// </para>
/// </summary>
public class PragmaPerSessionTests
{
    [Fact]
    public async Task SessionSetupSql_ShouldApplyToEveryPooledConnection()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"nexus_pragma_{Guid.NewGuid():N}.db");
        var settings = new PragmaSettings
        {
            BusyTimeoutMs = 4321,
            CacheSizeKb = -12345,
            ForeignKeys = true
        };
        var sql = SqlitePragmaInitializer.BuildSessionSetupSql(settings);
        sql.Should().Contain("PRAGMA cache_size=-12345").And.Contain("PRAGMA busy_timeout=4321");
        sql.Should().NotContain("journal_mode", "WAL 属于文件头持久化设置，不应每会话执行");

        await using var pool = PalSessionPool.Create(
            new DbOptions
            {
                ConnectionString = $"DataSource={dbFile}",
                SessionSetupSql = sql
            }, maxIdleSize: 4);

        try
        {
            // 同时租三个会话：池里至少有两个不同的物理连接，都要带上自定义 PRAGMA
            await using (var s1 = await pool.RentAsync())
            await using (var s2 = await pool.RentAsync())
            await using (var s3 = await pool.RentAsync())
            {
                foreach (var session in new[] { s1, s2, s3 })
                {
                    var cacheSize = await session.ScalarAsync<long>(
                        FormattableStringFactory.Create("PRAGMA cache_size", []), false);
                    cacheSize.Should().Be(-12345, "每个池化连接都应执行 SessionSetupSql");
                }
            }

            // 归还后重新租出（复用池中会话与物理连接）：PRAGMA 必须仍然生效
            await using (var reused = await pool.RentAsync())
            {
                var cacheSize = await reused.ScalarAsync<long>(
                    FormattableStringFactory.Create("PRAGMA cache_size", []), false);
                cacheSize.Should().Be(-12345, "复用租期也要重放 SessionSetupSql");
            }
        }
        finally
        {
            try { File.Delete(dbFile); } catch (IOException) { }
        }
    }
}
