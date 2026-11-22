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

    [Fact]
    public void ImageDecodeGuard_WithDecompressionBombHeader_ShouldReject()
    {
        // 几十字节的 PNG 头声明 20000×20000（400MP）：解码前必须拒收，
        // 否则全图解码会按像素分配 RGBA 缓冲（约 1.6GB）
        ImageDecodeGuard.IsWithinLimit(BuildPngHeader(20000, 20000)).Should().BeFalse();
    }

    [Fact]
    public void ImageDecodeGuard_AtPixelLimit_ShouldAcceptAndOnePixelsOverShouldReject()
    {
        var atLimit = (int)(ImageDecodeGuard.MaxPixels / 2000); // 40_000 × 2000 = 80MP
        ImageDecodeGuard.IsWithinLimit(BuildPngHeader(atLimit, 2000)).Should().BeTrue();
        ImageDecodeGuard.IsWithinLimit(BuildPngHeader(atLimit + 1, 2000)).Should().BeFalse();
    }

    /// <summary>
    /// 构造只含签名 + IHDR（+ IEND）的 PNG：足够让 Identify 读出宽高，但几乎没有像素数据。
    /// </summary>
    private static byte[] BuildPngHeader(int width, int height)
    {
        var bytes = new List<byte> { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        var ihdrData = new List<byte>();
        ihdrData.AddRange(BigEndian(width));
        ihdrData.AddRange(BigEndian(height));
        ihdrData.AddRange([8, 6, 0, 0, 0]); // 8bit、RGBA、deflate、默认滤波、无隔行
        AppendChunk(bytes, "IHDR", ihdrData);
        AppendChunk(bytes, "IEND", []);

        return [.. bytes];
    }

    private static byte[] BigEndian(int value) =>
        [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];

    private static void AppendChunk(List<byte> target, string type, List<byte> data)
    {
        target.AddRange(BigEndian(data.Count));
        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        target.AddRange(typeBytes);
        target.AddRange(data);
        target.AddRange(BigEndian((int)Crc32([.. typeBytes, .. data])));
    }

    private static uint Crc32(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return crc ^ 0xFFFFFFFFu;
    }
}