using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;
using Xunit;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 存储分析的取消语义测试。
/// 背景：这些方法原本不接受 CancellationToken（接口层也没有），客户端断开后
/// 全盘扫描与文件清理会继续跑完。加参数但不检查等于「收下就丢」，
/// 因此这里断言取消令牌确实会中止执行。
/// </summary>
public class StorageAnalyzerCancellationTests
{
    private static StorageAnalyzerService CreateService()
        => new(
            Substitute.For<IFileRepository>(),
            Substitute.For<IStorageProvider>(),
            NullLogger<StorageAnalyzerService>.Instance);

    private static (StorageAnalyzerService Service, IFileRepository Repository) CreateServiceWithRepository()
    {
        var repository = Substitute.For<IFileRepository>();
        return (new StorageAnalyzerService(
            repository,
            Substitute.For<IStorageProvider>(),
            NullLogger<StorageAnalyzerService>.Instance), repository);
    }

    [Fact]
    public async Task 已取消的令牌_扫描临时文件应立即中止()
    {
        var service = CreateService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // 用管理员视角（userId=null）保证进入系统临时目录扫描路径，
        // 否则普通用户存储根不存在时不会触发任何扫描，测不到取消语义。
        var act = async () => await service.GetTempFilesAsync(null, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task 已取消的令牌_清理操作应拒绝执行()
    {
        var service = CreateService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var request = new CleanupRequest
        {
            CleanDuplicates = false,
            CleanTempFiles = false,
            CleanCacheFiles = false
        };

        var act = async () => await service.CleanupAsync(request, "user-1", cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task 已取消的令牌_重复文件检测应在计算哈希前中止()
    {
        var service = CreateService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = async () => await service.GetDuplicateFilesAsync(null, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>
    /// 取消必须发生在读文件内容之前：命中大小相同的候选文件时，
    /// 逐文件计算 SHA256 是这一路径上最贵的操作。
    /// 这里用两个同大小的真实文件，断言取消时不会读到它们。
    /// </summary>
    [Fact]
    public async Task 已取消的令牌_同大小候选文件不应被读取()
    {
        var (service, repository) = CreateServiceWithRepository();

        var tempFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(tempFile, "0123456789");
            repository.GetAllFilesForDuplicateCheckAsync(Arg.Any<string?>())
                .Returns(
                [
                    new Core.Entities.FileItem
                    {
                        Id = "f1", Name = "a.txt", Path = "/a.txt",
                        PhysicalPath = tempFile, Size = 10, UpdatedAt = DateTime.UtcNow
                    },
                    new Core.Entities.FileItem
                    {
                        Id = "f2", Name = "b.txt", Path = "/b.txt",
                        PhysicalPath = tempFile, Size = 10, UpdatedAt = DateTime.UtcNow
                    }
                ]);

            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var act = async () => await service.GetDuplicateFilesAsync(null, cts.Token);

            await act.Should().ThrowAsync<OperationCanceledException>();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    /// <summary>
    /// 精确锁定「循环内」的取消检查：令牌在方法入口检查之后才被取消
    /// （由仓库替身在返回候选文件前触发）。若循环内没有检查，
    /// 会继续对真实文件计算 SHA256 并正常返回，用例即失败。
    /// </summary>
    [Fact]
    public async Task 候选文件取回后取消_应停止读取内容()
    {
        var (service, repository) = CreateServiceWithRepository();

        var tempFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(tempFile, "0123456789");

            using var cts = new CancellationTokenSource();
            List<Core.Entities.FileItem> candidates =
            [
                new() { Id = "f1", Name = "a.txt", Path = "/a.txt", PhysicalPath = tempFile, Size = 10, UpdatedAt = DateTime.UtcNow },
                new() { Id = "f2", Name = "b.txt", Path = "/b.txt", PhysicalPath = tempFile, Size = 10, UpdatedAt = DateTime.UtcNow }
            ];

            repository.GetAllFilesForDuplicateCheckAsync(Arg.Any<string?>())
                .Returns(_ =>
                {
                    // 模拟「客户端在数据取回后断开」
                    cts.Cancel();
                    return candidates;
                });

            var act = async () => await service.GetDuplicateFilesAsync(null, cts.Token);

            await act.Should().ThrowAsync<OperationCanceledException>();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task 未取消的令牌_空仓库查询不应抛出取消异常()
    {
        var service = CreateService();

        // 不取消时走正常路径（仓库替身返回空集合）——确认上面的用例不是因为别的原因抛异常
        var result = await service.GetDuplicateFilesAsync(null, CancellationToken.None);

        result.Should().NotBeNull();
    }
}