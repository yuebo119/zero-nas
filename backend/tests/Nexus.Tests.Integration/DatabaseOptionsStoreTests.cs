using Microsoft.Extensions.Configuration;
using Nexus.Core.Configuration;
using Nexus.Infrastructure.Configuration;

namespace Nexus.Tests.Integration.Data;

/// <summary>
/// DatabaseOptionsStore 测试：连接串优先级（环境变量 &gt; 文件 &gt; appsettings）、
/// 配置读写、损坏回退、连接串校验。
/// 本程序集 xunit.runner.json 关闭并行化，环境变量操作安全。
/// </summary>
public class DatabaseOptionsStoreTests
{
    private static (DatabaseOptionsStore Store, string DataDir, string ConfigPath) CreateStore(
        Dictionary<string, string?>? appSettings = null)
    {
        var dataDir = Path.Combine(Path.GetTempPath(), "nexus-dbopt-" + Guid.NewGuid().ToString("n"));
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(appSettings ?? new Dictionary<string, string?>())
            .Build();
        return (new DatabaseOptionsStore(configuration, dataDir), dataDir,
            Path.Combine(dataDir, "database.json"));
    }

    [Fact]
    public void Save_ThenLoad_RoundTrips()
    {
        var (store, _, configPath) = CreateStore();

        store.Save(new DatabaseOptions
        {
            NexusConnectionString = "Data Source=/tmp/a.db",
            HangfireConnectionString = "Data Source=/tmp/b.db",
            Pragmas = new PragmaSettings { BusyTimeoutMs = 1234, ForeignKeys = false }
        });

        File.Exists(configPath).Should().BeTrue();

        var loaded = store.Load();
        loaded.Should().NotBeNull();
        loaded!.NexusConnectionString.Should().Be("Data Source=/tmp/a.db");
        loaded.HangfireConnectionString.Should().Be("Data Source=/tmp/b.db");
        loaded.Pragmas.BusyTimeoutMs.Should().Be(1234);
        loaded.Pragmas.ForeignKeys.Should().BeFalse();
    }

    [Fact]
    public void Load_无文件_返回null()
    {
        var (store, _, _) = CreateStore();
        store.Load().Should().BeNull();
    }

    [Fact]
    public void Load_损坏文件_返回null不抛异常()
    {
        var (store, _, configPath) = CreateStore();
        File.WriteAllText(configPath, "{ this is not valid json ]");

        var loaded = store.Load();
        loaded.Should().BeNull();
    }

    [Fact]
    public void ResolveNexus_无文件无配置_返回内置默认()
    {
        var (store, _, _) = CreateStore();

        var (cs, source) = store.ResolveNexus();

        cs.Should().Be("Data Source=nexus.db");
        source.Should().Be(ConfigSource.AppSettings);
    }

    [Fact]
    public void ResolveNexus_appsettings值_来源标记为AppSettings()
    {
        var (store, _, _) = CreateStore(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Data Source=from-appsettings.db"
        });

        var (cs, source) = store.ResolveNexus();

        cs.Should().Be("Data Source=from-appsettings.db");
        source.Should().Be(ConfigSource.AppSettings);
    }

    [Fact]
    public void ResolveNexus_文件覆盖appsettings()
    {
        var (store, _, _) = CreateStore(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Data Source=from-appsettings.db"
        });
        store.Save(new DatabaseOptions { NexusConnectionString = "Data Source=from-file.db" });

        var (cs, source) = store.ResolveNexus();

        cs.Should().Be("Data Source=from-file.db");
        source.Should().Be(ConfigSource.File);
    }

    [Fact]
    public void ResolveNexus_环境变量覆盖文件()
    {
        const string envKey = "ConnectionStrings__DefaultConnection";
        var original = Environment.GetEnvironmentVariable(envKey);
        var (store, _, _) = CreateStore(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Data Source=from-appsettings.db"
        });
        store.Save(new DatabaseOptions { NexusConnectionString = "Data Source=from-file.db" });

        try
        {
            Environment.SetEnvironmentVariable(envKey, "Data Source=from-env.db");

            var (cs, source) = store.ResolveNexus();

            cs.Should().Be("Data Source=from-env.db");
            source.Should().Be(ConfigSource.Environment);
        }
        finally
        {
            Environment.SetEnvironmentVariable(envKey, original);
        }
    }

    [Fact]
    public void ResolveHangfire_环境变量覆盖文件()
    {
        const string envKey = "Hangfire__Storage__ConnectionString";
        var original = Environment.GetEnvironmentVariable(envKey);
        var (store, _, _) = CreateStore(new Dictionary<string, string?>
        {
            ["Hangfire:Storage:ConnectionString"] = "Data Source=from-appsettings.db"
        });
        store.Save(new DatabaseOptions { HangfireConnectionString = "Data Source=from-file.db" });

        try
        {
            Environment.SetEnvironmentVariable(envKey, "Data Source=from-env.db");

            var (cs, source) = store.ResolveHangfire();

            cs.Should().Be("Data Source=from-env.db");
            source.Should().Be(ConfigSource.Environment);
        }
        finally
        {
            Environment.SetEnvironmentVariable(envKey, original);
        }
    }

    [Fact]
    public void ApplyToConfiguration_写回两个生效连接串()
    {
        var (store, _, _) = CreateStore(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Data Source=from-appsettings.db",
            ["Hangfire:Storage:ConnectionString"] = "Data Source=hangfire-from-appsettings.db"
        });
        store.Save(new DatabaseOptions
        {
            NexusConnectionString = "Data Source=nexus-effective.db",
            HangfireConnectionString = "Data Source=hangfire-effective.db"
        });

        var manager = new ConfigurationManager();
        manager.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Data Source=from-appsettings.db"
        });
        store.ApplyToConfiguration(manager);

        manager.GetConnectionString("DefaultConnection").Should().Be("Data Source=nexus-effective.db");
        manager["Hangfire:Storage:ConnectionString"].Should().Be("Data Source=hangfire-effective.db");
    }

    [Fact]
    public void GetEffectivePragmas_无文件_返回默认值()
    {
        var (store, _, _) = CreateStore();

        var pragmas = store.GetEffectivePragmas();

        pragmas.BusyTimeoutMs.Should().Be(5000);
        pragmas.CacheSizeKb.Should().Be(-65536);
        pragmas.Synchronous.Should().Be("NORMAL");
        pragmas.ForeignKeys.Should().BeTrue();
    }

    [Fact]
    public void GetEffectivePragmas_有文件_返回文件值()
    {
        var (store, _, _) = CreateStore();
        store.Save(new DatabaseOptions
        {
            Pragmas = new PragmaSettings { BusyTimeoutMs = 999, Synchronous = "FULL" }
        });

        var pragmas = store.GetEffectivePragmas();

        pragmas.BusyTimeoutMs.Should().Be(999);
        pragmas.Synchronous.Should().Be("FULL");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Server=localhost")] // 缺 Data Source
    public void ValidateConnectionString_不合法输入_返回错误(string? input)
    {
        var (store, _, _) = CreateStore();

        var (isValid, _, _, error, _) = store.ValidateConnectionString(input);

        isValid.Should().BeFalse();
        error.Should().NotBeNull();
    }

    [Fact]
    public void ValidateConnectionString_已存在的SQLite文件_合法但警告数据切换()
    {
        var (store, dataDir, _) = CreateStore();
        var dbPath = Path.Combine(dataDir, "existing.db");
        File.WriteAllBytes(dbPath, "SQLite format 3\0"u8.ToArray());

        var (isValid, resolved, fileExists, error, warning) =
            store.ValidateConnectionString($"Data Source={dbPath}");

        isValid.Should().BeTrue();
        resolved.Should().Be(dbPath);
        fileExists.Should().BeTrue();
        error.Should().BeNull();
        warning.Should().Contain("已存在");
    }

    [Fact]
    public void ValidateConnectionString_已存在的非SQLite文件_拒绝()
    {
        var (store, dataDir, _) = CreateStore();
        var filePath = Path.Combine(dataDir, "not-a-db.txt");
        File.WriteAllText(filePath, "hello");

        var (isValid, _, _, error, _) = store.ValidateConnectionString($"Data Source={filePath}");

        isValid.Should().BeFalse();
        error.Should().Contain("不是 SQLite");
    }

    [Fact]
    public void ValidateConnectionString_目录不存在_拒绝()
    {
        var (store, _, _) = CreateStore();
        var missing = Path.Combine(Path.GetTempPath(), "nexus-no-such-dir-" + Guid.NewGuid().ToString("n"), "x.db");

        var (isValid, _, _, error, _) = store.ValidateConnectionString($"Data Source={missing}");

        isValid.Should().BeFalse();
        error.Should().Contain("目录不存在");
    }

    [Fact]
    public void ValidateConnectionString_可写目录的新文件_合法并警告将建空库()
    {
        var (store, dataDir, _) = CreateStore();
        var dbPath = Path.Combine(dataDir, "fresh.db");

        var (isValid, resolved, fileExists, error, warning) =
            store.ValidateConnectionString($"Data Source={dbPath}");

        isValid.Should().BeTrue();
        resolved.Should().Be(dbPath);
        fileExists.Should().BeFalse();
        error.Should().BeNull();
        warning.Should().Contain("不存在");
    }
}
