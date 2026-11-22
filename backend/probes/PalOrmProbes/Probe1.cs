using PalORM;
using PalORM.Sqlite;
using SqlSugar;
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace PalOrmProbes;

/// <summary>
/// 探针一：双 SQLite 引擎同进程同库共存。
/// SqlSugar 栈（Microsoft.Data.Sqlite 9.0.0 + e_sqlite3 2.1.10）与
/// PalORM 栈（Microsoft.Data.Sqlite.Core 11.0.0-rc.1 + SQLite3MC 2.6.1）
/// 在同一 net11.0 进程打开同一库文件，互相读写对方的表。
/// </summary>
public static class Probe1
{
    public static async Task<int> RunAsync()
    {
        var dir = Path.Combine(Path.GetTempPath(), "palorm-probe");
        Directory.CreateDirectory(dir);
        var dbPath = Path.Combine(dir, "probe1.db");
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

        Console.WriteLine("阶段 1: SqlSugar 建库并写入");
        const string sugarText = "from-sqlsugar";
        using (var sugar = new SqlSugarScope(new ConnectionConfig
        {
            DbType = DbType.Sqlite,
            ConnectionString = $"Data Source={dbPath}",
            IsAutoCloseConnection = true,
            InitKeyType = InitKeyType.Attribute,
        }))
        {
            sugar.Ado.ExecuteCommand("PRAGMA busy_timeout=5000;");
            sugar.Ado.ExecuteCommand("PRAGMA journal_mode=WAL;");
            sugar.Ado.ExecuteCommand("PRAGMA synchronous=NORMAL;");
            sugar.Ado.ExecuteCommand("PRAGMA foreign_keys=ON;");
            sugar.CodeFirst.InitTables(typeof(ProbeSugarRow));
            sugar.Insertable(new ProbeSugarRow { Id = "s1", Text = sugarText }).ExecuteCommand();
            var count = sugar.Queryable<ProbeSugarRow>().Count();
            Check("SqlSugar 建表并写入自有表", count == 1, $"ProbeSugarRows 行数={count}");
        }

        Console.WriteLine("阶段 2: PalORM 打开同一库文件");
        await using var db = await DataSession<PalSqliteProvider>.CreateAsync(new DbOptions
        {
            ConnectionString = $"Data Source={dbPath}"
        });

        await db.MigrateAsync();
        Console.WriteLine("  MigrateAsync 完成");

        var note = await db.InsertAsync(new ProbeNote { Text = "from-palorm" });
        var readBack = await db.GetAsync<ProbeNote>(note.Id);
        Check("PalORM 建表、插入并读回自有行", readBack?.Text == "from-palorm", $"读回 Text={readBack?.Text}");

        Console.WriteLine("阶段 3: 交叉验证");

        var sugarRows = await db.From<ProbeSugarRowViaPalorm>().ToListAsync();
        Check("PalORM 读 SqlSugar 写入的表", sugarRows.Count == 1 && sugarRows[0].Text == sugarText,
            $"行数={sugarRows.Count}, Text={sugarRows.FirstOrDefault()?.Text}");

        using (var sugar2 = new SqlSugarScope(new ConnectionConfig
        {
            DbType = DbType.Sqlite,
            ConnectionString = $"Data Source={dbPath}",
            IsAutoCloseConnection = true,
            InitKeyType = InitKeyType.Attribute,
        }))
        {
            var notes = await sugar2.Queryable<ProbeNoteViaSugar>().ToListAsync();
            Check("SqlSugar 读 PalORM 写入的表", notes.Count == 1 && notes[0].Text == "from-palorm",
                $"行数={notes.Count}, Text={notes.FirstOrDefault()?.Text}");
        }

        await db.InsertAsync(new ProbeNote { Text = "from-palorm-2" });
        using (var sugar3 = new SqlSugarScope(new ConnectionConfig
        {
            DbType = DbType.Sqlite,
            ConnectionString = $"Data Source={dbPath}",
            IsAutoCloseConnection = true,
            InitKeyType = InitKeyType.Attribute,
        }))
        {
            var notes = await sugar3.Queryable<ProbeNoteViaSugar>().ToListAsync();
            Check("PalORM 二次写入后 SqlSugar 可见", notes.Count == 2, $"行数={notes.Count}");
        }

        Console.WriteLine();
        if (failures.Count == 0)
        {
            Console.WriteLine("探针一结论: PASS（双引擎同进程同库共存，交叉读写正常）");
            return 0;
        }
        Console.WriteLine($"探针一结论: FAIL（{string.Join("; ", failures)}）");
        return 1;
    }
}

// ============================================================
// 实体定义
// ============================================================

[SugarTable("ProbeSugarRows")]
public class ProbeSugarRow
{
    [SugarColumn(IsPrimaryKey = true)]
    public string Id { get; set; } = "";

    public string Text { get; set; } = "";
}

[Table("ProbeNotes")]
public partial class ProbeNote
{
    [Key] public long Id { get; set; }

    [Column("text")] public string Text { get; set; } = "";
}

// PalORM 侧映射 SqlSugar 建的表（交叉读取用）
[Table("ProbeSugarRows")]
public partial class ProbeSugarRowViaPalorm
{
    // zero-nas 全链路字符串主键（GUID），PalORM 必须显式 AutoIncrement = false
    [Key(AutoIncrement = false)] [Column("id")] public string Id { get; set; } = "";

    [Column("text")] public string Text { get; set; } = "";
}

// SqlSugar 侧映射 PalORM 建的表（交叉读取用）
[SugarTable("ProbeNotes")]
public class ProbeNoteViaSugar
{
    [SugarColumn(IsPrimaryKey = true)]
    public long Id { get; set; }

    [SugarColumn(ColumnName = "text")]
    public string Text { get; set; } = "";
}
