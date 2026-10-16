using System.Diagnostics;
using System.Runtime.CompilerServices;
using PalORM;
using PalORM.Sqlite;
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace PalOrmProbes;

/// <summary>
/// 探针九（诊断）：批量插入策略对比。
/// 背景：R3 写基准 File_CreateMany100（100 行）BulkInsertAsync 5.33ms，
/// 改用多行 VALUES 后 6.45ms 反而更慢；SqlSugar 同操作约 3.09ms。
/// 本探针在同一会话、同一数据规模下对比四种策略，找出 PalORM 侧最优路径。
/// </summary>
public static class Probe9
{
    private const string InsertPrefix =
        "INSERT INTO ProbeBulk (Id, Name, Path, PhysicalPath, Size, MimeType, Extension, Hash, " +
        "IsDirectory, ParentId, OwnerId, ThumbnailPath, IsDeleted, DeletedAt, CreatedAt, UpdatedAt) VALUES ";

    public static async Task<int> RunAsync()
    {
        var dir = Path.Combine(Path.GetTempPath(), "palorm-probe");
        Directory.CreateDirectory(dir);
        var dbPath = Path.Combine(dir, "probe9.db");
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var p = dbPath + suffix;
            if (File.Exists(p)) File.Delete(p);
        }

        var pool = DataSessionPool<PalSqliteProvider>.Create(
            new DbOptions { ConnectionString = $"Data Source={dbPath}" }, maxIdleSize: 2);

        await using (var setup = await pool.RentAsync())
        {
            await setup.ExecuteAsync(FormattableStringFactory.Create(
                "CREATE TABLE IF NOT EXISTS ProbeBulk (Id TEXT PRIMARY KEY, Name TEXT, Path TEXT, " +
                "PhysicalPath TEXT, Size INTEGER, MimeType TEXT, Extension TEXT, Hash TEXT, " +
                "IsDirectory INTEGER, ParentId TEXT, OwnerId TEXT, ThumbnailPath TEXT, " +
                "IsDeleted INTEGER, DeletedAt TEXT, CreatedAt TEXT, UpdatedAt TEXT)"));
        }

        const int Iterations = 30;
        const int Rows = 100;
        var counter = 0;

        List<ProbeBulkRow> MakeRows()
        {
            var n = Interlocked.Increment(ref counter);
            return Enumerable.Range(0, Rows).Select(f => new ProbeBulkRow
            {
                Id = $"probe9-{n}-{f:D3}",
                Name = $"file-{f:D3}.bin",
                Path = $"/probe9/file-{f:D3}.bin",
                PhysicalPath = $"/storage/probe9/{n}-{f:D3}",
                Size = 2048,
                MimeType = "application/octet-stream",
                Extension = ".bin",
                IsDirectory = false,
                ParentId = null,
                OwnerId = "probe9-owner",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            }).ToList();
        }

        async Task Bench(string name, Func<DataSession<PalSqliteProvider>, List<ProbeBulkRow>, Task> action)
        {
            await using var warm = await pool.RentAsync();
            await action(warm, MakeRows());

            var sw = Stopwatch.StartNew();
            for (var i = 0; i < Iterations; i++)
            {
                await using var db = await pool.RentAsync();
                await action(db, MakeRows());
            }
            sw.Stop();
            Console.WriteLine($"  {name,-34}: {sw.Elapsed.TotalMilliseconds / Iterations,8:F3} ms/100行");
        }

        await Bench("A: BulkInsertAsync(100)", async (db, rows) => await db.BulkInsertAsync(rows, 500));
        await Bench("B: 多行 VALUES 50/批", (db, rows) => MultiRowInsert(db, rows, 50));
        await Bench("C: 多行 VALUES 100/批", (db, rows) => MultiRowInsert(db, rows, 100));
        await Bench("D: 单行 InsertAsync 循环", async (db, rows) =>
        {
            foreach (var row in rows) await db.InsertAsync(row);
        });

        if (pool is IAsyncDisposable d) await d.DisposeAsync();
        return 0;
    }

    private static async Task MultiRowInsert(DataSession<PalSqliteProvider> db,
        List<ProbeBulkRow> rows, int batchSize)
    {
        foreach (var batch in rows.Chunk(batchSize))
        {
            var args = new List<object?>();
            var placeholders = new List<string>();
            foreach (var item in batch)
            {
                var b = args.Count;
                placeholders.Add('(' + string.Join(',', Enumerable.Range(0, 16).Select(i => $"{{{b + i}}}")) + ')');
                args.Add(item.Id); args.Add(item.Name); args.Add(item.Path); args.Add(item.PhysicalPath);
                args.Add(item.Size); args.Add(item.MimeType); args.Add(item.Extension); args.Add(item.Hash);
                args.Add(item.IsDirectory); args.Add(item.ParentId); args.Add(item.OwnerId);
                args.Add(item.ThumbnailPath); args.Add(item.IsDeleted); args.Add(item.DeletedAt);
                args.Add(item.CreatedAt); args.Add(item.UpdatedAt);
            }
            await db.ExecuteAsync(FormattableStringFactory.Create(
                InsertPrefix + string.Join(',', placeholders), args.ToArray()));
        }
    }
}

[Table("ProbeBulk")]
public partial class ProbeBulkRow
{
    [Key(AutoIncrement = false)] public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public string PhysicalPath { get; set; } = "";
    public long Size { get; set; }
    public string? MimeType { get; set; }
    public string? Extension { get; set; }
    public string? Hash { get; set; }
    public bool IsDirectory { get; set; }
    public string? ParentId { get; set; }
    public string OwnerId { get; set; } = "";
    public string? ThumbnailPath { get; set; }
    public bool IsDeleted { get; set; }
    public string? DeletedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
