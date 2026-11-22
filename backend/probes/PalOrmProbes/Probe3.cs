using PalORM;
using PalORM.Sqlite;
using SqlSugar;
using System.Runtime.CompilerServices;
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace PalOrmProbes;

/// <summary>
/// 探针三：MigrateAsync 对存量库的行为（可行性报告阻塞三）。
///   3a MigrateAsync 是否给已存在表补列（预期：不补，需自建机制）
///   3b 缺列检测补齐机制（PRAGMA table_info 差集 + ALTER）可行性
///   3c 无 [Column] 特性时 MigrateAsync 生成的列名约定（影响 25 表对齐策略）
///   3d MigrateAsync 是否保留存量数据
/// </summary>
public static class Probe3
{
    public static async Task<int> RunAsync()
    {
        var dir = Path.Combine(Path.GetTempPath(), "palorm-probe");
        Directory.CreateDirectory(dir);
        var dbPath = Path.Combine(dir, "probe3.db");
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

        // ---------- 构造存量库（SqlSugar CodeFirst 模拟现有 nexus.db） ----------
        Console.WriteLine("构造存量库: SqlSugar CodeFirst 建 ProbeLegacy（Id + Name 两列）并写入一行");
        using (var sugar = new SqlSugarScope(new ConnectionConfig
        {
            DbType = DbType.Sqlite,
            ConnectionString = $"Data Source={dbPath}",
            IsAutoCloseConnection = true,
            InitKeyType = InitKeyType.Attribute,
        }))
        {
            sugar.CodeFirst.InitTables(typeof(ProbeLegacySugar));
            sugar.Insertable(new ProbeLegacySugar { Id = "L1", Name = "legacy-row" }).ExecuteCommand();
        }

        await using var db = await DataSession<PalSqliteProvider>.CreateAsync(new DbOptions
        {
            ConnectionString = $"Data Source={dbPath}"
        });

        // ---------- 3a MigrateAsync 是否补列 ----------
        Console.WriteLine("3a: MigrateAsync 对已存在表的行为");
        await db.MigrateAsync();
        var columnsAfterMigrate = await GetColumnsAsync(db, "ProbeLegacy");
        Check("MigrateAsync 未给已存在表补列（符合预期的保守语义）",
            !columnsAfterMigrate.Contains("Extra"),
            $"迁移后列: [{string.Join(",", columnsAfterMigrate)}]");

        // 实体带 Extra 列但表没有该列时的读取行为（观测项）
        try
        {
            var legacyRows = await db.From<ProbeLegacyPalorm>().ToListAsync();
            Check("缺列时实体可读", false, $"意外成功，行数={legacyRows.Count}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  [INFO] 缺列时实体读取抛错: {ex.GetType().Name}: {ex.Message}");
            Console.WriteLine("  [INFO] 结论: 补齐列必须先于任何 PalORM 读，验证 3b 机制");
        }

        // 实体带 Extra 列写入时的行为（观测项，不设通过条件）
        try
        {
            await db.InsertAsync(new ProbeLegacyPalorm { Id = "L2", Name = "with-extra", Extra = "e1" });
            var check = await db.From<ProbeLegacyPalorm>().Where($"id = {"L2"}").ToListAsync();
            Console.WriteLine($"  [INFO] 缺列时插入 Extra: 未抛错，读回 Extra={check.FirstOrDefault()?.Extra ?? "(null)"}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  [INFO] 缺列时插入 Extra 抛错: {ex.GetType().Name}: {ex.Message}");
        }

        // ---------- 3b 缺列检测补齐机制 ----------
        Console.WriteLine("3b: 缺列检测补齐机制（PRAGMA table_info 差集 + ALTER）");
        var wanted = new[] { "Id", "Name", "Extra" };
        var missing = wanted.Where(c => !columnsAfterMigrate.Contains(c, StringComparer.OrdinalIgnoreCase)).ToList();
        if (missing.Count > 0)
        {
            foreach (var column in missing)
            {
                // DLL 标识符不能走插值参数化，同 GetColumnsAsync 用 Factory 包装
                await db.ExecuteAsync(FormattableStringFactory.Create(
                    "ALTER TABLE ProbeLegacy ADD COLUMN " + column + " TEXT"));
            }
        }
        var columnsAfterAlter = await GetColumnsAsync(db, "ProbeLegacy");
        Check("ALTER 补列后表结构完整", wanted.All(c => columnsAfterAlter.Contains(c, StringComparer.OrdinalIgnoreCase)),
            $"补列后: [{string.Join(",", columnsAfterAlter)}]");

        var afterAlter = await db.From<ProbeLegacyPalorm>().Where($"id = {"L1"}").ToListAsync();
        Check("补列后存量行仍可读", afterAlter.Count == 1 && afterAlter[0].Name == "legacy-row");

        // ---------- 3c 默认列名约定 ----------
        Console.WriteLine("3c: 无 [Column] 时的列名约定");
        var noAttrColumns = await GetColumnsAsync(db, "ProbeNoColumn");
        Console.WriteLine($"  [INFO] ProbeNoColumn 实际列名: [{string.Join(",", noAttrColumns)}]");
        var pascal = noAttrColumns.Contains("DisplayName", StringComparer.OrdinalIgnoreCase);
        var snake = noAttrColumns.Contains("display_name", StringComparer.OrdinalIgnoreCase);
        Check("默认列名约定可判定", pascal || snake,
            pascal ? "PascalCase（属性名原样）" : snake ? "snake_case" : "其他约定，需逐表核对");

        // ---------- 3d 数据保留 ----------
        Console.WriteLine("3d: MigrateAsync 数据保留");
        // L2 的插入在缺列期间抛错（3a 已记录），因此全流程后应只有存量行 L1
        var finalRows = await db.From<ProbeLegacyPalorm>().ToListAsync();
        Check("存量行在全流程后保留", finalRows.Count == 1 && finalRows[0].Id == "L1",
            $"行数={finalRows.Count}, Id={finalRows.FirstOrDefault()?.Id}");

        Console.WriteLine();
        if (failures.Count == 0)
        {
            Console.WriteLine("探针三结论: PASS（MigrateAsync 保守语义确认；缺列补齐机制可行；默认列名约定已测定）");
            return 0;
        }
        Console.WriteLine($"探针三结论: FAIL（{string.Join("; ", failures)}）");
        return 1;
    }

    private static async Task<List<string>> GetColumnsAsync(DataSession<PalSqliteProvider> db, string table)
    {
        // 注意：PalORM 插值字符串会把所有孔参数化，PRAGMA 不接受参数，
        // 表名只能拼接后用 FormattableStringFactory 包装（探针内为硬编码常量，无注入面）
        var columns = new List<string>();
        var pragma = FormattableStringFactory.Create("PRAGMA table_info(" + table + ")");
        await foreach (var row in db.QueryAsyncEnumerable<ColumnInfoProbe>(pragma))
        {
            columns.Add(row.Name);
        }
        return columns;
    }
}

// ============================================================
// 实体定义
// ============================================================

// SqlSugar 侧：模拟现有库的两列旧表
[SugarTable("ProbeLegacy")]
public class ProbeLegacySugar
{
    [SugarColumn(IsPrimaryKey = true)]
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";
}

// PalORM 侧：同一张表，实体多一个 Extra 列
[Table("ProbeLegacy")]
public partial class ProbeLegacyPalorm
{
    [Key(AutoIncrement = false)] [Column("id")] public string Id { get; set; } = "";

    [Column("name")] public string Name { get; set; } = "";

    [Column("Extra")] public string? Extra { get; set; }
}

// 无 [Column] 特性，用于测定默认列名约定
[Table("ProbeNoColumn")]
public partial class ProbeNoColumnPalorm
{
    [Key(AutoIncrement = false)] public string Id { get; set; } = "";

    public string DisplayName { get; set; } = "";
}

[Projection]
public partial class ColumnInfoProbe
{
    public long Cid { get; set; }

    public string Name { get; set; } = "";

    public string Type { get; set; } = "";

    public long NotNull { get; set; }

    public string? DfltValue { get; set; }

    public long Pk { get; set; }
}
