using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.AI;
using Nexus.Infrastructure.Jobs;
using NSubstitute;

namespace Nexus.Tests.Unit.AI;

/// <summary>
/// 待处理照片批次的通知归属锁定测试。
/// 回归背景（2026-10-24 审计 P2）：批处理是全库取待处理照片，旧实现用
/// pendingPhotos.First().OwnerId 代表整批，混批时会把他人新人物名称/封面
/// 推给第一个用户，完成数也只归属他。
/// </summary>
public class PhotoProcessingJobOwnerScopeTests
{
    private readonly IAIService _aiService = Substitute.For<IAIService>();
    private readonly IAIRepository _aiRepository = Substitute.For<IAIRepository>();
    private readonly IAIProcessingNotifier _notifier = Substitute.For<IAIProcessingNotifier>();

    private PhotoProcessingJob CreateJob() => new(
        NullLogger<PhotoProcessingJob>.Instance, _aiService, _aiRepository, _notifier);

    private static FileItem Photo(string id, string ownerId) => new()
    {
        Id = id,
        OwnerId = ownerId,
        Name = id + ".jpg",
        Path = id + ".jpg",
        PhysicalPath = $"users/{ownerId}/{id}.jpg",
        IsDirectory = false,
        Size = 10
    };

    [Fact]
    public async Task ProcessPendingPhotosAsync_ShouldScopeNotificationsPerOwner()
    {
        _aiService.IsPhotoProcessingAvailable.Returns(true);
        _aiRepository.GetPendingPhotosAsync(Arg.Any<int>()).Returns(Task.FromResult(new List<FileItem>
        {
            Photo("pa1", "user-a"),
            Photo("pa2", "user-a"),
            Photo("pb1", "user-b")
        }));
        _aiRepository.GetFacesByPhotoIdAsync(Arg.Any<string>())
            .Returns(Task.FromResult(new List<Face>()));
        _aiRepository.GetPersonCountByOwnerAsync("user-a").Returns(5);
        _aiRepository.GetPersonCountByOwnerAsync("user-b").Returns(3);

        await CreateJob().ProcessPendingPhotosAsync(10);

        // 开始通知：每个用户各自拿到本批属于自己的张数，而不是整批数量
        await _notifier.Received(1).NotifyProcessingStartedAsync("user-a", 2);
        await _notifier.Received(1).NotifyProcessingStartedAsync("user-b", 1);

        // 完成通知：本批处理数按所有者分别汇总
        await _notifier.Received(1).NotifyProcessingCompletedAsync("user-a", 2, 0, 5, 0);
        await _notifier.Received(1).NotifyProcessingCompletedAsync("user-b", 1, 0, 3, 0);
    }
}