using FluentAssertions;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Storage;

namespace Nexus.Tests.Unit.Storage;

/// <summary>
/// 存储提供者属性测试
/// 验证文件操作的正确性属性
/// </summary>
public class StorageProviderPropertyTests : IDisposable
{
    private readonly string _testRoot;
    private readonly LocalStorageProvider _storageProvider;
    private readonly IRecycleBin _mockRecycleBin;

    public StorageProviderPropertyTests()
    {
        // 创建临时测试目录
        _testRoot = Path.Combine(Path.GetTempPath(), "NexusStorageTests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_testRoot);

        // 创建 Mock 依赖
        var logger = Substitute.For<ILogger<LocalStorageProvider>>();
        _mockRecycleBin = Substitute.For<IRecycleBin>();

        _storageProvider = new LocalStorageProvider(logger, _mockRecycleBin);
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

    #region Property 24: 文件移动原子性

    /// <summary>
    /// Property 24: 文件移动原子性
    /// 对于任意文件移动操作，移动后源位置应不存在该文件，目标位置应存在该文件。
    /// **Validates: Requirements 2.7**
    /// </summary>
    [Theory]
    [InlineData("test.txt", "moved.txt")]
    [InlineData("document.pdf", "archive/document.pdf")]
    [InlineData("image.jpg", "photos/2024/image.jpg")]
    [InlineData("data.json", "backup/data.json")]
    public async Task FileMove_ShouldBeAtomic(string sourceFileName, string destFileName)
    {
        // Arrange
        var sourcePath = Path.Combine(_testRoot, sourceFileName);
        var destPath = Path.Combine(_testRoot, destFileName);
        var content = $"Test content for {sourceFileName}";

        // 确保源目录存在
        var sourceDir = Path.GetDirectoryName(sourcePath);
        if (!string.IsNullOrEmpty(sourceDir) && !Directory.Exists(sourceDir))
        {
            Directory.CreateDirectory(sourceDir);
        }

        await File.WriteAllTextAsync(sourcePath, content);

        // Act
        await _storageProvider.MoveAsync(sourcePath, destPath);

        // Assert
        File.Exists(sourcePath).Should().BeFalse("源文件应该不存在");
        File.Exists(destPath).Should().BeTrue("目标文件应该存在");
        (await File.ReadAllTextAsync(destPath)).Should().Be(content, "文件内容应该保持不变");
    }

    /// <summary>
    /// Property 24: 文件移动原子性 - 100 次随机迭代测试
    /// **Validates: Requirements 2.7**
    /// </summary>
    [Fact]
    public async Task FileMove_ShouldBeAtomic_100Iterations()
    {
        var random = new Random(42);
        var extensions = new[] { ".txt", ".pdf", ".jpg", ".png", ".doc", ".zip" };

        for (int i = 0; i < 100; i++)
        {
            // 生成随机文件名
            var sourceFileName = $"source_{i}_{random.Next(1000)}{extensions[random.Next(extensions.Length)]}";
            var destFileName = $"dest_{i}_{random.Next(1000)}{extensions[random.Next(extensions.Length)]}";

            var sourcePath = Path.Combine(_testRoot, sourceFileName);
            var destPath = Path.Combine(_testRoot, destFileName);

            // 生成随机内容
            var contentLength = random.Next(100, 10000);
            var content = new string('X', contentLength);

            await File.WriteAllTextAsync(sourcePath, content);

            // Act
            await _storageProvider.MoveAsync(sourcePath, destPath);

            // Assert
            File.Exists(sourcePath).Should().BeFalse($"迭代 {i + 1}: 源文件应该不存在");
            File.Exists(destPath).Should().BeTrue($"迭代 {i + 1}: 目标文件应该存在");
            (await File.ReadAllTextAsync(destPath)).Should().Be(content, $"迭代 {i + 1}: 文件内容应该保持不变");

            // 清理
            File.Delete(destPath);
        }
    }

    #endregion

    #region Property 25: 文件复制完整性

    /// <summary>
    /// Property 25: 文件复制完整性
    /// 对于任意文件复制操作，复制后源文件和目标文件内容应完全一致。
    /// **Validates: Requirements 2.8**
    /// </summary>
    [Theory]
    [InlineData("original.txt", "copy.txt", 1024)]
    [InlineData("document.pdf", "document_backup.pdf", 10240)]
    [InlineData("image.jpg", "image_copy.jpg", 102400)]
    [InlineData("small.txt", "small_copy.txt", 10)]
    public async Task FileCopy_ShouldPreserveContent(string sourceFileName, string destFileName, int contentSize)
    {
        // Arrange
        var sourcePath = Path.Combine(_testRoot, sourceFileName);
        var destPath = Path.Combine(_testRoot, destFileName);

        // 生成指定大小的内容
        var content = new byte[contentSize];
        new Random(42).NextBytes(content);
        await File.WriteAllBytesAsync(sourcePath, content);

        // Act
        await _storageProvider.CopyAsync(sourcePath, destPath);

        // Assert
        File.Exists(sourcePath).Should().BeTrue("源文件应该仍然存在");
        File.Exists(destPath).Should().BeTrue("目标文件应该存在");

        var sourceContent = await File.ReadAllBytesAsync(sourcePath);
        var destContent = await File.ReadAllBytesAsync(destPath);

        destContent.Should().BeEquivalentTo(sourceContent, "复制后的内容应该与源文件完全一致");
    }

    /// <summary>
    /// Property 25: 文件复制完整性 - 100 次随机迭代测试
    /// **Validates: Requirements 2.8**
    /// </summary>
    [Fact]
    public async Task FileCopy_ShouldPreserveContent_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            var sourcePath = Path.Combine(_testRoot, $"source_{i}.bin");
            var destPath = Path.Combine(_testRoot, $"dest_{i}.bin");

            // 生成随机大小的内容（100 字节到 100KB）
            var contentSize = random.Next(100, 100000);
            var content = new byte[contentSize];
            random.NextBytes(content);

            await File.WriteAllBytesAsync(sourcePath, content);

            // Act
            await _storageProvider.CopyAsync(sourcePath, destPath);

            // Assert
            var destContent = await File.ReadAllBytesAsync(destPath);
            destContent.Should().BeEquivalentTo(content, $"迭代 {i + 1}: 复制后的内容应该与源文件完全一致");

            // 清理
            File.Delete(sourcePath);
            File.Delete(destPath);
        }
    }

    /// <summary>
    /// Property 25: 文件复制完整性 - 进度回调测试
    /// **Validates: Requirements 2.8**
    /// </summary>
    [Fact]
    public async Task FileCopy_ShouldReportProgress()
    {
        // Arrange
        var sourcePath = Path.Combine(_testRoot, "large_file.bin");
        var destPath = Path.Combine(_testRoot, "large_file_copy.bin");

        // 创建一个较大的文件（1MB）
        var content = new byte[1024 * 1024];
        new Random(42).NextBytes(content);
        await File.WriteAllBytesAsync(sourcePath, content);

        var progressValues = new List<double>();
        // 用同步收集器：Progress<T> 会把回调投递到同步上下文/线程池，固定 Task.Delay 在 Linux CI 上存在时序竞态
        var progress = new SynchronousProgress(progressValues.Add);

        // Act
        await _storageProvider.CopyAsync(sourcePath, destPath, progress);

        // Assert
        progressValues.Should().NotBeEmpty("应该有进度回调");
        progressValues.Last().Should().BeApproximately(100, 1, "最终进度应该接近 100%");
    }

    private sealed class SynchronousProgress(Action<double> onReport) : IProgress<double>
    {
        public void Report(double value) => onReport(value);
    }

    #endregion

    #region Property 5: 回收站往返恢复

    /// <summary>
    /// Property 5: 回收站往返恢复
    /// 对于任意文件，删除后从回收站恢复，文件应回到原始位置且内容不变。
    /// **Validates: Requirements 4.1, 4.3**
    /// 
    /// 注意：此测试使用 Mock 回收站，验证调用逻辑
    /// </summary>
    [Theory]
    [InlineData("document.txt")]
    [InlineData("photo.jpg")]
    [InlineData("video.mp4")]
    [InlineData("archive.zip")]
    public async Task RecycleBin_ShouldBeCalledCorrectly(string fileName)
    {
        // Arrange
        var filePath = Path.Combine(_testRoot, fileName);
        var content = $"Content of {fileName}";
        await File.WriteAllTextAsync(filePath, content);

        // Act
        await _storageProvider.MoveToRecycleBinAsync(filePath);

        // Assert
        await _mockRecycleBin.Received(1).MoveToRecycleBinAsync(filePath);
    }

    /// <summary>
    /// Property 5: 回收站往返恢复 - 恢复调用测试
    /// **Validates: Requirements 4.1, 4.3**
    /// </summary>
    [Theory]
    [InlineData("/home/user/documents/file.txt")]
    [InlineData("C:\\Users\\test\\Documents\\file.pdf")]
    [InlineData("/var/data/backup.zip")]
    public async Task RecycleBinRestore_ShouldBeCalledCorrectly(string originalPath)
    {
        // Act
        await _storageProvider.RestoreFromRecycleBinAsync(originalPath);

        // Assert
        await _mockRecycleBin.Received(1).RestoreFromRecycleBinAsync(originalPath);
    }

    /// <summary>
    /// Property 5: 回收站往返恢复 - 100 次迭代测试
    /// **Validates: Requirements 4.1, 4.3**
    /// </summary>
    [Fact]
    public async Task RecycleBin_ShouldBeCalledCorrectly_100Iterations()
    {
        var random = new Random(42);
        var extensions = new[] { ".txt", ".pdf", ".jpg", ".png", ".doc", ".zip" };

        for (int i = 0; i < 100; i++)
        {
            var fileName = $"file_{i}{extensions[random.Next(extensions.Length)]}";
            var filePath = Path.Combine(_testRoot, fileName);
            var content = new string('X', random.Next(100, 1000));

            await File.WriteAllTextAsync(filePath, content);

            // Act
            await _storageProvider.MoveToRecycleBinAsync(filePath);

            // Assert
            await _mockRecycleBin.Received(1).MoveToRecycleBinAsync(filePath);

            // 重置 Mock 以便下次迭代
            _mockRecycleBin.ClearReceivedCalls();
        }
    }

    #endregion

    #region 文件保存和读取测试

    /// <summary>
    /// 验证文件保存和读取的往返一致性
    /// </summary>
    [Fact]
    public async Task SaveAndRead_ShouldPreserveContent_100Iterations()
    {
        var random = new Random(42);

        for (int i = 0; i < 100; i++)
        {
            var filePath = Path.Combine(_testRoot, $"file_{i}.bin");

            // 生成随机内容
            var contentSize = random.Next(100, 50000);
            var content = new byte[contentSize];
            random.NextBytes(content);

            // 保存
            using (var writeStream = new MemoryStream(content))
            {
                await _storageProvider.SaveAsync(filePath, writeStream);
            }

            // 读取并验证
            byte[] readContent;
            await using (var readStream = await _storageProvider.ReadAsync(filePath))
            {
                using var memoryStream = new MemoryStream();
                await readStream.CopyToAsync(memoryStream);
                readContent = memoryStream.ToArray();
            }

            // 验证
            readContent.Should().BeEquivalentTo(content, $"迭代 {i + 1}: 读取的内容应该与保存的内容一致");

            // 清理（流已关闭，可以安全删除）
            File.Delete(filePath);
        }
    }

    #endregion

    #region 磁盘空间测试

    /// <summary>
    /// 验证磁盘空间查询功能
    /// </summary>
    [Fact]
    public void DiskSpace_ShouldReturnValidValues()
    {
        // Act
        var freeSpace = _storageProvider.GetAvailableFreeSpace(_testRoot);
        var totalSpace = _storageProvider.GetTotalSpace(_testRoot);

        // Assert
        freeSpace.Should().BeGreaterThan(0, "可用空间应该大于 0");
        totalSpace.Should().BeGreaterThan(0, "总空间应该大于 0");
        freeSpace.Should().BeLessThanOrEqualTo(totalSpace, "可用空间应该小于等于总空间");
    }

    #endregion

    #region 永久删除测试

    /// <summary>
    /// 验证永久删除功能
    /// </summary>
    [Fact]
    public async Task Delete_ShouldRemoveFile()
    {
        // Arrange
        var filePath = Path.Combine(_testRoot, "to_delete.txt");
        await File.WriteAllTextAsync(filePath, "Content to delete");

        // Act
        await _storageProvider.DeleteAsync(filePath);

        // Assert
        File.Exists(filePath).Should().BeFalse("文件应该被删除");
    }

    /// <summary>
    /// 验证永久删除目录功能
    /// </summary>
    [Fact]
    public async Task Delete_ShouldRemoveDirectory()
    {
        // Arrange
        var dirPath = Path.Combine(_testRoot, "dir_to_delete");
        Directory.CreateDirectory(dirPath);
        await File.WriteAllTextAsync(Path.Combine(dirPath, "file1.txt"), "Content 1");
        await File.WriteAllTextAsync(Path.Combine(dirPath, "file2.txt"), "Content 2");

        // Act
        await _storageProvider.DeleteAsync(dirPath);

        // Assert
        Directory.Exists(dirPath).Should().BeFalse("目录应该被删除");
    }

    #endregion
}
