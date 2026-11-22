using System.Runtime.CompilerServices;
using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;
using Xunit;

namespace Nexus.Tests.Integration.Repositories;

/// <summary>
/// 投影列序集成测试。
///
/// 背景：PalORM 对 [Projection] DTO 不注册 ColumnNames（sourcegen 行为），
/// ColumnOrderValidator 的列序校验对投影类型被跳过——裸 SQL 的 SELECT 列序与
/// DTO 属性声明序不一致时不会抛错，而是静默把数据映射到错误属性上
/// （实体查询有首行列名校效兜底，投影没有，这是结构性盲区）。
/// 本测试用可辨识数据锁定主要投影查询的列序：修复/回归前这些断言会红。
/// </summary>
public class ProjectionColumnOrderTests : RepositoryTestBase
{
    private readonly MediaRepository _mediaRepository;
    private readonly AuditRepository _auditRepository;

    public ProjectionColumnOrderTests()
    {
        _mediaRepository = new MediaRepository(PalormPool);
        _auditRepository = new AuditRepository(PalormPool);
    }

    /// <summary>
    /// AlbumPhotoProjection：SELECT AlbumId, PhotoId, SortOrder, AddedAt 四列
    /// 必须按 DTO 属性序落位。列序写反的退化形态是相册里每张照片的
    /// AlbumId/PhotoId 互换、排序号变成相册 ID。
    /// </summary>
    [Fact]
    public async Task AlbumPhotoProjection_ShouldMapColumnsToRightProperties()
    {
        var user = await CreateTestUserAsync();
        var albumId = Guid.NewGuid().ToString();
        var photoId = Guid.NewGuid().ToString();
        var addedAt = new DateTime(2026, 10, 20, 8, 30, 0, DateTimeKind.Utc);

        await using (var db = await PalormPool.RentAsync())
        {
            await db.InsertAsync(new Album
            {
                Id = albumId,
                Name = "列序验证相册",
                OwnerId = user.Id,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            });
            await db.ExecuteAsync(FormattableStringFactory.Create(
                "INSERT INTO AlbumPhotos (AlbumId, PhotoId, SortOrder, AddedAt) VALUES ({0}, {1}, {2}, {3})",
                albumId, photoId, 7, addedAt.ToString("O")));
        }

        var album = await _mediaRepository.GetAlbumByIdAsync(albumId);

        Assert.NotNull(album);
        var photo = Assert.Single(album!.Photos);
        Assert.Equal(albumId, photo.AlbumId);
        Assert.Equal(photoId, photo.PhotoId);
        Assert.Equal(7, photo.SortOrder);
        Assert.Equal(addedAt, photo.AddedAt.ToUniversalTime(), TimeSpan.FromSeconds(1));
    }

    /// <summary>
    /// 审计按操作统计投影：Action/COUNT(*) AS Count 两列必须分别落
    /// Action 与 Count 属性（写反的退化形态是统计字典按次数分组）。
    /// </summary>
    [Fact]
    public async Task AuditActionCountProjection_ShouldMapColumnsToRightProperties()
    {
        await CleanupDatabaseAsync();

        await using (var db = await PalormPool.RentAsync())
        {
            for (var i = 0; i < 3; i++)
            {
                await db.InsertAsync(new AuditLog
                {
                    Id = Guid.NewGuid().ToString(),
                    Action = "Login",
                    EntityType = "User",
                    CreatedAt = DateTime.UtcNow,
                });
            }
            await db.InsertAsync(new AuditLog
            {
                Id = Guid.NewGuid().ToString(),
                Action = "Upload",
                EntityType = "File",
                CreatedAt = DateTime.UtcNow,
            });
        }

        var byAction = await _auditRepository.GetCountByActionAsync();

        Assert.Equal(3, byAction["Login"]);
        Assert.Equal(1, byAction["Upload"]);
    }
}
