using System.Diagnostics;
using System.Runtime.CompilerServices;
using PalORM;
using PalORM.Sqlite;
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace PalOrmProbes;

/// <summary>
/// 探针七（诊断）：写路径耗时分解。
/// 背景：R3 微基准写路径比 R2（SqlSugar）慢 150%~200%，其中单条 INSERT/UPDATE
/// 也从约 1.1ms 劣化到约 3.2ms。本探针把「租约会话 / 查询 / 写入 / 归还」
/// 各环节分开计时，定位劣化发生的具体环节。
/// </summary>
public static class Probe7
{
    public static async Task<int> RunAsync()
    {
        var dir = Path.Combine(Path.GetTempPath(), "palorm-probe");
        Directory.CreateDirectory(dir);
        // PROBE7_DB 指向既有库时直接用它（用于在 16MB 种子库上对照）
        var dbPath = Environment.GetEnvironmentVariable("PROBE7_DB")
            ?? Path.Combine(dir, "probe7.db");
        if (Environment.GetEnvironmentVariable("PROBE7_DB") == null)
        {
            foreach (var suffix in new[] { "", "-wal", "-shm" })
            {
                var p = dbPath + suffix;
                if (File.Exists(p)) File.Delete(p);
            }
        }
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var p = dbPath + suffix;
            if (File.Exists(p)) File.Delete(p);
        }

        var pool = DataSessionPool<PalSqliteProvider>.Create(
            new DbOptions { ConnectionString = $"Data Source={dbPath}" }, maxIdleSize: 4);

        await using (var setup = await pool.RentAsync())
        {
            await setup.ExecuteAsync(FormattableStringFactory.Create(
                "CREATE TABLE IF NOT EXISTS ProbeWrite (Id TEXT PRIMARY KEY, Val INTEGER, UpdatedAt TEXT)"));
            await setup.ExecuteAsync(FormattableStringFactory.Create("DELETE FROM ProbeWrite WHERE Id = {0}", "seed-1"));
            await setup.InsertAsync(new ProbeWriteRow { Id = "seed-1", Val = 1 });
        }

        const int Iterations = 500;

        async Task Benchmark(string name, Func<DataSession<PalSqliteProvider>, Task> action)
        {
            // 预热
            await using (var warm = await pool.RentAsync()) await action(warm);

            var sw = Stopwatch.StartNew();
            for (var i = 0; i < Iterations; i++)
            {
                await using var db = await pool.RentAsync();
                await action(db);
            }
            sw.Stop();
            Console.WriteLine($"  {name,-28}: {sw.Elapsed.TotalMilliseconds / Iterations,7:F3} ms/op");
        }

        await Benchmark("仅租约+归还", db => Task.CompletedTask);
        await Benchmark("租约+SELECT", async db =>
            await db.From<ProbeWriteRow>().Where($"Id = {"seed-1"}").ToListAsync());
        await Benchmark("租约+INSERT", async db =>
            await db.InsertAsync(new ProbeWriteRow { Id = Guid.NewGuid().ToString(), Val = 1 }));
        await Benchmark("租约+UPDATE(实体)", async db =>
            await db.UpdateAsync(new ProbeWriteRow { Id = "seed-1", Val = 2 }));
        await Benchmark("租约+UPDATE(原生SQL)", async db =>
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "UPDATE ProbeWrite SET Val = {0} WHERE Id = {1}", 3, "seed-1")));
        await Benchmark("租约+DELETE(原生SQL)", async db =>
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "DELETE FROM ProbeWrite WHERE Id = {0}", "nonexistent")));

        // 对照：不池化，每次新建会话
        {
            async Task BenchmarkNoPool(string name, Func<DataSession<PalSqliteProvider>, Task> action)
            {
                var sw = Stopwatch.StartNew();
                for (var i = 0; i < Iterations; i++)
                {
                    await using var db = await DataSession<PalSqliteProvider>.CreateAsync(
                        new DbOptions { ConnectionString = $"Data Source={dbPath}" });
                    await action(db);
                }
                sw.Stop();
                Console.WriteLine($"  {name,-28}: {sw.Elapsed.TotalMilliseconds / Iterations,7:F3} ms/op");
            }

            Console.WriteLine("  --- 对照：每次新建会话（不池化）---");
            await BenchmarkNoPool("新建+SELECT", async db =>
                await db.From<ProbeWriteRow>().Where($"Id = {"seed-1"}").ToListAsync());
            await BenchmarkNoPool("新建+INSERT", async db =>
                await db.InsertAsync(new ProbeWriteRow { Id = Guid.NewGuid().ToString(), Val = 1 }));
        }

        if (pool is IAsyncDisposable d) await d.DisposeAsync();

        // BDN 模式模拟：每轮新建池（冷启动）+ 固定 15 次调用，看摊销后的单次成本
        Console.WriteLine("  --- BDN 模式模拟（新池 + 15 次调用/轮，5 轮）---");
        var template = Path.Combine(Path.GetTempPath(), "nexus-bench", "nexus-bench-template.db");
        if (File.Exists(template))
        {
            foreach (var trial in Enumerable.Range(1, 5))
            {
                var trialDb = Path.Combine(dir, $"probe7-trial-{trial}.db");
                File.Copy(template, trialDb, true);
                var trialPool = DataSessionPool<PalSqliteProvider>.Create(
                    new DbOptions { ConnectionString = $"Data Source={trialDb}" }, maxIdleSize: 4);
                var sw = Stopwatch.StartNew();
                for (var i = 0; i < 15; i++)
                {
                    await using var db = await trialPool.RentAsync();
                    await db.ExecuteAsync(FormattableStringFactory.Create(
                        "UPDATE Users SET StorageUsed = {0}, UpdatedAt = {1} WHERE Id = {2}",
                        1024L + i, DateTime.UtcNow, "bench-user-0050"));
                }
                sw.Stop();
                Console.WriteLine($"  轮 {trial}: 总计 {sw.Elapsed.TotalMilliseconds,8:F2} ms, 摊销 {sw.Elapsed.TotalMilliseconds / 15,7:F3} ms/op");
                if (trialPool is IAsyncDisposable td) await td.DisposeAsync();
                File.Delete(trialDb);
            }
        }

        return 0;
    }
}

[Table("ProbeWrite")]
public partial class ProbeWriteRow
{
    [Key(AutoIncrement = false)] public string Id { get; set; } = "";

    public long Val { get; set; }

    public string? UpdatedAt { get; set; }
}
