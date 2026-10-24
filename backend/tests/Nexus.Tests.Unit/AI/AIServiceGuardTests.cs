using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.AI;
using NSubstitute;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Nexus.Tests.Unit.AI;

/// <summary>
/// AI 图像处理护栏锁定测试：
/// - 聚类只与该用户已有的人物比对，新人物归该用户（此前用全库人物 + OwnerId="system"）
/// - 解码前先看像素数，超大图（解压炸弹）直接拒收而不是全图解码
/// </summary>
public class AIServiceGuardTests
{
    private static AIService CreateService(IAIRepository repository) => new(
        NullLogger<AIService>.Instance,
        Substitute.For<OnnxModelManager>(NullLogger<OnnxModelManager>.Instance),
        repository,
        Substitute.For<IOcrService>(),
        Substitute.For<IFileRepository>());

    private static FaceEmbedding Face(string photoId, float[] embedding) => new(photoId, embedding);

    [Fact]
    public async Task ClusterFacesAsync_ShouldCreatePersonUnderCallersOwner()
    {
        var repository = Substitute.For<IAIRepository>();
        repository.GetPersonsByOwnerWithEmbeddingAsync("user-1", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new List<Person>()));
        repository.AddPersonAsync(Arg.Any<Person>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var service = CreateService(repository);
        var embedding = new float[] { 1f, 0f, 0f, 0f };
        var faces = new List<FaceEmbedding>
        {
            Face("photo-1", embedding),
            Face("photo-1", embedding),
            Face("photo-1", embedding),
            Face("photo-2", embedding)
        };

        await service.ClusterFacesAsync(faces, "user-1");

        // 人物归属必须是调用者，且比对范围限定在该用户的人物集合内
        await repository.Received(1).AddPersonAsync(
            Arg.Is<Person>(p => p.OwnerId == "user-1"), Arg.Any<CancellationToken>());
        await repository.Received(1).GetPersonsByOwnerWithEmbeddingAsync("user-1", Arg.Any<CancellationToken>());
        await repository.DidNotReceive().GetAllPersonsWithEmbeddingAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void ImageDecodeGuard_WithEmptyOrGarbage_ShouldReject()
    {
        ImageDecodeGuard.IsWithinLimit([]).Should().BeFalse();
        ImageDecodeGuard.IsWithinLimit([1, 2, 3, 4, 5]).Should().BeFalse();
    }

    [Fact]
    public void ImageDecodeGuard_WithNormalPng_ShouldAccept()
    {
        using var image = new Image<Rgb24>(64, 64);
        using var ms = new MemoryStream();
        image.SaveAsPng(ms);

        ImageDecodeGuard.IsWithinLimit(ms.ToArray()).Should().BeTrue();
    }
}