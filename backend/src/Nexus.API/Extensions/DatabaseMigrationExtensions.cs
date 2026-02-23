using Microsoft.EntityFrameworkCore;
using Nexus.Core.Helpers;
using Nexus.Infrastructure.AI;
using Nexus.Infrastructure.Data;
using Serilog;

namespace Nexus.API.Extensions;

/// <summary>
/// 数据库初始化和迁移扩展方法
/// </summary>
public static class DatabaseMigrationExtensions
{
    /// <summary>
    /// 初始化数据库：创建表、执行 PRAGMA 优化、手动迁移、种子数据
    /// </summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app, WebApplicationBuilder builder)
    {
        using var scope = app.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // SQLite 性能优化 PRAGMA 设置（在迁移之前设置）
        await ApplySqlitePragmasAsync(dbContext);

        // 使用 EF Core Migrations 管理数据库 schema
        await ApplyMigrationsAsync(dbContext);

        // 兼容性：对已有数据库执行手动迁移（已有列/表则跳过）
        await RunManualMigrationsAsync(dbContext);

        Log.Information("数据库初始化完成");

        // 种子数据：创建默认管理员账号
        await SeedAdminUserAsync(dbContext, builder);

        // AI 模型初始化（后台异步，不阻塞启动）
        var modelManager = scope.ServiceProvider.GetRequiredService<OnnxModelManager>();
        SafeFireAndForget.Observe(
            Task.Run(async () =>
            {
                await modelManager.InitializeAsync();
                Log.Information("AI 模型初始化完成（后台）");
            }),
            ex => Log.Warning(ex, "AI 模型初始化失败，AI 功能将不可用"));
    }

    /// <summary>
    /// 应用 EF Core Migrations
    /// 对于已有数据库（通过 EnsureCreated 创建），会标记 InitialCreate 为已应用
    /// </summary>
    private static async Task ApplyMigrationsAsync(AppDbContext dbContext)
    {
        try
        {
            var pendingMigrations = (await dbContext.Database.GetPendingMigrationsAsync()).ToList();

            if (pendingMigrations.Count == 0)
            {
                Log.Information("数据库已是最新版本，无需迁移");
                return;
            }

            // 检查数据库是否已经存在表（由 EnsureCreated 创建）
            var connection = dbContext.Database.GetDbConnection();
            if (connection.State != System.Data.ConnectionState.Open)
                await connection.OpenAsync();

            using var checkCmd = connection.CreateCommand();
            checkCmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='Users'";
            var hasExistingTables = Convert.ToInt32(await checkCmd.ExecuteScalarAsync()) > 0;

            if (hasExistingTables && pendingMigrations.Contains("20260216153120_InitialCreate"))
            {
                // 已有数据库：标记 InitialCreate 为已应用，避免重复建表
                using var insertCmd = connection.CreateCommand();
                insertCmd.CommandText = @"
                    CREATE TABLE IF NOT EXISTS __EFMigrationsHistory (
                        MigrationId TEXT NOT NULL PRIMARY KEY,
                        ProductVersion TEXT NOT NULL
                    );
                    INSERT OR IGNORE INTO __EFMigrationsHistory (MigrationId, ProductVersion)
                    VALUES ('20260216153120_InitialCreate', '10.0.2');
                ";
                await insertCmd.ExecuteNonQueryAsync();
                Log.Information("已有数据库检测到，标记 InitialCreate 迁移为已应用");

                // 重新检查待执行的迁移（排除已标记的 InitialCreate）
                pendingMigrations = (await dbContext.Database.GetPendingMigrationsAsync()).ToList();
            }

            if (pendingMigrations.Count > 0)
            {
                Log.Information("正在应用 {Count} 个数据库迁移: {Migrations}",
                    pendingMigrations.Count, string.Join(", ", pendingMigrations));
                await dbContext.Database.MigrateAsync();
                Log.Information("数据库迁移完成");
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "EF Core 迁移失败，回退到 EnsureCreated");
            await dbContext.Database.EnsureCreatedAsync();
        }
    }

    /// <summary>
    /// 应用 SQLite PRAGMA 性能优化
    /// </summary>
    private static async Task ApplySqlitePragmasAsync(AppDbContext dbContext)
    {
        try
        {
            var connection = dbContext.Database.GetDbConnection();
            await connection.OpenAsync();

            using var pragmaCmd = connection.CreateCommand();
            pragmaCmd.CommandText = @"
                PRAGMA journal_mode=WAL;
                PRAGMA synchronous=NORMAL;
                PRAGMA cache_size=-64000;
                PRAGMA mmap_size=268435456;
                PRAGMA temp_store=MEMORY;
                PRAGMA busy_timeout=5000;
                PRAGMA foreign_keys=ON;
            ";
            await pragmaCmd.ExecuteNonQueryAsync();

            Log.Information("SQLite 性能优化 PRAGMA 设置完成");
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "设置 SQLite PRAGMA 时出错");
        }
    }

    /// <summary>
    /// 执行手动数据库迁移
    /// </summary>
    private static async Task RunManualMigrationsAsync(AppDbContext dbContext)
    {
        var connection = dbContext.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
            await connection.OpenAsync();

        // 迁移：添加 ShareLinks.IsBatch 列
        await AddColumnIfNotExistsAsync(connection, "ShareLinks", "IsBatch",
            "ALTER TABLE ShareLinks ADD COLUMN IsBatch INTEGER NOT NULL DEFAULT 0");

        // 迁移：创建 DownloadTasks 表
        await CreateTableIfNotExistsAsync(connection, "DownloadTasks", @"
            CREATE TABLE DownloadTasks (
                Id TEXT PRIMARY KEY NOT NULL,
                Name TEXT NOT NULL,
                Url TEXT NOT NULL,
                Type INTEGER NOT NULL DEFAULT 0,
                Status INTEGER NOT NULL DEFAULT 0,
                TotalSize INTEGER NOT NULL DEFAULT 0,
                DownloadedSize INTEGER NOT NULL DEFAULT 0,
                SavePath TEXT NOT NULL,
                ErrorMessage TEXT,
                Seeds INTEGER,
                Peers INTEGER,
                Ratio REAL,
                OwnerId TEXT NOT NULL,
                CreatedAt TEXT NOT NULL,
                CompletedAt TEXT,
                UpdatedAt TEXT NOT NULL,
                FOREIGN KEY (OwnerId) REFERENCES Users(Id) ON DELETE CASCADE
            );
            CREATE INDEX IX_DownloadTasks_OwnerId ON DownloadTasks(OwnerId);
            CREATE INDEX IX_DownloadTasks_Status ON DownloadTasks(Status);
            CREATE INDEX IX_DownloadTasks_CreatedAt ON DownloadTasks(CreatedAt);
        ");

        // 迁移：添加 Users.PreferredLocale 列
        await AddColumnIfNotExistsAsync(connection, "Users", "PreferredLocale",
            "ALTER TABLE Users ADD COLUMN PreferredLocale TEXT NOT NULL DEFAULT 'zh-CN'");
    }

    /// <summary>
    /// 如果列不存在则添加
    /// </summary>
    private static async Task AddColumnIfNotExistsAsync(
        System.Data.Common.DbConnection connection, string table, string column, string alterSql)
    {
        try
        {
            using var checkCmd = connection.CreateCommand();
            checkCmd.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name='{column}'";
            var exists = Convert.ToInt32(await checkCmd.ExecuteScalarAsync()) > 0;

            if (!exists)
            {
                using var alterCmd = connection.CreateCommand();
                alterCmd.CommandText = alterSql;
                await alterCmd.ExecuteNonQueryAsync();
                Log.Information("数据库迁移：添加 {Table}.{Column} 列", table, column);
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "检查/添加 {Table}.{Column} 列时出错（可能列已存在）", table, column);
        }
    }

    /// <summary>
    /// 如果表不存在则创建
    /// </summary>
    private static async Task CreateTableIfNotExistsAsync(
        System.Data.Common.DbConnection connection, string table, string createSql)
    {
        try
        {
            using var checkCmd = connection.CreateCommand();
            checkCmd.CommandText = $"SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='{table}'";
            var exists = Convert.ToInt32(await checkCmd.ExecuteScalarAsync()) > 0;

            if (!exists)
            {
                using var createCmd = connection.CreateCommand();
                createCmd.CommandText = createSql;
                await createCmd.ExecuteNonQueryAsync();
                Log.Information("数据库迁移：创建 {Table} 表", table);
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "检查/创建 {Table} 表时出错", table);
        }
    }

    /// <summary>
    /// 创建默认管理员账号
    /// </summary>
    private static async Task SeedAdminUserAsync(AppDbContext dbContext, WebApplicationBuilder builder)
    {
        if (!await dbContext.Users.AnyAsync())
        {
            var adminPassword = builder.Configuration["DefaultAdminPassword"]
                ?? Environment.GetEnvironmentVariable("NEXUS_ADMIN_PASSWORD")
                ?? "admin123";

            var adminUser = new Nexus.Core.Entities.User
            {
                Id = "usr_admin_001",
                Username = "admin",
                Email = "admin@nexus.local",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword),
                Role = Nexus.Core.Entities.UserRole.Admin,
                StorageQuota = 1099511627776, // 1TB
                StorageUsed = 0,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            dbContext.Users.Add(adminUser);
            await dbContext.SaveChangesAsync();
            Log.Information("默认管理员账号已创建");
        }
    }
}
