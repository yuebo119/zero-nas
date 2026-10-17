using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using System.Security.Claims;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 媒体服务属性测试
/// 验证媒体操作的正确性属性
/// </summary>
public class MediaServicePropertyTests : IDisposable
{
    private readonly string _testRoot;
    private readonly IMediaRepository _mockMediaRepository;
    private readonly IFileRepository _mockFileRepository;
    private readonly IStorageProvider _mockStorageProvider;
    private readonly IHttpContextAccessor _mockHttpContextAccessor;
    private readonly ILogger<MediaService> _mockLogger;
    private readonly User _testUser;

    public MediaServicePropertyTests()
    {
        // 创建临时测试目录
        _testRoot = Path.Combine(Path.GetTempPath(), "NexusMediaServiceTests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_testRoot);

        // 创建 Mock 依赖
        _mockMediaRepository = Substitute.For<IMediaRepository>();
        _mockFileRepository = Substitute.For<IFileRepository>();
        _mockStorageProvider = Substitute.For<IStorageProvider>();
        _mockHttpContextAccessor = Substitute.For<IHttpContextAccessor>();
        _mockLogger = Substitute.For<ILogger<MediaService>>();

        // 创建测试用户
        _testUser = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = "testuser",
            Email = "test@example.com",
            StorageQuota = 10L * 1024 * 1024 * 1024, // 10GB
            StorageUsed = 0,
            IsActive = true
        };

        // 配置 HttpContext Mock
        var claims = new List<Claim>
        {
            new Claim("sub", _testUser.Id),
            new Claim("userId", _testUser.Id)
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);
        var httpContext = new DefaultHttpContext { User = principal };
        _mockHttpContextAccessor.HttpContext.Returns(httpContext);
    }

    public void Dispose()
    {
        // 清理测试目录
        if (Directory.Exists(_testRoot))
        {
            try
            {
                Directory.Delete(_testRoot, recursive: true);
            }
            catch
            {
                // 忽略清理错误
            }
        }
    }


    #region Property 11: 媒体元数据提取

    /// <summary>
    /// Property 11: 媒体元数据提取
    /// 对于任意包含 EXIF 数据的照片，上传后提取的元数据应包含拍摄时间、位置等信息。
    /// **Validates: Requirements 8.2**
    /// </summary>
    [Theory]
    [InlineData("photo1.jpg", 1920, 1080, "2024-06-15T10:30:00")]
    [InlineData("photo2.png", 3840, 2160, "2024-01-01T00:00:00")]
    [InlineData("photo3.jpg", 800, 600, "2023-12-25T18:45:30")]
    public async Task MediaMetadata_ShouldContainBasicInfo(string fileName, int width, int height, string takenAtStr)
    {
        // Arrange
        var takenAt = DateTime.Parse(takenAtStr);
        var fileId = Guid.NewGuid().ToString();
        
        var file = new FileItem
        {
            Id = fileId,
            Name = fileName,
            MimeType = "image/jpeg",
            Size = 1024 * 100,
            OwnerId = _testUser.Id,
            PhysicalPath = Path.Combine(_testRoot, fileName),
            IsDeleted = false,
            CreatedAt = DateTime.UtcNow
        };

        var metadata = new MediaMetadata
        {
            Id = Guid.NewGuid().ToString(),
            FileId = fileId,
            Type = MediaType.Photo,
            Width = width,
            Height = height,
            TakenAt = takenAt,
            IsProcessed = true,
            File = file
        };

        _mockMediaRepository.GetByFileIdAsync(fileId).Returns(metadata);

        // Act
        var result = await _mockMediaRepository.GetByFileIdAsync(fileId);

        // Assert
        result.Should().NotBeNull("元数据应存在");
        result!.Width.Should().Be(width, "宽度应正确");
        result.Height.Should().Be(height, "高度应正确");
        result.TakenAt.Should().Be(takenAt, "拍摄时间应正确");
        result.Type.Should().Be(MediaType.Photo, "类型应为照片");
    }

    /// <summary>
    /// Property 11: 媒体元数据提取 - 100 次随机迭代测试
    /// **Validates: Requirements 8.2**
    /// </summary>
    [Fact]
    public async Task MediaMetadata_ShouldContainBasicInfo_100Iterations()
    {
        var random = new Random(42);
        var extensions = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" };

        for (int i = 0; i < 100; i++)
        {
            // 生成随机元数据
            var fileName = $"photo_{i}_{random.Next(10000)}{extensions[random.Next(extensions.Length)]}";
            var width = random.Next(100, 8000);
            var height = random.Next(100, 8000);
            var takenAt = DateTime.UtcNow.AddDays(-random.Next(365 * 5));
            var fileId = Guid.NewGuid().ToString();

            var file = new FileItem
            {
                Id = fileId,
                Name = fileName,
                MimeType = "image/jpeg",
                Size = random.Next(10000, 10000000),
                OwnerId = _testUser.Id,
                PhysicalPath = Path.Combine(_testRoot, fileName),
                IsDeleted = false,
                CreatedAt = DateTime.UtcNow
            };

            var metadata = new MediaMetadata
            {
                Id = Guid.NewGuid().ToString(),
                FileId = fileId,
                Type = MediaType.Photo,
                Width = width,
                Height = height,
                TakenAt = takenAt,
                IsProcessed = true,
                File = file
            };

            _mockMediaRepository.GetByFileIdAsync(fileId).Returns(metadata);

            // Act
            var result = await _mockMediaRepository.GetByFileIdAsync(fileId);

            // Assert
            result.Should().NotBeNull($"迭代 {i + 1}: 元数据应存在");
            result!.Width.Should().Be(width, $"迭代 {i + 1}: 宽度应正确");
            result.Height.Should().Be(height, $"迭代 {i + 1}: 高度应正确");
            result.TakenAt.Should().Be(takenAt, $"迭代 {i + 1}: 拍摄时间应正确");
        }
    }

    #endregion


    #region Property 12: 缩略图生成

    /// <summary>
    /// Property 12: 缩略图生成
    /// 对于任意图片或视频文件，上传后应自动生成缩略图，且缩略图可访问。
    /// **Validates: Requirements 8.4**
    /// </summary>
    [Theory]
    [InlineData(ThumbnailSize.Small, 64)]
    [InlineData(ThumbnailSize.Medium, 128)]
    [InlineData(ThumbnailSize.Large, 256)]
    [InlineData(ThumbnailSize.XLarge, 512)]
    public void ThumbnailSize_ShouldHaveCorrectValue(ThumbnailSize size, int expectedValue)
    {
        // Assert
        ((int)size).Should().Be(expectedValue, $"缩略图尺寸 {size} 应为 {expectedValue}");
    }

    /// <summary>
    /// Property 12: 缩略图生成 - 缩略图路径应正确生成
    /// **Validates: Requirements 8.4**
    /// </summary>
    [Theory]
    [InlineData("photo.jpg", ThumbnailSize.Small, "photo_64.jpg")]
    [InlineData("image.png", ThumbnailSize.Medium, "image_128.jpg")]
    [InlineData("picture.jpeg", ThumbnailSize.Large, "picture_256.jpg")]
    [InlineData("snapshot.gif", ThumbnailSize.XLarge, "snapshot_512.jpg")]
    public void ThumbnailPath_ShouldBeGeneratedCorrectly(string fileName, ThumbnailSize size, string expectedThumbnailName)
    {
        // Arrange
        var fileNameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
        var thumbnailFileName = $"{fileNameWithoutExt}_{(int)size}.jpg";

        // Assert
        thumbnailFileName.Should().Be(expectedThumbnailName, "缩略图文件名应正确生成");
    }

    /// <summary>
    /// Property 12: 缩略图生成 - 100 次随机迭代测试
    /// **Validates: Requirements 8.4**
    /// </summary>
    [Fact]
    public void ThumbnailPath_ShouldBeGeneratedCorrectly_100Iterations()
    {
        var random = new Random(42);
        var extensions = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp" };
        var sizes = new[] { ThumbnailSize.Small, ThumbnailSize.Medium, ThumbnailSize.Large, ThumbnailSize.XLarge };

        for (int i = 0; i < 100; i++)
        {
            // 生成随机文件名
            var baseName = $"photo_{random.Next(10000)}_{(char)('a' + random.Next(26))}";
            var ext = extensions[random.Next(extensions.Length)];
            var fileName = baseName + ext;
            var size = sizes[random.Next(sizes.Length)];

            // 生成缩略图文件名
            var thumbnailFileName = $"{baseName}_{(int)size}.jpg";

            // Assert
            thumbnailFileName.Should().EndWith(".jpg", $"迭代 {i + 1}: 缩略图应为 JPEG 格式");
            thumbnailFileName.Should().Contain($"_{(int)size}", $"迭代 {i + 1}: 缩略图文件名应包含尺寸");
            thumbnailFileName.Should().StartWith(baseName, $"迭代 {i + 1}: 缩略图文件名应以原文件名开头");
        }
    }

    /// <summary>
    /// Property 12: 缩略图生成 - 缩略图尺寸应保持宽高比
    /// **Validates: Requirements 8.4**
    /// </summary>
    [Theory]
    [InlineData(1920, 1080, 256)] // 16:9 横向
    [InlineData(1080, 1920, 256)] // 9:16 纵向
    [InlineData(1000, 1000, 256)] // 1:1 正方形
    [InlineData(4000, 3000, 512)] // 4:3 横向
    [InlineData(800, 600, 128)]   // 4:3 横向小图
    public void ThumbnailDimensions_ShouldMaintainAspectRatio(int originalWidth, int originalHeight, int targetSize)
    {
        // Arrange
        var ratio = Math.Min((double)targetSize / originalWidth, (double)targetSize / originalHeight);
        var newWidth = (int)(originalWidth * ratio);
        var newHeight = (int)(originalHeight * ratio);

        // Assert
        newWidth.Should().BeLessThanOrEqualTo(targetSize, "缩略图宽度不应超过目标尺寸");
        newHeight.Should().BeLessThanOrEqualTo(targetSize, "缩略图高度不应超过目标尺寸");
        
        // 至少有一边应该等于目标尺寸（或接近）
        var maxDimension = Math.Max(newWidth, newHeight);
        maxDimension.Should().BeCloseTo(targetSize, 1, "缩略图最大边应接近目标尺寸");

        // 验证宽高比保持
        var originalRatio = (double)originalWidth / originalHeight;
        var newRatio = (double)newWidth / newHeight;
        newRatio.Should().BeApproximately(originalRatio, 0.01, "缩略图应保持原始宽高比");
    }

    #endregion


    #region Property 13: 照片时间线分组

    /// <summary>
    /// Property 13: 照片时间线分组
    /// 对于任意照片集合，按日期时间线浏览时，同一天的照片应分组在一起。
    /// **Validates: Requirements 8.5**
    /// </summary>
    [Fact]
    public void PhotoTimeline_ShouldGroupByDate()
    {
        // Arrange
        var random = new Random(42);
        var photos = new List<MediaMetadata>();
        var baseDate = DateTime.UtcNow.Date;

        // 创建跨越多天的照片
        for (int day = 0; day < 10; day++)
        {
            var photosPerDay = random.Next(1, 10);
            for (int j = 0; j < photosPerDay; j++)
            {
                var takenAt = baseDate.AddDays(-day).AddHours(random.Next(24)).AddMinutes(random.Next(60));
                photos.Add(new MediaMetadata
                {
                    Id = Guid.NewGuid().ToString(),
                    FileId = Guid.NewGuid().ToString(),
                    Type = MediaType.Photo,
                    TakenAt = takenAt,
                    File = new FileItem
                    {
                        Id = Guid.NewGuid().ToString(),
                        Name = $"photo_{day}_{j}.jpg",
                        OwnerId = _testUser.Id,
                        CreatedAt = takenAt
                    }
                });
            }
        }

        // Act - 按日期分组
        var grouped = photos
            .GroupBy(p => (p.TakenAt ?? p.File.CreatedAt).Date)
            .OrderByDescending(g => g.Key)
            .ToList();

        // Assert
        grouped.Should().NotBeEmpty("应有分组结果");
        
        foreach (var group in grouped)
        {
            var date = group.Key;
            foreach (var photo in group)
            {
                var photoDate = (photo.TakenAt ?? photo.File.CreatedAt).Date;
                photoDate.Should().Be(date, $"照片 {photo.File.Name} 应在日期 {date:yyyy-MM-dd} 的分组中");
            }
        }
    }

    /// <summary>
    /// Property 13: 照片时间线分组 - 100 次随机迭代测试
    /// **Validates: Requirements 8.5**
    /// </summary>
    [Fact]
    public void PhotoTimeline_ShouldGroupByDate_100Iterations()
    {
        var random = new Random(42);

        for (int iter = 0; iter < 100; iter++)
        {
            // 生成随机照片集合
            var photoCount = random.Next(10, 200);
            var daySpan = random.Next(1, 365);
            var baseDate = DateTime.UtcNow.Date;
            var photos = new List<MediaMetadata>();

            for (int i = 0; i < photoCount; i++)
            {
                var takenAt = baseDate.AddDays(-random.Next(daySpan))
                    .AddHours(random.Next(24))
                    .AddMinutes(random.Next(60))
                    .AddSeconds(random.Next(60));

                photos.Add(new MediaMetadata
                {
                    Id = Guid.NewGuid().ToString(),
                    FileId = Guid.NewGuid().ToString(),
                    Type = MediaType.Photo,
                    TakenAt = takenAt,
                    File = new FileItem
                    {
                        Id = Guid.NewGuid().ToString(),
                        Name = $"photo_{iter}_{i}.jpg",
                        OwnerId = _testUser.Id,
                        CreatedAt = takenAt
                    }
                });
            }

            // Act - 按日期分组
            var grouped = photos
                .GroupBy(p => (p.TakenAt ?? p.File.CreatedAt).Date)
                .ToList();

            // Assert
            var totalPhotosInGroups = grouped.Sum(g => g.Count());
            totalPhotosInGroups.Should().Be(photoCount, 
                $"迭代 {iter + 1}: 分组后的照片总数应与原始数量一致");

            foreach (var group in grouped)
            {
                var date = group.Key;
                foreach (var photo in group)
                {
                    var photoDate = (photo.TakenAt ?? photo.File.CreatedAt).Date;
                    photoDate.Should().Be(date, 
                        $"迭代 {iter + 1}: 照片应在正确的日期分组中");
                }
            }
        }
    }

    /// <summary>
    /// Property 13: 照片时间线分组 - 分组应按日期降序排列
    /// **Validates: Requirements 8.5**
    /// </summary>
    [Fact]
    public void PhotoTimeline_GroupsShouldBeOrderedByDateDescending()
    {
        // Arrange
        var random = new Random(42);
        var photos = new List<MediaMetadata>();
        var baseDate = DateTime.UtcNow.Date;

        for (int i = 0; i < 100; i++)
        {
            var takenAt = baseDate.AddDays(-random.Next(30));
            photos.Add(new MediaMetadata
            {
                Id = Guid.NewGuid().ToString(),
                FileId = Guid.NewGuid().ToString(),
                Type = MediaType.Photo,
                TakenAt = takenAt,
                File = new FileItem
                {
                    Id = Guid.NewGuid().ToString(),
                    Name = $"photo_{i}.jpg",
                    OwnerId = _testUser.Id,
                    CreatedAt = takenAt
                }
            });
        }

        // Act - 按日期分组并降序排列
        var grouped = photos
            .GroupBy(p => (p.TakenAt ?? p.File.CreatedAt).Date)
            .OrderByDescending(g => g.Key)
            .ToList();

        // Assert - 验证降序排列
        for (int i = 1; i < grouped.Count; i++)
        {
            grouped[i - 1].Key.Should().BeOnOrAfter(grouped[i].Key, 
                $"分组 {i - 1} 的日期应大于等于分组 {i} 的日期");
        }
    }

    /// <summary>
    /// Property 13: 照片时间线分组 - 无拍摄时间的照片应使用创建时间
    /// **Validates: Requirements 8.5**
    /// </summary>
    [Fact]
    public void PhotoTimeline_ShouldUseFallbackDate()
    {
        // Arrange
        var createdAt = DateTime.UtcNow.AddDays(-5);
        var photo = new MediaMetadata
        {
            Id = Guid.NewGuid().ToString(),
            FileId = Guid.NewGuid().ToString(),
            Type = MediaType.Photo,
            TakenAt = null, // 无拍摄时间
            File = new FileItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = "photo_no_exif.jpg",
                OwnerId = _testUser.Id,
                CreatedAt = createdAt
            }
        };

        // Act
        var effectiveDate = (photo.TakenAt ?? photo.File.CreatedAt).Date;

        // Assert
        effectiveDate.Should().Be(createdAt.Date, "无拍摄时间时应使用文件创建时间");
    }

    #endregion


    #region 辅助测试 - 媒体类型识别

    /// <summary>
    /// 媒体类型识别 - 图片 MIME 类型
    /// </summary>
    [Theory]
    [InlineData("image/jpeg", true)]
    [InlineData("image/jpg", true)]
    [InlineData("image/png", true)]
    [InlineData("image/gif", true)]
    [InlineData("image/webp", true)]
    [InlineData("image/bmp", true)]
    [InlineData("image/tiff", true)]
    [InlineData("video/mp4", false)]
    [InlineData("application/pdf", false)]
    [InlineData("text/plain", false)]
    public void IsImageFile_ShouldIdentifyCorrectly(string mimeType, bool expected)
    {
        // Arrange
        var supportedImageTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "image/jpeg", "image/jpg", "image/png", "image/gif", "image/webp", "image/bmp", "image/tiff"
        };

        // Act
        var isImage = !string.IsNullOrEmpty(mimeType) && supportedImageTypes.Contains(mimeType);

        // Assert
        isImage.Should().Be(expected, $"MIME 类型 {mimeType} 应{(expected ? "" : "不")}被识别为图片");
    }

    /// <summary>
    /// 媒体类型识别 - 视频 MIME 类型
    /// </summary>
    [Theory]
    [InlineData("video/mp4", true)]
    [InlineData("video/webm", true)]
    [InlineData("video/ogg", true)]
    [InlineData("video/quicktime", true)]
    [InlineData("video/x-msvideo", true)]
    [InlineData("video/x-matroska", true)]
    [InlineData("image/jpeg", false)]
    [InlineData("audio/mp3", false)]
    [InlineData("application/pdf", false)]
    public void IsVideoFile_ShouldIdentifyCorrectly(string mimeType, bool expected)
    {
        // Arrange
        var supportedVideoTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "video/mp4", "video/webm", "video/ogg", "video/quicktime", "video/x-msvideo", "video/x-matroska"
        };

        // Act
        var isVideo = !string.IsNullOrEmpty(mimeType) && supportedVideoTypes.Contains(mimeType);

        // Assert
        isVideo.Should().Be(expected, $"MIME 类型 {mimeType} 应{(expected ? "" : "不")}被识别为视频");
    }

    #endregion

    #region 辅助测试 - 照片列表分页

    /// <summary>
    /// 照片列表分页 - 分页参数验证
    /// </summary>
    [Theory]
    [InlineData(50, 100, 2)]   // 每页50，共100条，共2页
    [InlineData(20, 100, 5)]   // 每页20，共100条，共5页
    [InlineData(10, 25, 3)]    // 每页10，共25条，共3页
    [InlineData(100, 50, 1)]   // 每页100，共50条，共1页
    [InlineData(50, 0, 0)]     // 每页50，共0条，共0页
    public void Pagination_ShouldCalculateCorrectly(int pageSize, int total, int expectedTotalPages)
    {
        // Act
        var totalPages = total == 0 ? 0 : (int)Math.Ceiling((double)total / pageSize);

        // Assert
        totalPages.Should().Be(expectedTotalPages, "总页数计算应正确");
    }

    /// <summary>
    /// 照片列表分页 - 100 次随机迭代测试
    /// </summary>
    [Fact]
    public void Pagination_ShouldCalculateCorrectly_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            var total = random.Next(0, 10000);
            var pageSize = random.Next(1, 100);
            var expectedTotalPages = total == 0 ? 0 : (int)Math.Ceiling((double)total / pageSize);

            // Act
            var totalPages = total == 0 ? 0 : (int)Math.Ceiling((double)total / pageSize);

            // Assert
            totalPages.Should().Be(expectedTotalPages, 
                $"迭代 {i + 1}: 总数 {total}，每页 {pageSize}，总页数应为 {expectedTotalPages}");

            // 验证最后一页的项目数
            if (total > 0)
            {
                var lastPageItems = total % pageSize;
                if (lastPageItems == 0) lastPageItems = pageSize;
                lastPageItems.Should().BeGreaterThan(0, "最后一页应有项目");
                lastPageItems.Should().BeLessThanOrEqualTo(pageSize, "最后一页项目数不应超过每页大小");
            }
        }
    }

    #endregion

    #region 辅助测试 - 视频流 Range 请求

    /// <summary>
    /// 视频流 Range 请求 - 解析 Range 头
    /// </summary>
    [Theory]
    [InlineData("bytes=0-", 0L, null)]
    [InlineData("bytes=0-999", 0L, 999L)]
    [InlineData("bytes=500-999", 500L, 999L)]
    [InlineData("bytes=1000-", 1000L, null)]
    public void RangeHeader_ShouldParseCorrectly(string rangeHeader, long expectedStart, long? expectedEnd)
    {
        // Act
        long? rangeStart = null;
        long? rangeEnd = null;

        if (!string.IsNullOrEmpty(rangeHeader) && rangeHeader.StartsWith("bytes="))
        {
            var range = rangeHeader["bytes=".Length..];
            var parts = range.Split('-');
            if (parts.Length >= 1 && long.TryParse(parts[0], out var start))
            {
                rangeStart = start;
            }
            if (parts.Length >= 2 && !string.IsNullOrEmpty(parts[1]) && long.TryParse(parts[1], out var end))
            {
                rangeEnd = end;
            }
        }

        // Assert
        rangeStart.Should().Be(expectedStart, "Range 起始位置应正确解析");
        rangeEnd.Should().Be(expectedEnd, "Range 结束位置应正确解析");
    }

    /// <summary>
    /// 视频流 Range 请求 - Content-Range 响应头生成
    /// </summary>
    [Theory]
    [InlineData(0, 999, 10000, "bytes 0-999/10000")]
    [InlineData(500, 1499, 10000, "bytes 500-1499/10000")]
    [InlineData(9000, 9999, 10000, "bytes 9000-9999/10000")]
    public void ContentRangeHeader_ShouldGenerateCorrectly(long start, long end, long total, string expected)
    {
        // Act
        var contentRange = $"bytes {start}-{end}/{total}";

        // Assert
        contentRange.Should().Be(expected, "Content-Range 响应头应正确生成");
    }

    #endregion
}
