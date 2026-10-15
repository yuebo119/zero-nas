using Hangfire;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PalORM;
using PalORM.Sqlite;
using Serilog;
using SqlSugar;
// SqlSugar 与 PalORM 都有 SqliteProvider 类型，迁移过渡期用别名区分
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace Nexus.Tests.Integration.Fixtures;

/// <summary>
/// 自定义 WebApplicationFactory，用于集成测试
/// 使用独立 SQLite 数据库隔离测试环境
/// </summary>
public class NexusWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _testDbPath = Path.Combine(
        Path.GetTempPath(), $"nexus_integration_{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // 设置测试环境（Program.cs 会跳过 Serilog 配置）
        builder.UseEnvironment("Testing");

        // 使用静默 Logger（不写入任何 Sink），彻底避免 disposed object 崩溃
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Fatal()
            .CreateLogger();

        builder.ConfigureServices(services =>
        {
            // Windows 上 Web 宿主默认注册 EventLog 日志器，宿主释放时与其竞态写入已释放对象，
            // testhost 进程随之崩溃（基线提交即存在，崩溃点随机，导致测试计数不稳定）。
            // 按提供器别名过滤掉 EventLog，Console/Debug 等其余提供器不受影响。
            services.Configure<LoggerFilterOptions>(options =>
                options.Rules.Add(new LoggerFilterRule("EventLog", null, LogLevel.None, null)));

            // 移除现有的 SqlSugar 客户端注册
            var sqlSugarDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(ISqlSugarClient));
            if (sqlSugarDescriptor != null)
            {
                services.Remove(sqlSugarDescriptor);
            }

            // 注册测试用的 SqlSugar 客户端（独立 SQLite 文件）
            services.AddSingleton<ISqlSugarClient>(_ =>
            {
                return new SqlSugarScope(new ConnectionConfig
                {
                    DbType = DbType.Sqlite,
                    ConnectionString = $"DataSource={_testDbPath}",
                    IsAutoCloseConnection = true,
                    InitKeyType = InitKeyType.Attribute,
                });
            });

            // 迁移过渡期：PalORM 会话池同样重定向到测试库
            // （Program.cs 里按生产连接串注册，不替换则测试连到另一个空库）
            var poolDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DataSessionPool<PalSqliteProvider>));
            if (poolDescriptor != null)
            {
                services.Remove(poolDescriptor);
            }
            services.AddSingleton(DataSessionPool<PalSqliteProvider>.Create(
                new DbOptions { ConnectionString = $"DataSource={_testDbPath}" }, maxIdleSize: 4));

            // 移除 Hangfire 相关服务（测试环境不需要后台任务）
            var hangfireDescriptors = services.Where(
                d => d.ServiceType.FullName?.Contains("Hangfire") == true).ToList();
            foreach (var descriptor in hangfireDescriptors)
            {
                services.Remove(descriptor);
            }

            // 重新配置 Hangfire 使用内存存储
            services.AddHangfire(config => config
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UseInMemoryStorage());
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            // 安全关闭 Serilog（避免 disposed object 崩溃）
            try { Log.CloseAndFlush(); } catch { /* 忽略 */ }
            // 清理临时测试数据库文件
            try { File.Delete(_testDbPath); } catch { /* 忽略清理失败 */ }
        }
    }
}
