using Hangfire;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Serilog;

namespace Nexus.Tests.Integration.Fixtures;

/// <summary>
/// 自定义 WebApplicationFactory，用于集成测试
/// 使用 SQLite 内存数据库隔离测试环境
/// </summary>
public class NexusWebApplicationFactory : WebApplicationFactory<Program>
{
    private SqliteConnection? _connection;
    private SqliteConnection? _hangfireConnection;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // 设置测试环境（Program.cs 会跳过 Serilog 配置）
        builder.UseEnvironment("Testing");

        // 重置 Serilog 为简单控制台输出（避免 RegisteredLogger 错误）
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Warning()
            .WriteTo.Console()
            .CreateLogger();

        builder.ConfigureServices(services =>
        {
            // 移除现有的 DbContext 注册
            var dbContextDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (dbContextDescriptor != null)
            {
                services.Remove(dbContextDescriptor);
            }

            // 创建 SQLite 内存连接（保持打开状态）
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();

            // 注册测试用的 DbContext
            services.AddDbContext<AppDbContext>(options =>
            {
                options.UseSqlite(_connection);
            });

            // 移除 Hangfire 相关服务（测试环境不需要后台任务）
            var hangfireDescriptors = services.Where(
                d => d.ServiceType.FullName?.Contains("Hangfire") == true).ToList();
            foreach (var descriptor in hangfireDescriptors)
            {
                services.Remove(descriptor);
            }

            // 创建独立的 Hangfire 内存数据库
            _hangfireConnection = new SqliteConnection("DataSource=:memory:");
            _hangfireConnection.Open();

            // 重新配置 Hangfire 使用内存数据库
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
            _connection?.Dispose();
            _hangfireConnection?.Dispose();
        }
    }
}
