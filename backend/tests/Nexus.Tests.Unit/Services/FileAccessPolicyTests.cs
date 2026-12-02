using FluentAssertions;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;

namespace Nexus.Tests.Unit.Services;

public class FileAccessPolicyTests
{
    private readonly IFileRepository _files = Substitute.For<IFileRepository>();
    private readonly IPermissionService _permissions = Substitute.For<IPermissionService>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IFolderPermissionRepository _folderPermissions = Substitute.For<IFolderPermissionRepository>();
    private readonly FileAccessPolicy _policy;

    public FileAccessPolicyTests()
    {
        _policy = new FileAccessPolicy(_files, _permissions, _users, _folderPermissions);
    }

    [Fact]
    public async Task Owner_无需ACL即可读写删()
    {
        var file = new FileItem { Id = "f1", OwnerId = "u1" };

        await _policy.RequireAsync("u1", file, ResourcePermission.Read | ResourcePermission.Write | ResourcePermission.Delete);
    }

    [Fact]
    public async Task ReadOnly_可读但不可写()
    {
        var file = new FileItem { Id = "f1", OwnerId = "other" };
        _users.GetByIdAsync("u2").Returns(new User { Id = "u2", Role = UserRole.User });
        _permissions.GetEffectiveFolderPermissionAsync("u2", "f1").Returns(ResourcePermission.Read);

        await _policy.RequireAsync("u2", file, ResourcePermission.Read);
        var act = () => _policy.RequireAsync("u2", file, ResourcePermission.Write);
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task None_应阻断访问()
    {
        var file = new FileItem { Id = "f1", OwnerId = "other" };
        _users.GetByIdAsync("u2").Returns(new User { Id = "u2", Role = UserRole.User });
        _permissions.GetEffectiveFolderPermissionAsync("u2", "f1").Returns(ResourcePermission.None);

        var act = () => _policy.RequireAsync("u2", file, ResourcePermission.Read);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task 系统管理员_绕过资源ACL()
    {
        var file = new FileItem { Id = "f1", OwnerId = "other" };
        _users.GetByIdAsync("admin").Returns(new User { Id = "admin", Role = UserRole.Admin });

        await _policy.RequireAsync("admin", file, ResourcePermission.Delete);
    }

    [Fact]
    public async Task 目录子树存在显式拒绝时应整体失败()
    {
        var root = new FileItem { Id = "root", OwnerId = "u1", IsDirectory = true };
        _files.GetAllChildrenAsync("root").Returns([
            new FileItem { Id = "child", OwnerId = "u1", IsDirectory = false },
            new FileItem { Id = "denied", OwnerId = "u1", IsDirectory = false }
        ]);
        _users.GetByIdAsync("u2").Returns(new User { Id = "u2", Role = UserRole.User });
        _permissions.GetEffectiveFolderPermissionAsync("u2", "root").Returns(ResourcePermission.Read);
        _permissions.GetEffectiveFolderPermissionAsync("u2", "child").Returns(ResourcePermission.Read);
        _permissions.GetEffectiveFolderPermissionAsync("u2", "denied").Returns(ResourcePermission.None);

        var act = () => _policy.RequireSubtreeAsync("u2", root, ResourcePermission.Read);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }
}
