using System.Runtime.CompilerServices;
using PalORM;
using PalORM.Sqlite;
using SqlSugar;
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace PalOrmProbes;

/// <summary>
/// 探针四（诊断）：枚举列的存储表示与 PalORM 解析行为。
/// 背景：User.Role（UserRole.User=2）经 SqlSugar 写入后，PalORM 读取报
/// "Value '2' does not match a defined member"；需确定库中实际存储形态
/// 与 PalORM 解析规则，决定迁移策略（值转换器 or 列类型调整）。
/// </summary>
public static class Probe4
{
    public static async Task<int> RunAsync()
    {
        var dir = Path.Combine(Path.GetTempPath(), "palorm-probe");
        Directory.CreateDirectory(dir);
        var dbPath = Path.Combine(dir, "probe4.db");
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var p = dbPath + suffix;
            if (File.Exists(p)) File.Delete(p);
        }

        // 1. SqlSugar 建表写枚举（模拟 User.Role 的存储路径）
        using (var sugar = new SqlSugarScope(new ConnectionConfig
        {
            DbType = DbType.Sqlite,
            ConnectionString = $"Data Source={dbPath}",
            IsAutoCloseConnection = true,
            InitKeyType = InitKeyType.Attribute,
        }))
        {
            sugar.CodeFirst.InitTables(typeof(ProbeEnumSugar));
            sugar.Insertable(new ProbeEnumSugar { Id = "e1", Role = ProbeRole.Second, Status = ProbeStatus.Active }).ExecuteCommand();
        }

        // 2. 原生读取列内容（不经过任何 ORM）
        await using var db = await DataSession<PalSqliteProvider>.CreateAsync(new DbOptions
        {
            ConnectionString = $"Data Source={dbPath}"
        });

        var raw = await db.QueryAsync<RawColumnProbe>(
            FormattableStringFactory.Create("SELECT Id, CAST(Role AS TEXT) AS Name FROM ProbeEnums"));
        foreach (var row in raw)
        {
            Console.WriteLine($"  原生读取: Id={row.Id}, Role 列内容=[{row.Name}]");
        }

        // 3. PalORM 读枚举列
        try
        {
            var rows = await db.From<ProbeEnumPalorm>().ToListAsync();
            Console.WriteLine($"  PalORM 读枚举: 成功, Role={rows[0].Role}, Status={rows[0].Status}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  PalORM 读枚举: 抛错 {ex.GetType().Name}: {ex.Message}");
        }

        // 4. PalORM 写枚举后再原生读（确定 PalORM 的存储形态）
        await db.InsertAsync(new ProbeEnumPalorm { Id = "e2", Role = ProbeRole.Second, Status = ProbeStatus.Active });
        var raw2 = await db.QueryAsync<RawColumnProbe>(
            FormattableStringFactory.Create("SELECT Id, CAST(Role AS TEXT) AS Name FROM ProbeEnums WHERE Id = 'e2'"));
        foreach (var row in raw2)
        {
            Console.WriteLine($"  PalORM 写入后原生读: Id={row.Id}, Role 列内容=[{row.Name}]");
        }

        return 0;
    }
}

public enum ProbeRole
{
    First = 0,
    Second = 2
}

public enum ProbeStatus
{
    Inactive = 0,
    Active = 1
}

[SugarTable("ProbeEnums")]
public class ProbeEnumSugar
{
    [SugarColumn(IsPrimaryKey = true)]
    public string Id { get; set; } = "";

    public ProbeRole Role { get; set; }

    public ProbeStatus Status { get; set; }
}

[Table("ProbeEnums")]
public partial class ProbeEnumPalorm
{
    [Key(AutoIncrement = false)] public string Id { get; set; } = "";

    public ProbeRole Role { get; set; }

    public ProbeStatus Status { get; set; }
}

[Projection]
public partial class RawColumnProbe
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";
}
