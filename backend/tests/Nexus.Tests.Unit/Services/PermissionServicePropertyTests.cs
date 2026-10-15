using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using Nexus.Infrastructure.Data;
using Nexus.Tests.Unit.Helpers;
using PalORM;
using PalORM.Sqlite;
using SqlSugar;
// SqlSugar 与 PalORM 都有 SqliteProvider 类型，迁移过渡期用别名区分
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// PermissionService 属性测试
/// 使用属性基测试方法验证权限服务的通用正确性属性
/// **Validates: Requirements 2.2, 2.3, 2.4, 2.5, 3.2, 3.4, 3.5, 3.6**
/// </summary>
public class PermissionServicePropertyTests : IDisposable
{
    private readonly ISqlSugarClient _db;
    private readonly DataSessionPool<PalSqliteProvider> _pool;
    private readonly string _dbFile;
    private readonly IRoleService _roleService;
    private readonly IMemoryCache _cache;
    private readonly ILogger<PermissionService> _logger;
    private readonly PermissionService _permissionService;

    // 所有有效角色
    private static readonly UserRole[] AllRoles = 
        { UserRole.Admin, UserRole.Power, UserRole.User, UserRole.Guest };

    // 所有功能权限（单独的权限，不包括组合权限）
    private static readonly FeaturePermission[] AllFeaturePermissions = new[]
    {
        FeaturePermission.FileRead,
        FeaturePermission.FileWrite,
        FeaturePermission.FileDelete,
        FeaturePermission.FileShare,
        FeaturePermission.ShareCreate,
        FeaturePermission.ShareManage,
        FeaturePermission.DownloadView,
        FeaturePermission.DownloadCreate,
        FeaturePermission.DownloadManage,
        FeaturePermission.AIAlbumView,
        FeaturePermission.AIAlbumManage,
        FeaturePermission.DockerView,
        FeaturePermission.DockerManage,
        FeaturePermission.UserView,
        FeaturePermission.UserCreate,
        FeaturePermission.UserEdit,
        FeaturePermission.UserDelete,
        FeaturePermission.SettingsView,
        FeaturePermission.SettingsEdit,
        FeaturePermission.BackupView,
        FeaturePermission.BackupCreate,
        FeaturePermission.BackupRestore,
        FeaturePermission.AuditView,
        FeaturePermission.AuditExport
    };

    // 所有资源权限
    private static readonly ResourcePermission[] AllResourcePermissions = new[]
    {
        ResourcePermission.Read,
        ResourcePermission.Write,
        ResourcePermission.Delete,
        ResourcePermission.Share,
        ResourcePermission.Admin
    };

    // 角色权限矩阵 - 定义每个角色应该拥有的权限
    private static readonly Dictionary<UserRole, FeaturePermission> RolePermissionMatrix = new()
    {
        { UserRole.Admin, FeaturePermission.AdminAll },
        { UserRole.Power, FeaturePermission.PowerUser },
        { UserRole.User, FeaturePermission.StandardUser },
        { UserRole.Guest, FeaturePermission.GuestUser }
    };

    public PermissionServicePropertyTests()
    {
        // PalORM 迁移后 UserRepository 需要 DataSessionPool；:memory: 库无法跨引擎共享，
        // 改用临时文件库（表结构由 SqlSugar CodeFirst 创建，PalORM 池指向同一文件）
        _dbFile = Path.Combine(Path.GetTempPath(), $"nexus_perm_{Guid.NewGuid():N}.db");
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

        _cache = new MemoryCache(new MemoryCacheOptions());
        _logger = Substitute.For<ILogger<PermissionService>>();

        // 创建真实的 RoleService
        var roleServiceLogger = Substitute.For<ILogger<RoleService>>();
        _roleService = new RoleService(_cache, roleServiceLogger);

        var userRepo = new UserRepository(_pool, _cache);
        var fileRepo = new FileRepository(_pool);
        var folderPermRepo = new FolderPermissionRepository(_pool, _cache, Substitute.For<ILogger<FolderPermissionRepository>>());

        _permissionService = new PermissionService(
            userRepo,
            fileRepo,
            folderPermRepo,
            _roleService,
            _cache,
            _logger);
    }

    public void Dispose()
    {
        if (_pool is IAsyncDisposable ap) ap.DisposeAsync();
        if (_db is IDisposable d) d.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var path = _dbFile + suffix;
            if (File.Exists(path)) File.Delete(path);
        }
        _cache.Dispose();
    }

    #region Property 5: 角色权限矩阵正确性

    /// <summary>
    /// Property 5: 角色权限矩阵正确性 - Admin 应拥有所有权限
    /// **Validates: Requirements 2.2**
    /// 
    /// 属性：Admin 角色应该拥有所有功能权限
    /// 使用 100 次迭代测试，每次随机选择一个权限进行验证
    /// </summary>
    [Fact]
    public async Task Property5_AdminRole_ShouldHaveAllPermissions_100Iterations()
    {
        var random = new Random(42);
        var userId = "admin-user-id";
        
        // 创建 Admin 用户
        var adminUser = new User 
        { 
            Id = userId, 
            Username = "admin",
            Email = "admin@test.com",
            PasswordHash = "hash",
            Role = UserRole.Admin,
            IsActive = true
        };
        _db.Insertable(adminUser).ExecuteCommand();
        

        for (int i = 0; i < 100; i++)
        {
            // 随机选择一个权限
            var permission = AllFeaturePermissions[random.Next(AllFeaturePermissions.Length)];

            // Act
            var hasPermission = await _permissionService.HasFeaturePermissionAsync(userId, permission);

            // Assert - Admin 应该拥有所有权限
            hasPermission.Should().BeTrue(
                $"迭代 {i + 1}: Admin 角色应该拥有 {permission} 权限");
        }
    }

    /// <summary>
    /// Property 5: 角色权限矩阵正确性 - Power 角色权限验证
    /// **Validates: Requirements 2.3**
    /// 
    /// 属性：Power 角色应该拥有文件管理、分享、下载中心、AI相册权限，
    /// 但没有用户管理、系统设置、备份恢复、审计日志权限
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property5_PowerRole_ShouldHaveCorrectPermissions_100Iterations()
    {
        var random = new Random(42);
        var userId = "power-user-id";
        
        // 创建 Power 用户
        var powerUser = new User 
        { 
            Id = userId, 
            Username = "poweruser",
            Email = "power@test.com",
            PasswordHash = "hash",
            Role = UserRole.Power,
            IsActive = true
        };
        _db.Insertable(powerUser).ExecuteCommand();
        

        // Power 角色应该拥有的权限
        var powerShouldHave = new[]
        {
            FeaturePermission.FileRead,
            FeaturePermission.FileWrite,
            FeaturePermission.FileDelete,
            FeaturePermission.FileShare,
            FeaturePermission.ShareCreate,
            FeaturePermission.ShareManage,
            FeaturePermission.DownloadView,
            FeaturePermission.DownloadCreate,
            FeaturePermission.DownloadManage,
            FeaturePermission.AIAlbumView,
            FeaturePermission.AIAlbumManage
        };

        // Power 角色不应该拥有的权限
        var powerShouldNotHave = new[]
        {
            FeaturePermission.UserView,
            FeaturePermission.UserCreate,
            FeaturePermission.UserEdit,
            FeaturePermission.UserDelete,
            FeaturePermission.SettingsView,
            FeaturePermission.SettingsEdit,
            FeaturePermission.BackupView,
            FeaturePermission.BackupCreate,
            FeaturePermission.BackupRestore,
            FeaturePermission.AuditView,
            FeaturePermission.AuditExport,
            FeaturePermission.DockerView,
            FeaturePermission.DockerManage
        };

        for (int i = 0; i < 100; i++)
        {
            // 随机选择一个应该拥有的权限
            var shouldHavePermission = powerShouldHave[random.Next(powerShouldHave.Length)];
            var hasPermission = await _permissionService.HasFeaturePermissionAsync(userId, shouldHavePermission);
            hasPermission.Should().BeTrue(
                $"迭代 {i + 1}: Power 角色应该拥有 {shouldHavePermission} 权限");

            // 随机选择一个不应该拥有的权限
            var shouldNotHavePermission = powerShouldNotHave[random.Next(powerShouldNotHave.Length)];
            var hasNotPermission = await _permissionService.HasFeaturePermissionAsync(userId, shouldNotHavePermission);
            hasNotPermission.Should().BeFalse(
                $"迭代 {i + 1}: Power 角色不应该拥有 {shouldNotHavePermission} 权限");
        }
    }

    /// <summary>
    /// Property 5: 角色权限矩阵正确性 - User 角色权限验证
    /// **Validates: Requirements 2.4**
    /// 
    /// 属性：User 角色应该拥有文件管理、分享、AI相册基本权限，
    /// 但没有下载中心、Docker管理、用户管理、系统设置、备份恢复、审计日志权限
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property5_UserRole_ShouldHaveCorrectPermissions_100Iterations()
    {
        var random = new Random(42);
        var userId = "standard-user-id";
        
        // 创建 User 用户
        var standardUser = new User 
        { 
            Id = userId, 
            Username = "standarduser",
            Email = "user@test.com",
            PasswordHash = "hash",
            Role = UserRole.User,
            IsActive = true
        };
        _db.Insertable(standardUser).ExecuteCommand();
        

        // User 角色应该拥有的权限
        var userShouldHave = new[]
        {
            FeaturePermission.FileRead,
            FeaturePermission.FileWrite,
            FeaturePermission.FileDelete,
            FeaturePermission.FileShare,
            FeaturePermission.ShareCreate,
            FeaturePermission.AIAlbumView
        };

        // User 角色不应该拥有的权限
        var userShouldNotHave = new[]
        {
            FeaturePermission.ShareManage,
            FeaturePermission.DownloadView,
            FeaturePermission.DownloadCreate,
            FeaturePermission.DownloadManage,
            FeaturePermission.AIAlbumManage,
            FeaturePermission.DockerView,
            FeaturePermission.DockerManage,
            FeaturePermission.UserView,
            FeaturePermission.UserCreate,
            FeaturePermission.UserEdit,
            FeaturePermission.UserDelete,
            FeaturePermission.SettingsView,
            FeaturePermission.SettingsEdit,
            FeaturePermission.BackupView,
            FeaturePermission.BackupCreate,
            FeaturePermission.BackupRestore,
            FeaturePermission.AuditView,
            FeaturePermission.AuditExport
        };

        for (int i = 0; i < 100; i++)
        {
            // 随机选择一个应该拥有的权限
            var shouldHavePermission = userShouldHave[random.Next(userShouldHave.Length)];
            var hasPermission = await _permissionService.HasFeaturePermissionAsync(userId, shouldHavePermission);
            hasPermission.Should().BeTrue(
                $"迭代 {i + 1}: User 角色应该拥有 {shouldHavePermission} 权限");

            // 随机选择一个不应该拥有的权限
            var shouldNotHavePermission = userShouldNotHave[random.Next(userShouldNotHave.Length)];
            var hasNotPermission = await _permissionService.HasFeaturePermissionAsync(userId, shouldNotHavePermission);
            hasNotPermission.Should().BeFalse(
                $"迭代 {i + 1}: User 角色不应该拥有 {shouldNotHavePermission} 权限");
        }
    }

    /// <summary>
    /// Property 5: 角色权限矩阵正确性 - Guest 角色权限验证
    /// **Validates: Requirements 2.5**
    /// 
    /// 属性：Guest 角色仅拥有文件只读和有限分享权限
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property5_GuestRole_ShouldHaveCorrectPermissions_100Iterations()
    {
        var random = new Random(42);
        var userId = "guest-user-id";
        
        // 创建 Guest 用户
        var guestUser = new User 
        { 
            Id = userId, 
            Username = "guestuser",
            Email = "guest@test.com",
            PasswordHash = "hash",
            Role = UserRole.Guest,
            IsActive = true
        };
        _db.Insertable(guestUser).ExecuteCommand();
        

        // Guest 角色应该拥有的权限
        var guestShouldHave = new[]
        {
            FeaturePermission.FileRead,
            FeaturePermission.ShareCreate
        };

        // Guest 角色不应该拥有的权限（除了 FileRead 和 ShareCreate 之外的所有权限）
        var guestShouldNotHave = AllFeaturePermissions
            .Except(guestShouldHave)
            .ToArray();

        for (int i = 0; i < 100; i++)
        {
            // 随机选择一个应该拥有的权限
            var shouldHavePermission = guestShouldHave[random.Next(guestShouldHave.Length)];
            var hasPermission = await _permissionService.HasFeaturePermissionAsync(userId, shouldHavePermission);
            hasPermission.Should().BeTrue(
                $"迭代 {i + 1}: Guest 角色应该拥有 {shouldHavePermission} 权限");

            // 随机选择一个不应该拥有的权限
            var shouldNotHavePermission = guestShouldNotHave[random.Next(guestShouldNotHave.Length)];
            var hasNotPermission = await _permissionService.HasFeaturePermissionAsync(userId, shouldNotHavePermission);
            hasNotPermission.Should().BeFalse(
                $"迭代 {i + 1}: Guest 角色不应该拥有 {shouldNotHavePermission} 权限");
        }
    }

    /// <summary>
    /// Property 5: 角色权限矩阵正确性 - 对于任意角色和权限组合
    /// **Validates: Requirements 2.2, 2.3, 2.4, 2.5**
    /// 
    /// 属性：对于任意角色和功能权限组合，权限检查结果应该符合预定义的权限矩阵
    /// 使用 100 次随机迭代测试
    /// </summary>
    [Fact]
    public async Task Property5_AnyRoleAndPermission_ShouldMatchMatrix_100Iterations()
    {
        var random = new Random(42);

        // 创建所有角色的用户
        foreach (var role in AllRoles)
        {
            var user = new User 
            { 
                Id = $"user-{role.ToString().ToLower()}", 
                Username = $"user_{role.ToString().ToLower()}",
                Email = $"{role.ToString().ToLower()}@test.com",
                PasswordHash = "hash",
                Role = role,
                IsActive = true
            };
            _db.Insertable(user).ExecuteCommand();
        }
        

        for (int i = 0; i < 100; i++)
        {
            // 随机选择一个角色
            var role = AllRoles[random.Next(AllRoles.Length)];
            var userId = $"user-{role.ToString().ToLower()}";

            // 随机选择一个权限
            var permission = AllFeaturePermissions[random.Next(AllFeaturePermissions.Length)];

            // 获取该角色的预期权限
            var expectedRolePermissions = RolePermissionMatrix[role];
            var expectedHasPermission = expectedRolePermissions.HasFlag(permission);

            // Act
            var actualHasPermission = await _permissionService.HasFeaturePermissionAsync(userId, permission);

            // Assert
            actualHasPermission.Should().Be(expectedHasPermission,
                $"迭代 {i + 1}: 角色 {role} 对权限 {permission} 的检查结果应为 {expectedHasPermission}");
        }
    }

    #endregion

    #region Property 7: 资源创建者自动获得管理权限

    /// <summary>
    /// Property 7: 资源创建者自动获得管理权限
    /// **Validates: Requirements 3.2**
    /// 
    /// 属性：对于任意用户创建的文件或文件夹，创建者应该自动获得该资源的 Owner 权限
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property7_ResourceCreator_ShouldHaveOwnerPermission_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID 和资源 ID
            var userId = $"user-{i}";
            var resourceId = $"resource-{i}";

            // 创建用户
            var user = new User 
            { 
                Id = userId, 
                Username = $"user{i}",
                Email = $"user{i}@test.com",
                PasswordHash = "hash",
                Role = UserRole.User,
                IsActive = true
            };
            _db.Insertable(user).ExecuteCommand();

            // 创建资源（用户是资源的所有者）
            var resource = new FileItem 
            { 
                Id = resourceId, 
                OwnerId = userId, 
                Name = $"TestFile_{i}",
                Path = $"/test/file_{i}",
                IsDirectory = random.Next(2) == 0
            };
            _db.Insertable(resource).ExecuteCommand();
            

            // Act
            var permission = await _permissionService.GetResourcePermissionAsync(userId, resourceId);

            // Assert - 创建者应该拥有 Owner 权限
            permission.Should().Be(ResourcePermission.Owner,
                $"迭代 {i + 1}: 资源创建者应该拥有 Owner 权限");

            // 验证 Owner 权限包含所有基本权限
            permission.HasFlag(ResourcePermission.Read).Should().BeTrue(
                $"迭代 {i + 1}: Owner 权限应包含 Read");
            permission.HasFlag(ResourcePermission.Write).Should().BeTrue(
                $"迭代 {i + 1}: Owner 权限应包含 Write");
            permission.HasFlag(ResourcePermission.Delete).Should().BeTrue(
                $"迭代 {i + 1}: Owner 权限应包含 Delete");
            permission.HasFlag(ResourcePermission.Share).Should().BeTrue(
                $"迭代 {i + 1}: Owner 权限应包含 Share");
            permission.HasFlag(ResourcePermission.Admin).Should().BeTrue(
                $"迭代 {i + 1}: Owner 权限应包含 Admin");
        }
    }

    /// <summary>
    /// Property 7: 资源创建者自动获得管理权限 - 所有者检查
    /// **Validates: Requirements 3.2**
    /// 
    /// 属性：IsResourceOwnerAsync 应该正确识别资源所有者
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property7_IsResourceOwner_ShouldBeCorrect_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID 和资源 ID
            var ownerId = $"owner-{i}";
            var otherUserId = $"other-{i}";
            var resourceId = $"res-{i}";

            // 创建资源（ownerId 是所有者）
            var resource = new FileItem 
            { 
                Id = resourceId, 
                OwnerId = ownerId, 
                Name = $"TestFile_{i}",
                Path = $"/test/file_{i}",
                IsDirectory = false
            };
            _db.Insertable(resource).ExecuteCommand();
            

            // Act & Assert - 所有者检查应该返回 true
            var isOwner = await _permissionService.IsResourceOwnerAsync(ownerId, resourceId);
            isOwner.Should().BeTrue(
                $"迭代 {i + 1}: 资源所有者检查应返回 true");

            // Act & Assert - 非所有者检查应该返回 false
            var isNotOwner = await _permissionService.IsResourceOwnerAsync(otherUserId, resourceId);
            isNotOwner.Should().BeFalse(
                $"迭代 {i + 1}: 非资源所有者检查应返回 false");
        }
    }

    #endregion

    #region Property 9: 资源权限检查正确性

    /// <summary>
    /// Property 9: 资源权限检查正确性 - 有权限时允许操作
    /// **Validates: Requirements 3.4, 3.5**
    /// 
    /// 属性：对于任意用户、资源和操作类型，如果用户拥有该权限，则权限检查应返回 true
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property9_HasResourcePermission_WhenGranted_ShouldReturnTrue_100Iterations()
    {
        var random = new Random(42);

        // 创建一个所有者用户
        var ownerId = "folder-owner";
        var owner = new User 
        { 
            Id = ownerId, 
            Username = "owner",
            Email = "owner@test.com",
            PasswordHash = "hash",
            Role = UserRole.User,
            IsActive = true
        };
        _db.Insertable(owner).ExecuteCommand();
        

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID 和资源 ID
            var userId = $"grantee-{i}";
            var resourceId = $"folder-{i}";

            // 创建被授权用户
            var user = new User 
            { 
                Id = userId, 
                Username = $"grantee{i}",
                Email = $"grantee{i}@test.com",
                PasswordHash = "hash",
                Role = UserRole.User,
                IsActive = true
            };
            _db.Insertable(user).ExecuteCommand();

            // 随机选择一个资源权限
            var grantedPermission = AllResourcePermissions[random.Next(AllResourcePermissions.Length)];

            // 创建资源（不是被授权用户的）
            var resource = new FileItem 
            { 
                Id = resourceId, 
                OwnerId = ownerId,
                Name = $"TestFolder_{i}",
                Path = $"/test/folder_{i}",
                IsDirectory = true
            };
            _db.Insertable(resource).ExecuteCommand();

            // 创建权限记录
            var folderPermission = new FolderPermission
            {
                Id = Guid.NewGuid().ToString(),
                FolderId = resourceId,
                UserId = userId,
                Permission = grantedPermission,
                GrantedBy = ownerId
            };
            _db.Insertable(folderPermission).ExecuteCommand();
            

            // Act
            var hasPermission = await _permissionService.HasResourcePermissionAsync(userId, resourceId, grantedPermission);

            // Assert - 应该拥有被授予的权限
            hasPermission.Should().BeTrue(
                $"迭代 {i + 1}: 用户应该拥有被授予的 {grantedPermission} 权限");
        }
    }

    /// <summary>
    /// Property 9: 资源权限检查正确性 - 无权限时拒绝操作
    /// **Validates: Requirements 3.4, 3.5**
    /// 
    /// 属性：对于任意用户、资源和操作类型，如果用户没有该权限，则权限检查应返回 false
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property9_HasResourcePermission_WhenNotGranted_ShouldReturnFalse_100Iterations()
    {
        var random = new Random(42);

        // 创建一个所有者用户
        var ownerId = "resource-owner";
        var owner = new User 
        { 
            Id = ownerId, 
            Username = "resowner",
            Email = "resowner@test.com",
            PasswordHash = "hash",
            Role = UserRole.User,
            IsActive = true
        };
        _db.Insertable(owner).ExecuteCommand();
        

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID 和资源 ID
            var userId = $"noperm-user-{i}";
            var resourceId = $"noperm-folder-{i}";

            // 创建用户（不是所有者，也没有被授予权限）
            var user = new User 
            { 
                Id = userId, 
                Username = $"noperm{i}",
                Email = $"noperm{i}@test.com",
                PasswordHash = "hash",
                Role = UserRole.User,
                IsActive = true
            };
            _db.Insertable(user).ExecuteCommand();

            // 创建资源
            var resource = new FileItem 
            { 
                Id = resourceId, 
                OwnerId = ownerId,
                Name = $"TestFolder_{i}",
                Path = $"/test/noperm_{i}",
                IsDirectory = true,
                ParentId = null
            };
            _db.Insertable(resource).ExecuteCommand();
            

            // 随机选择一个资源权限
            var permission = AllResourcePermissions[random.Next(AllResourcePermissions.Length)];

            // Act
            var hasPermission = await _permissionService.HasResourcePermissionAsync(userId, resourceId, permission);

            // Assert - 应该没有权限
            hasPermission.Should().BeFalse(
                $"迭代 {i + 1}: 用户不应该拥有未被授予的 {permission} 权限");
        }
    }

    /// <summary>
    /// Property 9: 资源权限检查正确性 - Owner 权限包含所有操作
    /// **Validates: Requirements 3.4, 3.5**
    /// 
    /// 属性：拥有 Owner 权限的用户应该能够执行所有资源操作
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property9_OwnerPermission_ShouldAllowAllOperations_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机用户 ID 和资源 ID
            var userId = $"owner-user-{i}";
            var resourceId = $"owned-resource-{i}";

            // 创建用户
            var user = new User 
            { 
                Id = userId, 
                Username = $"owneruser{i}",
                Email = $"owneruser{i}@test.com",
                PasswordHash = "hash",
                Role = UserRole.User,
                IsActive = true
            };
            _db.Insertable(user).ExecuteCommand();

            // 创建资源（用户是所有者）
            var resource = new FileItem 
            { 
                Id = resourceId, 
                OwnerId = userId,
                Name = $"OwnedFile_{i}",
                Path = $"/test/owned_{i}",
                IsDirectory = random.Next(2) == 0
            };
            _db.Insertable(resource).ExecuteCommand();
            

            // 随机选择一个资源权限
            var permission = AllResourcePermissions[random.Next(AllResourcePermissions.Length)];

            // Act
            var hasPermission = await _permissionService.HasResourcePermissionAsync(userId, resourceId, permission);

            // Assert - Owner 应该拥有所有权限
            hasPermission.Should().BeTrue(
                $"迭代 {i + 1}: 资源所有者应该拥有 {permission} 权限");
        }
    }

    #endregion

    #region Property 10: 权限继承正确性

    /// <summary>
    /// Property 10: 权限继承正确性 - 子文件夹继承父文件夹权限
    /// **Validates: Requirements 3.6**
    /// 
    /// 属性：如果子文件夹没有设置独立权限，则子文件夹的权限应该等于父文件夹的权限
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property10_ChildFolder_ShouldInheritParentPermission_100Iterations()
    {
        var random = new Random(42);

        // 创建一个所有者用户
        var ownerId = "inherit-owner";
        var owner = new User 
        { 
            Id = ownerId, 
            Username = "inheritowner",
            Email = "inheritowner@test.com",
            PasswordHash = "hash",
            Role = UserRole.User,
            IsActive = true
        };
        _db.Insertable(owner).ExecuteCommand();
        

        for (int i = 0; i < 100; i++)
        {
            // 生成随机 ID
            var userId = $"inherit-user-{i}";
            var parentFolderId = $"parent-folder-{i}";
            var childFolderId = $"child-folder-{i}";

            // 创建用户
            var user = new User 
            { 
                Id = userId, 
                Username = $"inherituser{i}",
                Email = $"inherituser{i}@test.com",
                PasswordHash = "hash",
                Role = UserRole.User,
                IsActive = true
            };
            _db.Insertable(user).ExecuteCommand();

            // 随机选择一个权限
            var parentPermission = AllResourcePermissions[random.Next(AllResourcePermissions.Length)];

            // 创建父文件夹
            var parentFolder = new FileItem 
            { 
                Id = parentFolderId, 
                OwnerId = ownerId,
                Name = $"ParentFolder_{i}",
                Path = $"/test/parent_{i}",
                IsDirectory = true,
                ParentId = null
            };
            _db.Insertable(parentFolder).ExecuteCommand();

            // 创建子文件夹
            var childFolder = new FileItem 
            { 
                Id = childFolderId, 
                OwnerId = ownerId,
                Name = $"ChildFolder_{i}",
                Path = $"/test/parent_{i}/child_{i}",
                IsDirectory = true,
                ParentId = parentFolderId
            };
            _db.Insertable(childFolder).ExecuteCommand();

            // 只为父文件夹设置权限，子文件夹没有独立权限
            var parentFolderPermission = new FolderPermission
            {
                Id = Guid.NewGuid().ToString(),
                FolderId = parentFolderId,
                UserId = userId,
                Permission = parentPermission,
                GrantedBy = ownerId
            };
            _db.Insertable(parentFolderPermission).ExecuteCommand();
            

            // Act - 获取子文件夹的有效权限
            var effectivePermission = await _permissionService.GetEffectiveFolderPermissionAsync(userId, childFolderId);

            // Assert - 子文件夹应该继承父文件夹的权限
            effectivePermission.Should().Be(parentPermission,
                $"迭代 {i + 1}: 子文件夹应该继承父文件夹的 {parentPermission} 权限");
        }
    }

    /// <summary>
    /// Property 10: 权限继承正确性 - 独立权限覆盖继承权限
    /// **Validates: Requirements 3.6**
    /// 
    /// 属性：如果子文件夹设置了独立权限，则应该使用独立权限而不是继承权限
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property10_IndependentPermission_ShouldOverrideInheritance_100Iterations()
    {
        var random = new Random(42);

        // 创建一个所有者用户
        var ownerId = "override-owner";
        var owner = new User 
        { 
            Id = ownerId, 
            Username = "overrideowner",
            Email = "overrideowner@test.com",
            PasswordHash = "hash",
            Role = UserRole.User,
            IsActive = true
        };
        _db.Insertable(owner).ExecuteCommand();
        

        for (int i = 0; i < 100; i++)
        {
            // 生成随机 ID
            var userId = $"override-user-{i}";
            var parentFolderId = $"override-parent-{i}";
            var childFolderId = $"override-child-{i}";

            // 创建用户
            var user = new User 
            { 
                Id = userId, 
                Username = $"overrideuser{i}",
                Email = $"overrideuser{i}@test.com",
                PasswordHash = "hash",
                Role = UserRole.User,
                IsActive = true
            };
            _db.Insertable(user).ExecuteCommand();

            // 选择不同的权限用于父文件夹和子文件夹
            var parentPermission = ResourcePermission.Read;
            var childPermission = ResourcePermission.Full;

            // 创建父文件夹
            var parentFolder = new FileItem 
            { 
                Id = parentFolderId, 
                OwnerId = ownerId,
                Name = $"OverrideParent_{i}",
                Path = $"/test/override_parent_{i}",
                IsDirectory = true,
                ParentId = null
            };
            _db.Insertable(parentFolder).ExecuteCommand();

            // 创建子文件夹
            var childFolder = new FileItem 
            { 
                Id = childFolderId, 
                OwnerId = ownerId,
                Name = $"OverrideChild_{i}",
                Path = $"/test/override_parent_{i}/child_{i}",
                IsDirectory = true,
                ParentId = parentFolderId
            };
            _db.Insertable(childFolder).ExecuteCommand();

            // 为父文件夹设置权限
            var parentFolderPermission = new FolderPermission
            {
                Id = Guid.NewGuid().ToString(),
                FolderId = parentFolderId,
                UserId = userId,
                Permission = parentPermission,
                GrantedBy = ownerId
            };
            _db.Insertable(parentFolderPermission).ExecuteCommand();

            // 为子文件夹设置独立权限
            var childFolderPermission = new FolderPermission
            {
                Id = Guid.NewGuid().ToString(),
                FolderId = childFolderId,
                UserId = userId,
                Permission = childPermission,
                GrantedBy = ownerId
            };
            _db.Insertable(childFolderPermission).ExecuteCommand();
            

            // Act - 获取子文件夹的有效权限
            var effectivePermission = await _permissionService.GetEffectiveFolderPermissionAsync(userId, childFolderId);

            // Assert - 子文件夹应该使用自己的独立权限
            effectivePermission.Should().Be(childPermission,
                $"迭代 {i + 1}: 子文件夹应该使用独立权限 {childPermission}，而不是继承的 {parentPermission}");
        }
    }

    /// <summary>
    /// Property 10: 权限继承正确性 - 多级继承
    /// **Validates: Requirements 3.6**
    /// 
    /// 属性：权限应该能够跨多级文件夹继承
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property10_MultiLevelInheritance_ShouldWork_100Iterations()
    {
        var random = new Random(42);

        // 创建一个所有者用户
        var ownerId = "multilevel-owner";
        var owner = new User 
        { 
            Id = ownerId, 
            Username = "multilevelowner",
            Email = "multilevelowner@test.com",
            PasswordHash = "hash",
            Role = UserRole.User,
            IsActive = true
        };
        _db.Insertable(owner).ExecuteCommand();
        

        for (int i = 0; i < 100; i++)
        {
            // 生成随机 ID
            var userId = $"multilevel-user-{i}";
            var grandparentId = $"grandparent-{i}";
            var parentId = $"ml-parent-{i}";
            var childId = $"ml-child-{i}";

            // 创建用户
            var user = new User 
            { 
                Id = userId, 
                Username = $"mluser{i}",
                Email = $"mluser{i}@test.com",
                PasswordHash = "hash",
                Role = UserRole.User,
                IsActive = true
            };
            _db.Insertable(user).ExecuteCommand();

            // 随机选择一个权限
            var rootPermission = AllResourcePermissions[random.Next(AllResourcePermissions.Length)];

            // 创建三级文件夹结构
            var grandparentFolder = new FileItem 
            { 
                Id = grandparentId, 
                OwnerId = ownerId,
                Name = $"Grandparent_{i}",
                Path = $"/test/gp_{i}",
                IsDirectory = true,
                ParentId = null
            };
            _db.Insertable(grandparentFolder).ExecuteCommand();

            var parentFolder = new FileItem 
            { 
                Id = parentId, 
                OwnerId = ownerId,
                Name = $"MLParent_{i}",
                Path = $"/test/gp_{i}/parent_{i}",
                IsDirectory = true,
                ParentId = grandparentId
            };
            _db.Insertable(parentFolder).ExecuteCommand();

            var childFolder = new FileItem 
            { 
                Id = childId, 
                OwnerId = ownerId,
                Name = $"MLChild_{i}",
                Path = $"/test/gp_{i}/parent_{i}/child_{i}",
                IsDirectory = true,
                ParentId = parentId
            };
            _db.Insertable(childFolder).ExecuteCommand();

            // 只为最顶层文件夹设置权限
            var grandparentPermission = new FolderPermission
            {
                Id = Guid.NewGuid().ToString(),
                FolderId = grandparentId,
                UserId = userId,
                Permission = rootPermission,
                GrantedBy = ownerId
            };
            _db.Insertable(grandparentPermission).ExecuteCommand();
            

            // Act - 获取最底层文件夹的有效权限
            var effectivePermission = await _permissionService.GetEffectiveFolderPermissionAsync(userId, childId);

            // Assert - 最底层文件夹应该继承最顶层的权限
            effectivePermission.Should().Be(rootPermission,
                $"迭代 {i + 1}: 子文件夹应该继承祖父文件夹的 {rootPermission} 权限");
        }
    }

    /// <summary>
    /// Property 10: 权限继承正确性 - 所有者权限不需要继承
    /// **Validates: Requirements 3.6**
    /// 
    /// 属性：如果用户是文件夹的所有者，应该直接返回 Owner 权限，不需要检查继承
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task Property10_OwnerPermission_ShouldNotNeedInheritance_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 生成随机 ID
            var userId = $"folder-owner-{i}";
            var folderId = $"owned-folder-{i}";

            // 创建用户
            var user = new User 
            { 
                Id = userId, 
                Username = $"folderowner{i}",
                Email = $"folderowner{i}@test.com",
                PasswordHash = "hash",
                Role = UserRole.User,
                IsActive = true
            };
            _db.Insertable(user).ExecuteCommand();

            // 创建文件夹（用户是所有者）
            var folder = new FileItem 
            { 
                Id = folderId, 
                OwnerId = userId,
                Name = $"OwnedFolder_{i}",
                Path = $"/test/owned_folder_{i}",
                IsDirectory = true,
                ParentId = null
            };
            _db.Insertable(folder).ExecuteCommand();
            

            // Act - 获取有效权限
            var effectivePermission = await _permissionService.GetEffectiveFolderPermissionAsync(userId, folderId);

            // Assert - 所有者应该拥有 Owner 权限
            effectivePermission.Should().Be(ResourcePermission.Owner,
                $"迭代 {i + 1}: 文件夹所有者应该拥有 Owner 权限");
        }
    }

    #endregion
}
