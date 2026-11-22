using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Data;
using Nexus.Infrastructure.Storage;
using Nexus.Tests.Integration.Repositories;
using PalORM;
using PalORM.Sqlite;
using PalSqliteProvider = PalORM.Sqlite.SqliteProvider;
using Xunit;

namespace Nexus.Tests.Integration.Database;

/// <summary>
/// UserDataCleaner 集成测试
/// 锁定「删用户 = 该用户全部数据一次性清干净」：SQLite 除 UserPreferences 外无外键
/// 声明，级联全靠 UserDataCleaner；退化表现为分享链接在用户删后仍可下载（数据泄漏）、
/// FileItems/UserQuotas/RefreshTokens 等十几类子表孤儿。
/// </summary>
public class UserDataCleanerTests : RepositoryTestBase
{
    private readonly Mock<IStorageProvider> _storageMock;

    public UserDataCleanerTests()
    {
        _storageMock = new Mock<IStorageProvider>();
        _storageMock.Setup(s => s.DeleteAsync(It.IsAny<string>())).Returns(Task.CompletedTask);
    }

    private UserDataCleaner CreateCleaner() =>
        new(PalormPool, _storageMock.Object, NullLogger<UserDataCleaner>.Instance);

    [Fact]
    public async Task DeleteAllUserData_ShouldRemoveEveryChildRow_AndPhysicalFiles()
    {
        var user = await CreateTestUserAsync();
        var userId = user.Id;

        // 铺一个用户的完整数据面：文件、分享、相册、人物、配额、偏好、历史、令牌、凭据、通知、目录、下载
        await using (var db = await PalormPool.RentAsync())
        {
            var file = new FileItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = "photo.jpg",
                Path = "/photo.jpg",
                PhysicalPath = "/storage/photo.jpg",
                Size = 1024,
                OwnerId = userId,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };
            await db.InsertAsync(file);

            await db.InsertAsync(new ShareLink
            {
                Id = Guid.NewGuid().ToString(),
                FileId = file.Id,
                Token = "tok-userdel",
                CreatedBy = userId,
                CreatedAt = DateTime.UtcNow,
            });

            var album = new Album
            {
                Id = Guid.NewGuid().ToString(),
                Name = "旅行",
                OwnerId = userId,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };
            await db.InsertAsync(album);
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "INSERT INTO AlbumPhotos (AlbumId, PhotoId, SortOrder, AddedAt) VALUES ({0}, {1}, 0, {2})",
                album.Id, file.Id, DateTime.UtcNow.ToString("O")));

            await db.InsertAsync(new Person
            {
                Id = Guid.NewGuid().ToString(),
                Name = "小明",
                OwnerId = userId,
                CreatedAt = DateTime.UtcNow,
            });

            await db.InsertAsync(new UserQuota
            {
                Id = Guid.NewGuid().ToString(),
                UserId = userId,
                StorageLimit = 1024,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            });

            await db.InsertAsync(new RefreshToken
            {
                Id = Guid.NewGuid().ToString(),
                UserId = userId,
                TokenHash = "hash",
                ExpiresAt = DateTime.UtcNow.AddDays(1),
                CreatedAt = DateTime.UtcNow,
            });

            await db.InsertAsync(new WebAuthnCredential
            {
                Id = Guid.NewGuid().ToString(),
                UserId = userId,
                CredentialId = "cred-id-b64",
                PublicKey = "pk-b64",
                CreatedAt = DateTime.UtcNow,
            });

            await db.InsertAsync(new Notification
            {
                Id = Guid.NewGuid().ToString(),
                UserId = userId,
                Title = "测试",
                Message = "消息",
                CreatedAt = DateTime.UtcNow,
            });

            await db.InsertAsync(new MediaDirectory
            {
                Id = Guid.NewGuid().ToString(),
                Path = "/media",
                Type = MediaDirectoryType.All,
                OwnerId = userId,
                CreatedAt = DateTime.UtcNow,
            });

            await db.InsertAsync(new SearchHistory
            {
                Id = Guid.NewGuid().ToString(),
                UserId = userId,
                Query = "测试",
                SearchedAt = DateTime.UtcNow,
            });

            await db.InsertAsync(new StorageUsageHistory
            {
                Id = Guid.NewGuid().ToString(),
                UserId = userId,
                StorageUsed = 100,
                RecordedAt = DateTime.UtcNow,
            });

            // 2FA 凭据（含 TOTP 密钥与未用备份码）与活跃会话：
            // 都是用户私有敏感数据，删用户必须一并清除
            await db.InsertAsync(new TwoFactorCredential
            {
                Id = Guid.NewGuid().ToString(),
                UserId = userId,
                IsEnabled = true,
                Method = TwoFactorMethod.Authenticator,
                Secret = "JBSWY3DPEHPK3PXP",
                BackupCodes = "[\"11111111\"]",
                CreatedAt = DateTime.UtcNow,
            });

            await db.InsertAsync(new ActiveSession
            {
                Id = Guid.NewGuid().ToString(),
                UserId = userId,
                Username = "cleaner-test",
                IpAddress = "127.0.0.1",
                UserAgent = "test",
                LoginTime = DateTime.UtcNow,
                LastActivityTime = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(7),
            });
        }

        // 另一个用户的数据必须不受影响
        var otherUser = await CreateTestUserAsync();
        await using (var db = await PalormPool.RentAsync())
        {
            await db.InsertAsync(new FileItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = "keep.txt",
                Path = "/keep.txt",
                PhysicalPath = "/storage/keep.txt",
                Size = 10,
                OwnerId = otherUser.Id,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            });
        }

        // Act
        var deletedFiles = await CreateCleaner().DeleteAllUserDataAsync(userId);

        // Assert：全部子表清零（按用户维度）
        await using (var db = await PalormPool.RentAsync())
        {
            Assert.Equal(0, await CountWhere(db, "FileItems", "OwnerId", userId));
            Assert.Equal(0, await CountWhere(db, "ShareLinks", "CreatedBy", userId));
            Assert.Equal(0, await CountWhere(db, "Albums", "OwnerId", userId));
            Assert.Equal(0, await CountWhere(db, "Persons", "OwnerId", userId));
            Assert.Equal(0, await CountWhere(db, "UserQuotas", "UserId", userId));
            Assert.Equal(0, await CountWhere(db, "RefreshTokens", "UserId", userId));
            Assert.Equal(0, await CountWhere(db, "WebAuthnCredentials", "UserId", userId));
            Assert.Equal(0, await CountWhere(db, "Notifications", "UserId", userId));
            Assert.Equal(0, await CountWhere(db, "MediaDirectories", "OwnerId", userId));
            Assert.Equal(0, await CountWhere(db, "SearchHistories", "UserId", userId));
            Assert.Equal(0, await CountWhere(db, "StorageUsageHistories", "UserId", userId));
            Assert.Equal(0, await CountWhere(db, "TwoFactorCredentials", "UserId", userId));
            Assert.Equal(0, await CountWhere(db, "ActiveSessions", "UserId", userId));
            Assert.Equal(0, await Count(db, "AlbumPhotos"));

            // 别人的数据原样还在
            Assert.Equal(1, await CountWhere(db, "FileItems", "OwnerId", otherUser.Id));
        }

        // 物理文件被删（best-effort，路径来自删除前收集）
        Assert.Equal(1, deletedFiles);
        _storageMock.Verify(s => s.DeleteAsync("/storage/photo.jpg"), Times.Once());
        _storageMock.Verify(s => s.DeleteAsync("/storage/keep.txt"), Times.Never());
    }

    private static async Task<long> Count(DataSession<PalSqliteProvider> db, string table)
    {
        return await db.ScalarAsync<long>(
            FormattableStringFactory.Create($"SELECT COUNT(*) FROM {table}", []), false);
    }

    private static async Task<long> CountWhere(
        DataSession<PalSqliteProvider> db, string table, string column, string value)
    {
        return await db.ScalarAsync<long>(
            FormattableStringFactory.Create($"SELECT COUNT(*) FROM {table} WHERE {column} = {{0}}", value), false);
    }
}
