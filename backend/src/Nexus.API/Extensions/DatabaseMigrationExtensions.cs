using Nexus.Core.Entities;
using Nexus.Core.Helpers;
using Nexus.Infrastructure.AI;
using Nexus.Infrastructure.Data;
using PalORM;
using PalORM.Sqlite;
using Serilog;
using SqlSugar;
// SqlSugar 与 PalORM 都有 SqliteProvider 类型，迁移过渡期用别名区分
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;
using System.Runtime.CompilerServices;

namespace Nexus.API.Extensions;

/// <summary>
/// 数据库初始化和迁移扩展方法
/// </summary>
public static class DatabaseMigrationExtensions
{
    /// <summary>
    /// 初始化数据库：PalORM 建表 + 缺列补齐 + PRAGMA 优化 + 种子数据。
    /// 迁移过渡期：schema 所有权已切到 PalORM（MigrateAsync + PRAGMA 差集补齐），
    /// SqlSugar 客户端仍保留给健康检查与 ExecutionLogService 使用。
    /// </summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app, WebApplicationBuilder builder)
    {
        var db = app.Services.GetRequiredService<ISqlSugarClient>();

        // SQLite 性能优化 PRAGMA 设置（SqlSugar 侧连接）
        ApplySqlitePragmas(db);

        // PalORM：建表 + 缺列补齐 + 角色/模板种子
        var palorm = app.Services.GetRequiredService<DataSessionPool<PalSqliteProvider>>();
        await using var session = await palorm.RentAsync();
        ApplySqlitePragmasPalorm(session);
        await DbInitializerPalorm.InitializeAsync(session);

        Log.Information("数据库初始化完成（PalORM MigrateAsync + 缺列补齐）");

        // 种子数据：创建默认管理员账号
        await SeedAdminUserAsync(session, builder);

        // AI 模型初始化（后台异步，不阻塞启动）
        using var scope = app.Services.CreateScope();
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
    /// 应用 SQLite PRAGMA 优化设置（PalORM 侧连接，与 SqlSugar 侧一致）
    /// </summary>
    private static void ApplySqlitePragmasPalorm(DataSession<PalSqliteProvider> db)
    {
        try
        {
            db.ExecuteAsync(FormattableStringFactory.Create("PRAGMA busy_timeout=5000;")).GetAwaiter().GetResult();
            db.ExecuteAsync(FormattableStringFactory.Create("PRAGMA journal_mode=WAL;")).GetAwaiter().GetResult();
            db.ExecuteAsync(FormattableStringFactory.Create("PRAGMA synchronous=NORMAL;")).GetAwaiter().GetResult();
            db.ExecuteAsync(FormattableStringFactory.Create("PRAGMA cache_size=-65536;")).GetAwaiter().GetResult();
            db.ExecuteAsync(FormattableStringFactory.Create("PRAGMA temp_store=MEMORY;")).GetAwaiter().GetResult();
            db.ExecuteAsync(FormattableStringFactory.Create("PRAGMA mmap_size=268435456;")).GetAwaiter().GetResult();
            db.ExecuteAsync(FormattableStringFactory.Create("PRAGMA foreign_keys=ON;")).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "应用 SQLite PRAGMA 设置失败（PalORM）");
        }
    }

    /// <summary>
    /// 应用 SQLite PRAGMA 优化设置
    /// </summary>
    private static void ApplySqlitePragmas(ISqlSugarClient db)
    {
        try
        {
            db.Ado.ExecuteCommand("PRAGMA busy_timeout=5000;"); // 5秒等待锁释放
            db.Ado.ExecuteCommand("PRAGMA journal_mode=WAL;");
            db.Ado.ExecuteCommand("PRAGMA synchronous=NORMAL;");
            db.Ado.ExecuteCommand("PRAGMA cache_size=-65536;"); // 64MB
            db.Ado.ExecuteCommand("PRAGMA temp_store=MEMORY;");
            db.Ado.ExecuteCommand("PRAGMA mmap_size=268435456;"); // 256MB
            db.Ado.ExecuteCommand("PRAGMA foreign_keys=ON;");
            Log.Information("SQLite PRAGMA 优化设置已应用");
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "应用 SQLite PRAGMA 设置失败");
        }
    }

    /// <summary>
    /// 种子数据：创建默认管理员账号
    /// </summary>
    private static async Task SeedAdminUserAsync(DataSession<PalSqliteProvider> db, WebApplicationBuilder builder)
    {
        try
        {
            // 检查是否已有用户
            var userCount = await db.CountAsync<User>(FormattableStringFactory.Create("1 = 1", Array.Empty<object?>()));
            if (userCount > 0) return;

            var adminPassword = builder.Configuration["DefaultAdmin:Password"] ?? "admin123";
            var adminEmail = builder.Configuration["DefaultAdmin:Email"] ?? "admin@nexus.local";

            var admin = new User
            {
                Id = Guid.NewGuid().ToString(),
                Username = "admin",
                Email = adminEmail,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword),
                Role = UserRole.Admin,
                StorageQuota = -1,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            await db.InsertAsync(admin);

            // 创建管理员配额记录
            var quota = new UserQuota
            {
                Id = Guid.NewGuid().ToString(),
                UserId = admin.Id,
                StorageLimit = -1,
                SingleFileLimit = -1,
                UnlimitedStorage = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            await db.InsertAsync(quota);

            Log.Information("默认管理员账号已创建: admin / {Password}", adminPassword);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "创建默认管理员账号失败");
        }
    }
}
