using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Nexus.Core.Configuration;

namespace Nexus.Infrastructure.Configuration;

/// <summary>
/// 配置值来源（用于界面展示当前生效值由谁提供）。
/// </summary>
public enum ConfigSource
{
    /// <summary>appsettings.json 或内置默认值</summary>
    AppSettings,

    /// <summary>数据目录 database.json（用户在系统设置中保存的值）</summary>
    File,

    /// <summary>环境变量（Docker / 部署契约，优先级最高）</summary>
    Environment
}

/// <summary>
/// 数据库配置存储：数据目录 database.json 的读写与生效值解析。
/// 连接串优先级：环境变量 &gt; database.json &gt; appsettings.json；
/// PRAGMA 优化项只认 database.json。文件不存在时懒创建（首次保存才落盘），
/// 文件损坏时回退 appsettings 不阻塞启动。
/// </summary>
public sealed class DatabaseOptionsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly IConfiguration _configuration;
    private readonly string _filePath;
    private readonly object _gate = new();

    public DatabaseOptionsStore(IConfiguration configuration, string dataDirectory)
    {
        _configuration = configuration;
        Directory.CreateDirectory(dataDirectory);
        _filePath = Path.Combine(dataDirectory, "database.json");
    }

    /// <summary>配置文件完整路径（界面展示用）。</summary>
    public string FilePath => _filePath;

    /// <summary>
    /// 读取文件中的配置。文件不存在或内容损坏时返回 null（不抛异常）。
    /// </summary>
    public DatabaseOptions? Load()
    {
        lock (_gate)
        {
            if (!File.Exists(_filePath)) return null;
            try
            {
                return JsonSerializer.Deserialize<DatabaseOptions>(File.ReadAllText(_filePath));
            }
            catch
            {
                return null;
            }
        }
    }

    /// <summary>
    /// 保存配置到数据目录（临时文件加移动，避免半写文件）。
    /// </summary>
    public void Save(DatabaseOptions options)
    {
        lock (_gate)
        {
            var temp = _filePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(options, JsonOptions));
            File.Move(temp, _filePath, overwrite: true);
        }
    }

    /// <summary>
    /// 解析 nexus.db 生效连接串及来源。优先级：环境变量 &gt; database.json &gt; appsettings。
    /// </summary>
    public (string ConnectionString, ConfigSource Source) ResolveNexus()
    {
        var fromEnv = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        if (!string.IsNullOrWhiteSpace(fromEnv))
            return (fromEnv, ConfigSource.Environment);

        var fromFile = Load()?.NexusConnectionString;
        if (!string.IsNullOrWhiteSpace(fromFile))
            return (fromFile, ConfigSource.File);

        var fromConfig = _configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(fromConfig))
            return (fromConfig, ConfigSource.AppSettings);

        return ("Data Source=nexus.db", ConfigSource.AppSettings);
    }

    /// <summary>
    /// 解析 hangfire.db 生效连接串及来源。优先级：环境变量 &gt; database.json &gt; appsettings。
    /// </summary>
    public (string ConnectionString, ConfigSource Source) ResolveHangfire()
    {
        var fromEnv = Environment.GetEnvironmentVariable("Hangfire__Storage__ConnectionString");
        if (!string.IsNullOrWhiteSpace(fromEnv))
            return (fromEnv, ConfigSource.Environment);

        var fromFile = Load()?.HangfireConnectionString;
        if (!string.IsNullOrWhiteSpace(fromFile))
            return (fromFile, ConfigSource.File);

        var fromConfig = _configuration["Hangfire:Storage:ConnectionString"];
        if (!string.IsNullOrWhiteSpace(fromConfig))
            return (fromConfig, ConfigSource.AppSettings);

        return ("Data Source=hangfire.db", ConfigSource.AppSettings);
    }

    /// <summary>
    /// 当前生效的 PRAGMA 优化配置（文件优先，无文件用默认值）。
    /// </summary>
    public PragmaSettings GetEffectivePragmas() => Load()?.Pragmas ?? new PragmaSettings();

    /// <summary>
    /// 把生效连接串写回 IConfiguration，使 PalORM 注册、Hangfire 配置、
    /// 备份作业、健康检查等所有下游消费者无感拿到生效值。
    /// 必须在任何读取连接串的组件初始化之前调用。
    /// </summary>
    public void ApplyToConfiguration(ConfigurationManager configuration)
    {
        var (nexus, _) = ResolveNexus();
        var (hangfire, _) = ResolveHangfire();

        configuration["ConnectionStrings:DefaultConnection"] = nexus;
        configuration["Hangfire:Storage:ConnectionString"] = hangfire;
    }

    /// <summary>
    /// 校验候选连接串：解析 Data Source 路径，检查目录存在性与可写性。
    /// </summary>
    /// <returns>是否合法；解析出的路径；数据库文件是否已存在；错误与警告信息</returns>
    public (bool IsValid, string? ResolvedPath, bool FileExists, string? Error, string? Warning)
        ValidateConnectionString(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return (false, null, false, "连接串不能为空", null);

        string? dataSource = null;
        foreach (var part in connectionString.Split(';'))
        {
            var trimmed = part.Trim();
            if (trimmed.StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase))
            {
                dataSource = trimmed["Data Source=".Length..].Trim();
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(dataSource))
            return (false, null, false, "连接串缺少 Data Source 段", null);

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(dataSource);
        }
        catch (Exception ex)
        {
            return (false, null, false, $"路径不合法: {ex.Message}", null);
        }

        var directory = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrEmpty(directory))
            return (false, null, false, "无法解析数据库所在目录", null);

        if (File.Exists(fullPath))
        {
            // 已存在的文件：确认是 SQLite 数据库且可写
            try
            {
                using var stream = File.Open(fullPath, FileMode.Open, FileAccess.ReadWrite);
                var header = new byte[16];
                _ = stream.Read(header);
                var isSqlite = header.Length >= 15 &&
                    System.Text.Encoding.ASCII.GetString(header, 0, 15) == "SQLite format 3";
                if (!isSqlite)
                    return (false, fullPath, true, "目标文件存在但不是 SQLite 数据库", null);
            }
            catch (Exception ex)
            {
                return (false, fullPath, true, $"文件无法读写: {ex.Message}", null);
            }

            return (true, fullPath, true, null,
                "数据库文件已存在，切换后原库数据不再使用，请确认已备份");
        }

        // 不存在的文件：确认目录可创建文件
        if (!Directory.Exists(directory))
            return (false, fullPath, false, $"目录不存在: {directory}", null);

        try
        {
            var probe = Path.Combine(directory, $".write-probe-{Guid.NewGuid():n}");
            using var _ = File.Create(probe, 1, FileOptions.DeleteOnClose);
        }
        catch (Exception ex)
        {
            return (false, fullPath, false, $"目录不可写: {ex.Message}", null);
        }

        return (true, fullPath, false, null,
            "数据库文件不存在，启动时将创建空库并执行迁移，原库数据不会自动迁移");
    }
}
