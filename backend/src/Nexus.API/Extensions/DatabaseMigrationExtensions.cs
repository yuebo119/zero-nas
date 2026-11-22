using Nexus.Core.Data;
using Nexus.Core.Entities;
using Nexus.Core.Helpers;
using Nexus.Infrastructure.AI;
using Nexus.Infrastructure.Data;
using PalORM;
using PalORM.Sqlite;
using Serilog;
using System.Security.Cryptography;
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
    /// schema 所有权在 PalORM（MigrateAsync + PRAGMA 差集补齐）。
    /// </summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app, WebApplicationBuilder builder)
    {
        // PalORM：PRAGMA + 建表 + 缺列补齐 + 角色/模板种子
        var palorm = app.Services.GetRequiredService<DataSessionPool<PalSqliteProvider>>();
        var pragmas = app.Services.GetRequiredService<Nexus.Infrastructure.Configuration.DatabaseOptionsStore>()
            .GetEffectivePragmas();
        await using var session = await palorm.RentAsync();
        ApplySqlitePragmasPalorm(session, pragmas);
        await DbInitializerPalorm.InitializeAsync(session);

        Log.Information("数据库初始化完成（PalORM MigrateAsync + 缺列补齐）");

        // 种子数据：创建默认管理员账号
        await SeedAdminUserAsync(session, builder);

        // 历史物理路径迁移到 users/{ownerId}（幂等；标记文件存在则跳过）
        // Testing 环境使用一次性临时库，无需迁移，也避免污染真实数据目录标记。
        if (!app.Environment.IsEnvironment("Testing"))
        {
            using var migrationScope = app.Services.CreateScope();
            var migrator = migrationScope.ServiceProvider
                .GetRequiredService<Nexus.Core.Interfaces.IStorageLayoutMigrator>();
            await migrator.MigrateAsync();
        }

        // 活跃文件记录唯一约束：并发同名上传由数据库兜底拒绝（历史重复仅告警）
        await EnsureActiveNameUniqueIndexAsync(session);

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
    /// 为同一父目录下的活跃文件建立唯一约束，消除"先查后写"竞态。
    /// 历史库若已有重复（旧的无约束并发上传遗留）会创建失败，仅记录告警不阻断启动。
    /// </summary>
    private static async Task EnsureActiveNameUniqueIndexAsync(DataSession<PalSqliteProvider> db)
    {
        try
        {
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "CREATE UNIQUE INDEX IF NOT EXISTS UX_FileItems_ActiveName "
                + "ON FileItems(OwnerId, COALESCE(ParentId, ''), Name) WHERE IsDeleted = 0"));
            Log.Information("FileItems 活跃记录唯一索引已就绪");
        }
        catch (Exception ex)
        {
            Log.Warning(ex,
                "创建 FileItems 活跃记录唯一索引失败（可能已存在同名重复记录）；"
                + "并发同名上传将由应用层的唯一冲突重试兜底");
        }

        // 大小写不敏感的唯一约束：Windows 文件系统把 "Report.txt" 与 "report.txt"
        // 视为同一文件，BINARY 索引拦不住这种碰撞（两条活跃记录指向同一物理文件）。
        try
        {
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "CREATE UNIQUE INDEX IF NOT EXISTS UX_FileItems_ActiveName_Nocase "
                + "ON FileItems(OwnerId, COALESCE(ParentId, ''), Name COLLATE NOCASE) WHERE IsDeleted = 0"));
            Log.Information("FileItems 活跃记录大小写不敏感唯一索引已就绪");
        }
        catch (Exception ex)
        {
            Log.Warning(ex,
                "创建大小写不敏感唯一索引失败（历史库可能已存在大小写重复记录）；"
                + "应用层 ExistsByNameInParentAsync 仍按 NOCASE 比较，新碰撞会被改名规避");
        }
    }

    /// <summary>
    /// 应用 SQLite PRAGMA 优化设置（PalORM 会话连接）。
    /// 统一入口：与 hangfire.db 连接工厂共用同一组 PRAGMA，
    /// 配置值来自 DatabaseOptionsStore（系统设置可调）。
    /// </summary>
    private static void ApplySqlitePragmasPalorm(
        DataSession<PalSqliteProvider> db, Core.Configuration.PragmaSettings pragmas)
    {
        try
        {
            SqlitePragmaInitializer.Apply(sql =>
                db.ExecuteAsync(FormattableStringFactory.Create(sql)).GetAwaiter().GetResult(), pragmas);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "应用 SQLite PRAGMA 设置失败（PalORM）");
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
            var userCount = await db.CountAsync<User>(FormattableStringFactory.Create("1 = 1", []));
            if (userCount > 0) return;

            var isProduction = !builder.Environment.IsDevelopment()
                && !builder.Environment.IsEnvironment("Testing");
            var configuredPassword = builder.Configuration["DefaultAdmin:Password"];
            string adminPassword;
            var generatedPassword = false;

            if (!string.IsNullOrWhiteSpace(configuredPassword))
            {
                // 生产环境不接受弱口令：默认账号是公开已知用户名，弱口令等于公开管理员入口。
                if (isProduction && (configuredPassword.Length < 12
                    || configuredPassword.Equals("admin123", StringComparison.OrdinalIgnoreCase)))
                {
                    throw new InvalidOperationException(
                        "DefaultAdmin:Password 过弱：生产环境至少 12 个字符且不得使用默认口令。");
                }

                adminPassword = configuredPassword;
            }
            else if (isProduction)
            {
                // 未配置时生成一次性随机口令并在本次启动日志输出一次，
                // 既避免"所有部署共享 admin123"，也保证首次部署有可用入口。
                adminPassword = GenerateAdminPassword();
                generatedPassword = true;
            }
            else
            {
                // Development/Testing 保留固定口令，便于本地与集成测试登录。
                adminPassword = "admin123";
            }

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

            if (generatedPassword)
            {
                // 仅在口令由系统生成时输出一次（运营者需要它完成首登）；
                // 配置来源的口令绝不写日志。
                Log.Warning(
                    "已创建默认管理员 admin，一次性初始口令：{Password}。请登录后立即修改，本口令不会再次输出。",
                    adminPassword);
            }
            else
            {
                Log.Information("默认管理员账号已创建: admin（口令来自 DefaultAdmin:Password 配置）");
            }
        }
        catch (Exception ex)
        {
            // 弱口令属于配置错误：必须让启动失败，不能吞掉后以"无管理员"状态继续运行。
            if (ex is InvalidOperationException)
            {
                Log.Error(ex, "默认管理员配置无效，拒绝启动");
                throw;
            }

            Log.Warning(ex, "创建默认管理员账号失败");
        }
    }

    /// <summary>
    /// 生成满足登录校验的随机初始口令（大小写字母 + 数字 + 符号，24 字符）。
    /// </summary>
    private static string GenerateAdminPassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnopqrstuvwxyz";
        const string digits = "23456789";
        const string symbols = "!@#$%^&*";
        const string all = upper + lower + digits + symbols;
        var chars = new char[24];

        chars[0] = upper[RandomNumberGenerator.GetInt32(upper.Length)];
        chars[1] = lower[RandomNumberGenerator.GetInt32(lower.Length)];
        chars[2] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        chars[3] = symbols[RandomNumberGenerator.GetInt32(symbols.Length)];
        for (var i = 4; i < chars.Length; i++)
        {
            chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];
        }

        // Fisher-Yates 打乱，避免前四位固定字符类型顺序
        for (var i = chars.Length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        return new string(chars);
    }
}
