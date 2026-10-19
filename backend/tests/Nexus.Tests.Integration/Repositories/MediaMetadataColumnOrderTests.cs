using System.Runtime.CompilerServices;
using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;
using PalORM;

namespace Nexus.Tests.Integration.Repositories;

/// <summary>
/// MediaMetadata 列序兼容集成测试。
///
/// 背景：2026-10-18 为影视刮削给 MediaMetadata 追加了 7 个 TMDB 字段。
/// 存量库经 DbInitializerPalorm 的 ALTER TABLE 补列后，这些列位于表尾，
/// 而实体声明序把它们放在 IsProcessed 之后、CreatedAt 之前——两者不一致。
/// MediaRepository 原先用 SELECT m.*，PalORM 按结果集序号映射时拒绝执行
/// （result column 11 is 'CreatedAt' but entity expects 'TmdbId'），
/// 导致 /media/photos 与 /media/grouped 全部 400。
///
/// 本测试把 MediaMetadata 重建成存量库形态后跑各查询路径，
/// 锁定「显式列清单按实体声明序」这一修复。
/// </summary>
public class MediaMetadataColumnOrderTests : RepositoryTestBase
{
    private readonly MediaRepository _mediaRepository;

    public MediaMetadataColumnOrderTests()
    {
        _mediaRepository = new MediaRepository(PalormPool);
    }

    /// <summary>
    /// 把 MediaMetadata 重建成存量库形态：TMDB 字段被 ALTER 追加在表尾
    /// </summary>
    private async Task RebuildMediaMetadataAsLegacyOrderAsync()
    {
        await using var db = await PalormPool.RentAsync();
        await db.ExecuteAsync(FormattableStringFactory.Create("DROP TABLE IF EXISTS MediaMetadata"));
        await db.ExecuteAsync(FormattableStringToSql(
            "CREATE TABLE MediaMetadata (" +
            "Id TEXT NOT NULL PRIMARY KEY, " +
            "FileId TEXT NOT NULL UNIQUE, " +
            "Type INTEGER NOT NULL, " +
            "Width INTEGER NULL, " +
            "Height INTEGER NULL, " +
            "Duration INTEGER NULL, " +
            "TakenAt TEXT NULL, " +
            "Location TEXT NULL, " +
            "Tags TEXT NULL, " +
            "Faces TEXT NULL, " +
            "IsProcessed INTEGER NOT NULL, " +
            "CreatedAt TEXT NOT NULL, " +
            // 以下 8 列经 ALTER 追加在表尾，与实体声明序（CreatedAt 之后是 OcrText）不一致。
            // OcrText 也要放在这里：存量库的补列顺序就是"新列追加在表尾"
            "TmdbId INTEGER NULL, " +
            "TmdbMediaType TEXT NULL, " +
            "TmdbTitle TEXT NULL, " +
            "TmdbOverview TEXT NULL, " +
            "TmdbPosterPath TEXT NULL, " +
            "TmdbBackdropPath TEXT NULL, " +
            "TmdbReleaseDate TEXT NULL, " +
            "TmdbVoteAverage REAL NULL, " +
            "OcrText TEXT NULL)"));
    }

    private static FormattableString FormattableStringToSql(string sql) =>
        FormattableStringFactory.Create(sql, []);

    [Fact]
    public async Task GetPhotosAsync_存量库TMDB列在表尾_应正常返回且字段不错位()
    {
        await RebuildMediaMetadataAsLegacyOrderAsync();

        var user = await CreateTestUserAsync();
        await InsertPhotoAsync(user.Id, "photo-1", "海滩.jpg", tmdbTitle: "测试影片");

        var (items, total) = await _mediaRepository.GetPhotosAsync(
            user.Id,
            albumId: null,
            startDate: null,
            endDate: null,
            personId: null,
            page: 1,
            pageSize: 10);

        total.Should().Be(1);
        var photo = items.Single();
        photo.FileId.Should().Be("photo-1");
        photo.IsProcessed.Should().BeTrue("列序正确时表尾的 TMDB 列不会挤占 CreatedAt 的位置");
        photo.TmdbTitle.Should().Be("测试影片");
    }

    [Fact]
    public async Task GetPhotosByDateAsync_存量库TMDB列在表尾_应正常返回()
    {
        await RebuildMediaMetadataAsLegacyOrderAsync();

        var user = await CreateTestUserAsync();
        await InsertPhotoAsync(user.Id, "photo-2", "日落.jpg", tmdbTitle: null);

        var groups = await _mediaRepository.GetPhotosByDateAsync(
            user.Id,
            DateTime.UtcNow.AddDays(-1),
            DateTime.UtcNow.AddDays(1));

        groups.SelectMany(g => g.Photos).Should().ContainSingle()
            .Which.FileId.Should().Be("photo-2");
    }

    [Fact]
    public async Task GetVideosAsync_存量库TMDB列在表尾_应正常返回()
    {
        await RebuildMediaMetadataAsLegacyOrderAsync();

        var user = await CreateTestUserAsync();
        await InsertPhotoAsync(user.Id, "video-1", "电影.mkv", tmdbTitle: "某部电影", type: MediaType.Video);

        var (items, total) = await _mediaRepository.GetVideosAsync(user.Id, 1, 10);

        total.Should().Be(1);
        items.Single().TmdbTitle.Should().Be("某部电影");
    }

    [Fact]
    public async Task GetPhotosAsync_存量库OcrText列在表尾_OCR文字应正确落位()
    {
        await RebuildMediaMetadataAsLegacyOrderAsync();

        var user = await CreateTestUserAsync();
        await InsertPhotoAsync(
            user.Id, "ocr-1", "截图.png", tmdbTitle: null, ocrText: "识别出的文字");

        var (items, _) = await _mediaRepository.GetPhotosAsync(user.Id, null, null, null, null, 1, 10);

        var photo = items.Single();
        photo.OcrText.Should().Be("识别出的文字", "OcrText 在表尾，列序错位会落进别的字段");
        photo.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1),
            "表尾新增列不能把 CreatedAt 挤错位");
    }

    private async Task InsertPhotoAsync(
        string ownerId,
        string fileId,
        string name,
        string? tmdbTitle,
        MediaType type = MediaType.Photo,
        string? ocrText = null)
    {
        await using var db = await PalormPool.RentAsync();

        await db.InsertAsync(new FileItem
        {
            Id = fileId,
            Name = name,
            Path = "/" + name,
            PhysicalPath = Path.Combine(Path.GetTempPath(), name),
            Size = 1024,
            Extension = Path.GetExtension(name),
            IsDirectory = false,
            OwnerId = ownerId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });

        await db.ExecuteAsync(FormattableStringFactory.Create(
            "INSERT INTO MediaMetadata (Id, FileId, Type, Width, Height, Duration, TakenAt, Location, Tags, Faces, IsProcessed, CreatedAt, TmdbId, TmdbMediaType, TmdbTitle, TmdbOverview, TmdbPosterPath, TmdbBackdropPath, TmdbReleaseDate, TmdbVoteAverage, OcrText) " +
            "VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7}, {8}, {9}, {10}, {11}, {12}, {13}, {14}, {15}, {16}, {17}, {18}, {19}, {20})",
            Guid.NewGuid().ToString(), fileId, (int)type, 1920, 1080, 0, DateTime.UtcNow, null, null, null, true, DateTime.UtcNow,
            tmdbTitle == null ? null : 101, tmdbTitle == null ? null : "movie", tmdbTitle, null, null, null, null, tmdbTitle == null ? null : 7.5,
            ocrText));
    }
}
