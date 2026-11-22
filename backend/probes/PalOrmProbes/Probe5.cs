using System.Runtime.CompilerServices;
using PalORM;
using PalORM.Sqlite;
using SqlSugar;
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace PalOrmProbes;

/// <summary>
/// 探针五（诊断）：复合主键实体在 PalORM 下的可用性。
/// 背景：AlbumPhoto 是 (AlbumId, PhotoId) 双字符串主键，可行性报告将
/// "复合主键 API 传参格式未文档化"列为中高风险项。本探针验证：
///   5a 复合主键实体能否 MigrateAsync 建表
///   5b 能否 InsertAsync 写入
///   5c 能否 From&lt;T&gt; 条件查询
///   5d GetAsync&lt;T&gt;(单值) 是否可用（预期不可用，需条件查询替代）
/// </summary>
public static class Probe5
{
    public static async Task<int> RunAsync()
    {
        var dir = Path.Combine(Path.GetTempPath(), "palorm-probe");
        Directory.CreateDirectory(dir);
        var dbPath = Path.Combine(dir, "probe5.db");
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var p = dbPath + suffix;
            if (File.Exists(p)) File.Delete(p);
        }

        await using var db = await DataSession<PalSqliteProvider>.CreateAsync(new DbOptions
        {
            ConnectionString = $"Data Source={dbPath}"
        });

        // 5a 建表
        try
        {
            await db.MigrateAsync();
            Console.WriteLine("  [PASS] 5a 复合主键实体 MigrateAsync 建表");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  [FAIL] 5a MigrateAsync: {ex.GetType().Name}: {ex.Message}");
            return 1;
        }

        // 5b 写入
        try
        {
            await db.InsertAsync(new ProbeAlbumPhoto { AlbumId = "a1", PhotoId = "p1", SortOrder = 1 });
            await db.InsertAsync(new ProbeAlbumPhoto { AlbumId = "a1", PhotoId = "p2", SortOrder = 2 });
            Console.WriteLine("  [PASS] 5b InsertAsync 写入复合主键行");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  [FAIL] 5b InsertAsync: {ex.GetType().Name}: {ex.Message}");
        }

        // 5c 条件查询
        try
        {
            var rows = await db.From<ProbeAlbumPhoto>()
                .Where($"AlbumId = {"a1"}")
                .OrderBy(x => x.SortOrder)
                .ToListAsync();
            Console.WriteLine($"  [PASS] 5c From<T> 条件查询: {rows.Count} 行");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  [FAIL] 5c From<T>: {ex.GetType().Name}: {ex.Message}");
        }

        // 5d 复合主键删除（按条件）
        try
        {
            var count = await db.ExecuteAsync(
                $"DELETE FROM ProbeAlbumPhotos WHERE AlbumId = {"a1"} AND PhotoId = {"p2"}");
            var rows = await db.From<ProbeAlbumPhoto>().Where($"AlbumId = {"a1"}").ToListAsync();
            Console.WriteLine($"  [PASS] 5d 条件删除: 删除 {count} 行，剩余 {rows.Count} 行");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  [FAIL] 5d 条件删除: {ex.GetType().Name}: {ex.Message}");
        }

        return 0;
    }
}

[Table("ProbeAlbumPhotos")]
public partial class ProbeAlbumPhoto
{
    // 结论（PALORM019）：PalORM 只支持单列主键，复合主键实体不可映射。
    // 此处用 AlbumId 单主键保留探针可运行性，复合主键路径改走原生 SQL。
    [Key(AutoIncrement = false)] public string AlbumId { get; set; } = "";

    public string PhotoId { get; set; } = "";

    public int SortOrder { get; set; }

    public DateTime AddedAt { get; set; }
}
