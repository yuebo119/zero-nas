using FluentAssertions;
using Microsoft.Extensions.Logging;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;

namespace Nexus.Tests.Unit.Services;

public class FileServiceDeleteSafetyTests
{
    [Fact]
    public async Task DeleteManyAsync_父子项同时提交只处理父目录()
    {
        var files = Substitute.For<IFileRepository>();
        var storage = Substitute.For<IStorageProvider>();
        var currentUser = Substitute.For<ICurrentUserService>();
        currentUser.UserId.Returns("user-1");
        currentUser.IsAuthenticated.Returns(true);
        var parent = new FileItem
        {
            Id = "parent", OwnerId = "user-1", Name = "docs", Path = "docs",
            PhysicalPath = "/storage/docs", IsDirectory = true, IsDeleted = false
        };
        var child = new FileItem
        {
            Id = "child", ParentId = parent.Id, OwnerId = "user-1", Name = "a.txt", Path = "docs/a.txt",
            PhysicalPath = "/storage/docs/a.txt", IsDeleted = false
        };
        files.GetByIdsAsync(Arg.Any<IEnumerable<string>>()).Returns([parent, child]);
        files.GetAllChildrenAsync(parent.Id).Returns([child]);
        var users = Substitute.For<IUserRepository>();
        users.GetByIdAsync("user-1").Returns(new User { Id = "user-1", Username = "alice", IsActive = true });
        var service = new FileService(files, users, storage, currentUser,
            Substitute.For<ISettingsService>(), Substitute.For<ILogger<FileService>>());

        await service.DeleteManyAsync([child.Id, parent.Id], permanent: false);

        await storage.Received(1).MoveToRecycleBinAsync(parent.PhysicalPath);
        await storage.DidNotReceive().MoveToRecycleBinAsync(child.PhysicalPath);
    }

    [Fact]
    public async Task DeleteManyAsync_跨级祖先未被预加载时也应过滤孙项()
    {
        var files = Substitute.For<IFileRepository>();
        var storage = Substitute.For<IStorageProvider>();
        var currentUser = Substitute.For<ICurrentUserService>();
        currentUser.UserId.Returns("user-1");
        currentUser.IsAuthenticated.Returns(true);
        var ancestor = new FileItem
        {
            Id = "ancestor", OwnerId = "user-1", Name = "docs", Path = "docs",
            PhysicalPath = "/storage/docs", IsDirectory = true
        };
        var middle = new FileItem
        {
            Id = "middle", ParentId = ancestor.Id, OwnerId = "user-1", Name = "sub", Path = "docs/sub",
            PhysicalPath = "/storage/docs/sub", IsDirectory = true
        };
        var grandchild = new FileItem
        {
            Id = "grandchild", ParentId = middle.Id, OwnerId = "user-1", Name = "a.txt", Path = "docs/sub/a.txt",
            PhysicalPath = "/storage/docs/sub/a.txt"
        };
        files.GetByIdsAsync(Arg.Any<IEnumerable<string>>()).Returns([ancestor, grandchild]);
        files.GetByIdAsync(middle.Id).Returns(middle);
        files.GetAllChildrenAsync(ancestor.Id).Returns([middle, grandchild]);
        var users = Substitute.For<IUserRepository>();
        users.GetByIdAsync("user-1").Returns(new User { Id = "user-1", Username = "alice", IsActive = true });
        var service = new FileService(files, users, storage, currentUser,
            Substitute.For<ISettingsService>(), Substitute.For<ILogger<FileService>>());

        await service.DeleteManyAsync([grandchild.Id, ancestor.Id], permanent: false);

        await storage.Received(1).MoveToRecycleBinAsync(ancestor.PhysicalPath);
        await storage.DidNotReceive().MoveToRecycleBinAsync(grandchild.PhysicalPath);
    }

    [Fact]
    public async Task DeleteManyAsync_回收站子项不得绕过父目录单独永久删除()
    {
        var files = Substitute.For<IFileRepository>();
        var storage = Substitute.For<IStorageProvider>();
        var currentUser = Substitute.For<ICurrentUserService>();
        currentUser.UserId.Returns("user-1");
        currentUser.IsAuthenticated.Returns(true);
        var parent = new FileItem
        {
            Id = "parent", OwnerId = "user-1", Name = "docs", Path = "docs",
            PhysicalPath = "/storage/docs", IsDirectory = true, IsDeleted = true
        };
        var child = new FileItem
        {
            Id = "child", ParentId = parent.Id, OwnerId = "user-1", Name = "a.txt", Path = "docs/a.txt",
            PhysicalPath = "/storage/docs/a.txt", IsDeleted = true
        };
        files.GetByIdsAsync(Arg.Any<IEnumerable<string>>()).Returns([child]);
        files.GetByIdAsync(parent.Id).Returns(parent);
        var users = Substitute.For<IUserRepository>();
        users.GetByIdAsync("user-1").Returns(new User { Id = "user-1", Username = "alice", IsActive = true });
        var service = new FileService(files, users, storage, currentUser,
            Substitute.For<ISettingsService>(), Substitute.For<ILogger<FileService>>());

        var act = () => service.DeleteManyAsync([child.Id], permanent: true);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*父目录*");
        await storage.DidNotReceive().DeleteFromRecycleBinAsync(Arg.Any<string>());
        await files.DidNotReceive().DeleteManyAsync(Arg.Any<IEnumerable<string>>());
    }

    [Fact]
    public async Task DeleteManyAsync_重复ID只能软删除一次()
    {
        var files = Substitute.For<IFileRepository>();
        var storage = Substitute.For<IStorageProvider>();
        var currentUser = Substitute.For<ICurrentUserService>();
        currentUser.UserId.Returns("user-1");
        currentUser.IsAuthenticated.Returns(true);
        var file = new FileItem
        {
            Id = "file-1",
            OwnerId = "user-1",
            Name = "a.txt",
            Path = "a.txt",
            PhysicalPath = "/storage/a.txt",
            IsDeleted = false
        };
        files.GetByIdsAsync(Arg.Any<IEnumerable<string>>()).Returns([file]);
        var users = Substitute.For<IUserRepository>();
        users.GetByIdAsync("user-1").Returns(new User { Id = "user-1", Username = "alice", IsActive = true });
        var service = new FileService(
            files,
            users,
            storage,
            currentUser,
            Substitute.For<ISettingsService>(),
            Substitute.For<ILogger<FileService>>());

        await service.DeleteManyAsync(["file-1", "file-1"], permanent: false);

        await storage.Received(1).MoveToRecycleBinAsync(file.PhysicalPath);
        await files.DidNotReceive().DeleteCascadeByFileIdsAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>());
        file.IsDeleted.Should().BeTrue();
    }
}
