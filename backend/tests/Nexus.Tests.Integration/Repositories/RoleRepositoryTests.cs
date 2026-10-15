using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;

namespace Nexus.Tests.Integration.Repositories;

/// <summary>
/// RoleRepository 集成测试
/// 测试角色数据的持久化和缓存行为
/// </summary>
public class RoleRepositoryTests : RepositoryTestBase
{
    private readonly RoleRepository _repository;

    public RoleRepositoryTests()
    {
        _repository = new RoleRepository(PalormPool, Cache, CreateLogger<RoleRepository>());
    }

    #region GetAllAsync 测试

    [Fact]
    public async Task GetAllAsync_应返回所有角色_包括种子数据()
    {
        // Act
        var roles = await _repository.GetAllAsync();

        // Assert
        roles.Should().NotBeEmpty();
        roles.Should().Contain(r => r.Name == "Admin");
        roles.Should().Contain(r => r.Name == "Power");
        roles.Should().Contain(r => r.Name == "User");
        roles.Should().Contain(r => r.Name == "Guest");
    }

    [Fact]
    public async Task GetAllAsync_第二次调用应从缓存获取()
    {
        // Arrange - 第一次调用
        var firstResult = await _repository.GetAllAsync();

        // Act - 第二次调用
        var secondResult = await _repository.GetAllAsync();

        // Assert
        secondResult.Should().BeEquivalentTo(firstResult);
    }

    #endregion

    #region GetByIdAsync 测试

    [Fact]
    public async Task GetByIdAsync_存在的角色_应返回角色()
    {
        // Act
        var role = await _repository.GetByIdAsync("role-admin");

        // Assert
        role.Should().NotBeNull();
        role!.Name.Should().Be("Admin");
        role.DisplayName.Should().Be("管理员");
        role.IsSystem.Should().BeTrue();
    }

    [Fact]
    public async Task GetByIdAsync_不存在的角色_应返回null()
    {
        // Act
        var role = await _repository.GetByIdAsync("non-existent-id");

        // Assert
        role.Should().BeNull();
    }

    #endregion

    #region GetByNameAsync 测试

    [Fact]
    public async Task GetByNameAsync_存在的角色名_应返回角色()
    {
        // Act
        var role = await _repository.GetByNameAsync("Admin");

        // Assert
        role.Should().NotBeNull();
        role!.Id.Should().Be("role-admin");
    }

    [Fact]
    public async Task GetByNameAsync_不区分大小写_应返回角色()
    {
        // Act
        var role = await _repository.GetByNameAsync("admin");

        // Assert
        role.Should().NotBeNull();
        role!.Name.Should().Be("Admin");
    }

    [Fact]
    public async Task GetByNameAsync_不存在的角色名_应返回null()
    {
        // Act
        var role = await _repository.GetByNameAsync("NonExistent");

        // Assert
        role.Should().BeNull();
    }

    #endregion

    #region GetByEnumAsync 测试

    [Theory]
    [InlineData(UserRole.Admin, "role-admin", "Admin")]
    [InlineData(UserRole.Power, "role-power", "Power")]
    [InlineData(UserRole.User, "role-user", "User")]
    [InlineData(UserRole.Guest, "role-guest", "Guest")]
    public async Task GetByEnumAsync_应返回对应角色(UserRole roleEnum, string expectedId, string expectedName)
    {
        // Act
        var role = await _repository.GetByEnumAsync(roleEnum);

        // Assert
        role.Should().NotBeNull();
        role!.Id.Should().Be(expectedId);
        role.Name.Should().Be(expectedName);
    }

    #endregion

    #region CreateAsync 测试

    [Fact]
    public async Task CreateAsync_应成功创建角色并持久化()
    {
        // Arrange
        var newRole = new Role
        {
            Id = Guid.NewGuid().ToString(),
            Name = "CustomRole",
            DisplayName = "自定义角色",
            Description = "测试用自定义角色",
            Permissions = FeaturePermission.FileRead | FeaturePermission.FileWrite,
            DefaultStorageLimit = 50 * GB,
            DefaultSingleFileLimit = 1 * GB,
            IsSystem = false
        };

        // Act
        var createdRole = await _repository.CreateAsync(newRole);

        // Assert
        createdRole.Should().NotBeNull();
        createdRole.Id.Should().Be(newRole.Id);
        createdRole.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));

        // 验证持久化
        var retrievedRole = await _repository.GetByIdAsync(newRole.Id);
        retrievedRole.Should().NotBeNull();
        retrievedRole!.Name.Should().Be("CustomRole");
    }

    #endregion

    #region UpdateAsync 测试

    [Fact]
    public async Task UpdateAsync_应成功更新角色()
    {
        // Arrange
        var newRole = new Role
        {
            Id = Guid.NewGuid().ToString(),
            Name = "UpdateTestRole",
            DisplayName = "更新测试角色",
            Permissions = FeaturePermission.FileRead,
            DefaultStorageLimit = 10 * GB,
            DefaultSingleFileLimit = 500 * MB,
            IsSystem = false
        };
        await _repository.CreateAsync(newRole);

        // Act
        newRole.DisplayName = "已更新的角色";
        newRole.DefaultStorageLimit = 20 * GB;
        await _repository.UpdateAsync(newRole);

        // Assert
        var updatedRole = await _repository.GetByIdAsync(newRole.Id);
        updatedRole.Should().NotBeNull();
        updatedRole!.DisplayName.Should().Be("已更新的角色");
        updatedRole.DefaultStorageLimit.Should().Be(20 * GB);
        updatedRole.UpdatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    #endregion

    #region DeleteAsync 测试

    [Fact]
    public async Task DeleteAsync_非系统角色_应成功删除()
    {
        // Arrange
        var newRole = new Role
        {
            Id = Guid.NewGuid().ToString(),
            Name = "DeleteTestRole",
            DisplayName = "删除测试角色",
            Permissions = FeaturePermission.FileRead,
            DefaultStorageLimit = 10 * GB,
            DefaultSingleFileLimit = 500 * MB,
            IsSystem = false
        };
        await _repository.CreateAsync(newRole);

        // Act
        var result = await _repository.DeleteAsync(newRole.Id);

        // Assert
        result.Should().BeTrue();
        var deletedRole = await _repository.GetByIdAsync(newRole.Id);
        deletedRole.Should().BeNull();
    }

    [Fact]
    public async Task DeleteAsync_系统角色_应返回false()
    {
        // Act
        var result = await _repository.DeleteAsync("role-admin");

        // Assert
        result.Should().BeFalse();
        var adminRole = await _repository.GetByIdAsync("role-admin");
        adminRole.Should().NotBeNull();
    }

    [Fact]
    public async Task DeleteAsync_不存在的角色_应返回false()
    {
        // Act
        var result = await _repository.DeleteAsync("non-existent-id");

        // Assert
        result.Should().BeFalse();
    }

    #endregion

    #region ExistsAsync 测试

    [Fact]
    public async Task ExistsAsync_存在的角色_应返回true()
    {
        // Act
        var exists = await _repository.ExistsAsync("role-admin");

        // Assert
        exists.Should().BeTrue();
    }

    [Fact]
    public async Task ExistsAsync_不存在的角色_应返回false()
    {
        // Act
        var exists = await _repository.ExistsAsync("non-existent-id");

        // Assert
        exists.Should().BeFalse();
    }

    #endregion

    #region NameExistsAsync 测试

    [Fact]
    public async Task NameExistsAsync_存在的名称_应返回true()
    {
        // Act
        var exists = await _repository.NameExistsAsync("Admin");

        // Assert
        exists.Should().BeTrue();
    }

    [Fact]
    public async Task NameExistsAsync_排除指定ID_应返回false()
    {
        // Act
        var exists = await _repository.NameExistsAsync("Admin", "role-admin");

        // Assert
        exists.Should().BeFalse();
    }

    #endregion

    #region GetSystemRolesAsync 测试

    [Fact]
    public async Task GetSystemRolesAsync_应返回所有系统角色()
    {
        // Act
        var systemRoles = await _repository.GetSystemRolesAsync();

        // Assert
        systemRoles.Should().HaveCount(4);
        systemRoles.Should().OnlyContain(r => r.IsSystem);
    }

    #endregion

    #region 角色默认配额正确性测试 (Property 12)

    [Fact]
    public async Task 角色默认配额_Admin应为无限存储()
    {
        // Act
        var role = await _repository.GetByEnumAsync(UserRole.Admin);

        // Assert
        role.Should().NotBeNull();
        role!.DefaultStorageLimit.Should().Be(-1);
        role.DefaultSingleFileLimit.Should().Be(-1);
    }

    [Fact]
    public async Task 角色默认配额_Power应为500GB存储10GB单文件()
    {
        // Act
        var role = await _repository.GetByEnumAsync(UserRole.Power);

        // Assert
        role.Should().NotBeNull();
        role!.DefaultStorageLimit.Should().Be(500 * GB);
        role.DefaultSingleFileLimit.Should().Be(10 * GB);
    }

    [Fact]
    public async Task 角色默认配额_User应为100GB存储2GB单文件()
    {
        // Act
        var role = await _repository.GetByEnumAsync(UserRole.User);

        // Assert
        role.Should().NotBeNull();
        role!.DefaultStorageLimit.Should().Be(100 * GB);
        role.DefaultSingleFileLimit.Should().Be(2 * GB);
    }

    [Fact]
    public async Task 角色默认配额_Guest应为1GB存储100MB单文件()
    {
        // Act
        var role = await _repository.GetByEnumAsync(UserRole.Guest);

        // Assert
        role.Should().NotBeNull();
        role!.DefaultStorageLimit.Should().Be(1 * GB);
        role.DefaultSingleFileLimit.Should().Be(100 * MB);
    }

    #endregion
}
