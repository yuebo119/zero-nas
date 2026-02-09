using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Services;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// RoleService 属性测试
/// 使用属性基测试方法验证角色服务的通用正确性属性
/// **Validates: Requirements 1.2, 1.3, 4.2, 4.3, 4.4, 4.5**
/// </summary>
public class RoleServicePropertyTests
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

    // 所有有效角色
    private static readonly UserRole[] AllRoles = 
        { UserRole.Admin, UserRole.Power, UserRole.User, UserRole.Guest };

    #endregion

    public RoleServicePropertyTests()
    {
        _cache = new MemoryCache(new MemoryCacheOptions());
        _logger = Substitute.For<ILogger<RoleService>>();
        _roleService = new RoleService(_cache, _logger);
    }

    #region Property 2: 角色默认配置完整性

    /// <summary>
    /// Property 2: 角色默认配置完整性 - 对于任意角色，系统应该为其定义默认的功能权限集合
    /// **Validates: Requirements 1.2**
    /// 
    /// 属性：对于任意有效的 UserRole 枚举值，GetRoleDefaultPermissionsAsync 应返回非 None 的权限值
    /// 使用 100 次随机迭代测试
    /// </summary>
    [Fact]
    public async Task Property2_RoleDefaultPermissions_ShouldBeNonEmpty_100Iterations()
    {
        var random = new Random(42); // 固定种子以保证可重复性

        for (int i = 0; i < 100; i++)
        {
            // 随机选择一个角色
            var role = AllRoles[random.Next(AllRoles.Length)];

            // Act
            var permissions = await _roleService.GetRoleDefaultPermissionsAsync(role);

            // Assert - 权限应该是非空的（不等于 None）
            permissions.Should().NotBe(FeaturePermission.None,
                $"迭代 {i + 1}: 角色 {role} 的默认权限不应为 None");
        }
    }

    /// <summary>
    /// Property 2: 角色默认配置完整性 - 对于任意角色，系统应该为其定义默认的存储配额策略
    /// **Validates: Requirements 1.3**
    /// 
    /// 属性：对于任意有效的 UserRole 枚举值，GetRoleQuotaDefaultsAsync 应返回有效的配额设置
    /// 配额设置应该是非空的、有效的（存储限制和单文件限制都应该有定义）
    /// 使用 100 次随机迭代测试
    /// </summary>
    [Fact]
    public async Task Property2_RoleDefaultQuota_ShouldBeValid_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 随机选择一个角色
            var role = AllRoles[random.Next(AllRoles.Length)];

            // Act
            var quota = await _roleService.GetRoleQuotaDefaultsAsync(role);

            // Assert - 配额应该是有效的
            quota.Should().NotBeNull(
                $"迭代 {i + 1}: 角色 {role} 的默认配额不应为 null");

            // 存储限制要么是 -1（无限），要么是正数
            (quota.StorageLimit == -1 || quota.StorageLimit > 0).Should().BeTrue(
                $"迭代 {i + 1}: 角色 {role} 的存储限制应为 -1（无限）或正数，实际值: {quota.StorageLimit}");

            // 单文件限制要么是 -1（无限），要么是正数
            (quota.SingleFileLimit == -1 || quota.SingleFileLimit > 0).Should().BeTrue(
                $"迭代 {i + 1}: 角色 {role} 的单文件限制应为 -1（无限）或正数，实际值: {quota.SingleFileLimit}");
        }
    }

    /// <summary>
    /// Property 2: 角色默认配置完整性 - 权限和配额应该同时存在
    /// **Validates: Requirements 1.2, 1.3**
    /// 
    /// 属性：对于任意角色，同时获取权限和配额应该都成功
    /// 使用 100 次随机迭代测试
    /// </summary>
    [Fact]
    public async Task Property2_RoleDefaultConfig_ShouldHaveBothPermissionsAndQuota_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 随机选择一个角色
            var role = AllRoles[random.Next(AllRoles.Length)];

            // Act
            var permissions = await _roleService.GetRoleDefaultPermissionsAsync(role);
            var quota = await _roleService.GetRoleQuotaDefaultsAsync(role);

            // Assert - 权限应该非空
            permissions.Should().NotBe(FeaturePermission.None,
                $"迭代 {i + 1}: 角色 {role} 应该有有效的权限配置");

            // Assert - 配额应该有效
            quota.Should().NotBeNull(
                $"迭代 {i + 1}: 角色 {role} 应该有有效的配额配置");

            // 存储限制验证
            (quota.StorageLimit == -1 || quota.StorageLimit > 0).Should().BeTrue(
                $"迭代 {i + 1}: 角色 {role} 的存储限制应有效");

            // 单文件限制验证
            (quota.SingleFileLimit == -1 || quota.SingleFileLimit > 0).Should().BeTrue(
                $"迭代 {i + 1}: 角色 {role} 的单文件限制应有效");
        }
    }

    /// <summary>
    /// Property 2: 角色默认配置完整性 - 角色定义应该包含完整信息
    /// **Validates: Requirements 1.2, 1.3**
    /// 
    /// 属性：对于任意角色，通过 GetRoleByEnumAsync 获取的角色定义应该包含完整的信息
    /// 使用 100 次随机迭代测试
    /// </summary>
    [Fact]
    public async Task Property2_RoleDefinition_ShouldBeComplete_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 随机选择一个角色
            var role = AllRoles[random.Next(AllRoles.Length)];

            // Act
            var roleDefinition = await _roleService.GetRoleByEnumAsync(role);

            // Assert - 角色定义应该完整
            roleDefinition.Should().NotBeNull(
                $"迭代 {i + 1}: 角色 {role} 的定义不应为 null");

            roleDefinition!.Id.Should().NotBeNullOrEmpty(
                $"迭代 {i + 1}: 角色 {role} 应该有有效的 ID");

            roleDefinition.Name.Should().NotBeNullOrEmpty(
                $"迭代 {i + 1}: 角色 {role} 应该有有效的名称");

            roleDefinition.DisplayName.Should().NotBeNullOrEmpty(
                $"迭代 {i + 1}: 角色 {role} 应该有有效的显示名称");

            roleDefinition.PermissionList.Should().NotBeNull(
                $"迭代 {i + 1}: 角色 {role} 应该有权限列表");

            roleDefinition.PermissionList.Should().NotBeEmpty(
                $"迭代 {i + 1}: 角色 {role} 的权限列表不应为空");

            // 存储限制验证
            (roleDefinition.DefaultStorageLimit == -1 || roleDefinition.DefaultStorageLimit > 0).Should().BeTrue(
                $"迭代 {i + 1}: 角色 {role} 的默认存储限制应有效");

            // 单文件限制验证
            (roleDefinition.DefaultSingleFileLimit == -1 || roleDefinition.DefaultSingleFileLimit > 0).Should().BeTrue(
                $"迭代 {i + 1}: 角色 {role} 的默认单文件限制应有效");
        }
    }

    #endregion

    #region Property 12: 角色默认配额正确性

    /// <summary>
    /// Property 12: 角色默认配额正确性 - Admin 角色应有无限存储
    /// **Validates: Requirements 4.2**
    /// 
    /// 属性：Admin 角色的默认配额应该是无限存储（-1）和无限单文件（-1）
    /// 使用 100 次迭代测试确保一致性
    /// </summary>
    [Fact]
    public async Task Property12_AdminRole_ShouldHaveUnlimitedStorage_100Iterations()
    {
        for (int i = 0; i < 100; i++)
        {
            // Act
            var quota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.Admin);

            // Assert
            quota.StorageLimit.Should().Be(AdminStorageLimit,
                $"迭代 {i + 1}: Admin 角色的存储限制应为 {AdminStorageLimit}（无限）");

            quota.SingleFileLimit.Should().Be(AdminSingleFileLimit,
                $"迭代 {i + 1}: Admin 角色的单文件限制应为 {AdminSingleFileLimit}（无限）");

            quota.UnlimitedStorage.Should().BeTrue(
                $"迭代 {i + 1}: Admin 角色应启用无限存储标志");
        }
    }

    /// <summary>
    /// Property 12: 角色默认配额正确性 - Power 角色应有 500GB 存储和 10GB 单文件限制
    /// **Validates: Requirements 4.3**
    /// 
    /// 属性：Power 角色的默认配额应该是 500GB 存储和 10GB 单文件限制
    /// 使用 100 次迭代测试确保一致性
    /// </summary>
    [Fact]
    public async Task Property12_PowerRole_ShouldHave500GBStorageAnd10GBSingleFile_100Iterations()
    {
        for (int i = 0; i < 100; i++)
        {
            // Act
            var quota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.Power);

            // Assert
            quota.StorageLimit.Should().Be(PowerStorageLimit,
                $"迭代 {i + 1}: Power 角色的存储限制应为 {PowerStorageLimit}（500GB）");

            quota.SingleFileLimit.Should().Be(PowerSingleFileLimit,
                $"迭代 {i + 1}: Power 角色的单文件限制应为 {PowerSingleFileLimit}（10GB）");

            quota.UnlimitedStorage.Should().BeFalse(
                $"迭代 {i + 1}: Power 角色不应启用无限存储标志");
        }
    }

    /// <summary>
    /// Property 12: 角色默认配额正确性 - User 角色应有 100GB 存储和 2GB 单文件限制
    /// **Validates: Requirements 4.4**
    /// 
    /// 属性：User 角色的默认配额应该是 100GB 存储和 2GB 单文件限制
    /// 使用 100 次迭代测试确保一致性
    /// </summary>
    [Fact]
    public async Task Property12_UserRole_ShouldHave100GBStorageAnd2GBSingleFile_100Iterations()
    {
        for (int i = 0; i < 100; i++)
        {
            // Act
            var quota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.User);

            // Assert
            quota.StorageLimit.Should().Be(UserStorageLimit,
                $"迭代 {i + 1}: User 角色的存储限制应为 {UserStorageLimit}（100GB）");

            quota.SingleFileLimit.Should().Be(UserSingleFileLimit,
                $"迭代 {i + 1}: User 角色的单文件限制应为 {UserSingleFileLimit}（2GB）");

            quota.UnlimitedStorage.Should().BeFalse(
                $"迭代 {i + 1}: User 角色不应启用无限存储标志");
        }
    }

    /// <summary>
    /// Property 12: 角色默认配额正确性 - Guest 角色应有 1GB 存储和 100MB 单文件限制
    /// **Validates: Requirements 4.5**
    /// 
    /// 属性：Guest 角色的默认配额应该是 1GB 存储和 100MB 单文件限制
    /// 使用 100 次迭代测试确保一致性
    /// </summary>
    [Fact]
    public async Task Property12_GuestRole_ShouldHave1GBStorageAnd100MBSingleFile_100Iterations()
    {
        for (int i = 0; i < 100; i++)
        {
            // Act
            var quota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.Guest);

            // Assert
            quota.StorageLimit.Should().Be(GuestStorageLimit,
                $"迭代 {i + 1}: Guest 角色的存储限制应为 {GuestStorageLimit}（1GB）");

            quota.SingleFileLimit.Should().Be(GuestSingleFileLimit,
                $"迭代 {i + 1}: Guest 角色的单文件限制应为 {GuestSingleFileLimit}（100MB）");

            quota.UnlimitedStorage.Should().BeFalse(
                $"迭代 {i + 1}: Guest 角色不应启用无限存储标志");
        }
    }

    /// <summary>
    /// Property 12: 角色默认配额正确性 - 对于任意角色，配额应符合预定义值
    /// **Validates: Requirements 4.2, 4.3, 4.4, 4.5**
    /// 
    /// 属性：对于任意有效的 UserRole 枚举值，配额应该符合预定义的值
    /// 使用 100 次随机迭代测试
    /// </summary>
    [Fact]
    public async Task Property12_AnyRole_ShouldHaveCorrectPredefinedQuota_100Iterations()
    {
        var random = new Random(42);

        // 预定义的配额值映射
        var expectedQuotas = new Dictionary<UserRole, (long StorageLimit, long SingleFileLimit, bool UnlimitedStorage)>
        {
            { UserRole.Admin, (AdminStorageLimit, AdminSingleFileLimit, true) },
            { UserRole.Power, (PowerStorageLimit, PowerSingleFileLimit, false) },
            { UserRole.User, (UserStorageLimit, UserSingleFileLimit, false) },
            { UserRole.Guest, (GuestStorageLimit, GuestSingleFileLimit, false) }
        };

        for (int i = 0; i < 100; i++)
        {
            // 随机选择一个角色
            var role = AllRoles[random.Next(AllRoles.Length)];
            var expected = expectedQuotas[role];

            // Act
            var quota = await _roleService.GetRoleQuotaDefaultsAsync(role);

            // Assert - 存储限制
            quota.StorageLimit.Should().Be(expected.StorageLimit,
                $"迭代 {i + 1}: 角色 {role} 的存储限制应为 {expected.StorageLimit}");

            // Assert - 单文件限制
            quota.SingleFileLimit.Should().Be(expected.SingleFileLimit,
                $"迭代 {i + 1}: 角色 {role} 的单文件限制应为 {expected.SingleFileLimit}");

            // Assert - 无限存储标志
            quota.UnlimitedStorage.Should().Be(expected.UnlimitedStorage,
                $"迭代 {i + 1}: 角色 {role} 的无限存储标志应为 {expected.UnlimitedStorage}");
        }
    }

    /// <summary>
    /// Property 12: 角色默认配额正确性 - 配额层级关系验证
    /// **Validates: Requirements 4.2, 4.3, 4.4, 4.5**
    /// 
    /// 属性：角色配额应该遵循层级关系：Admin > Power > User > Guest
    /// （Admin 为无限，其他角色配额递减）
    /// 使用 100 次迭代测试确保一致性
    /// </summary>
    [Fact]
    public async Task Property12_QuotaHierarchy_ShouldBeCorrect_100Iterations()
    {
        for (int i = 0; i < 100; i++)
        {
            // Act
            var adminQuota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.Admin);
            var powerQuota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.Power);
            var userQuota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.User);
            var guestQuota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.Guest);

            // Assert - Admin 应该是无限存储
            adminQuota.UnlimitedStorage.Should().BeTrue(
                $"迭代 {i + 1}: Admin 角色应启用无限存储");
            adminQuota.StorageLimit.Should().Be(-1,
                $"迭代 {i + 1}: Admin 角色的存储限制应为 -1（无限）");
            adminQuota.SingleFileLimit.Should().Be(-1,
                $"迭代 {i + 1}: Admin 角色的单文件限制应为 -1（无限）");

            // Assert - Power > User > Guest 的存储配额层级
            powerQuota.StorageLimit.Should().BeGreaterThan(userQuota.StorageLimit,
                $"迭代 {i + 1}: Power 角色的存储配额应大于 User 角色");
            userQuota.StorageLimit.Should().BeGreaterThan(guestQuota.StorageLimit,
                $"迭代 {i + 1}: User 角色的存储配额应大于 Guest 角色");

            // Assert - Power > User > Guest 的单文件限制层级
            powerQuota.SingleFileLimit.Should().BeGreaterThan(userQuota.SingleFileLimit,
                $"迭代 {i + 1}: Power 角色的单文件限制应大于 User 角色");
            userQuota.SingleFileLimit.Should().BeGreaterThan(guestQuota.SingleFileLimit,
                $"迭代 {i + 1}: User 角色的单文件限制应大于 Guest 角色");
        }
    }

    #endregion

    #region 辅助属性测试 - 权限转换一致性

    /// <summary>
    /// 权限转换往返一致性属性测试
    /// **Validates: Requirements 1.2**
    /// 
    /// 属性：对于任意角色的默认权限（除 Admin 外），转换为字符串列表后再转换回权限枚举，应该得到相同的值
    /// 注意：Admin 角色的 AdminAll 是 -1（所有位都是 1），转换后只包含已定义的 24 个权限，这是预期行为
    /// 使用 100 次随机迭代测试
    /// </summary>
    [Fact]
    public async Task PermissionConversion_ShouldBeReversible_100Iterations()
    {
        var random = new Random(42);
        // 排除 Admin 角色，因为 AdminAll (-1) 的往返转换行为是特殊的
        var nonAdminRoles = new[] { UserRole.Power, UserRole.User, UserRole.Guest };

        for (int i = 0; i < 100; i++)
        {
            // 随机选择一个非 Admin 角色
            var role = nonAdminRoles[random.Next(nonAdminRoles.Length)];

            // Act
            var originalPermissions = await _roleService.GetRoleDefaultPermissionsAsync(role);
            var stringList = _roleService.ConvertPermissionsToStringList(originalPermissions);
            var convertedBack = _roleService.ConvertStringListToPermissions(stringList);

            // Assert - 往返转换应该保持一致
            convertedBack.Should().Be(originalPermissions,
                $"迭代 {i + 1}: 角色 {role} 的权限往返转换应保持一致");
        }
    }

    /// <summary>
    /// Admin 角色权限转换特殊测试
    /// **Validates: Requirements 1.2**
    /// 
    /// 属性：Admin 角色的 AdminAll 权限转换为字符串列表后应包含所有 24 个单独权限
    /// AdminAll 是 -1（所有位都是 1），转换后包含所有已定义的权限
    /// </summary>
    [Fact]
    public async Task AdminPermissionConversion_ShouldContainAllDefinedPermissions()
    {
        // Act
        var adminPermissions = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.Admin);
        var stringList = _roleService.ConvertPermissionsToStringList(adminPermissions);
        var convertedBack = _roleService.ConvertStringListToPermissions(stringList);

        // Assert - AdminAll 应该转换为 24 个单独权限
        stringList.Should().HaveCount(24,
            "Admin 角色应该有 24 个单独权限");

        // Assert - 转换回来的权限应该包含所有已定义的权限
        // 注意：AdminAll 是 -1，但转换后只包含已定义的 24 个权限位
        convertedBack.Should().HaveFlag(FeaturePermission.FileRead);
        convertedBack.Should().HaveFlag(FeaturePermission.FileWrite);
        convertedBack.Should().HaveFlag(FeaturePermission.FileDelete);
        convertedBack.Should().HaveFlag(FeaturePermission.FileShare);
        convertedBack.Should().HaveFlag(FeaturePermission.UserView);
        convertedBack.Should().HaveFlag(FeaturePermission.UserCreate);
        convertedBack.Should().HaveFlag(FeaturePermission.UserEdit);
        convertedBack.Should().HaveFlag(FeaturePermission.UserDelete);
        convertedBack.Should().HaveFlag(FeaturePermission.SettingsView);
        convertedBack.Should().HaveFlag(FeaturePermission.SettingsEdit);
        convertedBack.Should().HaveFlag(FeaturePermission.AuditView);
        convertedBack.Should().HaveFlag(FeaturePermission.AuditExport);
    }

    /// <summary>
    /// 权限列表非空属性测试
    /// **Validates: Requirements 1.2**
    /// 
    /// 属性：对于任意角色，其权限列表应该是非空的
    /// 使用 100 次随机迭代测试
    /// </summary>
    [Fact]
    public async Task PermissionList_ShouldNotBeEmpty_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 随机选择一个角色
            var role = AllRoles[random.Next(AllRoles.Length)];

            // Act
            var permissions = await _roleService.GetRoleDefaultPermissionsAsync(role);
            var permissionList = _roleService.ConvertPermissionsToStringList(permissions);

            // Assert - 权限列表应该非空
            permissionList.Should().NotBeNull(
                $"迭代 {i + 1}: 角色 {role} 的权限列表不应为 null");
            permissionList.Should().NotBeEmpty(
                $"迭代 {i + 1}: 角色 {role} 的权限列表不应为空");
        }
    }

    #endregion

    #region 辅助属性测试 - 缓存一致性

    /// <summary>
    /// 缓存一致性属性测试
    /// **Validates: Requirements 1.2, 1.3**
    /// 
    /// 属性：对于任意角色，多次获取权限和配额应该返回相同的结果
    /// 使用 100 次随机迭代测试
    /// </summary>
    [Fact]
    public async Task CacheConsistency_ShouldReturnSameResults_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 随机选择一个角色
            var role = AllRoles[random.Next(AllRoles.Length)];

            // Act - 第一次获取
            var permissions1 = await _roleService.GetRoleDefaultPermissionsAsync(role);
            var quota1 = await _roleService.GetRoleQuotaDefaultsAsync(role);

            // Act - 第二次获取（应该从缓存获取）
            var permissions2 = await _roleService.GetRoleDefaultPermissionsAsync(role);
            var quota2 = await _roleService.GetRoleQuotaDefaultsAsync(role);

            // Assert - 两次获取应该返回相同的结果
            permissions1.Should().Be(permissions2,
                $"迭代 {i + 1}: 角色 {role} 的权限两次获取应相同");

            quota1.StorageLimit.Should().Be(quota2.StorageLimit,
                $"迭代 {i + 1}: 角色 {role} 的存储限制两次获取应相同");
            quota1.SingleFileLimit.Should().Be(quota2.SingleFileLimit,
                $"迭代 {i + 1}: 角色 {role} 的单文件限制两次获取应相同");
            quota1.UnlimitedStorage.Should().Be(quota2.UnlimitedStorage,
                $"迭代 {i + 1}: 角色 {role} 的无限存储标志两次获取应相同");
        }
    }

    #endregion

    #region 综合属性测试 - 角色系统完整性

    /// <summary>
    /// 角色系统完整性属性测试 - 所有角色都应该有唯一的配额配置
    /// **Validates: Requirements 1.2, 1.3, 4.2, 4.3, 4.4, 4.5**
    /// 
    /// 属性：不同角色应该有不同的配额配置
    /// </summary>
    [Fact]
    public async Task AllRoles_ShouldHaveDistinctQuotaConfigurations()
    {
        // Act
        var adminQuota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.Admin);
        var powerQuota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.Power);
        var userQuota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.User);
        var guestQuota = await _roleService.GetRoleQuotaDefaultsAsync(UserRole.Guest);

        // Assert - 每个角色的配额应该是唯一的
        var quotaConfigs = new[]
        {
            (adminQuota.StorageLimit, adminQuota.SingleFileLimit),
            (powerQuota.StorageLimit, powerQuota.SingleFileLimit),
            (userQuota.StorageLimit, userQuota.SingleFileLimit),
            (guestQuota.StorageLimit, guestQuota.SingleFileLimit)
        };

        quotaConfigs.Should().OnlyHaveUniqueItems(
            "每个角色应该有唯一的配额配置");
    }

    /// <summary>
    /// 角色系统完整性属性测试 - 所有角色都应该有唯一的权限配置
    /// **Validates: Requirements 1.2**
    /// 
    /// 属性：不同角色应该有不同的权限配置
    /// </summary>
    [Fact]
    public async Task AllRoles_ShouldHaveDistinctPermissionConfigurations()
    {
        // Act
        var adminPermissions = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.Admin);
        var powerPermissions = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.Power);
        var userPermissions = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.User);
        var guestPermissions = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.Guest);

        // Assert - 每个角色的权限应该是唯一的
        var permissionConfigs = new[]
        {
            adminPermissions,
            powerPermissions,
            userPermissions,
            guestPermissions
        };

        permissionConfigs.Should().OnlyHaveUniqueItems(
            "每个角色应该有唯一的权限配置");
    }

    /// <summary>
    /// 角色系统完整性属性测试 - 权限层级应该正确
    /// **Validates: Requirements 1.2**
    /// 
    /// 属性：Admin 应该拥有所有其他角色的权限
    /// </summary>
    [Fact]
    public async Task AdminRole_ShouldHaveAllOtherRolesPermissions()
    {
        // Act
        var adminPermissions = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.Admin);
        var powerPermissions = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.Power);
        var userPermissions = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.User);
        var guestPermissions = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.Guest);

        // Assert - Admin 应该包含所有其他角色的权限
        (adminPermissions & powerPermissions).Should().Be(powerPermissions,
            "Admin 应该包含 Power 角色的所有权限");
        (adminPermissions & userPermissions).Should().Be(userPermissions,
            "Admin 应该包含 User 角色的所有权限");
        (adminPermissions & guestPermissions).Should().Be(guestPermissions,
            "Admin 应该包含 Guest 角色的所有权限");
    }

    /// <summary>
    /// 角色系统完整性属性测试 - 权限层级递减
    /// **Validates: Requirements 1.2**
    /// 
    /// 属性：Power 应该包含 User 的权限，User 应该包含 Guest 的权限
    /// </summary>
    [Fact]
    public async Task PermissionHierarchy_ShouldBeCorrect()
    {
        // Act
        var powerPermissions = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.Power);
        var userPermissions = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.User);
        var guestPermissions = await _roleService.GetRoleDefaultPermissionsAsync(UserRole.Guest);

        // Assert - Power 应该包含 User 的权限
        (powerPermissions & userPermissions).Should().Be(userPermissions,
            "Power 应该包含 User 角色的所有权限");

        // Assert - User 应该包含 Guest 的权限
        (userPermissions & guestPermissions).Should().Be(guestPermissions,
            "User 应该包含 Guest 角色的所有权限");
    }

    #endregion
}
