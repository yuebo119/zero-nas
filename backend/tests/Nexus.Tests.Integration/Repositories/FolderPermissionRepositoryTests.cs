using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;

namespace Nexus.Tests.Integration.Repositories;

/// <summary>
/// FolderPermissionRepository 集成测试
/// 测试文件夹权限数据的持久化和缓存行为
/// </summary>
public class FolderPermissionRepositoryTests : RepositoryTestBase
{
    private readonly FolderPermissionRepository _repository;

    public FolderPermissionRepositoryTests()
    {
        _repository = new FolderPermissionRepository(PalormPool, Cache, CreateLogger<FolderPermissionRepository>());
    }

    #region GetByIdAsync 测试

    [Fact]
    public async Task GetByIdAsync_存在的权限_应返回权限()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var targetUser = await CreateTestUserAsync(username: "target");
        var folder = await CreateTestFolderAsync(owner.Id);

        var permission = new FolderPermission
        {
            Id = Guid.NewGuid().ToString(),
            FolderId = folder.Id,
            UserId = targetUser.Id,
            Permission = ResourcePermission.ReadWrite,
            GrantedBy = owner.Id
        };
        await _repository.CreateAsync(permission);

        // Act
        var result = await _repository.GetByIdAsync(permission.Id);

        // Assert
        result.Should().NotBeNull();
        result!.FolderId.Should().Be(folder.Id);
        result.UserId.Should().Be(targetUser.Id);
        result.Permission.Should().Be(ResourcePermission.ReadWrite);
    }

    [Fact]
    public async Task GetByIdAsync_不存在的权限_应返回null()
    {
        // Act
        var result = await _repository.GetByIdAsync("non-existent-id");

        // Assert
        result.Should().BeNull();
    }

    #endregion

    #region GetByFolderIdAsync 测试

    [Fact]
    public async Task GetByFolderIdAsync_应返回文件夹的所有权限()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var user1 = await CreateTestUserAsync(username: "user1");
        var user2 = await CreateTestUserAsync(username: "user2");
        var folder = await CreateTestFolderAsync(owner.Id);

        await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder.Id,
            UserId = user1.Id,
            Permission = ResourcePermission.Read,
            GrantedBy = owner.Id
        });

        await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder.Id,
            UserId = user2.Id,
            Permission = ResourcePermission.ReadWrite,
            GrantedBy = owner.Id
        });

        // Act
        var permissions = await _repository.GetByFolderIdAsync(folder.Id);

        // Assert
        permissions.Should().HaveCount(2);
        permissions.Should().Contain(p => p.UserId == user1.Id);
        permissions.Should().Contain(p => p.UserId == user2.Id);
    }

    [Fact]
    public async Task GetByFolderIdAsync_第二次调用应从缓存获取()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var targetUser = await CreateTestUserAsync(username: "target");
        var folder = await CreateTestFolderAsync(owner.Id);

        await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder.Id,
            UserId = targetUser.Id,
            Permission = ResourcePermission.Read,
            GrantedBy = owner.Id
        });

        // Act
        var firstResult = await _repository.GetByFolderIdAsync(folder.Id);
        var secondResult = await _repository.GetByFolderIdAsync(folder.Id);

        // Assert
        secondResult.Should().BeEquivalentTo(firstResult);
    }

    #endregion

    #region GetByFolderAndUserAsync 测试

    [Fact]
    public async Task GetByFolderAndUserAsync_存在的权限_应返回权限()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var targetUser = await CreateTestUserAsync(username: "target");
        var folder = await CreateTestFolderAsync(owner.Id);

        await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder.Id,
            UserId = targetUser.Id,
            Permission = ResourcePermission.Full,
            GrantedBy = owner.Id
        });

        // Act
        var result = await _repository.GetByFolderAndUserAsync(folder.Id, targetUser.Id);

        // Assert
        result.Should().NotBeNull();
        result!.Permission.Should().Be(ResourcePermission.Full);
    }

    [Fact]
    public async Task GetByFolderAndUserAsync_不存在的权限_应返回null()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var folder = await CreateTestFolderAsync(owner.Id);

        // Act
        var result = await _repository.GetByFolderAndUserAsync(folder.Id, "non-existent-user");

        // Assert
        result.Should().BeNull();
    }

    #endregion

    #region GetByUserIdAsync 测试

    [Fact]
    public async Task GetByUserIdAsync_应返回用户的所有文件夹权限()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var targetUser = await CreateTestUserAsync(username: "target");
        var folder1 = await CreateTestFolderAsync(owner.Id, name: "folder1");
        var folder2 = await CreateTestFolderAsync(owner.Id, name: "folder2");

        await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder1.Id,
            UserId = targetUser.Id,
            Permission = ResourcePermission.Read,
            GrantedBy = owner.Id
        });

        await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder2.Id,
            UserId = targetUser.Id,
            Permission = ResourcePermission.ReadWrite,
            GrantedBy = owner.Id
        });

        // Act
        var permissions = await _repository.GetByUserIdAsync(targetUser.Id);

        // Assert
        permissions.Should().HaveCount(2);
        permissions.Should().Contain(p => p.FolderId == folder1.Id);
        permissions.Should().Contain(p => p.FolderId == folder2.Id);
    }

    #endregion

    #region CreateAsync 测试

    [Fact]
    public async Task CreateAsync_应成功创建权限并持久化()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var targetUser = await CreateTestUserAsync(username: "target");
        var folder = await CreateTestFolderAsync(owner.Id);

        var permission = new FolderPermission
        {
            FolderId = folder.Id,
            UserId = targetUser.Id,
            Permission = ResourcePermission.ReadWrite,
            GrantedBy = owner.Id
        };

        // Act
        var createdPermission = await _repository.CreateAsync(permission);

        // Assert
        createdPermission.Should().NotBeNull();
        createdPermission.Id.Should().NotBeNullOrEmpty();
        createdPermission.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));

        // 验证持久化
        var retrievedPermission = await _repository.GetByIdAsync(createdPermission.Id);
        retrievedPermission.Should().NotBeNull();
        retrievedPermission!.Permission.Should().Be(ResourcePermission.ReadWrite);
    }

    #endregion

    #region UpdateAsync 测试

    [Fact]
    public async Task UpdateAsync_应成功更新权限()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var targetUser = await CreateTestUserAsync(username: "target");
        var folder = await CreateTestFolderAsync(owner.Id);

        var permission = new FolderPermission
        {
            FolderId = folder.Id,
            UserId = targetUser.Id,
            Permission = ResourcePermission.Read,
            GrantedBy = owner.Id
        };
        await _repository.CreateAsync(permission);

        // Act
        permission.Permission = ResourcePermission.Full;
        await _repository.UpdateAsync(permission);

        // Assert
        var updatedPermission = await _repository.GetByIdAsync(permission.Id);
        updatedPermission.Should().NotBeNull();
        updatedPermission!.Permission.Should().Be(ResourcePermission.Full);
        updatedPermission.UpdatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    #endregion

    #region DeleteAsync 测试

    [Fact]
    public async Task DeleteAsync_存在的权限_应成功删除()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var targetUser = await CreateTestUserAsync(username: "target");
        var folder = await CreateTestFolderAsync(owner.Id);

        var permission = new FolderPermission
        {
            FolderId = folder.Id,
            UserId = targetUser.Id,
            Permission = ResourcePermission.Read,
            GrantedBy = owner.Id
        };
        await _repository.CreateAsync(permission);

        // Act
        var result = await _repository.DeleteAsync(permission.Id);

        // Assert
        result.Should().BeTrue();
        var deletedPermission = await _repository.GetByIdAsync(permission.Id);
        deletedPermission.Should().BeNull();
    }

    [Fact]
    public async Task DeleteAsync_不存在的权限_应返回false()
    {
        // Act
        var result = await _repository.DeleteAsync("non-existent-id");

        // Assert
        result.Should().BeFalse();
    }

    #endregion

    #region DeleteByFolderIdAsync 测试

    [Fact]
    public async Task DeleteByFolderIdAsync_应删除文件夹的所有权限()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var user1 = await CreateTestUserAsync(username: "user1");
        var user2 = await CreateTestUserAsync(username: "user2");
        var folder = await CreateTestFolderAsync(owner.Id);

        await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder.Id,
            UserId = user1.Id,
            Permission = ResourcePermission.Read,
            GrantedBy = owner.Id
        });

        await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder.Id,
            UserId = user2.Id,
            Permission = ResourcePermission.ReadWrite,
            GrantedBy = owner.Id
        });

        // Act
        var deletedCount = await _repository.DeleteByFolderIdAsync(folder.Id);

        // Assert
        deletedCount.Should().Be(2);
        var remainingPermissions = await _repository.GetByFolderIdAsync(folder.Id);
        remainingPermissions.Should().BeEmpty();
    }

    #endregion

    #region DeleteByFolderAndUserAsync 测试

    [Fact]
    public async Task DeleteByFolderAndUserAsync_存在的权限_应成功删除()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var targetUser = await CreateTestUserAsync(username: "target");
        var folder = await CreateTestFolderAsync(owner.Id);

        await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder.Id,
            UserId = targetUser.Id,
            Permission = ResourcePermission.Read,
            GrantedBy = owner.Id
        });

        // Act
        var result = await _repository.DeleteByFolderAndUserAsync(folder.Id, targetUser.Id);

        // Assert
        result.Should().BeTrue();
        var deletedPermission = await _repository.GetByFolderAndUserAsync(folder.Id, targetUser.Id);
        deletedPermission.Should().BeNull();
    }

    #endregion

    #region DeleteByUserIdAsync 测试

    [Fact]
    public async Task DeleteByUserIdAsync_应删除用户的所有文件夹权限()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var targetUser = await CreateTestUserAsync(username: "target");
        var folder1 = await CreateTestFolderAsync(owner.Id, name: "folder1");
        var folder2 = await CreateTestFolderAsync(owner.Id, name: "folder2");

        await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder1.Id,
            UserId = targetUser.Id,
            Permission = ResourcePermission.Read,
            GrantedBy = owner.Id
        });

        await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder2.Id,
            UserId = targetUser.Id,
            Permission = ResourcePermission.ReadWrite,
            GrantedBy = owner.Id
        });

        // Act
        var deletedCount = await _repository.DeleteByUserIdAsync(targetUser.Id);

        // Assert
        deletedCount.Should().Be(2);
        var remainingPermissions = await _repository.GetByUserIdAsync(targetUser.Id);
        remainingPermissions.Should().BeEmpty();
    }

    #endregion

    #region ExistsAsync 测试

    [Fact]
    public async Task ExistsAsync_存在的权限_应返回true()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var targetUser = await CreateTestUserAsync(username: "target");
        var folder = await CreateTestFolderAsync(owner.Id);

        await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder.Id,
            UserId = targetUser.Id,
            Permission = ResourcePermission.Read,
            GrantedBy = owner.Id
        });

        // Act
        var exists = await _repository.ExistsAsync(folder.Id, targetUser.Id);

        // Assert
        exists.Should().BeTrue();
    }

    [Fact]
    public async Task ExistsAsync_不存在的权限_应返回false()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var folder = await CreateTestFolderAsync(owner.Id);

        // Act
        var exists = await _repository.ExistsAsync(folder.Id, "non-existent-user");

        // Assert
        exists.Should().BeFalse();
    }

    #endregion

    #region 批量操作测试

    [Fact]
    public async Task CreateBatchAsync_应成功批量创建权限()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var user1 = await CreateTestUserAsync(username: "user1");
        var user2 = await CreateTestUserAsync(username: "user2");
        var user3 = await CreateTestUserAsync(username: "user3");
        var folder = await CreateTestFolderAsync(owner.Id);

        var permissions = new List<FolderPermission>
        {
            new FolderPermission
            {
                FolderId = folder.Id,
                UserId = user1.Id,
                Permission = ResourcePermission.Read,
                GrantedBy = owner.Id
            },
            new FolderPermission
            {
                FolderId = folder.Id,
                UserId = user2.Id,
                Permission = ResourcePermission.ReadWrite,
                GrantedBy = owner.Id
            },
            new FolderPermission
            {
                FolderId = folder.Id,
                UserId = user3.Id,
                Permission = ResourcePermission.Full,
                GrantedBy = owner.Id
            }
        };

        // Act
        await _repository.CreateBatchAsync(permissions);

        // Assert
        var createdPermissions = await _repository.GetByFolderIdAsync(folder.Id);
        createdPermissions.Should().HaveCount(3);
    }

    [Fact]
    public async Task UpdateBatchAsync_应成功批量更新权限()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var user1 = await CreateTestUserAsync(username: "user1");
        var user2 = await CreateTestUserAsync(username: "user2");
        var folder = await CreateTestFolderAsync(owner.Id);

        var permission1 = new FolderPermission
        {
            FolderId = folder.Id,
            UserId = user1.Id,
            Permission = ResourcePermission.Read,
            GrantedBy = owner.Id
        };
        var permission2 = new FolderPermission
        {
            FolderId = folder.Id,
            UserId = user2.Id,
            Permission = ResourcePermission.Read,
            GrantedBy = owner.Id
        };

        await _repository.CreateAsync(permission1);
        await _repository.CreateAsync(permission2);

        // Act
        permission1.Permission = ResourcePermission.Full;
        permission2.Permission = ResourcePermission.Full;
        await _repository.UpdateBatchAsync(new[] { permission1, permission2 });

        // Assert
        var updatedPermission1 = await _repository.GetByFolderAndUserAsync(folder.Id, user1.Id);
        var updatedPermission2 = await _repository.GetByFolderAndUserAsync(folder.Id, user2.Id);

        updatedPermission1!.Permission.Should().Be(ResourcePermission.Full);
        updatedPermission2!.Permission.Should().Be(ResourcePermission.Full);
    }

    [Fact]
    public async Task DeleteBatchAsync_应成功批量删除权限()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var user1 = await CreateTestUserAsync(username: "user1");
        var user2 = await CreateTestUserAsync(username: "user2");
        var folder = await CreateTestFolderAsync(owner.Id);

        var permission1 = await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder.Id,
            UserId = user1.Id,
            Permission = ResourcePermission.Read,
            GrantedBy = owner.Id
        });

        var permission2 = await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder.Id,
            UserId = user2.Id,
            Permission = ResourcePermission.ReadWrite,
            GrantedBy = owner.Id
        });

        // Act
        var deletedCount = await _repository.DeleteBatchAsync(new[] { permission1.Id, permission2.Id });

        // Assert
        deletedCount.Should().Be(2);
        var remainingPermissions = await _repository.GetByFolderIdAsync(folder.Id);
        remainingPermissions.Should().BeEmpty();
    }

    #endregion

    #region GetFolderPermissionStatsAsync 测试

    [Fact]
    public async Task GetFolderPermissionStatsAsync_应返回正确的统计信息()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var user1 = await CreateTestUserAsync(username: "user1");
        var user2 = await CreateTestUserAsync(username: "user2");
        var user3 = await CreateTestUserAsync(username: "user3");
        var user4 = await CreateTestUserAsync(username: "user4");
        var folder = await CreateTestFolderAsync(owner.Id);

        // 创建不同权限级别的权限
        await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder.Id,
            UserId = user1.Id,
            Permission = ResourcePermission.ReadOnly,
            GrantedBy = owner.Id
        });

        await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder.Id,
            UserId = user2.Id,
            Permission = ResourcePermission.ReadWrite,
            GrantedBy = owner.Id
        });

        await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder.Id,
            UserId = user3.Id,
            Permission = ResourcePermission.Full,
            GrantedBy = owner.Id
        });

        await _repository.CreateAsync(new FolderPermission
        {
            FolderId = folder.Id,
            UserId = user4.Id,
            Permission = ResourcePermission.Owner,
            GrantedBy = owner.Id
        });

        // Act
        var stats = await _repository.GetFolderPermissionStatsAsync(folder.Id);

        // Assert
        stats.FolderId.Should().Be(folder.Id);
        stats.TotalPermissions.Should().Be(4);
        stats.ReadOnlyCount.Should().Be(1);
        stats.ReadWriteCount.Should().Be(1);
        stats.FullAccessCount.Should().Be(1);
        stats.AdminCount.Should().Be(1); // Owner 包含 Admin 权限
    }

    #endregion

    #region 配置持久化正确性测试 (Property 20)

    [Fact]
    public async Task 文件夹权限配置_创建后重新查询应保持一致()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var targetUser = await CreateTestUserAsync(username: "target");
        var folder = await CreateTestFolderAsync(owner.Id);

        var originalPermission = new FolderPermission
        {
            FolderId = folder.Id,
            UserId = targetUser.Id,
            Permission = ResourcePermission.ReadWrite | ResourcePermission.Share,
            GrantedBy = owner.Id
        };

        // Act
        await _repository.CreateAsync(originalPermission);

        // 清除缓存，强制从数据库读取
        Cache.Remove($"repo:folderperm:folder:{folder.Id}");
        Cache.Remove($"repo:folderperm:user:{targetUser.Id}");
        Cache.Remove($"repo:folderperm:folderuser:{folder.Id}:{targetUser.Id}");

        var retrievedPermission = await _repository.GetByFolderAndUserAsync(folder.Id, targetUser.Id);

        // Assert
        retrievedPermission.Should().NotBeNull();
        retrievedPermission!.FolderId.Should().Be(originalPermission.FolderId);
        retrievedPermission.UserId.Should().Be(originalPermission.UserId);
        retrievedPermission.Permission.Should().Be(originalPermission.Permission);
        retrievedPermission.GrantedBy.Should().Be(originalPermission.GrantedBy);
    }

    [Fact]
    public async Task 文件夹权限配置_更新后重新查询应反映变更()
    {
        // Arrange
        var owner = await CreateTestUserAsync(username: "owner");
        var targetUser = await CreateTestUserAsync(username: "target");
        var folder = await CreateTestFolderAsync(owner.Id);

        var permission = new FolderPermission
        {
            FolderId = folder.Id,
            UserId = targetUser.Id,
            Permission = ResourcePermission.Read,
            GrantedBy = owner.Id
        };
        await _repository.CreateAsync(permission);

        // Act
        permission.Permission = ResourcePermission.Full | ResourcePermission.Admin;
        await _repository.UpdateAsync(permission);

        // 清除缓存，强制从数据库读取
        Cache.Remove($"repo:folderperm:folder:{folder.Id}");
        Cache.Remove($"repo:folderperm:user:{targetUser.Id}");
        Cache.Remove($"repo:folderperm:folderuser:{folder.Id}:{targetUser.Id}");

        var retrievedPermission = await _repository.GetByFolderAndUserAsync(folder.Id, targetUser.Id);

        // Assert
        retrievedPermission.Should().NotBeNull();
        retrievedPermission!.Permission.Should().Be(ResourcePermission.Full | ResourcePermission.Admin);
    }

    #endregion
}
