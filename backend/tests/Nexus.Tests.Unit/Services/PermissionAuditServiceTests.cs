using Microsoft.Extensions.Logging;
using NSubstitute;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 权限变更审计完整性测试
/// **Validates: Property 22 - 权限变更审计完整性**
/// </summary>
public class PermissionAuditServiceTests
{
    private readonly IAuditRepository _mockAuditRepository;
    private readonly ISettingsService _mockSettingsService;
    private readonly ILogger<AuditService> _mockLogger;
    private readonly AuditService _auditService;
    private readonly List<AuditLog> _capturedLogs;

    public PermissionAuditServiceTests()
    {
        _mockAuditRepository = Substitute.For<IAuditRepository>();
        _mockSettingsService = Substitute.For<ISettingsService>();
        _mockLogger = Substitute.For<ILogger<AuditService>>();
        _capturedLogs = new List<AuditLog>();

        // 捕获所有添加的审计日志
        _mockAuditRepository
            .AddAsync(Arg.Any<AuditLog>())
            .Returns(callInfo =>
            {
                var log = callInfo.Arg<AuditLog>();
                _capturedLogs.Add(log);
                return log.Id;
            });

        _auditService = new AuditService(
            _mockAuditRepository,
            _mockSettingsService,
            _mockLogger);
    }

    #region 角色变更审计测试

    [Fact]
    public async Task LogRoleChangeAsync_ShouldRecordAllRequiredFields()
    {
        // Arrange
        var adminUserId = "admin-123";
        var targetUserId = "user-456";
        var targetUsername = "testuser";
        var oldRole = "User";
        var newRole = "Power";
        var ipAddress = "192.168.1.100";

        // Act
        await _auditService.LogRoleChangeAsync(
            adminUserId, targetUserId, targetUsername, oldRole, newRole, ipAddress);

        // Assert
        _capturedLogs.Should().HaveCount(1);
        var log = _capturedLogs[0];
        
        log.UserId.Should().Be(adminUserId);
        log.Action.Should().Be("ROLE_CHANGE");
        log.EntityType.Should().Be("User");
        log.EntityId.Should().Be(targetUserId);
        log.IpAddress.Should().Be(ipAddress);
        log.Details.Should().NotBeNull();
        log.Details.Should().Contain("targetUserId");
        log.Details.Should().Contain("targetUsername");
        log.Details.Should().Contain("oldRole");
        log.Details.Should().Contain("newRole");
    }

    [Theory]
    [InlineData("Admin", "Power")]
    [InlineData("Power", "User")]
    [InlineData("User", "Guest")]
    [InlineData("Guest", "Admin")]
    public async Task LogRoleChangeAsync_ShouldRecordAllRoleTransitions(string oldRole, string newRole)
    {
        // Arrange
        var adminUserId = "admin-123";
        var targetUserId = "user-456";
        var targetUsername = "testuser";

        // Act
        await _auditService.LogRoleChangeAsync(
            adminUserId, targetUserId, targetUsername, oldRole, newRole, null);

        // Assert
        _capturedLogs.Should().HaveCount(1);
        var log = _capturedLogs[0];
        log.Details.Should().Contain($"\"{oldRole}\"");
        log.Details.Should().Contain($"\"{newRole}\"");
    }

    #endregion

    #region 权限拒绝审计测试

    [Fact]
    public async Task LogPermissionDeniedAsync_ShouldRecordAttemptedAction()
    {
        // Arrange
        var userId = "user-123";
        var attemptedAction = "DELETE_USER";
        var resourceType = "User";
        var resourceId = "target-user-456";
        var ipAddress = "192.168.1.100";

        // Act
        await _auditService.LogPermissionDeniedAsync(
            userId, attemptedAction, resourceType, resourceId, ipAddress);

        // Assert
        _capturedLogs.Should().HaveCount(1);
        var log = _capturedLogs[0];
        
        log.UserId.Should().Be(userId);
        log.Action.Should().Be("PERMISSION_DENIED");
        log.EntityType.Should().Be(resourceType);
        log.EntityId.Should().Be(resourceId);
        log.Details.Should().Contain("attemptedAction");
        log.Details.Should().Contain(attemptedAction);
    }

    [Fact]
    public async Task LogPermissionDeniedAsync_ShouldHandleNullResourceInfo()
    {
        // Arrange
        var userId = "user-123";
        var attemptedAction = "ACCESS_ADMIN_PANEL";

        // Act
        await _auditService.LogPermissionDeniedAsync(
            userId, attemptedAction, null, null, null);

        // Assert
        _capturedLogs.Should().HaveCount(1);
        var log = _capturedLogs[0];
        
        log.EntityType.Should().Be("System");
        log.EntityId.Should().BeNull();
    }

    #endregion

    #region 配额变更审计测试

    [Fact]
    public async Task LogQuotaChangeAsync_ShouldRecordAllQuotaChanges()
    {
        // Arrange
        var adminUserId = "admin-123";
        var targetUserId = "user-456";
        var targetUsername = "testuser";
        long oldStorageLimit = 100L * 1024 * 1024 * 1024; // 100GB
        long newStorageLimit = 200L * 1024 * 1024 * 1024; // 200GB
        long oldSingleFileLimit = 2L * 1024 * 1024 * 1024; // 2GB
        long newSingleFileLimit = 5L * 1024 * 1024 * 1024; // 5GB
        var ipAddress = "192.168.1.100";

        // Act
        await _auditService.LogQuotaChangeAsync(
            adminUserId, targetUserId, targetUsername,
            oldStorageLimit, newStorageLimit,
            oldSingleFileLimit, newSingleFileLimit,
            false, false, ipAddress);

        // Assert
        _capturedLogs.Should().HaveCount(1);
        var log = _capturedLogs[0];
        
        log.UserId.Should().Be(adminUserId);
        log.Action.Should().Be("QUOTA_UPDATE");
        log.EntityType.Should().Be("UserQuota");
        log.EntityId.Should().Be(targetUserId);
        log.Details.Should().Contain("oldStorageLimit");
        log.Details.Should().Contain("newStorageLimit");
        log.Details.Should().Contain("oldSingleFileLimit");
        log.Details.Should().Contain("newSingleFileLimit");
    }

    [Fact]
    public async Task LogQuotaChangeAsync_ShouldRecordUnlimitedStorageChange()
    {
        // Arrange
        var adminUserId = "admin-123";
        var targetUserId = "user-456";
        var targetUsername = "testuser";

        // Act
        await _auditService.LogQuotaChangeAsync(
            adminUserId, targetUserId, targetUsername,
            null, null, null, null,
            false, true, null);

        // Assert
        _capturedLogs.Should().HaveCount(1);
        var log = _capturedLogs[0];
        log.Details.Should().Contain("oldUnlimitedStorage");
        log.Details.Should().Contain("newUnlimitedStorage");
    }

    #endregion

    #region 配额超限审计测试

    [Fact]
    public async Task LogQuotaExceededAsync_ShouldRecordQuotaExceededDetails()
    {
        // Arrange
        var userId = "user-123";
        var operationType = "FILE_UPLOAD";
        long requiredSpace = 5L * 1024 * 1024 * 1024; // 5GB
        long availableSpace = 1L * 1024 * 1024 * 1024; // 1GB
        var ipAddress = "192.168.1.100";

        // Act
        await _auditService.LogQuotaExceededAsync(
            userId, operationType, requiredSpace, availableSpace, ipAddress);

        // Assert
        _capturedLogs.Should().HaveCount(1);
        var log = _capturedLogs[0];
        
        log.UserId.Should().Be(userId);
        log.Action.Should().Be("QUOTA_EXCEEDED");
        log.EntityType.Should().Be("UserQuota");
        log.Details.Should().Contain("operationType");
        log.Details.Should().Contain("requiredSpace");
        log.Details.Should().Contain("availableSpace");
    }

    #endregion

    #region 配额警告审计测试

    [Theory]
    [InlineData(80.0, "warning")]
    [InlineData(95.0, "critical")]
    [InlineData(99.0, "critical")]
    public async Task LogQuotaWarningAsync_ShouldRecordCorrectWarningLevel(double usagePercent, string expectedLevel)
    {
        // Arrange
        var userId = "user-123";
        long storageUsed = (long)(usagePercent * 1024 * 1024 * 1024); // usagePercent GB
        long storageLimit = 100L * 1024 * 1024 * 1024; // 100GB

        // Act
        await _auditService.LogQuotaWarningAsync(userId, usagePercent, storageUsed, storageLimit);

        // Assert
        _capturedLogs.Should().HaveCount(1);
        var log = _capturedLogs[0];
        
        log.Action.Should().Be("QUOTA_WARNING");
        log.Details.Should().Contain($"\"warningLevel\":\"{expectedLevel}\"");
    }

    #endregion

    #region 文件夹权限审计测试

    [Fact]
    public async Task LogFolderPermissionGrantAsync_ShouldRecordAllDetails()
    {
        // Arrange
        var grantorUserId = "admin-123";
        var folderId = "folder-456";
        var folderName = "Shared Documents";
        var targetUserId = "user-789";
        var targetUsername = "testuser";
        var permission = "ReadWrite";
        var ipAddress = "192.168.1.100";

        // Act
        await _auditService.LogFolderPermissionGrantAsync(
            grantorUserId, folderId, folderName, targetUserId, targetUsername, permission, ipAddress);

        // Assert
        _capturedLogs.Should().HaveCount(1);
        var log = _capturedLogs[0];
        
        log.UserId.Should().Be(grantorUserId);
        log.Action.Should().Be("FOLDER_PERMISSION_GRANT");
        log.EntityType.Should().Be("FolderPermission");
        log.EntityId.Should().Be(folderId);
        log.Details.Should().Contain("folderName");
        log.Details.Should().Contain("targetUserId");
        log.Details.Should().Contain("targetUsername");
        log.Details.Should().Contain("permission");
    }

    [Fact]
    public async Task LogFolderPermissionRevokeAsync_ShouldRecordAllDetails()
    {
        // Arrange
        var revokerUserId = "admin-123";
        var folderId = "folder-456";
        var folderName = "Shared Documents";
        var targetUserId = "user-789";
        var targetUsername = "testuser";
        var ipAddress = "192.168.1.100";

        // Act
        await _auditService.LogFolderPermissionRevokeAsync(
            revokerUserId, folderId, folderName, targetUserId, targetUsername, ipAddress);

        // Assert
        _capturedLogs.Should().HaveCount(1);
        var log = _capturedLogs[0];
        
        log.UserId.Should().Be(revokerUserId);
        log.Action.Should().Be("FOLDER_PERMISSION_REVOKE");
        log.EntityType.Should().Be("FolderPermission");
    }

    [Fact]
    public async Task LogFolderPermissionUpdateAsync_ShouldRecordOldAndNewPermissions()
    {
        // Arrange
        var updaterUserId = "admin-123";
        var folderId = "folder-456";
        var folderName = "Shared Documents";
        var targetUserId = "user-789";
        var targetUsername = "testuser";
        var oldPermission = "Read";
        var newPermission = "ReadWrite";
        var ipAddress = "192.168.1.100";

        // Act
        await _auditService.LogFolderPermissionUpdateAsync(
            updaterUserId, folderId, folderName, targetUserId, targetUsername,
            oldPermission, newPermission, ipAddress);

        // Assert
        _capturedLogs.Should().HaveCount(1);
        var log = _capturedLogs[0];
        
        log.Action.Should().Be("FOLDER_PERMISSION_UPDATE");
        log.Details.Should().Contain("oldPermission");
        log.Details.Should().Contain("newPermission");
        log.Details.Should().Contain($"\"{oldPermission}\"");
        log.Details.Should().Contain($"\"{newPermission}\"");
    }

    [Fact]
    public async Task LogFolderPermissionBatchAsync_ShouldRecordBatchOperationResults()
    {
        // Arrange
        var operatorUserId = "admin-123";
        var totalCount = 10;
        var successCount = 8;
        var failedCount = 2;
        var ipAddress = "192.168.1.100";

        // Act
        await _auditService.LogFolderPermissionBatchAsync(
            operatorUserId, totalCount, successCount, failedCount, ipAddress);

        // Assert
        _capturedLogs.Should().HaveCount(1);
        var log = _capturedLogs[0];
        
        log.Action.Should().Be("FOLDER_PERMISSION_BATCH");
        log.Details.Should().Contain("totalCount");
        log.Details.Should().Contain("successCount");
        log.Details.Should().Contain("failedCount");
    }

    #endregion
}

/// <summary>
/// 权限变更审计属性测试
/// **Validates: Property 22 - 权限变更审计完整性**
/// </summary>
public class PermissionAuditPropertyTests
{
    private readonly IAuditRepository _mockAuditRepository;
    private readonly ISettingsService _mockSettingsService;
    private readonly ILogger<AuditService> _mockLogger;
    private readonly AuditService _auditService;
    private readonly List<AuditLog> _capturedLogs;

    public PermissionAuditPropertyTests()
    {
        _mockAuditRepository = Substitute.For<IAuditRepository>();
        _mockSettingsService = Substitute.For<ISettingsService>();
        _mockLogger = Substitute.For<ILogger<AuditService>>();
        _capturedLogs = new List<AuditLog>();

        _mockAuditRepository
            .AddAsync(Arg.Any<AuditLog>())
            .Returns(callInfo =>
            {
                var log = callInfo.Arg<AuditLog>();
                _capturedLogs.Add(log);
                return log.Id;
            });

        _auditService = new AuditService(
            _mockAuditRepository,
            _mockSettingsService,
            _mockLogger);
    }

    /// <summary>
    /// Property 22: 权限变更审计完整性
    /// 对于任意权限变更操作，系统应该记录审计日志，包含操作者信息、目标用户/资源信息、变更前后的值、操作时间
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task RoleChangeAudit_ShouldContainAllRequiredFields()
    {
        var random = new Random(42);
        var roles = new[] { "Admin", "Power", "User", "Guest" };

        for (int i = 0; i < 100; i++)
        {
            _capturedLogs.Clear();
            
            var adminId = $"admin-{random.Next(1000)}";
            var targetId = $"user-{random.Next(1000)}";
            var targetUsername = $"testuser{random.Next(1000)}";
            var oldRole = roles[random.Next(roles.Length)];
            var newRole = roles[random.Next(roles.Length)];

            await _auditService.LogRoleChangeAsync(
                adminId, targetId, targetUsername, oldRole, newRole, null);

            _capturedLogs.Should().HaveCount(1, $"迭代 {i + 1}: 应记录一条日志");
            
            var log = _capturedLogs[0];
            
            // 验证必需字段
            log.UserId.Should().Be(adminId, $"迭代 {i + 1}: 应记录操作者");
            log.EntityId.Should().Be(targetId, $"迭代 {i + 1}: 应记录目标用户");
            log.Action.Should().Be("ROLE_CHANGE", $"迭代 {i + 1}: 应记录操作类型");
            log.Details.Should().NotBeNullOrEmpty($"迭代 {i + 1}: 应记录详情");
            log.Details.Should().Contain("oldRole", $"迭代 {i + 1}: 应记录旧角色");
            log.Details.Should().Contain("newRole", $"迭代 {i + 1}: 应记录新角色");
            log.CreatedAt.Should().NotBe(default, $"迭代 {i + 1}: 应记录时间戳");
        }
    }

    /// <summary>
    /// Property 22: 配额变更审计完整性
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task QuotaChangeAudit_ShouldContainAllRequiredFields()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            _capturedLogs.Clear();
            
            var adminId = $"admin-{random.Next(1000)}";
            var targetId = $"user-{random.Next(1000)}";
            var targetUsername = $"testuser{random.Next(1000)}";
            var oldLimit = (long)random.Next(1, 1000) * 1024 * 1024 * 1024;
            var newLimit = (long)random.Next(1, 1000) * 1024 * 1024 * 1024;

            await _auditService.LogQuotaChangeAsync(
                adminId, targetId, targetUsername,
                oldLimit, newLimit, null, null, null, null, null);

            _capturedLogs.Should().HaveCount(1, $"迭代 {i + 1}: 应记录一条日志");
            
            var log = _capturedLogs[0];
            
            // 验证必需字段
            log.UserId.Should().Be(adminId, $"迭代 {i + 1}: 应记录操作者");
            log.EntityId.Should().Be(targetId, $"迭代 {i + 1}: 应记录目标用户");
            log.Action.Should().Be("QUOTA_UPDATE", $"迭代 {i + 1}: 应记录操作类型");
            log.Details.Should().NotBeNullOrEmpty($"迭代 {i + 1}: 应记录详情");
            log.CreatedAt.Should().NotBe(default, $"迭代 {i + 1}: 应记录时间戳");
        }
    }

    /// <summary>
    /// Property 22: 文件夹权限变更审计完整性
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task FolderPermissionAudit_ShouldContainAllRequiredFields()
    {
        var random = new Random(42);
        var permissions = new[] { "Read", "Write", "ReadWrite", "Full", "Admin" };

        for (int i = 0; i < 100; i++)
        {
            _capturedLogs.Clear();
            
            var grantorId = $"admin-{random.Next(1000)}";
            var folderId = $"folder-{random.Next(1000)}";
            var folderName = $"TestFolder{random.Next(1000)}";
            var targetId = $"user-{random.Next(1000)}";
            var targetUsername = $"testuser{random.Next(1000)}";
            var permission = permissions[random.Next(permissions.Length)];

            await _auditService.LogFolderPermissionGrantAsync(
                grantorId, folderId, folderName,
                targetId, targetUsername, permission, null);

            _capturedLogs.Should().HaveCount(1, $"迭代 {i + 1}: 应记录一条日志");
            
            var log = _capturedLogs[0];
            
            // 验证必需字段
            log.UserId.Should().Be(grantorId, $"迭代 {i + 1}: 应记录操作者");
            log.EntityId.Should().Be(folderId, $"迭代 {i + 1}: 应记录资源 ID");
            log.Action.Should().Be("FOLDER_PERMISSION_GRANT", $"迭代 {i + 1}: 应记录操作类型");
            log.Details.Should().NotBeNullOrEmpty($"迭代 {i + 1}: 应记录详情");
            log.Details.Should().Contain("targetUserId", $"迭代 {i + 1}: 应记录目标用户");
            log.Details.Should().Contain("permission", $"迭代 {i + 1}: 应记录权限");
            log.CreatedAt.Should().NotBe(default, $"迭代 {i + 1}: 应记录时间戳");
        }
    }
}
