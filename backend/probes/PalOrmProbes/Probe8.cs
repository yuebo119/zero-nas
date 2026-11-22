using System.Diagnostics;
using System.Runtime.CompilerServices;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using PalORM;
using PalORM.Sqlite;
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace PalOrmProbes;

/// <summary>
/// 探针八（诊断）：BDN 热池写基准。
/// 目的：区分「PalORM 写路径每操作固有劣化」与「每迭代新建池的一次性
/// 连接初始化成本（PRAGMA optimize 即 ANALYZE）被 BDN 摊销」。
/// 本类用 GlobalSetup 建一次池，全程热池；对照 WriteBenchmarks 的
/// IterationSetup 每迭代新建池。
/// </summary>
[MemoryDiagnoser]
public class Probe8Bench
{
    private DataSessionPool<PalSqliteProvider> _pool = null!;
    private string _dbPath = null!;
    private int _counter;

    [GlobalSetup]
    public async Task Setup()
    {
        var dir = Path.Combine(Path.GetTempPath(), "palorm-probe");
        Directory.CreateDirectory(dir);
        _dbPath = Path.Combine(dir, "probe8.db");
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var p = _dbPath + suffix;
            if (File.Exists(p)) File.Delete(p);
        }
        _pool = DataSessionPool<PalSqliteProvider>.Create(
            new DbOptions { ConnectionString = $"Data Source={_dbPath}" }, maxIdleSize: 4);
        var setup = _pool.RentAsync().GetAwaiter().GetResult();
        try
        {
            await setup.ExecuteAsync(FormattableStringFactory.Create(
                "CREATE TABLE IF NOT EXISTS ProbeWrite (Id TEXT PRIMARY KEY, Val INTEGER)"));
            await setup.ExecuteAsync(FormattableStringFactory.Create(
                "INSERT OR REPLACE INTO ProbeWrite (Id, Val) VALUES ({0}, {1})", "seed-1", 1));
        }
        finally
        {
            await setup.DisposeAsync();
        }
    }

    [GlobalCleanup]
    public async Task Cleanup()
    {
        if (_pool is IAsyncDisposable d) d.DisposeAsync().GetAwaiter().GetResult();
    }

    /// <summary>热池 + 单条 UPDATE（原生 SQL）</summary>
    [Benchmark]
    public async Task UpdateNativeSql()
    {
        var n = Interlocked.Increment(ref _counter);
        await using var db = await _pool.RentAsync();
        await db.ExecuteAsync(FormattableStringFactory.Create(
            "UPDATE ProbeWrite SET Val = {0} WHERE Id = {1}", n, "seed-1"));
    }

    /// <summary>热池 + 单条 INSERT</summary>
    [Benchmark]
    public async Task InsertRow()
    {
        var n = Interlocked.Increment(ref _counter);
        await using var db = await _pool.RentAsync();
        await db.ExecuteAsync(FormattableStringFactory.Create(
            "INSERT INTO ProbeWrite (Id, Val) VALUES ({0}, {1})", $"probe8-{n}", n));
    }
}

/// <summary>探针八的 BDN 入口</summary>
public static class Probe8
{
    public static Task<int> RunBenchmarkAsync()
    {
        // SqlSugarCore 包体带禁用优化特性会触发 JIT 校验器静默中止，显式关闭
        var config = BenchmarkDotNet.Configs.DefaultConfig.Instance
            .WithOptions(BenchmarkDotNet.Configs.ConfigOptions.DisableOptimizationsValidator);
        BenchmarkDotNet.Running.BenchmarkRunner.Run<Probe8Bench>(config);
        return Task.FromResult(0);
    }
}
