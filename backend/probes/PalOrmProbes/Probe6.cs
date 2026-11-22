using System.Diagnostics;
using System.Runtime.CompilerServices;
using PalORM;
using PalORM.Sqlite;
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace PalOrmProbes;

/// <summary>
/// 探针六（诊断）：PalORM 读路径并发扩展性。
/// 背景：负载测试发现 files 场景（纯读）并发 8 → 32 时服务端每请求耗时
/// 从 0.83ms 劣化到 10.6ms（吞吐 9,660 → 3,000 RPS），health 场景无此现象。
/// 本探针绕过 HTTP 与 ASP.NET，直接测仓储层并发，定位劣化发生在
/// PalORM 层还是 Web 层。
/// </summary>
public static class Probe6
{
    public static async Task<int> RunAsync()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), "nexus-bench", "nexus-bench-template.db");
        if (!File.Exists(dbPath))
        {
            Console.WriteLine($"模板库不存在: {dbPath}（先运行 seed）");
            return 1;
        }

        foreach (var concurrency in new[] { 1, 8, 32 })
        {
            var pool = DataSessionPool<PalSqliteProvider>.Create(
                new DbOptions { ConnectionString = $"Data Source={dbPath};Cache=Shared;Mode=ReadWriteCreate;Pooling=True" },
                maxIdleSize: 64);

            // 预热
            await using (var warm = await pool.RentAsync())
            {
                await warm.From<ProbeFileRow>().Where($"OwnerId = {"bench-user-0050"}").ToListAsync();
            }

            var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            long total = 0;
            double latencySum = 0;
            long latencyCount = 0;
            var sw = Stopwatch.StartNew();

            bool rentPerOp = Environment.GetEnvironmentVariable("PROBE_RENT_PER_OP") != "0";
            bool sharedPool = Environment.GetEnvironmentVariable("PROBE_SHARED_POOL") != "0";
            var workerPool = sharedPool ? pool : DataSessionPool<PalSqliteProvider>.Create(
                new DbOptions { ConnectionString = $"Data Source={dbPath};Cache=Shared;Mode=ReadWriteCreate;Pooling=True" },
                maxIdleSize: 4);

            var workers = Enumerable.Range(0, concurrency).Select(_ => Task.Run(async () =>
            {
                var p2 = workerPool;
                if (!rentPerOp)
                {
                    // 变体 A：每 worker 只租一次，复用会话
                    await using var db = await p2.RentAsync();
                    while (!cts.IsCancellationRequested)
                    {
                        var opSw = Stopwatch.StartNew();
                        var rows = await db.From<ProbeFileRow>()
                            .Where($"OwnerId = {"bench-user-0050"} AND IsDeleted = {false}")
                            .ToListAsync();
                        opSw.Stop();
                        Interlocked.Add(ref total, rows.Count);
                        Interlocked.Increment(ref latencyCount);
                        Interlocked.Exchange(ref latencySum, latencySum + opSw.Elapsed.TotalMilliseconds);
                    }
                    return;
                }
                while (!cts.IsCancellationRequested)
                {
                    var opSw = Stopwatch.StartNew();
                    await using var db = await p2.RentAsync();
                    var rows = await db.From<ProbeFileRow>()
                        .Where($"OwnerId = {"bench-user-0050"} AND IsDeleted = {false}")
                        .ToListAsync();
                    opSw.Stop();
                    Interlocked.Add(ref total, rows.Count);
                    Interlocked.Increment(ref latencyCount);
                    Interlocked.Exchange(ref latencySum, latencySum + opSw.Elapsed.TotalMilliseconds);
                }
            })).ToArray();

            await Task.WhenAll(workers);
            sw.Stop();
            var ops = latencyCount;
            var rps = ops / sw.Elapsed.TotalSeconds;
            var meanMs = latencySum / Math.Max(1, latencyCount);

            Console.WriteLine($"  并发 {concurrency,2}: {rps,8:F0} ops/s, 平均 {meanMs,6:F2} ms/op, 总行数 {total}");

            if (pool is IAsyncDisposable d) await d.DisposeAsync();
        }

        // 对照：绕过 PalORM，直接用 Microsoft.Data.Sqlite 跑同等并发
        Console.WriteLine("  --- 原生 Microsoft.Data.Sqlite 对照（绕过 PalORM）---");
        var rawConnStr = $"Data Source={dbPath};Cache=Shared;Mode=ReadWriteCreate;Pooling=True";
        foreach (var maxPool in new[] { 0, 4, 8 })
        {
            var cs = maxPool == 0 ? rawConnStr : $"Data Source={dbPath};Cache=Shared;Mode=ReadWriteCreate;Pooling=True;Max Pool Size={maxPool}";
            Console.WriteLine($"  --- Max Pool Size={maxPool}（0=默认100）---");
            foreach (var concurrency in new[] { 32 })
            {
                using var warmConn = new Microsoft.Data.Sqlite.SqliteConnection(cs);
                warmConn.Open();
                using (var warmCmd = warmConn.CreateCommand()) { warmCmd.CommandText = "SELECT COUNT(*) FROM FileItems"; warmCmd.ExecuteScalar(); }
                var cts3 = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                long ops3 = 0; double lat3 = 0;
                var sw3 = Stopwatch.StartNew();
                var ws = Enumerable.Range(0, concurrency).Select(_ => Task.Run(() =>
                {
                    while (!cts3.IsCancellationRequested)
                    {
                        var opSw = Stopwatch.StartNew();
                        using var conn = new Microsoft.Data.Sqlite.SqliteConnection(cs);
                        conn.Open();
                        using var cmd = conn.CreateCommand();
                        cmd.CommandText = "SELECT Id, Name FROM FileItems WHERE OwnerId = @o AND IsDeleted = 0";
                        cmd.Parameters.AddWithValue("@o", "bench-user-0050");
                        using var reader = cmd.ExecuteReader();
                        var n = 0; while (reader.Read()) n++;
                        opSw.Stop();
                        Interlocked.Increment(ref ops3);
                        Interlocked.Exchange(ref lat3, lat3 + opSw.Elapsed.TotalMilliseconds);
                    }
                })).ToArray();
                await Task.WhenAll(ws);
                sw3.Stop();
                Console.WriteLine($"  原生 c{concurrency} MaxPool={maxPool}: {ops3 / sw3.Elapsed.TotalSeconds,8:F0} ops/s, 平均 {lat3 / Math.Max(1, ops3),6:F2} ms/op");
            }
        }
        foreach (var concurrency in new[] { 8, 32 })
        {
            using var warmConn = new Microsoft.Data.Sqlite.SqliteConnection(rawConnStr);
            warmConn.Open();
            using (var warmCmd = warmConn.CreateCommand())
            {
                warmCmd.CommandText = "SELECT COUNT(*) FROM FileItems";
                warmCmd.ExecuteScalar();
            }

            var cts2 = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            long rawOps = 0;
            double rawLatency = 0;
            var sw2 = Stopwatch.StartNew();
            var rawWorkers = Enumerable.Range(0, concurrency).Select(_ => Task.Run(() =>
            {
                while (!cts2.IsCancellationRequested)
                {
                    var opSw = Stopwatch.StartNew();
                    using var conn = new Microsoft.Data.Sqlite.SqliteConnection(rawConnStr);
                    conn.Open();
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = "SELECT Id, Name FROM FileItems WHERE OwnerId = @o AND IsDeleted = 0";
                    cmd.Parameters.AddWithValue("@o", "bench-user-0050");
                    using var reader = cmd.ExecuteReader();
                    var n = 0;
                    while (reader.Read()) n++;
                    opSw.Stop();
                    Interlocked.Increment(ref rawOps);
                    Interlocked.Exchange(ref rawLatency, rawLatency + opSw.Elapsed.TotalMilliseconds);
                }
            })).ToArray();
            await Task.WhenAll(rawWorkers);
            sw2.Stop();
            Console.WriteLine($"  原生 并发 {concurrency,2}: {rawOps / sw2.Elapsed.TotalSeconds,8:F0} ops/s, 平均 {rawLatency / Math.Max(1, rawOps),6:F2} ms/op");
        }

        return 0;
    }
}

[Table("FileItems")]
public partial class ProbeFileRow
{
    [Key(AutoIncrement = false)] public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public string OwnerId { get; set; } = "";

    public bool IsDeleted { get; set; }

    public bool IsDirectory { get; set; }
}
