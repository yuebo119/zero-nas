namespace Nexus.Tests.Unit.Entities;

using Microsoft.EntityFrameworkCore;
using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;

/// <summary>
/// 角色默认配额测试
/// 验证系统角色的默认存储配额和单文件限制配置的正确性
/// </summary>
public class RoleDefaultsTests
{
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

    #region 辅助方法

    /// <summary>
    /// 创建内存数据库上下文用于测试
    /// </summary>
    private static AppDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        var context = new AppDbContext(options);
        context.Database.EnsureCreated();
        return context;
    }

    #endregion

    #region Admin 角色默认配额测试

    [Fact]
    public async Task AdminRole_ShouldHaveUnlimitedStorage()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var adminRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Admin");

        // Assert
        adminRole.Should().NotBeNull("Admin 角色应该存在");
        adminRole!.DefaultStorageLimit.Should().Be(AdminStorageLimit,
            "Admin 角色应该有无限存储（-1）");
    }

    [Fact]
    public async Task AdminRole_ShouldHaveUnlimitedSingleFileLimit()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var adminRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Admin");

        // Assert
        adminRole.Should().NotBeNull();
        adminRole!.DefaultSingleFileLimit.Should().Be(AdminSingleFileLimit,
            "Admin 角色应该有无限单文件大小（-1）");
    }

    [Fact]
    public async Task AdminRole_ShouldHaveAllPermissions()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var adminRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Admin");

        // Assert
        adminRole.Should().NotBeNull();
        adminRole!.Permissions.Should().Be(FeaturePermission.AdminAll,
            "Admin 角色应该拥有所有权限");
    }

    [Fact]
    public async Task AdminRole_ShouldBeSystemRole()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var adminRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Admin");

        // Assert
        adminRole.Should().NotBeNull();
        adminRole!.IsSystem.Should().BeTrue("Admin 角色应该是系统内置角色");
    }

    [Fact]
    public async Task AdminRole_ShouldHaveCorrectDisplayName()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var adminRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Admin");

        // Assert
        adminRole.Should().NotBeNull();
        adminRole!.DisplayName.Should().Be("管理员");
    }

    #endregion

    #region Power 角色默认配额测试

    [Fact]
    public async Task PowerRole_ShouldHave500GBStorage()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var powerRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Power");

        // Assert
        powerRole.Should().NotBeNull("Power 角色应该存在");
        powerRole!.DefaultStorageLimit.Should().Be(PowerStorageLimit,
            "Power 角色应该有 500GB 存储配额");
    }

    [Fact]
    public async Task PowerRole_ShouldHave10GBSingleFileLimit()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var powerRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Power");

        // Assert
        powerRole.Should().NotBeNull();
        powerRole!.DefaultSingleFileLimit.Should().Be(PowerSingleFileLimit,
            "Power 角色应该有 10GB 单文件限制");
    }

    [Fact]
    public async Task PowerRole_ShouldHavePowerUserPermissions()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var powerRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Power");

        // Assert
        powerRole.Should().NotBeNull();
        powerRole!.Permissions.Should().Be(FeaturePermission.PowerUser,
            "Power 角色应该拥有 PowerUser 权限组合");
    }

    [Fact]
    public async Task PowerRole_ShouldBeSystemRole()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var powerRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Power");

        // Assert
        powerRole.Should().NotBeNull();
        powerRole!.IsSystem.Should().BeTrue("Power 角色应该是系统内置角色");
    }

    [Fact]
    public async Task PowerRole_ShouldHaveCorrectDisplayName()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var powerRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Power");

        // Assert
        powerRole.Should().NotBeNull();
        powerRole!.DisplayName.Should().Be("高级用户");
    }

    #endregion

    #region User 角色默认配额测试

    [Fact]
    public async Task UserRole_ShouldHave100GBStorage()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var userRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "User");

        // Assert
        userRole.Should().NotBeNull("User 角色应该存在");
        userRole!.DefaultStorageLimit.Should().Be(UserStorageLimit,
            "User 角色应该有 100GB 存储配额");
    }

    [Fact]
    public async Task UserRole_ShouldHave2GBSingleFileLimit()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var userRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "User");

        // Assert
        userRole.Should().NotBeNull();
        userRole!.DefaultSingleFileLimit.Should().Be(UserSingleFileLimit,
            "User 角色应该有 2GB 单文件限制");
    }

    [Fact]
    public async Task UserRole_ShouldHaveStandardUserPermissions()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var userRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "User");

        // Assert
        userRole.Should().NotBeNull();
        userRole!.Permissions.Should().Be(FeaturePermission.StandardUser,
            "User 角色应该拥有 StandardUser 权限组合");
    }

    [Fact]
    public async Task UserRole_ShouldBeSystemRole()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var userRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "User");

        // Assert
        userRole.Should().NotBeNull();
        userRole!.IsSystem.Should().BeTrue("User 角色应该是系统内置角色");
    }

    [Fact]
    public async Task UserRole_ShouldHaveCorrectDisplayName()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var userRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "User");

        // Assert
        userRole.Should().NotBeNull();
        userRole!.DisplayName.Should().Be("普通用户");
    }

    #endregion

    #region Guest 角色默认配额测试

    [Fact]
    public async Task GuestRole_ShouldHave1GBStorage()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var guestRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Guest");

        // Assert
        guestRole.Should().NotBeNull("Guest 角色应该存在");
        guestRole!.DefaultStorageLimit.Should().Be(GuestStorageLimit,
            "Guest 角色应该有 1GB 存储配额");
    }

    [Fact]
    public async Task GuestRole_ShouldHave100MBSingleFileLimit()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var guestRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Guest");

        // Assert
        guestRole.Should().NotBeNull();
        guestRole!.DefaultSingleFileLimit.Should().Be(GuestSingleFileLimit,
            "Guest 角色应该有 100MB 单文件限制");
    }

    [Fact]
    public async Task GuestRole_ShouldHaveGuestUserPermissions()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var guestRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Guest");

        // Assert
        guestRole.Should().NotBeNull();
        guestRole!.Permissions.Should().Be(FeaturePermission.GuestUser,
            "Guest 角色应该拥有 GuestUser 权限组合");
    }

    [Fact]
    public async Task GuestRole_ShouldBeSystemRole()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var guestRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Guest");

        // Assert
        guestRole.Should().NotBeNull();
        guestRole!.IsSystem.Should().BeTrue("Guest 角色应该是系统内置角色");
    }

    [Fact]
    public async Task GuestRole_ShouldHaveCorrectDisplayName()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var guestRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Guest");

        // Assert
        guestRole.Should().NotBeNull();
        guestRole!.DisplayName.Should().Be("访客");
    }

    #endregion

    #region 所有角色完整性测试

    [Fact]
    public async Task AllSystemRoles_ShouldExist()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var roles = await context.Roles.Where(r => r.IsSystem).ToListAsync();

        // Assert
        roles.Should().HaveCount(4, "应该有 4 个系统内置角色");
        roles.Select(r => r.Name).Should().BeEquivalentTo(
            new[] { "Admin", "Power", "User", "Guest" },
            "系统角色应该包含 Admin、Power、User、Guest");
    }

    [Fact]
    public async Task AllSystemRoles_ShouldHaveUniqueIds()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var roles = await context.Roles.Where(r => r.IsSystem).ToListAsync();
        var ids = roles.Select(r => r.Id).ToList();

        // Assert
        ids.Should().OnlyHaveUniqueItems("每个角色应该有唯一的 ID");
    }

    [Fact]
    public async Task AllSystemRoles_ShouldHaveUniqueNames()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var roles = await context.Roles.Where(r => r.IsSystem).ToListAsync();
        var names = roles.Select(r => r.Name).ToList();

        // Assert
        names.Should().OnlyHaveUniqueItems("每个角色应该有唯一的名称");
    }

    [Fact]
    public async Task AllSystemRoles_ShouldHaveDescriptions()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var roles = await context.Roles.Where(r => r.IsSystem).ToListAsync();

        // Assert
        foreach (var role in roles)
        {
            role.Description.Should().NotBeNullOrEmpty(
                $"角色 {role.Name} 应该有描述");
        }
    }

    #endregion

    #region 配额层级关系测试

    [Fact]
    public async Task StorageQuota_ShouldDecreaseWithLowerRoles()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var adminRole = await context.Roles.FirstAsync(r => r.Name == "Admin");
        var powerRole = await context.Roles.FirstAsync(r => r.Name == "Power");
        var userRole = await context.Roles.FirstAsync(r => r.Name == "User");
        var guestRole = await context.Roles.FirstAsync(r => r.Name == "Guest");

        // Assert - Admin 是无限的，所以跳过与 Admin 的比较
        powerRole.DefaultStorageLimit.Should().BeGreaterThan(userRole.DefaultStorageLimit,
            "Power 角色的存储配额应该大于 User 角色");
        userRole.DefaultStorageLimit.Should().BeGreaterThan(guestRole.DefaultStorageLimit,
            "User 角色的存储配额应该大于 Guest 角色");
    }

    [Fact]
    public async Task SingleFileLimit_ShouldDecreaseWithLowerRoles()
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var adminRole = await context.Roles.FirstAsync(r => r.Name == "Admin");
        var powerRole = await context.Roles.FirstAsync(r => r.Name == "Power");
        var userRole = await context.Roles.FirstAsync(r => r.Name == "User");
        var guestRole = await context.Roles.FirstAsync(r => r.Name == "Guest");

        // Assert - Admin 是无限的，所以跳过与 Admin 的比较
        powerRole.DefaultSingleFileLimit.Should().BeGreaterThan(userRole.DefaultSingleFileLimit,
            "Power 角色的单文件限制应该大于 User 角色");
        userRole.DefaultSingleFileLimit.Should().BeGreaterThan(guestRole.DefaultSingleFileLimit,
            "User 角色的单文件限制应该大于 Guest 角色");
    }

    #endregion

    #region 配额值精确性测试

    [Theory]
    [InlineData("Admin", -1, -1)]
    [InlineData("Power", 536870912000, 10737418240)]   // 500GB, 10GB
    [InlineData("User", 107374182400, 2147483648)]     // 100GB, 2GB
    [InlineData("Guest", 1073741824, 104857600)]       // 1GB, 100MB
    public async Task RoleQuota_ShouldHaveExactValues(
        string roleName, long expectedStorageLimit, long expectedSingleFileLimit)
    {
        // Arrange
        using var context = CreateInMemoryContext();

        // Act
        var role = await context.Roles.FirstOrDefaultAsync(r => r.Name == roleName);

        // Assert
        role.Should().NotBeNull($"角色 {roleName} 应该存在");
        role!.DefaultStorageLimit.Should().Be(expectedStorageLimit,
            $"角色 {roleName} 的存储配额应该是 {expectedStorageLimit}");
        role.DefaultSingleFileLimit.Should().Be(expectedSingleFileLimit,
            $"角色 {roleName} 的单文件限制应该是 {expectedSingleFileLimit}");
    }

    #endregion

    #region Role 实体属性测试

    [Fact]
    public void Role_NewInstance_ShouldHaveDefaultValues()
    {
        // Arrange & Act
        var role = new Role();

        // Assert
        role.Id.Should().NotBeNullOrEmpty("Id 应该自动生成");
        role.Name.Should().BeEmpty("Name 默认应该为空字符串");
        role.DisplayName.Should().BeEmpty("DisplayName 默认应该为空字符串");
        role.Description.Should().BeNull("Description 默认应该为 null");
        role.Permissions.Should().Be(FeaturePermission.None, "Permissions 默认应该为 None");
        role.DefaultStorageLimit.Should().Be(0, "DefaultStorageLimit 默认应该为 0");
        role.DefaultSingleFileLimit.Should().Be(0, "DefaultSingleFileLimit 默认应该为 0");
        role.IsSystem.Should().BeFalse("IsSystem 默认应该为 false");
        role.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
        role.UpdatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Role_Id_ShouldBeValidGuid()
    {
        // Arrange & Act
        var role = new Role();

        // Assert
        Guid.TryParse(role.Id, out _).Should().BeTrue("Id 应该是有效的 GUID 格式");
    }

    #endregion
}
