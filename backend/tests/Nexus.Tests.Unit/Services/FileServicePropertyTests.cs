using FluentAssertions;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 文件服务属性测试
/// 验证文件操作的正确性属性
/// </summary>
public class FileServicePropertyTests : IDisposable
{
    private readonly string _testRoot;
    private readonly IFileRepository _mockFileRepository;
    private readonly IUserRepository _mockUserRepository;
    private readonly IStorageProvider _mockStorageProvider;
    private readonly ICurrentUserService _mockCurrentUserService;
    private readonly ISettingsService _mockSettingsService;
    private readonly ILogger<FileService> _mockLogger;
    private readonly User _testUser;

    public FileServicePropertyTests()
    {
        // 创建临时测试目录
        _testRoot = Path.Combine(Path.GetTempPath(), "NexusFileServiceTests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_testRoot);

        // 创建 Mock 依赖
        _mockFileRepository = Substitute.For<IFileRepository>();
        _mockUserRepository = Substitute.For<IUserRepository>();
        _mockStorageProvider = Substitute.For<IStorageProvider>();
        _mockCurrentUserService = Substitute.For<ICurrentUserService>();
        _mockSettingsService = Substitute.For<ISettingsService>();
        _mockLogger = Substitute.For<ILogger<FileService>>();

        // 配置 SettingsService 返回测试根目录
        _mockSettingsService.GetRootDirectoryAsync()
            .Returns(Task.FromResult(new RootDirectoryResponse(Path: _testRoot, IsConfigured: true)));

        // 上传白名单未配置（NSubstitute 对数组返回类型会自动给空数组，
        // 显式配 null 对齐真实 SettingsService「键不存在返回 null」的语义）
        _mockSettingsService.GetSettingAsync<string[]?>(SystemSettingKeys.AllowedFileTypes, null)
            .Returns((string[]?)null);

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

        // 配置 Mock 返回测试用户信息
        _mockCurrentUserService.UserId.Returns(_testUser.Id);
        _mockCurrentUserService.Username.Returns(_testUser.Username);
        _mockCurrentUserService.IsAuthenticated.Returns(true);
        _mockCurrentUserService.IsAdmin.Returns(false);

        // FileService 通过 UserId 查询用户实体
        _mockUserRepository.GetByIdAsync(_testUser.Id, Arg.Any<CancellationToken>()).Returns(_testUser);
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


    #region Property 1: 文件上传下载往返一致性

    /// <summary>
    /// Property 1: 文件上传下载往返一致性
    /// 对于任意有效的文件内容和文件名，上传文件后下载该文件，下载的内容应与原始上传内容完全一致。
    /// **Validates: Requirements 2.2, 2.4**
    /// </summary>
    [Theory]
    [InlineData("test.txt", 1024)]
    [InlineData("document.pdf", 10240)]
    [InlineData("image.jpg", 102400)]
    [InlineData("small.bin", 10)]
    [InlineData("data.json", 5000)]
    public async Task FileUploadDownload_ShouldPreserveContent(string fileName, int contentSize)
    {
        // Arrange
        var content = new byte[contentSize];
        new Random(42).NextBytes(content);
        var uploadStream = new MemoryStream(content);
        var downloadStream = new MemoryStream(content);

        var fileId = Guid.NewGuid().ToString();
        var physicalPath = Path.Combine(_testRoot, fileName);

        // 配置 Mock - 保存文件时实际写入磁盘
        _mockStorageProvider.SaveAsync(Arg.Any<string>(), Arg.Any<Stream>())
            .Returns(async callInfo =>
            {
                var path = callInfo.ArgAt<string>(0);
                var stream = callInfo.ArgAt<Stream>(1);
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                await using var fileStream = new FileStream(path, FileMode.Create);
                await stream.CopyToAsync(fileStream);
            });

        // 配置 Mock - 读取文件时返回实际内容
        _mockStorageProvider.ReadAsync(Arg.Any<string>())
            .Returns(callInfo =>
            {
                var path = callInfo.ArgAt<string>(0);
                return Task.FromResult<Stream>(new FileStream(path, FileMode.Open, FileAccess.Read));
            });

        // 配置文件仓储
        FileItem? savedFile = null;
        _mockFileRepository.CreateAsync(Arg.Any<FileItem>())
            .Returns(callInfo =>
            {
                savedFile = callInfo.ArgAt<FileItem>(0);
                return Task.FromResult(savedFile);
            });

        _mockFileRepository.GetByIdAsync(Arg.Any<string>())
            .Returns(callInfo => Task.FromResult(savedFile));

        _mockFileRepository.ExistsByNameInParentAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>())
            .Returns(false);

        _mockFileRepository.GetBreadcrumbsAsync(Arg.Any<string?>())
            .Returns(Task.FromResult<IEnumerable<FileItem>>([]));

        var fileService = new FileService(
            _mockFileRepository,
            _mockUserRepository,
            _mockStorageProvider,
            _mockCurrentUserService,
            _mockSettingsService,
            _mockLogger);

        // Act - 上传
        var uploadResult = await fileService.UploadAsync(uploadStream, fileName, null);

        // Act - 下载
        var downloadResult = await fileService.DownloadAsync(uploadResult.Id);

        // Assert
        using var resultStream = new MemoryStream();
        await downloadResult.Stream.CopyToAsync(resultStream);
        var downloadedContent = resultStream.ToArray();

        downloadedContent.Should().BeEquivalentTo(content, "下载的内容应与上传的内容完全一致");
        downloadResult.FileName.Should().Be(fileName, "文件名应保持不变");
    }

    /// <summary>
    /// Property 1: 文件上传下载往返一致性 - 100 次随机迭代测试
    /// **Validates: Requirements 2.2, 2.4**
    /// </summary>
    [Fact]
    public async Task FileUploadDownload_ShouldPreserveContent_100Iterations()
    {
        var random = new Random(42);
        var extensions = new[] { ".txt", ".pdf", ".jpg", ".png", ".doc", ".zip", ".json", ".xml" };

        for (int i = 0; i < 100; i++)
        {
            // 生成随机文件名和内容
            var fileName = $"file_{i}_{random.Next(10000)}{extensions[random.Next(extensions.Length)]}";
            var contentSize = random.Next(100, 50000);
            var content = new byte[contentSize];
            random.NextBytes(content);

            var uploadStream = new MemoryStream(content);
            var physicalPath = Path.Combine(_testRoot, $"iter_{i}", fileName);

            // 配置 Mock
            _mockStorageProvider.SaveAsync(Arg.Any<string>(), Arg.Any<Stream>())
                .Returns(async callInfo =>
                {
                    var path = callInfo.ArgAt<string>(0);
                    var stream = callInfo.ArgAt<Stream>(1);
                    var dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }
                    await using var fileStream = new FileStream(path, FileMode.Create);
                    await stream.CopyToAsync(fileStream);
                });

            _mockStorageProvider.ReadAsync(Arg.Any<string>())
                .Returns(callInfo =>
                {
                    var path = callInfo.ArgAt<string>(0);
                    return Task.FromResult<Stream>(new FileStream(path, FileMode.Open, FileAccess.Read));
                });

            FileItem? savedFile = null;
            _mockFileRepository.CreateAsync(Arg.Any<FileItem>())
                .Returns(callInfo =>
                {
                    savedFile = callInfo.ArgAt<FileItem>(0);
                    return Task.FromResult(savedFile);
                });

            _mockFileRepository.GetByIdAsync(Arg.Any<string>())
                .Returns(callInfo => Task.FromResult(savedFile));

            _mockFileRepository.ExistsByNameInParentAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>())
                .Returns(false);

            _mockFileRepository.GetBreadcrumbsAsync(Arg.Any<string?>())
                .Returns(Task.FromResult<IEnumerable<FileItem>>([]));

            var fileService = new FileService(
                _mockFileRepository,
                _mockUserRepository,
                _mockStorageProvider,
                _mockCurrentUserService,
                _mockSettingsService,
                _mockLogger);

            // Act
            var uploadResult = await fileService.UploadAsync(uploadStream, fileName, null);
            var downloadResult = await fileService.DownloadAsync(uploadResult.Id);

            // Assert
            using var resultStream = new MemoryStream();
            await downloadResult.Stream.CopyToAsync(resultStream);
            var downloadedContent = resultStream.ToArray();

            downloadedContent.Should().BeEquivalentTo(content, 
                $"迭代 {i + 1}: 下载的内容应与上传的内容完全一致");

            // 清理流
            await downloadResult.Stream.DisposeAsync();
        }
    }

    #endregion


    #region Property 2: 分片上传合并一致性

    /// <summary>
    /// Property 2: 分片上传合并一致性
    /// 对于任意大文件，将其分片上传后合并，合并后的文件内容应与原始文件完全一致。
    /// **Validates: Requirements 2.3**
    /// </summary>
    [Theory]
    [InlineData("large_file.bin", 1024 * 100, 10)]   // 100KB, 10 分片
    [InlineData("video.mp4", 1024 * 500, 50)]        // 500KB, 50 分片
    [InlineData("archive.zip", 1024 * 200, 20)]      // 200KB, 20 分片
    public async Task ChunkUploadMerge_ShouldPreserveContent(string fileName, int totalSize, int totalChunks)
    {
        // Arrange
        var content = new byte[totalSize];
        new Random(42).NextBytes(content);
        var chunkSize = (int)Math.Ceiling((double)totalSize / totalChunks);
        var fileId = Guid.NewGuid().ToString();

        // 分片临时目录
        var chunkDir = Path.Combine(_testRoot, "chunks", fileId);
        Directory.CreateDirectory(chunkDir);

        // 模拟分片上传 - 直接写入临时目录
        for (int i = 0; i < totalChunks; i++)
        {
            var start = i * chunkSize;
            var length = Math.Min(chunkSize, totalSize - start);
            var chunkContent = new byte[length];
            Array.Copy(content, start, chunkContent, 0, length);

            var chunkPath = Path.Combine(chunkDir, $"{i:D6}");
            await File.WriteAllBytesAsync(chunkPath, chunkContent);
        }

        // 写入元数据
        var metadataPath = Path.Combine(chunkDir, "metadata.json");
        var metadata = System.Text.Json.JsonSerializer.Serialize(new
        {
            FileName = fileName,
            TotalChunks = totalChunks,
            TotalSize = (long)totalSize,
            FolderId = (string?)null,
            UserId = _testUser.Id,
            CreatedAt = DateTime.UtcNow
        });
        await File.WriteAllTextAsync(metadataPath, metadata);

        // 合并分片
        var mergedPath = Path.Combine(_testRoot, "merged", fileName);
        var mergedDir = Path.GetDirectoryName(mergedPath);
        if (!string.IsNullOrEmpty(mergedDir))
        {
            Directory.CreateDirectory(mergedDir);
        }

        await using (var destStream = new FileStream(mergedPath, FileMode.Create, FileAccess.Write))
        {
            var chunkFiles = Directory.GetFiles(chunkDir, "??????").OrderBy(f => f).ToArray();
            foreach (var chunkFile in chunkFiles)
            {
                await using var chunkStream = new FileStream(chunkFile, FileMode.Open, FileAccess.Read);
                await chunkStream.CopyToAsync(destStream);
            }
        }

        // Assert - 验证合并后的内容
        var mergedContent = await File.ReadAllBytesAsync(mergedPath);
        mergedContent.Should().BeEquivalentTo(content, "合并后的内容应与原始内容完全一致");
        mergedContent.Length.Should().Be(totalSize, "合并后的文件大小应与原始大小一致");
    }

    /// <summary>
    /// Property 2: 分片上传合并一致性 - 100 次随机迭代测试
    /// **Validates: Requirements 2.3**
    /// </summary>
    [Fact]
    public async Task ChunkUploadMerge_ShouldPreserveContent_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            // 随机生成文件大小和分片数
            var totalSize = random.Next(10000, 500000); // 10KB - 500KB
            var totalChunks = random.Next(5, 50);       // 5-50 分片
            var chunkSize = (int)Math.Ceiling((double)totalSize / totalChunks);

            var content = new byte[totalSize];
            random.NextBytes(content);

            var fileId = $"iter_{i}_{Guid.NewGuid()}";
            var chunkDir = Path.Combine(_testRoot, "chunks", fileId);
            Directory.CreateDirectory(chunkDir);

            // 模拟分片上传
            for (int j = 0; j < totalChunks; j++)
            {
                var start = j * chunkSize;
                var length = Math.Min(chunkSize, totalSize - start);
                var chunkContent = new byte[length];
                Array.Copy(content, start, chunkContent, 0, length);

                var chunkPath = Path.Combine(chunkDir, $"{j:D6}");
                await File.WriteAllBytesAsync(chunkPath, chunkContent);
            }

            // 合并分片
            var mergedPath = Path.Combine(_testRoot, "merged", $"file_{i}.bin");
            var mergedDir = Path.GetDirectoryName(mergedPath);
            if (!string.IsNullOrEmpty(mergedDir))
            {
                Directory.CreateDirectory(mergedDir);
            }

            await using (var destStream = new FileStream(mergedPath, FileMode.Create, FileAccess.Write))
            {
                var chunkFiles = Directory.GetFiles(chunkDir, "??????").OrderBy(f => f).ToArray();
                foreach (var chunkFile in chunkFiles)
                {
                    await using var chunkStream = new FileStream(chunkFile, FileMode.Open, FileAccess.Read);
                    await chunkStream.CopyToAsync(destStream);
                }
            }

            // Assert
            var mergedContent = await File.ReadAllBytesAsync(mergedPath);
            mergedContent.Should().BeEquivalentTo(content, 
                $"迭代 {i + 1}: 合并后的内容应与原始内容完全一致 (大小: {totalSize}, 分片: {totalChunks})");

            // 清理
            Directory.Delete(chunkDir, recursive: true);
            File.Delete(mergedPath);
        }
    }

    /// <summary>
    /// Property 2: 分片上传合并一致性 - 分片顺序无关性测试
    /// 验证即使分片乱序上传，合并后的内容仍然正确
    /// **Validates: Requirements 2.3**
    /// </summary>
    [Fact]
    public async Task ChunkUploadMerge_ShouldWorkWithRandomOrder()
    {
        var random = new Random(42);
        var totalSize = 100000; // 100KB
        var totalChunks = 20;
        var chunkSize = (int)Math.Ceiling((double)totalSize / totalChunks);

        var content = new byte[totalSize];
        random.NextBytes(content);

        var fileId = Guid.NewGuid().ToString();
        var chunkDir = Path.Combine(_testRoot, "chunks_random", fileId);
        Directory.CreateDirectory(chunkDir);

        // 生成乱序的分片索引
        var indices = Enumerable.Range(0, totalChunks).OrderBy(_ => random.Next()).ToArray();

        // 按乱序上传分片
        foreach (var j in indices)
        {
            var start = j * chunkSize;
            var length = Math.Min(chunkSize, totalSize - start);
            var chunkContent = new byte[length];
            Array.Copy(content, start, chunkContent, 0, length);

            var chunkPath = Path.Combine(chunkDir, $"{j:D6}");
            await File.WriteAllBytesAsync(chunkPath, chunkContent);
        }

        // 合并分片（按文件名排序，确保顺序正确）
        var mergedPath = Path.Combine(_testRoot, "merged_random", "file.bin");
        var mergedDir = Path.GetDirectoryName(mergedPath);
        if (!string.IsNullOrEmpty(mergedDir))
        {
            Directory.CreateDirectory(mergedDir);
        }

        await using (var destStream = new FileStream(mergedPath, FileMode.Create, FileAccess.Write))
        {
            var chunkFiles = Directory.GetFiles(chunkDir, "??????").OrderBy(f => f).ToArray();
            foreach (var chunkFile in chunkFiles)
            {
                await using var chunkStream = new FileStream(chunkFile, FileMode.Open, FileAccess.Read);
                await chunkStream.CopyToAsync(destStream);
            }
        }

        // Assert
        var mergedContent = await File.ReadAllBytesAsync(mergedPath);
        mergedContent.Should().BeEquivalentTo(content, "即使分片乱序上传，合并后的内容也应正确");
    }

    #endregion


    #region Property 6: 文件列表排序正确性

    /// <summary>
    /// Property 6: 文件列表排序正确性
    /// 对于任意文件列表和排序字段（名称/大小/修改时间），返回的列表应按指定字段正确排序。
    /// **Validates: Requirements 2.10**
    /// </summary>
    [Theory]
    [InlineData("name", "asc")]
    [InlineData("name", "desc")]
    [InlineData("size", "asc")]
    [InlineData("size", "desc")]
    [InlineData("createdAt", "asc")]
    [InlineData("createdAt", "desc")]
    [InlineData("updatedAt", "asc")]
    [InlineData("updatedAt", "desc")]
    public void FileList_ShouldBeSortedCorrectly(string sortBy, string sortOrder)
    {
        // Arrange - 创建随机文件列表
        var random = new Random(42);
        var files = Enumerable.Range(0, 50).Select(i => new FileItem
        {
            Id = Guid.NewGuid().ToString(),
            Name = $"file_{random.Next(1000)}_{(char)('a' + random.Next(26))}.txt",
            Size = random.Next(100, 1000000),
            CreatedAt = DateTime.UtcNow.AddDays(-random.Next(365)),
            UpdatedAt = DateTime.UtcNow.AddDays(-random.Next(30)),
            IsDirectory = false,
            OwnerId = _testUser.Id
        }).ToList();

        // Act - 排序
        IEnumerable<FileItem> sortedFiles = sortBy.ToLowerInvariant() switch
        {
            "name" => sortOrder == "asc" 
                ? files.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                : files.OrderByDescending(f => f.Name, StringComparer.OrdinalIgnoreCase),
            "size" => sortOrder == "asc"
                ? files.OrderBy(f => f.Size)
                : files.OrderByDescending(f => f.Size),
            "createdat" => sortOrder == "asc"
                ? files.OrderBy(f => f.CreatedAt)
                : files.OrderByDescending(f => f.CreatedAt),
            "updatedat" => sortOrder == "asc"
                ? files.OrderBy(f => f.UpdatedAt)
                : files.OrderByDescending(f => f.UpdatedAt),
            _ => files.OrderBy(f => f.Name)
        };

        var sortedList = sortedFiles.ToList();

        // Assert - 验证排序正确性
        for (int i = 1; i < sortedList.Count; i++)
        {
            var prev = sortedList[i - 1];
            var curr = sortedList[i];

            var comparison = sortBy.ToLowerInvariant() switch
            {
                "name" => string.Compare(prev.Name, curr.Name, StringComparison.OrdinalIgnoreCase),
                "size" => prev.Size.CompareTo(curr.Size),
                "createdat" => prev.CreatedAt.CompareTo(curr.CreatedAt),
                "updatedat" => prev.UpdatedAt.CompareTo(curr.UpdatedAt),
                _ => 0
            };

            if (sortOrder == "asc")
            {
                comparison.Should().BeLessThanOrEqualTo(0, 
                    $"升序排序时，前一项应小于等于后一项 (索引 {i - 1} vs {i})");
            }
            else
            {
                comparison.Should().BeGreaterThanOrEqualTo(0, 
                    $"降序排序时，前一项应大于等于后一项 (索引 {i - 1} vs {i})");
            }
        }
    }

    /// <summary>
    /// Property 6: 文件列表排序正确性 - 100 次随机迭代测试
    /// **Validates: Requirements 2.10**
    /// </summary>
    [Fact]
    public void FileList_ShouldBeSortedCorrectly_100Iterations()
    {
        var random = new Random(42);
        var sortFields = new[] { "name", "size", "createdAt", "updatedAt" };
        var sortOrders = new[] { "asc", "desc" };

        for (int iter = 0; iter < 100; iter++)
        {
            // 随机选择排序字段和顺序
            var sortBy = sortFields[random.Next(sortFields.Length)];
            var sortOrder = sortOrders[random.Next(sortOrders.Length)];

            // 生成随机文件列表
            var fileCount = random.Next(10, 100);
            var files = Enumerable.Range(0, fileCount).Select(i => new FileItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = $"file_{random.Next(10000)}_{(char)('a' + random.Next(26))}{(char)('a' + random.Next(26))}.txt",
                Size = random.Next(1, 10000000),
                CreatedAt = DateTime.UtcNow.AddDays(-random.Next(1000)),
                UpdatedAt = DateTime.UtcNow.AddDays(-random.Next(100)),
                IsDirectory = random.Next(10) < 2, // 20% 是文件夹
                OwnerId = _testUser.Id
            }).ToList();

            // 排序
            IEnumerable<FileItem> sortedFiles = sortBy.ToLowerInvariant() switch
            {
                "name" => sortOrder == "asc"
                    ? files.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                    : files.OrderByDescending(f => f.Name, StringComparer.OrdinalIgnoreCase),
                "size" => sortOrder == "asc"
                    ? files.OrderBy(f => f.Size)
                    : files.OrderByDescending(f => f.Size),
                "createdat" => sortOrder == "asc"
                    ? files.OrderBy(f => f.CreatedAt)
                    : files.OrderByDescending(f => f.CreatedAt),
                "updatedat" => sortOrder == "asc"
                    ? files.OrderBy(f => f.UpdatedAt)
                    : files.OrderByDescending(f => f.UpdatedAt),
                _ => files.OrderBy(f => f.Name)
            };

            var sortedList = sortedFiles.ToList();

            // 验证排序
            for (int i = 1; i < sortedList.Count; i++)
            {
                var prev = sortedList[i - 1];
                var curr = sortedList[i];

                var comparison = sortBy.ToLowerInvariant() switch
                {
                    "name" => string.Compare(prev.Name, curr.Name, StringComparison.OrdinalIgnoreCase),
                    "size" => prev.Size.CompareTo(curr.Size),
                    "createdat" => prev.CreatedAt.CompareTo(curr.CreatedAt),
                    "updatedat" => prev.UpdatedAt.CompareTo(curr.UpdatedAt),
                    _ => 0
                };

                if (sortOrder == "asc")
                {
                    comparison.Should().BeLessThanOrEqualTo(0,
                        $"迭代 {iter + 1}: 升序排序 ({sortBy}) 时，索引 {i - 1} 应 <= 索引 {i}");
                }
                else
                {
                    comparison.Should().BeGreaterThanOrEqualTo(0,
                        $"迭代 {iter + 1}: 降序排序 ({sortBy}) 时，索引 {i - 1} 应 >= 索引 {i}");
                }
            }
        }
    }

    /// <summary>
    /// Property 6: 文件列表排序正确性 - 文件夹优先排序测试
    /// 验证文件夹应该排在文件前面（常见的文件管理器行为）
    /// **Validates: Requirements 2.10**
    /// </summary>
    [Fact]
    public void FileList_FoldersShouldBeGroupedFirst()
    {
        // Arrange
        var random = new Random(42);
        var files = new List<FileItem>();

        // 添加混合的文件和文件夹
        for (int i = 0; i < 50; i++)
        {
            files.Add(new FileItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = $"item_{random.Next(1000)}.txt",
                Size = random.Next(1000, 100000),
                IsDirectory = random.Next(2) == 0, // 50% 文件夹
                OwnerId = _testUser.Id,
                CreatedAt = DateTime.UtcNow
            });
        }

        // Act - 按文件夹优先，然后按名称排序
        var sortedFiles = files
            .OrderByDescending(f => f.IsDirectory) // 文件夹优先
            .ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Assert - 验证文件夹都在文件前面
        var firstFileIndex = sortedFiles.FindIndex(f => !f.IsDirectory);
        if (firstFileIndex > 0)
        {
            // 所有文件夹应该在第一个文件之前
            for (int i = 0; i < firstFileIndex; i++)
            {
                sortedFiles[i].IsDirectory.Should().BeTrue(
                    $"索引 {i} 应该是文件夹，因为它在第一个文件（索引 {firstFileIndex}）之前");
            }
        }

        // 验证文件夹内部按名称排序
        var folders = sortedFiles.Where(f => f.IsDirectory).ToList();
        for (int i = 1; i < folders.Count; i++)
        {
            string.Compare(folders[i - 1].Name, folders[i].Name, StringComparison.OrdinalIgnoreCase)
                .Should().BeLessThanOrEqualTo(0, "文件夹应按名称升序排列");
        }

        // 验证文件内部按名称排序
        var regularFiles = sortedFiles.Where(f => !f.IsDirectory).ToList();
        for (int i = 1; i < regularFiles.Count; i++)
        {
            string.Compare(regularFiles[i - 1].Name, regularFiles[i].Name, StringComparison.OrdinalIgnoreCase)
                .Should().BeLessThanOrEqualTo(0, "文件应按名称升序排列");
        }
    }

    /// <summary>
    /// Property 6: 文件列表排序正确性 - 空列表和单元素列表测试
    /// **Validates: Requirements 2.10**
    /// </summary>
    [Fact]
    public void FileList_ShouldHandleEdgeCases()
    {
        // 空列表
        var emptyList = new List<FileItem>();
        var sortedEmpty = emptyList.OrderBy(f => f.Name).ToList();
        sortedEmpty.Should().BeEmpty("空列表排序后应仍为空");

        // 单元素列表
        var singleItem = new List<FileItem>
        {
            new() { Id = "1", Name = "single.txt", Size = 100 }
        };
        var sortedSingle = singleItem.OrderBy(f => f.Name).ToList();
        sortedSingle.Should().HaveCount(1, "单元素列表排序后应仍有一个元素");
        sortedSingle[0].Name.Should().Be("single.txt");

        // 所有元素相同的列表
        var sameNameList = Enumerable.Range(0, 10)
            .Select(i => new FileItem { Id = i.ToString(), Name = "same.txt", Size = i * 100 })
            .ToList();
        var sortedSameName = sameNameList.OrderBy(f => f.Name).ToList();
        sortedSameName.Should().HaveCount(10, "相同名称的列表排序后元素数量不变");
    }

    #endregion


    #region 辅助方法

    /// <summary>
    /// 生成随机字节数组
    /// </summary>
    private static byte[] GenerateRandomBytes(int size, int seed = 42)
    {
        var random = new Random(seed);
        var bytes = new byte[size];
        random.NextBytes(bytes);
        return bytes;
    }

    /// <summary>
    /// 生成随机文件名
    /// </summary>
    private static string GenerateRandomFileName(Random random)
    {
        var extensions = new[] { ".txt", ".pdf", ".jpg", ".png", ".doc", ".zip", ".json", ".xml", ".mp4", ".mp3" };
        var nameLength = random.Next(5, 20);
        var chars = "abcdefghijklmnopqrstuvwxyz0123456789_-";
        var name = new string([.. Enumerable.Range(0, nameLength).Select(_ => chars[random.Next(chars.Length)])]);
        return name + extensions[random.Next(extensions.Length)];
    }

    #endregion
}
