using PalORM;
using PalORM.Sqlite;
using SqlSugar;
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace PalOrmProbes;

/// <summary>
/// 探针二：三个最难查询的 PalORM 原型（可行性报告 4.5 节点名的三项）。
///   2a 面包屑递归 CTE（FileRepository.GetBreadcrumbsAsync，WITH RECURSIVE）
///   2b GroupBy 统计（AuditRepository.GetCountByActionAsync，20k 行级聚合）
///   2c upsert 语义（SettingsRepository.UpsertSettingAsync，Storageable WhereColumns(Key)）
/// 每项同时给出 SqlSugar 现行实现作为对照基线。
/// </summary>
public static class Probe2
{
    public static async Task<int> RunAsync()
    {
        var dir = Path.Combine(Path.GetTempPath(), "palorm-probe");
        Directory.CreateDirectory(dir);
        var dbPath = Path.Combine(dir, "probe2.db");
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var p = dbPath + suffix;
            if (File.Exists(p)) File.Delete(p);
        }

        var failures = new List<string>();
        void Check(string name, bool ok, string detail = "")
        {
            Console.WriteLine($"  [{(ok ? "PASS" : "FAIL")}] {name}{(detail.Length > 0 ? $" — {detail}" : "")}");
            if (!ok) failures.Add(name);
        }

        await using var db = await DataSession<PalSqliteProvider>.CreateAsync(new DbOptions
        {
            ConnectionString = $"Data Source={dbPath}"
        });
        await db.MigrateAsync();

        // ---------- 2a 递归 CTE ----------
        Console.WriteLine("2a: 面包屑递归 CTE（WITH RECURSIVE）");
        await db.InsertAsync(new ProbeFilePalorm { Id = "f-root", Name = "root", ParentId = null });
        await db.InsertAsync(new ProbeFilePalorm { Id = "f-sub", Name = "sub", ParentId = "f-root" });
        await db.InsertAsync(new ProbeFilePalorm { Id = "f-leaf", Name = "leaf", ParentId = "f-sub" });

        const string recursiveSql = @"
            WITH RECURSIVE ancestors AS (
                SELECT * FROM ProbeFiles WHERE Id = @fileId
                UNION ALL
                SELECT pf.* FROM ProbeFiles pf
                INNER JOIN ancestors a ON pf.Id = a.ParentId
            )
            SELECT * FROM ancestors";

        // SqlSugar 基线（与 FileRepository 现 routine 相同形态）
        List<string> sugarOrder;
        using (var sugar = new SqlSugarScope(new ConnectionConfig
        {
            DbType = DbType.Sqlite,
            ConnectionString = $"Data Source={dbPath}",
            IsAutoCloseConnection = true,
            InitKeyType = InitKeyType.Attribute,
        }))
        {
            var rows = await sugar.Ado.SqlQueryAsync<ProbeFileSugar>(recursiveSql, new SugarParameter("@fileId", "f-leaf"));
            sugarOrder = rows.Select(r => r.Id).ToList();
        }

        // PalORM 原生 SQL + 实体映射（插值参数化）
        var palormRows = new List<ProbeFilePalorm>();
        await foreach (var row in db.QueryAsyncEnumerable<ProbeFilePalorm>(
            $@"WITH RECURSIVE ancestors AS (
                SELECT * FROM ProbeFiles WHERE Id = {"f-leaf"}
                UNION ALL
                SELECT pf.* FROM ProbeFiles pf
                INNER JOIN ancestors a ON pf.Id = a.ParentId
            )
            SELECT * FROM ancestors"))
        {
            palormRows.Add(row);
        }
        var palormOrder = palormRows.Select(r => r.Id).ToList();

        Check("递归 CTE 两侧行序一致", sugarOrder.SequenceEqual(palormOrder),
            $"SqlSugar=[{string.Join(",", sugarOrder)}] PalORM=[{string.Join(",", palormOrder)}]");
        Check("递归 CTE 返回完整祖先链", palormOrder.Count == 3, $"行数={palormOrder.Count}");

        // ---------- 2b GroupBy 统计 ----------
        Console.WriteLine("2b: GroupBy 统计");
        var actions = new[] { "login", "upload", "delete" };
        // i in [0,100) 按 i%3 分配：login 取 i=0,3,..,99 共 34 个，upload 33 个，delete 33 个
        var expected = new Dictionary<string, long> { ["login"] = 34, ["upload"] = 33, ["delete"] = 33 };
        for (var i = 0; i < 100; i++)
        {
            await db.InsertAsync(new ProbeAuditPalorm { Action = actions[i % 3] });
        }

        // 方案 A：[Projection] DTO + 原生 SQL（文档推荐的报表路径）
        List<ActionCountProbe> statsA;
        try
        {
            statsA = await db.QueryAsync<ActionCountProbe>(
                $"SELECT action AS Action, COUNT(*) AS Count FROM ProbeAudits GROUP BY action");
            var dictA = statsA.ToDictionary(x => x.Action, x => x.Count);
            Check("Projection DTO + 原生 SQL GroupBy", expected.All(kv => dictA.TryGetValue(kv.Key, out var v) && v == kv.Value),
                string.Join(", ", dictA.Select(kv => $"{kv.Key}={kv.Value}")));
        }
        catch (Exception ex)
        {
            statsA = [];
            Check("Projection DTO + 原生 SQL GroupBy", false, ex.Message);
        }

        // 方案 B：QueryBuilder.GroupBy（验证聚合投影是否可用）
        try
        {
            var statsB = await db.From<ProbeAuditPalorm>()
                .GroupBy(a => a.Action)
                .Select(a => new ActionCountProbe { Action = a.Action, Count = 0 })
                .ToListAsync();
            Check("QueryBuilder.GroupBy + Select 聚合", false,
                $"编译运行通过但聚合语义存疑（Count 恒 0?），返回 {statsB.Count} 行，需人工确认");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  [INFO] QueryBuilder.GroupBy 聚合投影不可用: {ex.GetType().Name}: {ex.Message}");
        }

        // ---------- 2c upsert 语义 ----------
        Console.WriteLine("2c: upsert 语义（Storageable WhereColumns(Key) 对照）");

        // c1: SaveAsync 同主键两次 → 插入后更新
        var settingId = Guid.NewGuid().ToString();
        await db.InsertAsync(new ProbeSettingPalorm { Id = settingId, Key = "k1", Value = "v1" });
        await db.SaveAsync(new ProbeSettingPalorm { Id = settingId, Key = "k1", Value = "v2" });
        var afterSave = await db.From<ProbeSettingPalorm>().Where($"key = {"k1"}").ToListAsync();
        Check("SaveAsync 同主键二次调用为更新", afterSave.Count == 1 && afterSave[0].Value == "v2",
            $"行数={afterSave.Count}, Value={afterSave.FirstOrDefault()?.Value}");

        // c2: SaveAsync 换主键同 Key → 是否按 Key 判重（记录语义缺口，不设通过条件）
        await db.SaveAsync(new ProbeSettingPalorm { Id = Guid.NewGuid().ToString(), Key = "k1", Value = "v3" });
        var afterSave2 = await db.From<ProbeSettingPalorm>().Where($"Key = {"k1"}").ToListAsync();
        Console.WriteLine($"  [INFO] SaveAsync 同 Key 换主键: 产生 {afterSave2.Count} 行 —— 确认 PK 语义，按 Key upsert 需自建变通（见 c3）");

        // c3: 按 Key upsert 的可行变通（先查后写）
        async Task UpsertByKey(string key, string value)
        {
            var existing = await db.From<ProbeSettingPalorm>().Where($"key = {key}").ToListAsync();
            if (existing.Count > 0)
            {
                var row = existing[0];
                row.Value = value;
                await db.SaveAsync(row);
            }
            else
            {
                await db.InsertAsync(new ProbeSettingPalorm { Id = Guid.NewGuid().ToString(), Key = key, Value = value });
            }
        }
        await UpsertByKey("k2", "first");
        await UpsertByKey("k2", "second");
        var k2rows = await db.From<ProbeSettingPalorm>().Where($"key = {"k2"}").ToListAsync();
        Check("先查后写变通实现按 Key upsert", k2rows.Count == 1 && k2rows[0].Value == "second",
            $"行数={k2rows.Count}, Value={k2rows.FirstOrDefault()?.Value}");

        // c4: 插值参数化防注入（Key 含单引号）
        await UpsertByKey("o'brien", "quote-value");
        var quoteRows = await db.From<ProbeSettingPalorm>().Where($"key = {"o'brien"}").ToListAsync();
        Check("插值 Where 参数化（含单引号键名）", quoteRows.Count == 1 && quoteRows[0].Value == "quote-value",
            $"行数={quoteRows.Count}");

        Console.WriteLine();
        if (failures.Count == 0)
        {
            Console.WriteLine("探针二结论: PASS（三个最难查询均有可行 PalORM 路径；按 Key upsert 需自建变通）");
            return 0;
        }
        Console.WriteLine($"探针二结论: FAIL（{string.Join("; ", failures)}）");
        return 1;
    }
}

// ============================================================
// 实体定义（探针专用，列名对齐 PalORM [Column] 命名）
// ============================================================

[Table("ProbeFiles")]
public partial class ProbeFilePalorm
{
    [Key(AutoIncrement = false)] [Column("Id")] public string Id { get; set; } = "";

    [Column("Name")] public string Name { get; set; } = "";

    [Column("ParentId")] public string? ParentId { get; set; }
}

[SugarTable("ProbeFiles")]
public class ProbeFileSugar
{
    [SugarColumn(IsPrimaryKey = true, ColumnName = "id")]
    public string Id { get; set; } = "";

    [SugarColumn(ColumnName = "name")]
    public string Name { get; set; } = "";

    [SugarColumn(IsNullable = true, ColumnName = "parent_id")]
    public string? ParentId { get; set; }
}

[Table("ProbeAudits")]
public partial class ProbeAuditPalorm
{
    [Key] public long Id { get; set; }

    [Column("Action")] public string Action { get; set; } = "";
}

/// <summary>报表投影 DTO（PalORM [Projection] 获得源生成 RowFactory）</summary>
[Projection]
public partial class ActionCountProbe
{
    public string Action { get; set; } = "";

    public long Count { get; set; }
}

[Table("ProbeSettings")]
public partial class ProbeSettingPalorm
{
    [Key(AutoIncrement = false)] [Column("Id")] public string Id { get; set; } = "";

    [Column("Key")] public string Key { get; set; } = "";

    [Column("Value")] public string Value { get; set; } = "";
}
