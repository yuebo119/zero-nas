using PalORM;
using PalORM.Sqlite;
// SqlSugar 与 PalORM 都有 SqliteProvider 类型，迁移过渡期用别名区分
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using Nexus.Infrastructure.Data;
using Nexus.Tests.Unit.Helpers;
using SqlSugar;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// AuditService 属性测试
/// 使用 FsCheck 进行属性基测试，验证审计日志服务的通用正确性属性
/// **Validates: Requirements 15.1, 15.2**
/// </summary>
public class AuditServicePropertyTests : IDisposable
{
    private readonly ISqlSugarClient _db;
    private readonly DataSessionPool<PalSqliteProvider> _pool;
    private readonly string _dbFile;
    private readonly AuditRepository _auditRepository;
    private readonly ISettingsService _settingsService;
    private readonly ILogger<AuditService> _logger;
    private readonly AuditService _auditService;

    // 操作类型列表
    private static readonly string[] ActionTypes =
    [
        "USER_LOGIN", "USER_LOGIN_FAILED", "USER_LOGOUT", "USER_REGISTER",
        "FILE_UPLOAD", "FILE_DOWNLOAD", "FILE_DELETE", "FILE_RENAME", "FILE_MOVE", "FILE_COPY",
        "SHARE_CREATE", "SHARE_ACCESS", "SHARE_DELETE",
        "USER_CREATE", "USER_UPDATE", "USER_DELETE",
        "SETTING_UPDATE", "SYSTEM_SETTING_UPDATE"
    ];

    // 实体类型列表
    private static readonly string[] EntityTypes =
    [
        "User", "File", "ShareLink", "Setting", "System"
    ];

    public AuditServicePropertyTests()
    {
        // PalORM 迁移后 AuditRepository 需要 DataSessionPool；:memory: 库无法跨引擎共享，
        // 改用临时文件库（表结构由 SqlSugar CodeFirst 创建，PalORM 池指向同一文件）
        _dbFile = Path.Combine(Path.GetTempPath(), $"nexus_audit_{Guid.NewGuid():N}.db");
        _db = new SqlSugarScope(new ConnectionConfig
        {
            DbType = DbType.Sqlite,
            ConnectionString = $"DataSource={_dbFile}",
            IsAutoCloseConnection = true,
            InitKeyType = InitKeyType.Attribute,
        });
        DbInitializer.Initialize(_db);
        _pool = DataSessionPool<PalSqliteProvider>.Create(
            new DbOptions { ConnectionString = $"DataSource={_dbFile}" }, maxIdleSize: 2);
        _auditRepository = new AuditRepository(_pool);
        _settingsService = Substitute.For<ISettingsService>();
        _logger = Substitute.For<ILogger<AuditService>>();

        // 配置默认设置
        _settingsService.GetSettingAsync("audit.cleanup.enabled", true).Returns(true);
        _settingsService.GetSettingAsync("audit.cleanup.retentionDays", 90).Returns(90);
        _settingsService.GetSettingAsync<string?>("audit.cleanup.lastTime", null).Returns((string?)null);
        _settingsService.GetSettingAsync<long?>("audit.cleanup.lastCount", null).Returns((long?)null);

        _auditService = new AuditService(
            _auditRepository,
            _settingsService,
            _logger);

        // 创建测试用户
        SeedTestUsers();
    }

    /// <summary>
    /// 创建测试用户数据
    /// </summary>
    private void SeedTestUsers()
    {
        var users = new[]
        {
            new User { Id = "user-1", Username = "admin", Email = "admin@test.com", PasswordHash = "hash", Role = UserRole.Admin },
            new User { Id = "user-2", Username = "user1", Email = "user1@test.com", PasswordHash = "hash", Role = UserRole.User },
            new User { Id = "user-3", Username = "user2", Email = "user2@test.com", PasswordHash = "hash", Role = UserRole.User },
        };

        _db.Insertable(users.ToList()).ExecuteCommand();
    }

    public void Dispose()
    {
        if (_pool is IAsyncDisposable ap) ap.DisposeAsync();
        if (_db is IDisposable disposable)
            disposable.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var path = _dbFile + suffix;
            if (File.Exists(path)) File.Delete(path);
        }
    }

    #region Property 21: 审计日志完整性

    /// <summary>
    /// Property 21: 审计日志完整性 - 用户登录操作应被完整记录
    /// **Validates: Requirements 15.1, 15.2**
    /// 
    /// 属性：对于任意用户登录操作，系统应记录完整的审计日志，
    /// 包含操作时间、用户、类型、对象和结果
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task UserLoginOperations_ShouldBeCompletelyLogged()
    {
        var random = new Random(42);
        var userIds = new[] { "user-1", "user-2", "user-3" };
        var usernames = new[] { "admin", "user1", "user2" };
        var ipAddresses = new[] { "192.168.1.1", "10.0.0.1", "172.16.0.1", "127.0.0.1" };

        for (int i = 0; i < 100; i++)
        {
            // Arrange
            var userId = userIds[random.Next(userIds.Length)];
            var username = usernames[random.Next(usernames.Length)];
            var success = random.Next(2) == 1;
            var ipAddress = ipAddresses[random.Next(ipAddresses.Length)];
            var userAgent = $"TestBrowser/{i}";
            var failureReason = success ? null : "密码错误";

            var beforeLog = DateTime.UtcNow;

            // Act
            await _auditService.LogLoginAsync(userId, username, success, ipAddress, userAgent, failureReason);

            var afterLog = DateTime.UtcNow;

            // Assert - 查询刚记录的日志
            var logs = await _auditService.GetLogsAsync(new GetAuditLogsRequest(
                UserId: userId,
                Action: success ? "USER_LOGIN" : "USER_LOGIN_FAILED",
                Page: 1,
                PageSize: 100
            ));

            var latestLog = logs.Items.FirstOrDefault(l => 
                l.CreatedAt >= beforeLog && l.CreatedAt <= afterLog.AddSeconds(1));

            latestLog.Should().NotBeNull($"迭代 {i + 1}: 登录操作应被记录");
            
            // 验证完整性 - 15.2: 记录操作时间、操作用户、操作类型、操作对象、操作结果
            latestLog!.UserId.Should().Be(userId, "应记录操作用户 ID");
            latestLog.Action.Should().Be(success ? "USER_LOGIN" : "USER_LOGIN_FAILED", "应记录操作类型");
            latestLog.EntityType.Should().Be("User", "应记录操作对象类型");
            latestLog.EntityId.Should().Be(userId, "应记录操作对象 ID");
            latestLog.IpAddress.Should().Be(ipAddress, "应记录 IP 地址");
            latestLog.Result.Should().Be(success ? "success" : "failure", "应记录操作结果");
            latestLog.CreatedAt.Should().BeOnOrAfter(beforeLog, "应记录操作时间");
            latestLog.CreatedAt.Should().BeOnOrBefore(afterLog.AddSeconds(1), "操作时间应准确");
        }
    }

    /// <summary>
    /// Property 21: 审计日志完整性 - 文件操作应被完整记录
    /// **Validates: Requirements 15.1, 15.2**
    /// 
    /// 属性：对于任意文件操作（上传、下载、删除、重命名、移动、复制），
    /// 系统应记录完整的审计日志
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task FileOperations_ShouldBeCompletelyLogged()
    {
        var random = new Random(42);
        var userIds = new[] { "user-1", "user-2", "user-3" };
        var fileActions = new[] { "FILE_UPLOAD", "FILE_DOWNLOAD", "FILE_DELETE", "FILE_RENAME", "FILE_MOVE", "FILE_COPY" };
        var ipAddresses = new[] { "192.168.1.1", "10.0.0.1", "172.16.0.1" };

        for (int i = 0; i < 100; i++)
        {
            // Arrange
            var userId = userIds[random.Next(userIds.Length)];
            var action = fileActions[random.Next(fileActions.Length)];
            var fileId = Guid.NewGuid().ToString();
            var fileName = $"test_file_{i}.txt";
            var ipAddress = ipAddresses[random.Next(ipAddresses.Length)];
            var details = new Dictionary<string, object>
            {
                ["fileSize"] = random.Next(1000, 1000000),
                ["mimeType"] = "text/plain"
            };

            var beforeLog = DateTime.UtcNow;

            // Act
            await _auditService.LogFileOperationAsync(userId, action, fileId, fileName, details, ipAddress);

            var afterLog = DateTime.UtcNow;

            // Assert
            var logs = await _auditService.GetLogsAsync(new GetAuditLogsRequest(
                UserId: userId,
                Action: action,
                Page: 1,
                PageSize: 100
            ));

            var latestLog = logs.Items.FirstOrDefault(l =>
                l.EntityId == fileId && l.CreatedAt >= beforeLog && l.CreatedAt <= afterLog.AddSeconds(1));

            latestLog.Should().NotBeNull($"迭代 {i + 1}: 文件操作 {action} 应被记录");

            // 验证完整性
            latestLog!.UserId.Should().Be(userId, "应记录操作用户 ID");
            latestLog.Action.Should().Be(action, "应记录操作类型");
            latestLog.EntityType.Should().Be("File", "应记录操作对象类型");
            latestLog.EntityId.Should().Be(fileId, "应记录操作对象 ID");
            latestLog.IpAddress.Should().Be(ipAddress, "应记录 IP 地址");
            latestLog.Details.Should().NotBeNull("应记录操作详情");
            latestLog.CreatedAt.Should().BeOnOrAfter(beforeLog, "应记录操作时间");
        }
    }

    /// <summary>
    /// Property 21: 审计日志完整性 - 设置变更应被完整记录
    /// **Validates: Requirements 15.1, 15.2**
    /// 
    /// 属性：对于任意设置变更操作，系统应记录完整的审计日志，
    /// 包含旧值和新值
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task SettingChanges_ShouldBeCompletelyLogged()
    {
        var random = new Random(42);
        var userIds = new[] { "user-1", "user-2", "user-3" };
        var settingKeys = new[] { "site.name", "storage.maxFileSize", "security.maxLoginAttempts", "maintenance.enabled" };
        var ipAddresses = new[] { "192.168.1.1", "10.0.0.1" };

        for (int i = 0; i < 100; i++)
        {
            // Arrange
            var userId = userIds[random.Next(userIds.Length)];
            var settingKey = settingKeys[random.Next(settingKeys.Length)];
            var oldValue = $"old_value_{i}";
            var newValue = $"new_value_{i}";
            var ipAddress = ipAddresses[random.Next(ipAddresses.Length)];

            var beforeLog = DateTime.UtcNow;

            // Act
            await _auditService.LogSettingChangeAsync(userId, settingKey, oldValue, newValue, ipAddress);

            var afterLog = DateTime.UtcNow;

            // Assert
            var logs = await _auditService.GetLogsAsync(new GetAuditLogsRequest(
                UserId: userId,
                Action: "SETTING_UPDATE",
                Page: 1,
                PageSize: 100
            ));

            var latestLog = logs.Items.FirstOrDefault(l =>
                l.EntityId == settingKey && l.CreatedAt >= beforeLog && l.CreatedAt <= afterLog.AddSeconds(1));

            latestLog.Should().NotBeNull($"迭代 {i + 1}: 设置变更应被记录");

            // 验证完整性
            latestLog!.UserId.Should().Be(userId, "应记录操作用户 ID");
            latestLog.Action.Should().Be("SETTING_UPDATE", "应记录操作类型");
            latestLog.EntityType.Should().Be("Setting", "应记录操作对象类型");
            latestLog.EntityId.Should().Be(settingKey, "应记录设置键名");
            latestLog.Details.Should().NotBeNull("应记录操作详情（包含新旧值）");
            latestLog.CreatedAt.Should().BeOnOrAfter(beforeLog, "应记录操作时间");
        }
    }

    /// <summary>
    /// Property 21: 审计日志完整性 - 所有操作类型都应被正确记录
    /// **Validates: Requirements 15.1, 15.2**
    /// 
    /// 属性：对于任意操作类型，系统应能正确记录并查询
    /// </summary>
    [Fact]
    public async Task AllActionTypes_ShouldBeCorrectlyLogged()
    {
        var userId = "user-1";
        var ipAddress = "192.168.1.1";

        foreach (var action in ActionTypes)
        {
            // Arrange
            var entityId = Guid.NewGuid().ToString();
            var entityType = GetEntityTypeForAction(action);

            var beforeLog = DateTime.UtcNow;

            // Act
            await _auditService.LogAsync(new CreateAuditLogRequest(
                UserId: userId,
                Action: action,
                EntityType: entityType,
                EntityId: entityId,
                Details: new { testAction = action },
                IpAddress: ipAddress
            ));

            var afterLog = DateTime.UtcNow;

            // Assert
            var logs = await _auditService.GetLogsAsync(new GetAuditLogsRequest(
                Action: action,
                Page: 1,
                PageSize: 10
            ));

            var latestLog = logs.Items.FirstOrDefault(l =>
                l.EntityId == entityId && l.CreatedAt >= beforeLog && l.CreatedAt <= afterLog.AddSeconds(1));

            latestLog.Should().NotBeNull($"操作类型 '{action}' 应被正确记录");
            latestLog!.Action.Should().Be(action);
            latestLog.EntityType.Should().Be(entityType);
        }
    }

    /// <summary>
    /// Property 21: 审计日志完整性 - 日志记录应是原子的
    /// **Validates: Requirements 15.1**
    /// 
    /// 属性：每次记录操作应生成唯一的日志 ID
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task LogRecording_ShouldBeAtomic()
    {
        var logIds = new HashSet<string>();
        var userId = "user-1";

        for (int i = 0; i < 100; i++)
        {
            // Act
            var logId = await _auditService.LogAsync(new CreateAuditLogRequest(
                UserId: userId,
                Action: "USER_LOGIN",
                EntityType: "User",
                EntityId: userId,
                Details: new { iteration = i }
            ));

            // Assert - 每个日志 ID 应该是唯一的
            logIds.Add(logId).Should().BeTrue($"迭代 {i + 1}: 日志 ID '{logId}' 应该是唯一的");
        }

        // 验证总数
        logIds.Count.Should().Be(100, "应该有 100 条唯一的日志记录");
    }

    /// <summary>
    /// Property 21: 审计日志完整性 - 并发记录应保持完整性
    /// **Validates: Requirements 15.1**
    /// 
    /// 属性：并发记录多条日志时，所有日志都应被完整保存
    /// </summary>
    [Fact]
    public async Task ConcurrentLogging_ShouldMaintainIntegrity()
    {
        var tasks = new List<Task<string>>();
        var expectedCount = 50;

        // 并发记录 50 条日志
        for (int i = 0; i < expectedCount; i++)
        {
            var iteration = i;
            tasks.Add(_auditService.LogAsync(new CreateAuditLogRequest(
                UserId: $"user-{iteration % 3 + 1}",
                Action: ActionTypes[iteration % ActionTypes.Length],
                EntityType: EntityTypes[iteration % EntityTypes.Length],
                EntityId: Guid.NewGuid().ToString(),
                Details: new { concurrent = true, iteration }
            )));
        }

        // 等待所有任务完成
        var logIds = await Task.WhenAll(tasks);

        // Assert
        logIds.Should().HaveCount(expectedCount, "所有并发日志都应被记录");
        logIds.Distinct().Count().Should().Be(expectedCount, "所有日志 ID 应该是唯一的");

        // 验证数据库中的记录数
        var stats = await _auditService.GetStatsAsync();
        stats.TotalCount.Should().BeGreaterOrEqualTo(expectedCount, "数据库中应有足够的日志记录");
    }

    #endregion

    #region 辅助方法

    /// <summary>
    /// 根据操作类型获取实体类型
    /// </summary>
    private static string GetEntityTypeForAction(string action)
    {
        if (action.StartsWith("USER_") || action.StartsWith("TOKEN_"))
            return "User";
        if (action.StartsWith("FILE_") || action.StartsWith("FOLDER_"))
            return "File";
        if (action.StartsWith("SHARE_"))
            return "ShareLink";
        if (action.StartsWith("SETTING_") || action.StartsWith("SYSTEM_"))
            return "Setting";
        return "Unknown";
    }

    #endregion
}

