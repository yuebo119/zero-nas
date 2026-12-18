using System.Runtime.CompilerServices;
using FluentAssertions;
using PalORM;
using PalORM.Sqlite;
using Nexus.Infrastructure.Data;

namespace Nexus.Tests.Integration.Database;

/// <summary>
/// PalSessionPool 适配层契约：租出后重放 SessionSetupSql（PalORM 6.7+ 池租出会覆盖 Provider
/// 默认 PRAGMA 的上游回归，7.8.0 复测仍存在），失败时会话不得以半初始化状态返池。
/// </summary>
public class PalSessionPoolTests
{
    [Fact]
    public async Task RentAsync_WithoutSessionSetupSql_LeavesProviderDefaults()
    {
        var dbFile = CreateTempDb();
        await using var pool = PalSessionPool.Create(
            new DbOptions { ConnectionString = $"DataSource={dbFile}" }, maxIdleSize: 2);

        try
        {
            await using var session = await pool.RentAsync();
            var cacheSize = await session.ScalarAsync<long>(
                FormattableStringFactory.Create("PRAGMA cache_size", []), false);

            // 未配置 SessionSetupSql 时包装层不额外执行任何 PRAGMA，值为 Provider 默认（-2000，即 2MB；
            // PalORM 7.2.0 起 SQLite 每连接页缓存由 64MB 下调为引擎默认 2MB）
            cacheSize.Should().Be(-2000, "包装层在未配置 SessionSetupSql 时不应注入额外命令");
        }
        finally
        {
            DeleteTempDb(dbFile);
        }
    }

    [Fact]
    public async Task RentAsync_WhenSetupSqlFails_ThrowsAndDoesNotReturnSessionToPool()
    {
        var dbFile = CreateTempDb();
        await using var pool = PalSessionPool.Create(
            new DbOptions
            {
                ConnectionString = $"DataSource={dbFile}",
                SessionSetupSql = "THIS IS NOT VALID SQL;"
            }, maxIdleSize: 2);

        try
        {
            var act = async () =>
            {
                await using var _ = await pool.RentAsync();
            };
            await act.Should().ThrowAsync<Exception>("无效 SessionSetupSql 必须让租出失败");

            // 失败会话不得进入空闲池（PalORM CreateAsync 失败时自行 TearDown；
            // 包装层 catch 再关闭连接兜底），池保持可观测的干净状态。
            pool.IdleCount.Should().Be(0, "初始化失败的会话不应返池");
        }
        finally
        {
            DeleteTempDb(dbFile);
        }
    }

    private static string CreateTempDb()
        => Path.Combine(Path.GetTempPath(), $"nexus_palpool_{Guid.NewGuid():N}.db");

    private static void DeleteTempDb(string dbFile)
    {
        try { File.Delete(dbFile); } catch (IOException) { }
    }
}
