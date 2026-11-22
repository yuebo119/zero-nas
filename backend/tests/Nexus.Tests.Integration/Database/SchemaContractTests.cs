using System.Reflection;
using System.Runtime.CompilerServices;
using Nexus.Infrastructure.Data;
using PalORM;
using PalORM.Sqlite;
using Xunit;

namespace Nexus.Tests.Integration.Database;

/// <summary>
/// 数据库 schema 契约测试
/// 锁定「全新库初始化后必须存在的全部表」—— PalORM MigrateAsync 的实体发现范围
/// 与 DbInitializerPalorm.PalormEntityTypes 手工列表是否覆盖全部 [Table] 实体，
/// 以前只能靠真机起库才发现（缺表时功能在全新部署上直接坏）。
/// </summary>
public class SchemaContractTests
{
    /// <summary>
    /// 全部应有表的清单（30 张）：25 个 PalORM 映射实体 + AlbumPhotos/ShareLinkFiles
    /// 显式 DDL + Notifications/Snapshots/WebAuthnCredentials 三个在映射清单外、
    /// 依赖 MigrateAsync 自动发现的表。
    /// </summary>
    private static readonly string[] ExpectedTables =
    [
        "Users", "FileItems", "MediaMetadata", "ShareLinks", "AuditLogs", "SearchHistories",
        "Persons", "Faces", "ImageEmbeddings", "SystemSettings", "UserPreferences",
        "BackupPlans", "BackupHistories", "MediaDirectories", "DownloadTasks", "Roles",
        "UserQuotas", "FolderPermissions", "StorageUsageHistories", "ComposeProjects",
        "ComposeVersions", "ComposeEnvironments", "ComposeTemplates", "RefreshTokens",
        "Albums", "AlbumPhotos", "ShareLinkFiles",
        "Notifications", "Snapshots", "WebAuthnCredentials",
    ];

    [Fact]
    public async Task FreshDatabase_ShouldCreateAllExpectedTables()
    {
        // 临时库文件不主动删除（与 RepositoryTestBase 一致：pool 释放后文件仍可能被占用，
        // %TEMP% 下的测试库由系统清理；删除逻辑只会带来 flaky）
        var dbFile = Path.Combine(Path.GetTempPath(), $"schema_contract_{Guid.NewGuid():N}.db");
        await using var pool = DataSessionPool<SqliteProvider>.Create(
            new DbOptions { ConnectionString = $"DataSource={dbFile}" }, maxIdleSize: 2);
        await using var session = await pool.RentAsync();
        await DbInitializerPalorm.InitializeAsync(session);

        var tables = await session.QueryAsync<SchemaTableProjection>(
            FormattableStringFactory.Create(
                "SELECT name AS Name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'", []));
        var names = tables.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missing = ExpectedTables.Where(t => !names.Contains(t)).ToList();
        Assert.True(missing.Count == 0,
            $"全新库缺少表: {string.Join(", ", missing)}（MigrateAsync 发现范围或 ExtraTablesDdl 不全）");
    }

    /// <summary>
    /// 列级契约：每个 [Table] 实体的每个映射属性，新建库里都必须有对应列。
    /// 这条锁住「缺列补齐清单覆盖全部实体」——漏一个实体，该表将来加列时
    /// 存量库不会 ALTER 补齐（FileItems 列序漂移同款事故的根因就是这类清单漂移）。
    /// </summary>
    [Fact]
    public async Task FreshDatabase_EveryMappedProperty_ShouldHaveColumn()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"schema_columns_{Guid.NewGuid():N}.db");
        await using var pool = DataSessionPool<SqliteProvider>.Create(
            new DbOptions { ConnectionString = $"DataSource={dbFile}" }, maxIdleSize: 2);
        await using var session = await pool.RentAsync();
        await DbInitializerPalorm.InitializeAsync(session);

        var coreAssembly = typeof(Nexus.Core.Entities.User).Assembly;
        var tableEntities = coreAssembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && t.GetCustomAttribute<PalORM.TableAttribute>() != null)
            .ToList();

        var problems = new List<string>();
        foreach (var entity in tableEntities)
        {
            var table = entity.GetCustomAttribute<PalORM.TableAttribute>()!.Name;
            var expectedColumns = entity.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.GetCustomAttribute<NotMappedAttribute>() == null)
                .Select(p => p.GetCustomAttribute<ColumnAttribute>()?.Name ?? p.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var actualColumns = (await session.QueryAsync<SchemaTableProjection>(
                FormattableStringFactory.Create($"SELECT name AS Name FROM pragma_table_info('{table}')", [])))
                .Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var missing = expectedColumns.Where(c => !actualColumns.Contains(c)).ToList();
            if (missing.Count > 0)
            {
                problems.Add($"{table}: {string.Join(", ", missing)}");
            }
        }

        Assert.True(problems.Count == 0,
            $"以下表缺列（实体属性在库里没有对应列）: {string.Join("; ", problems)}");
    }
}

/// <summary>
/// sqlite_master 表名投影
/// </summary>
[Projection]
public partial class SchemaTableProjection
{
    public string Name { get; set; } = "";
}
