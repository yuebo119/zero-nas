using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.API.Extensions;
using Nexus.Core.Configuration;
using Nexus.Core.Data;
using Nexus.Infrastructure.Jobs;
using PalORM;
using PalORM.Sqlite;
using System.Runtime.CompilerServices;

namespace Nexus.Tests.Integration.Data;

/// <summary>
/// SQLite 统一管理锁定测试。
/// 背景：Hangfire.Storage.SQLite 曾把整条连接串当文件名，生成
/// "Data Source=hangfire.db;Cache=Shared;Pooling=True" 残file，
/// 且 Docker 下该文件不在 nexus-data 卷内（容器重建即丢作业数据）。
/// </summary>
public class SqliteUnificationTests
{
    [Fact]
    public void HangfireConnectionFactory_AppliesUnifiedPragmasAndResolvesRealPath()
    {
        using var temp = new TempDir();
        var dbPath = Path.Combine(temp.Path, "hangfire.db");

        var factory = HangfireStorageFactory.CreateConnectionFactory(
            $"Data Source={dbPath};Cache=Shared;Pooling=True");

        using var connection = factory.Create();

        // 路径提取：库必须建在指定位置，而不是名叫 "Data Source=..." 的文件
        File.Exists(dbPath).Should().BeTrue();

        connection.ExecuteScalar<string>("PRAGMA journal_mode").Should().Be("wal");
        connection.ExecuteScalar<int>("PRAGMA foreign_keys").Should().Be(1);
        var defaults = new PragmaSettings();
        connection.ExecuteScalar<int>("PRAGMA cache_size").Should().Be(defaults.CacheSizeKb);
        connection.BusyTimeout
            .Should().Be(TimeSpan.FromMilliseconds(defaults.BusyTimeoutMs));
    }

    [Fact]
    public void HangfireConnectionFactory_CustomPragmasTakeEffect()
    {
        using var temp = new TempDir();
        var dbPath = Path.Combine(temp.Path, "custom.db");
        var pragmas = new PragmaSettings
        {
            BusyTimeoutMs = 1234,
            CacheSizeKb = -2048,
            Synchronous = "FULL",
            TempStore = "FILE",
            ForeignKeys = false
        };

        var factory = HangfireStorageFactory.CreateConnectionFactory($"Data Source={dbPath}", pragmas);

        using var connection = factory.Create();

        connection.BusyTimeout.Should().Be(TimeSpan.FromMilliseconds(1234));
        connection.ExecuteScalar<int>("PRAGMA cache_size").Should().Be(-2048);
        connection.ExecuteScalar<int>("PRAGMA foreign_keys").Should().Be(0);
        connection.ExecuteScalar<int>("PRAGMA synchronous").Should().Be(2); // FULL
        connection.ExecuteScalar<int>("PRAGMA temp_store").Should().Be(1); // FILE
    }

    [Fact]
    public async Task DatabaseBackupJob_CreatesBackupThroughPalormSession()
    {
        using var temp = new TempDir();
        var dbPath = Path.Combine(temp.Path, "nexus.db");
        var connectionString = $"Data Source={dbPath}";

        var pool = DataSessionPool<SqliteProvider>.Create(
            new DbOptions { ConnectionString = connectionString }, maxIdleSize: 2);

        // 先建库：VACUUM INTO 要求源库文件存在
        await using (var session = await pool.RentAsync())
        {
            await session.ExecuteAsync(FormattableStringFactory.Create(
                "CREATE TABLE IF NOT EXISTS probe (id INTEGER PRIMARY KEY)"));
        }

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connectionString
            })
            .Build();

        var job = new DatabaseBackupJob(pool, configuration, NullLogger<DatabaseBackupJob>.Instance);
        await job.ExecuteAsync();

        var expected = Path.Combine(temp.Path, "backups", $"nexus-{DateTime.UtcNow:yyyy-MM-dd}.db");
        File.Exists(expected).Should().BeTrue();
    }

    private sealed class TempDir : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "nexus-sqlite-test-" + Guid.NewGuid().ToString("n"));

        public TempDir() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            try { Directory.Delete(Path, recursive: true); }
            catch
            {
                // 清理失败不影响测试结论
            }
        }
    }
}
