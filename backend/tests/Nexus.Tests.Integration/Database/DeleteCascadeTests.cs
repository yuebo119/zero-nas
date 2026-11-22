using System.Runtime.CompilerServices;
using Nexus.Core.Entities;
using Nexus.Tests.Integration.Repositories;
using PalORM;
using PalORM.Sqlite;
using Xunit;

namespace Nexus.Tests.Integration.Database;

/// <summary>
/// 删除级联集成测试
/// 锁定「删父记录必须连带清子表」：SQLite 除 UserPreferences 外无外键声明，
/// 级联全靠应用层。退化症状：相册幽灵照片、批量分享静默丢文件、
/// Compose 环境变量（加密敏感值）残留、备份历史挂靠已删计划。
/// </summary>
public class DeleteCascadeTests : RepositoryTestBase
{
    [Fact]
    public async Task DeleteCascadeByFileIds_ShouldClearAllChildTables()
    {
        var user = await CreateTestUserAsync();
        var file = new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = "photo.jpg",
            Path = "/photo.jpg",
            PhysicalPath = "/storage/photo.jpg",
            Size = 2048,
            OwnerId = user.Id,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        await using (var db = await PalormPool.RentAsync())
        {
            await db.InsertAsync(file);

            await db.InsertAsync(new ShareLink
            {
                Id = Guid.NewGuid().ToString(),
                FileId = file.Id,
                Token = "tok-cascade",
                CreatedBy = user.Id,
                CreatedAt = DateTime.UtcNow,
            });

            var album = new Album
            {
                Id = Guid.NewGuid().ToString(),
                Name = "相册",
                OwnerId = user.Id,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };
            await db.InsertAsync(album);
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "INSERT INTO AlbumPhotos (AlbumId, PhotoId, SortOrder, AddedAt) VALUES ({0}, {1}, 0, {2})",
                album.Id, file.Id, DateTime.UtcNow.ToString("O")));

            await db.InsertAsync(new MediaMetadata
            {
                Id = Guid.NewGuid().ToString(),
                FileId = file.Id,
                CreatedAt = DateTime.UtcNow,
            });

            await db.InsertAsync(new FolderPermission
            {
                Id = Guid.NewGuid().ToString(),
                FolderId = file.Id,
                UserId = user.Id,
                Permission = ResourcePermission.Read,
                GrantedBy = user.Id,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            });
        }

        await using (var db = await PalormPool.RentAsync())
        {
            var repo = new Nexus.Infrastructure.Data.FileRepository(PalormPool);
            await repo.DeleteCascadeByFileIdsAsync([file.Id]);
        }

        await using (var db = await PalormPool.RentAsync())
        {
            Assert.Equal(0, await CountWhere(db, "ShareLinks", "FileId", file.Id));
            Assert.Equal(0, await CountWhere(db, "MediaMetadata", "FileId", file.Id));
            Assert.Equal(0, await CountWhere(db, "FolderPermissions", "FolderId", file.Id));
            Assert.Equal(0, await Count(db, "AlbumPhotos"));
            // 文件行本身还在（级联只清子表，删 FileItems 是调用方的事）
            Assert.Equal(1, await CountWhere(db, "FileItems", "Id", file.Id));
        }
    }

    [Fact]
    public async Task DeleteAlbum_ShouldRemoveAlbumPhotos()
    {
        var user = await CreateTestUserAsync();
        string albumId;
        await using (var db = await PalormPool.RentAsync())
        {
            var album = new Album
            {
                Id = Guid.NewGuid().ToString(),
                Name = "待删相册",
                OwnerId = user.Id,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };
            albumId = album.Id;
            await db.InsertAsync(album);
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "INSERT INTO AlbumPhotos (AlbumId, PhotoId, SortOrder, AddedAt) VALUES ({0}, {1}, 0, {2})",
                albumId, Guid.NewGuid().ToString(), DateTime.UtcNow.ToString("O")));
        }

        await using (var db = await PalormPool.RentAsync())
        {
            var repo = new Nexus.Infrastructure.Data.MediaRepository(PalormPool);
            await repo.DeleteAlbumAsync(albumId);
        }

        await using (var db = await PalormPool.RentAsync())
        {
            Assert.Equal(0, await CountWhere(db, "Albums", "Id", albumId));
            Assert.Equal(0, await CountWhere(db, "AlbumPhotos", "AlbumId", albumId));
        }
    }

    [Fact]
    public async Task DeletePlan_ShouldRemoveHistories()
    {
        string planId;
        await using (var db = await PalormPool.RentAsync())
        {
            var plan = new BackupPlan
            {
                Id = Guid.NewGuid().ToString(),
                Name = "待删计划",
                SourcePath = "/src",
                DestinationPath = "/dst",
                Type = "Full",
                CreatedBy = "admin",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };
            planId = plan.Id;
            await db.InsertAsync(plan);
            await db.InsertAsync(new BackupHistory
            {
                Id = Guid.NewGuid().ToString(),
                PlanId = planId,
                Status = "Completed",
                Type = "Full",
                StartTime = DateTime.UtcNow,
            });
        }

        await using (var db = await PalormPool.RentAsync())
        {
            var repo = new Nexus.Infrastructure.Data.BackupRepository(PalormPool);
            await repo.DeletePlanAsync(planId);
        }

        await using (var db = await PalormPool.RentAsync())
        {
            Assert.Equal(0, await CountWhere(db, "BackupPlans", "Id", planId));
            Assert.Equal(0, await CountWhere(db, "BackupHistories", "PlanId", planId));
        }
    }

    [Fact]
    public async Task DeleteProject_ShouldRemoveVersionsAndEnvironments()
    {
        string projectId;
        await using (var db = await PalormPool.RentAsync())
        {
            var project = new ComposeProject
            {
                Id = Guid.NewGuid().ToString(),
                Name = "待删项目",
                Status = "stopped",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };
            projectId = project.Id;
            await db.InsertAsync(project);
            await db.InsertAsync(new ComposeVersion
            {
                Id = Guid.NewGuid().ToString(),
                ProjectId = projectId,
                VersionNumber = 1,
                ComposeContent = "services: {}",
                CreatedAt = DateTime.UtcNow,
            });
            await db.InsertAsync(new ComposeEnvironment
            {
                Id = Guid.NewGuid().ToString(),
                ProjectId = projectId,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            });
        }

        await using (var db = await PalormPool.RentAsync())
        {
            var repo = new Nexus.Infrastructure.Data.ComposeRepository(PalormPool);
            var project = await repo.GetProjectByIdAsync(projectId);
            Assert.NotNull(project);
            await repo.DeleteProjectAsync(project!);
        }

        await using (var db = await PalormPool.RentAsync())
        {
            Assert.Equal(0, await CountWhere(db, "ComposeProjects", "Id", projectId));
            Assert.Equal(0, await CountWhere(db, "ComposeVersions", "ProjectId", projectId));
            Assert.Equal(0, await CountWhere(db, "ComposeEnvironments", "ProjectId", projectId));
        }
    }

    private static async Task<long> Count(DataSession<PalORM.Sqlite.SqliteProvider> db, string table)
    {
        return await db.ScalarAsync<long>(
            FormattableStringFactory.Create($"SELECT COUNT(*) FROM {table}", []), false);
    }

    private static async Task<long> CountWhere(
        DataSession<PalORM.Sqlite.SqliteProvider> db, string table, string column, string value)
    {
        return await db.ScalarAsync<long>(
            FormattableStringFactory.Create($"SELECT COUNT(*) FROM {table} WHERE {column} = {{0}}", value), false);
    }
}
