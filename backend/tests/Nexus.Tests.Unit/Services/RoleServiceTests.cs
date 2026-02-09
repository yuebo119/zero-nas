using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// RoleService 单元测试
/// 验证角色服务的默认权限获取、配额获取、权限转换等功能
/// Validates: Requirements 1.2, 1.3
/// </summary>
public class RoleServiceTests
{
    private readonly IMemoryCache _cache;
    private readonly ILogger<RoleService> _logger;
    private readonly RoleService _roleService;

    #region 常量定义 - 配额值

    // 存储单位常量
    private const long KB = 1024L;
    private const long MB = KB * 1024;
    private const long GB = MB * 1024;

    // Admin 角色配额
    private const long AdminStorageLimit = -1;      // 无限存储
    private const long AdminSingleFileLimit = -1;   // 无限单文件

    // Power 角色配额
    private const long PowerStorageLimit = 500 * GB;    // 500GB
    private const long PowerSingleFileLimit = 10 * GB;  // 10GB

    // User 角色配额
    private const long UserStorageLimit = 100 * GB;     // 100GB
    private const long UserSingleFileLimit = 2 * GB;    // 2GB

    // Guest 角色配额
    private const long GuestStorageLimit = 1 * GB;      // 1GB
    private const long GuestSingleFileLimit = 100 * MB; // 100MB

    #endregion

    public RoleServiceTests()
    {
        _cache = new MemoryCache(new MemoryCacheOptions());
        _logger = Substitute.For<ILogger<RoleService>>();
        _roleService = new RoleService(_cache, _logger);
    }

    #region GetRoleDefaultPermissionsAsync 测试

    /// <summary>
    /// 测试：Admin 角色应返回 AdminAll 权限
    /// Validates: Requirements 1.2
    /// </summary>
    [Fact]
    public async Task GetRoleDefaultPermissionsAsync_AdminRole_ShouldReturnAdminAllPermissions()
    {
        // Act
        var permissions = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.Admin);

        // Assert
        permissions.Should().Be(FeaturePermission.AdminAll,
            "Admin 角色应该拥有所有权限 (AdminAll)");
    }

    /// <summary>
    /// 测试：Power 角色应返回 PowerUser 权限
    /// Validates: Requirements 1.2
    /// </summary>
    [Fact]
    public async Task GetRoleDefaultPermissionsAsync_PowerRole_ShouldReturnPowerUserPermissions()
    {
        // Act
        var permissions = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.Power);

        // Assert
        permissions.Should().Be(FeaturePermission.PowerUser,
            "Power 角色应该拥有 PowerUser 权限组合");
    }

    /// <summary>
    /// 测试：User 角色应返回 StandardUser 权限
    /// Validates: Requirements 1.2
    /// </summary>
    [Fact]
    public async Task GetRoleDefaultPermissionsAsync_UserRole_ShouldReturnStandardUserPermissions()
    {
        // Act
        var permissions = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.User);

        // Assert
        permissions.Should().Be(FeaturePermission.StandardUser,
            "User 角色应该拥有 StandardUser 权限组合");
    }

    /// <summary>
    /// 测试：Guest 角色应返回 GuestUser 权限
    /// Validates: Requirements 1.2
    /// </summary>
    [Fact]
    public async Task GetRoleDefaultPermissionsAsync_GuestRole_ShouldReturnGuestUserPermissions()
    {
        // Act
        var permissions = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.Guest);

        // Assert
        permissions.Should().Be(FeaturePermission.GuestUser,
            "Guest 角色应该拥有 GuestUser 权限组合");
    }

    /// <summary>
    /// 测试：权限应该被缓存
    /// Validates: Requirements 1.2
    /// </summary>
    [Fact]
    public async Task GetRoleDefaultPermissionsAsync_ShouldCacheResult()
    {
        // Act - 第一次调用
        var permissions1 = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.Admin);
        
        // Act - 第二次调用（应该从缓存获取）
        var permissions2 = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.Admin);

        // Assert
        permissions1.Should().Be(permissions2, "两次调用应该返回相同的结果");
        
        // 验证缓存键存在
        var cacheKey = "roles:enum:Admin:permissions";
        _cache.TryGetValue(cacheKey, out FeaturePermission cachedValue).Should().BeTrue(
            "权限应该被缓存");
        cachedValue.Should().Be(FeaturePermission.AdminAll);
    }

    /// <summary>
    /// 测试：所有角色的权限应该正确映射
    /// Validates: Requirements 1.2
    /// </summary>
    [Theory]
    [InlineData(UserRole.Admin, FeaturePermission.AdminAll)]
    [InlineData(UserRole.Power, FeaturePermission.PowerUser)]
    [InlineData(UserRole.User, FeaturePermission.StandardUser)]
    [InlineData(UserRole.Guest, FeaturePermission.GuestUser)]
    public async Task GetRoleDefaultPermissionsAsync_AllRoles_ShouldReturnCorrectPermissions(
        UserRole role, FeaturePermission expectedPermissions)
    {
        // Act
        var permissions = await _roleService.GetRoleDefaultPermissionsAsync(role);

        // Assert
        permissions.Should().Be(expectedPermissions,
            $"角色 {role} 应该返回 {expectedPermissions} 权限");
    }

    #endregion


    #region GetRoleQuotaDefaultsAsync 测试

    /// <summary>
    /// 测试：Admin 角色应返回无限存储配额
    /// Validates: Requirements 1.3, 4.2
    /// </summary>
    [Fact]
    public async Task GetRoleQuotaDefaultsAsync_AdminRole_ShouldReturnUnlimitedStorage()
    {
        // Act
        var quota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.Admin);

        // Assert
        quota.Should().NotBeNull("Admin 角色应该有配额设置");
        quota.StorageLimit.Should().Be(AdminStorageLimit, "Admin 角色应该有无限存储（-1）");
        quota.SingleFileLimit.Should().Be(AdminSingleFileLimit, "Admin 角色应该有无限单文件大小（-1）");
        quota.UnlimitedStorage.Should().BeTrue("Admin 角色应该启用无限存储标志");
    }

    /// <summary>
    /// 测试：Power 角色应返回 500GB 存储、10GB 单文件
    /// Validates: Requirements 1.3, 4.3
    /// </summary>
    [Fact]
    public async Task GetRoleQuotaDefaultsAsync_PowerRole_ShouldReturn500GBStorageAnd10GBSingleFile()
    {
        // Act
        var quota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.Power);

        // Assert
        quota.Should().NotBeNull("Power 角色应该有配额设置");
        quota.StorageLimit.Should().Be(PowerStorageLimit, "Power 角色应该有 500GB 存储配额");
        quota.SingleFileLimit.Should().Be(PowerSingleFileLimit, "Power 角色应该有 10GB 单文件限制");
        quota.UnlimitedStorage.Should().BeFalse("Power 角色不应该启用无限存储标志");
    }

    /// <summary>
    /// 测试：User 角色应返回 100GB 存储、2GB 单文件
    /// Validates: Requirements 1.3, 4.4
    /// </summary>
    [Fact]
    public async Task GetRoleQuotaDefaultsAsync_UserRole_ShouldReturn100GBStorageAnd2GBSingleFile()
    {
        // Act
        var quota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.User);

        // Assert
        quota.Should().NotBeNull("User 角色应该有配额设置");
        quota.StorageLimit.Should().Be(UserStorageLimit, "User 角色应该有 100GB 存储配额");
        quota.SingleFileLimit.Should().Be(UserSingleFileLimit, "User 角色应该有 2GB 单文件限制");
        quota.UnlimitedStorage.Should().BeFalse("User 角色不应该启用无限存储标志");
    }

    /// <summary>
    /// 测试：Guest 角色应返回 1GB 存储、100MB 单文件
    /// Validates: Requirements 1.3, 4.5
    /// </summary>
    [Fact]
    public async Task GetRoleQuotaDefaultsAsync_GuestRole_ShouldReturn1GBStorageAnd100MBSingleFile()
    {
        // Act
        var quota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.Guest);

        // Assert
        quota.Should().NotBeNull("Guest 角色应该有配额设置");
        quota.StorageLimit.Should().Be(GuestStorageLimit, "Guest 角色应该有 1GB 存储配额");
        quota.SingleFileLimit.Should().Be(GuestSingleFileLimit, "Guest 角色应该有 100MB 单文件限制");
        quota.UnlimitedStorage.Should().BeFalse("Guest 角色不应该启用无限存储标志");
    }

    /// <summary>
    /// 测试：配额应该被缓存
    /// Validates: Requirements 1.3
    /// </summary>
    [Fact]
    public async Task GetRoleQuotaDefaultsAsync_ShouldCacheResult()
    {
        // Act - 第一次调用
        var quota1 = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.Power);
        
        // Act - 第二次调用（应该从缓存获取）
        var quota2 = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.Power);

        // Assert
        quota1.Should().BeEquivalentTo(quota2, "两次调用应该返回相同的结果");
        
        // 验证缓存键存在
        var cacheKey = "roles:enum:Power:quota";
        _cache.TryGetValue(cacheKey, out RoleQuotaDefaults? cachedValue).Should().BeTrue(
            "配额应该被缓存");
        cachedValue.Should().NotBeNull();
        cachedValue!.StorageLimit.Should().Be(PowerStorageLimit);
    }

    /// <summary>
    /// 测试：所有角色的配额应该正确映射
    /// Validates: Requirements 1.3, 4.2, 4.3, 4.4, 4.5
    /// </summary>
    [Theory]
    [InlineData(UserRole.Admin, -1, -1, true)]
    [InlineData(UserRole.Power, 536870912000, 10737418240, false)]   // 500GB, 10GB
    [InlineData(UserRole.User, 107374182400, 2147483648, false)]     // 100GB, 2GB
    [InlineData(UserRole.Guest, 1073741824, 104857600, false)]       // 1GB, 100MB
    public async Task GetRoleQuotaDefaultsAsync_AllRoles_ShouldReturnCorrectQuota(
        UserRole role, long expectedStorageLimit, long expectedSingleFileLimit, bool expectedUnlimitedStorage)
    {
        // Act
        var quota = await _roleService.GetRoleQuotaDefaultsAsync(role);

        // Assert
        quota.StorageLimit.Should().Be(expectedStorageLimit,
            $"角色 {role} 的存储配额应该是 {expectedStorageLimit}");
        quota.SingleFileLimit.Should().Be(expectedSingleFileLimit,
            $"角色 {role} 的单文件限制应该是 {expectedSingleFileLimit}");
        quota.UnlimitedStorage.Should().Be(expectedUnlimitedStorage,
            $"角色 {role} 的无限存储标志应该是 {expectedUnlimitedStorage}");
    }

    /// <summary>
    /// 测试：配额层级关系 - 高级角色应该有更大的配额
    /// Validates: Requirements 1.3
    /// </summary>
    [Fact]
    public async Task GetRoleQuotaDefaultsAsync_QuotaHierarchy_ShouldDecreaseWithLowerRoles()
    {
        // Act
        var powerQuota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.Power);
        var userQuota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.User);
        var guestQuota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.Guest);

        // Assert - 存储配额层级
        powerQuota.StorageLimit.Should().BeGreaterThan(userQuota.StorageLimit,
            "Power 角色的存储配额应该大于 User 角色");
        userQuota.StorageLimit.Should().BeGreaterThan(guestQuota.StorageLimit,
            "User 角色的存储配额应该大于 Guest 角色");

        // Assert - 单文件限制层级
        powerQuota.SingleFileLimit.Should().BeGreaterThan(userQuota.SingleFileLimit,
            "Power 角色的单文件限制应该大于 User 角色");
        userQuota.SingleFileLimit.Should().BeGreaterThan(guestQuota.SingleFileLimit,
            "User 角色的单文件限制应该大于 Guest 角色");
    }

    #endregion


    #region GetAllRolesAsync 测试

    /// <summary>
    /// 测试：应返回四个角色定义
    /// Validates: Requirements 1.1
    /// </summary>
    [Fact]
    public async Task GetAllRolesAsync_ShouldReturnFourRoles()
    {
        // Act
        var roles = await _roleService.GetAllRolesAsync();

        // Assert
        roles.Should().HaveCount(4, "应该返回 4 个系统角色");
    }

    /// <summary>
    /// 测试：应返回所有预定义角色
    /// Validates: Requirements 1.1
    /// </summary>
    [Fact]
    public async Task GetAllRolesAsync_ShouldContainAllPredefinedRoles()
    {
        // Act
        var roles = (await _roleService.GetAllRolesAsync()).ToList();

        // Assert
        var roleNames = roles.Select(r => r.Name).ToList();
        roleNames.Should().Contain("Admin", "应该包含 Admin 角色");
        roleNames.Should().Contain("Power", "应该包含 Power 角色");
        roleNames.Should().Contain("User", "应该包含 User 角色");
        roleNames.Should().Contain("Guest", "应该包含 Guest 角色");
    }

    /// <summary>
    /// 测试：每个角色的属性应该正确
    /// Validates: Requirements 1.1, 1.2, 1.3
    /// </summary>
    [Fact]
    public async Task GetAllRolesAsync_EachRole_ShouldHaveCorrectProperties()
    {
        // Act
        var roles = (await _roleService.GetAllRolesAsync()).ToList();

        // Assert - Admin 角色
        var adminRole = roles.First(r => r.Name == "Admin");
        adminRole.Id.Should().Be("role-admin");
        adminRole.DisplayName.Should().Be("管理员");
        adminRole.Permissions.Should().Be((long)FeaturePermission.AdminAll);
        adminRole.DefaultStorageLimit.Should().Be(-1);
        adminRole.DefaultSingleFileLimit.Should().Be(-1);
        adminRole.IsSystem.Should().BeTrue();

        // Assert - Power 角色
        var powerRole = roles.First(r => r.Name == "Power");
        powerRole.Id.Should().Be("role-power");
        powerRole.DisplayName.Should().Be("高级用户");
        powerRole.Permissions.Should().Be((long)FeaturePermission.PowerUser);
        powerRole.DefaultStorageLimit.Should().Be(PowerStorageLimit);
        powerRole.DefaultSingleFileLimit.Should().Be(PowerSingleFileLimit);
        powerRole.IsSystem.Should().BeTrue();

        // Assert - User 角色
        var userRole = roles.First(r => r.Name == "User");
        userRole.Id.Should().Be("role-user");
        userRole.DisplayName.Should().Be("普通用户");
        userRole.Permissions.Should().Be((long)FeaturePermission.StandardUser);
        userRole.DefaultStorageLimit.Should().Be(UserStorageLimit);
        userRole.DefaultSingleFileLimit.Should().Be(UserSingleFileLimit);
        userRole.IsSystem.Should().BeTrue();

        // Assert - Guest 角色
        var guestRole = roles.First(r => r.Name == "Guest");
        guestRole.Id.Should().Be("role-guest");
        guestRole.DisplayName.Should().Be("访客");
        guestRole.Permissions.Should().Be((long)FeaturePermission.GuestUser);
        guestRole.DefaultStorageLimit.Should().Be(GuestStorageLimit);
        guestRole.DefaultSingleFileLimit.Should().Be(GuestSingleFileLimit);
        guestRole.IsSystem.Should().BeTrue();
    }

    /// <summary>
    /// 测试：每个角色应该有唯一的 ID
    /// Validates: Requirements 1.1
    /// </summary>
    [Fact]
    public async Task GetAllRolesAsync_EachRole_ShouldHaveUniqueId()
    {
        // Act
        var roles = (await _roleService.GetAllRolesAsync()).ToList();

        // Assert
        var ids = roles.Select(r => r.Id).ToList();
        ids.Should().OnlyHaveUniqueItems("每个角色应该有唯一的 ID");
    }

    /// <summary>
    /// 测试：每个角色应该有描述
    /// Validates: Requirements 1.1
    /// </summary>
    [Fact]
    public async Task GetAllRolesAsync_EachRole_ShouldHaveDescription()
    {
        // Act
        var roles = (await _roleService.GetAllRolesAsync()).ToList();

        // Assert
        foreach (var role in roles)
        {
            role.Description.Should().NotBeNullOrEmpty(
                $"角色 {role.Name} 应该有描述");
        }
    }

    /// <summary>
    /// 测试：每个角色应该有权限列表
    /// Validates: Requirements 1.2
    /// </summary>
    [Fact]
    public async Task GetAllRolesAsync_EachRole_ShouldHavePermissionList()
    {
        // Act
        var roles = (await _roleService.GetAllRolesAsync()).ToList();

        // Assert
        foreach (var role in roles)
        {
            role.PermissionList.Should().NotBeNull(
                $"角色 {role.Name} 应该有权限列表");
            role.PermissionList.Should().NotBeEmpty(
                $"角色 {role.Name} 的权限列表不应该为空");
        }
    }

    /// <summary>
    /// 测试：结果应该被缓存
    /// Validates: Requirements 1.1
    /// </summary>
    [Fact]
    public async Task GetAllRolesAsync_ShouldCacheResult()
    {
        // Act - 第一次调用
        var roles1 = await _roleService.GetAllRolesAsync();
        
        // Act - 第二次调用（应该从缓存获取）
        var roles2 = await _roleService.GetAllRolesAsync();

        // Assert
        roles1.Should().BeEquivalentTo(roles2, "两次调用应该返回相同的结果");
        
        // 验证缓存键存在
        _cache.TryGetValue("roles:all", out IEnumerable<RoleDefinitionDto>? cachedValue).Should().BeTrue(
            "角色列表应该被缓存");
        cachedValue.Should().NotBeNull();
        cachedValue!.Count().Should().Be(4);
    }

    #endregion


    #region ConvertPermissionsToStringList 测试

    /// <summary>
    /// 测试：单个权限转换
    /// </summary>
    [Fact]
    public void ConvertPermissionsToStringList_SinglePermission_ShouldReturnSingleItem()
    {
        // Act
        var result = _roleService.ConvertPermissionsToStringList(FeaturePermission.FileRead);

        // Assert
        result.Should().HaveCount(1, "单个权限应该返回单个项");
        result.Should().Contain("FileRead");
    }

    /// <summary>
    /// 测试：组合权限转换
    /// </summary>
    [Fact]
    public void ConvertPermissionsToStringList_CombinedPermissions_ShouldReturnMultipleItems()
    {
        // Arrange
        var permissions = FeaturePermission.FileRead | FeaturePermission.FileWrite | FeaturePermission.FileDelete;

        // Act
        var result = _roleService.ConvertPermissionsToStringList(permissions);

        // Assert
        result.Should().HaveCount(3, "三个组合权限应该返回三个项");
        result.Should().Contain("FileRead");
        result.Should().Contain("FileWrite");
        result.Should().Contain("FileDelete");
    }

    /// <summary>
    /// 测试：AdminAll 转换应返回所有单独权限
    /// </summary>
    [Fact]
    public void ConvertPermissionsToStringList_AdminAll_ShouldReturnAllIndividualPermissions()
    {
        // Act
        var result = _roleService.ConvertPermissionsToStringList(FeaturePermission.AdminAll);

        // Assert
        result.Should().HaveCount(24, "AdminAll 应该返回所有 24 个单独权限");
        
        // 验证包含所有权限类别
        result.Should().Contain("FileRead");
        result.Should().Contain("FileWrite");
        result.Should().Contain("FileDelete");
        result.Should().Contain("FileShare");
        result.Should().Contain("ShareCreate");
        result.Should().Contain("ShareManage");
        result.Should().Contain("DownloadView");
        result.Should().Contain("DownloadCreate");
        result.Should().Contain("DownloadManage");
        result.Should().Contain("AIAlbumView");
        result.Should().Contain("AIAlbumManage");
        result.Should().Contain("DockerView");
        result.Should().Contain("DockerManage");
        result.Should().Contain("UserView");
        result.Should().Contain("UserCreate");
        result.Should().Contain("UserEdit");
        result.Should().Contain("UserDelete");
        result.Should().Contain("SettingsView");
        result.Should().Contain("SettingsEdit");
        result.Should().Contain("BackupView");
        result.Should().Contain("BackupCreate");
        result.Should().Contain("BackupRestore");
        result.Should().Contain("AuditView");
        result.Should().Contain("AuditExport");
    }

    /// <summary>
    /// 测试：PowerUser 权限组合转换
    /// </summary>
    [Fact]
    public void ConvertPermissionsToStringList_PowerUser_ShouldReturnCorrectPermissions()
    {
        // Act
        var result = _roleService.ConvertPermissionsToStringList(FeaturePermission.PowerUser);

        // Assert
        result.Should().HaveCount(11, "PowerUser 应该有 11 个权限");
        
        // 应该包含的权限
        result.Should().Contain("FileRead");
        result.Should().Contain("FileWrite");
        result.Should().Contain("FileDelete");
        result.Should().Contain("FileShare");
        result.Should().Contain("ShareCreate");
        result.Should().Contain("ShareManage");
        result.Should().Contain("DownloadView");
        result.Should().Contain("DownloadCreate");
        result.Should().Contain("DownloadManage");
        result.Should().Contain("AIAlbumView");
        result.Should().Contain("AIAlbumManage");
        
        // 不应该包含的权限
        result.Should().NotContain("UserView");
        result.Should().NotContain("SettingsView");
        result.Should().NotContain("BackupView");
        result.Should().NotContain("AuditView");
    }

    /// <summary>
    /// 测试：StandardUser 权限组合转换
    /// </summary>
    [Fact]
    public void ConvertPermissionsToStringList_StandardUser_ShouldReturnCorrectPermissions()
    {
        // Act
        var result = _roleService.ConvertPermissionsToStringList(FeaturePermission.StandardUser);

        // Assert
        result.Should().HaveCount(6, "StandardUser 应该有 6 个权限");
        
        // 应该包含的权限
        result.Should().Contain("FileRead");
        result.Should().Contain("FileWrite");
        result.Should().Contain("FileDelete");
        result.Should().Contain("FileShare");
        result.Should().Contain("ShareCreate");
        result.Should().Contain("AIAlbumView");
        
        // 不应该包含的权限
        result.Should().NotContain("ShareManage");
        result.Should().NotContain("DownloadView");
        result.Should().NotContain("AIAlbumManage");
    }

    /// <summary>
    /// 测试：GuestUser 权限组合转换
    /// </summary>
    [Fact]
    public void ConvertPermissionsToStringList_GuestUser_ShouldReturnCorrectPermissions()
    {
        // Act
        var result = _roleService.ConvertPermissionsToStringList(FeaturePermission.GuestUser);

        // Assert
        result.Should().HaveCount(2, "GuestUser 应该有 2 个权限");
        result.Should().Contain("FileRead");
        result.Should().Contain("ShareCreate");
        
        // 不应该包含的权限
        result.Should().NotContain("FileWrite");
        result.Should().NotContain("FileDelete");
    }

    /// <summary>
    /// 测试：None 权限转换应返回空列表
    /// </summary>
    [Fact]
    public void ConvertPermissionsToStringList_None_ShouldReturnEmptyList()
    {
        // Act
        var result = _roleService.ConvertPermissionsToStringList(FeaturePermission.None);

        // Assert
        result.Should().BeEmpty("None 权限应该返回空列表");
    }

    #endregion


    #region ConvertStringListToPermissions 测试

    /// <summary>
    /// 测试：字符串列表转换为权限枚举 - 单个权限
    /// </summary>
    [Fact]
    public void ConvertStringListToPermissions_SinglePermission_ShouldReturnCorrectEnum()
    {
        // Arrange
        var permissionNames = new[] { "FileRead" };

        // Act
        var result = _roleService.ConvertStringListToPermissions(permissionNames);

        // Assert
        result.Should().Be(FeaturePermission.FileRead);
    }

    /// <summary>
    /// 测试：字符串列表转换为权限枚举 - 多个权限
    /// </summary>
    [Fact]
    public void ConvertStringListToPermissions_MultiplePermissions_ShouldReturnCombinedEnum()
    {
        // Arrange
        var permissionNames = new[] { "FileRead", "FileWrite", "FileDelete" };

        // Act
        var result = _roleService.ConvertStringListToPermissions(permissionNames);

        // Assert
        var expected = FeaturePermission.FileRead | FeaturePermission.FileWrite | FeaturePermission.FileDelete;
        result.Should().Be(expected);
    }

    /// <summary>
    /// 测试：无效权限名称应被忽略
    /// </summary>
    [Fact]
    public void ConvertStringListToPermissions_InvalidPermissionName_ShouldBeIgnored()
    {
        // Arrange
        var permissionNames = new[] { "FileRead", "InvalidPermission", "FileWrite" };

        // Act
        var result = _roleService.ConvertStringListToPermissions(permissionNames);

        // Assert
        var expected = FeaturePermission.FileRead | FeaturePermission.FileWrite;
        result.Should().Be(expected, "无效的权限名称应该被忽略");
    }

    /// <summary>
    /// 测试：空列表应返回 None
    /// </summary>
    [Fact]
    public void ConvertStringListToPermissions_EmptyList_ShouldReturnNone()
    {
        // Arrange
        var permissionNames = Array.Empty<string>();

        // Act
        var result = _roleService.ConvertStringListToPermissions(permissionNames);

        // Assert
        result.Should().Be(FeaturePermission.None);
    }

    /// <summary>
    /// 测试：大小写不敏感
    /// </summary>
    [Fact]
    public void ConvertStringListToPermissions_CaseInsensitive_ShouldWork()
    {
        // Arrange
        var permissionNames = new[] { "fileread", "FILEWRITE", "FileDelete" };

        // Act
        var result = _roleService.ConvertStringListToPermissions(permissionNames);

        // Assert
        var expected = FeaturePermission.FileRead | FeaturePermission.FileWrite | FeaturePermission.FileDelete;
        result.Should().Be(expected, "权限名称应该大小写不敏感");
    }

    /// <summary>
    /// 测试：重复权限名称应该只计算一次
    /// </summary>
    [Fact]
    public void ConvertStringListToPermissions_DuplicatePermissions_ShouldBeHandled()
    {
        // Arrange
        var permissionNames = new[] { "FileRead", "FileRead", "FileWrite", "FileWrite" };

        // Act
        var result = _roleService.ConvertStringListToPermissions(permissionNames);

        // Assert
        var expected = FeaturePermission.FileRead | FeaturePermission.FileWrite;
        result.Should().Be(expected, "重复的权限应该只计算一次");
    }

    /// <summary>
    /// 测试：转换往返一致性 - 权限转字符串再转回权限应该相等
    /// </summary>
    [Theory]
    [InlineData(FeaturePermission.FileRead)]
    [InlineData(FeaturePermission.PowerUser)]
    [InlineData(FeaturePermission.StandardUser)]
    [InlineData(FeaturePermission.GuestUser)]
    public void ConvertPermissions_RoundTrip_ShouldBeConsistent(FeaturePermission originalPermissions)
    {
        // Act
        var stringList = _roleService.ConvertPermissionsToStringList(originalPermissions);
        var convertedBack = _roleService.ConvertStringListToPermissions(stringList);

        // Assert
        convertedBack.Should().Be(originalPermissions,
            "权限转换往返应该保持一致");
    }

    #endregion


    #region GetRoleByEnumAsync 测试

    /// <summary>
    /// 测试：根据枚举获取角色定义
    /// </summary>
    [Theory]
    [InlineData(UserRole.Admin, "role-admin", "Admin", "管理员")]
    [InlineData(UserRole.Power, "role-power", "Power", "高级用户")]
    [InlineData(UserRole.User, "role-user", "User", "普通用户")]
    [InlineData(UserRole.Guest, "role-guest", "Guest", "访客")]
    public async Task GetRoleByEnumAsync_ValidRole_ShouldReturnCorrectDefinition(
        UserRole role, string expectedId, string expectedName, string expectedDisplayName)
    {
        // Act
        var roleDto = await _roleService.GetRoleByEnumAsync(role);

        // Assert
        roleDto.Should().NotBeNull($"角色 {role} 应该存在");
        roleDto!.Id.Should().Be(expectedId);
        roleDto.Name.Should().Be(expectedName);
        roleDto.DisplayName.Should().Be(expectedDisplayName);
        roleDto.IsSystem.Should().BeTrue();
    }

    /// <summary>
    /// 测试：无效角色枚举应返回 null
    /// </summary>
    [Fact]
    public async Task GetRoleByEnumAsync_InvalidRole_ShouldReturnNull()
    {
        // Arrange
        var invalidRole = (UserRole)999;

        // Act
        var roleDto = await _roleService.GetRoleByEnumAsync(invalidRole);

        // Assert
        roleDto.Should().BeNull("无效的角色枚举应该返回 null");
    }

    #endregion

    #region GetRoleByIdAsync 测试

    /// <summary>
    /// 测试：根据 ID 获取角色定义
    /// </summary>
    [Theory]
    [InlineData("role-admin", "Admin", "管理员")]
    [InlineData("role-power", "Power", "高级用户")]
    [InlineData("role-user", "User", "普通用户")]
    [InlineData("role-guest", "Guest", "访客")]
    public async Task GetRoleByIdAsync_ValidId_ShouldReturnCorrectDefinition(
        string roleId, string expectedName, string expectedDisplayName)
    {
        // Act
        var roleDto = await _roleService.GetRoleByIdAsync(roleId);

        // Assert
        roleDto.Should().NotBeNull($"角色 ID {roleId} 应该存在");
        roleDto!.Id.Should().Be(roleId);
        roleDto.Name.Should().Be(expectedName);
        roleDto.DisplayName.Should().Be(expectedDisplayName);
    }

    /// <summary>
    /// 测试：无效角色 ID 应返回 null
    /// </summary>
    [Fact]
    public async Task GetRoleByIdAsync_InvalidId_ShouldReturnNull()
    {
        // Act
        var roleDto = await _roleService.GetRoleByIdAsync("invalid-role-id");

        // Assert
        roleDto.Should().BeNull("无效的角色 ID 应该返回 null");
    }

    #endregion

    #region IsSystemRoleAsync 测试

    /// <summary>
    /// 测试：所有预定义角色都是系统角色
    /// </summary>
    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Power)]
    [InlineData(UserRole.User)]
    [InlineData(UserRole.Guest)]
    public async Task IsSystemRoleAsync_PredefinedRoles_ShouldReturnTrue(UserRole role)
    {
        // Act
        var isSystem = await _roleService.IsSystemRoleAsync(role);

        // Assert
        isSystem.Should().BeTrue($"角色 {role} 应该是系统角色");
    }

    /// <summary>
    /// 测试：无效角色不是系统角色
    /// </summary>
    [Fact]
    public async Task IsSystemRoleAsync_InvalidRole_ShouldReturnFalse()
    {
        // Arrange
        var invalidRole = (UserRole)999;

        // Act
        var isSystem = await _roleService.IsSystemRoleAsync(invalidRole);

        // Assert
        isSystem.Should().BeFalse("无效的角色不应该是系统角色");
    }

    #endregion

    #region RefreshCacheAsync 测试

    /// <summary>
    /// 测试：刷新缓存应清除所有角色相关缓存
    /// </summary>
    [Fact]
    public async Task RefreshCacheAsync_ShouldClearAllRoleCache()
    {
        // Arrange - 先填充缓存
        await _roleService.GetAllRolesAsync();
        await _roleService.GetRoleDefaultPermissionsAsync(UserRole.Admin);
        await _roleService.GetRoleQuotaDefaultsAsync(UserRole.Admin);

        // 验证缓存已填充
        _cache.TryGetValue("roles:all", out _).Should().BeTrue();
        _cache.TryGetValue("roles:enum:Admin:permissions", out _).Should().BeTrue();
        _cache.TryGetValue("roles:enum:Admin:quota", out _).Should().BeTrue();

        // Act
        await _roleService.RefreshCacheAsync();

        // Assert - 缓存应该被清除
        _cache.TryGetValue("roles:all", out _).Should().BeFalse("角色列表缓存应该被清除");
        _cache.TryGetValue("roles:enum:Admin:permissions", out _).Should().BeFalse("权限缓存应该被清除");
        _cache.TryGetValue("roles:enum:Admin:quota", out _).Should().BeFalse("配额缓存应该被清除");
    }

    /// <summary>
    /// 测试：刷新缓存后重新获取数据应该正常工作
    /// </summary>
    [Fact]
    public async Task RefreshCacheAsync_AfterRefresh_ShouldBeAbleToReloadData()
    {
        // Arrange - 先填充缓存
        var rolesBefore = await _roleService.GetAllRolesAsync();

        // Act
        await _roleService.RefreshCacheAsync();
        var rolesAfter = await _roleService.GetAllRolesAsync();

        // Assert - 排除时间戳字段的比较（因为每次调用会生成新的时间戳）
        rolesAfter.Should().BeEquivalentTo(rolesBefore, options => options
            .Excluding(r => r.CreatedAt)
            .Excluding(r => r.UpdatedAt),
            "刷新缓存后重新获取的数据应该相同（除时间戳外）");
        
        // 验证角色数量和名称一致
        rolesAfter.Count().Should().Be(rolesBefore.Count());
        rolesAfter.Select(r => r.Name).Should().BeEquivalentTo(rolesBefore.Select(r => r.Name));
    }

    #endregion

    #region UpdateRoleDefinitionAsync 测试

    /// <summary>
    /// 测试：更新无效角色应抛出 InvalidRoleException
    /// </summary>
    [Fact]
    public async Task UpdateRoleDefinitionAsync_InvalidRole_ShouldThrowInvalidRoleException()
    {
        // Arrange
        var invalidRole = (UserRole)999;
        var request = new UpdateRoleRequest(DisplayName: "测试");

        // Act
        var act = async () => await _roleService.UpdateRoleDefinitionAsync(invalidRole, request);

        // Assert
        await act.Should().ThrowAsync<InvalidRoleException>();
    }

    /// <summary>
    /// 测试：更新有效角色应该成功（不抛出异常）
    /// </summary>
    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Power)]
    [InlineData(UserRole.User)]
    [InlineData(UserRole.Guest)]
    public async Task UpdateRoleDefinitionAsync_ValidRole_ShouldNotThrow(UserRole role)
    {
        // Arrange
        var request = new UpdateRoleRequest(DisplayName: "测试显示名称");

        // Act
        var act = async () => await _roleService.UpdateRoleDefinitionAsync(role, request);

        // Assert
        await act.Should().NotThrowAsync();
    }

    #endregion
}
