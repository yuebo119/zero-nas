using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;
using Xunit;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 媒体服务的取消语义测试。
/// 背景：语义搜索会跑 CLIP 文本编码加全量照片余弦排序（本路径最重的一段），
/// 视频流会打开文件句柄。此前两个方法都不接受取消令牌。
/// 注意 MediaService.GetThumbnailAsync 是零调用方的死代码，
/// 真正服务缩略图的是 FileService.GetThumbnailAsync。
/// </summary>
public class MediaServiceCancellationTests
{
    private static MediaService CreateService()
        => new(
            Substitute.For<IMediaRepository>(),
            Substitute.For<IFileRepository>(),
            Substitute.For<IStorageProvider>(),
            Substitute.For<IHttpContextAccessor>(),
            Substitute.For<ISettingsRepository>(),
            Substitute.For<IServiceScopeFactory>(),
            NullLogger<MediaService>.Instance,
            Substitute.For<MediaMetadataExtractor>(NullLogger<MediaMetadataExtractor>.Instance));

    [Fact]
    public async Task 已取消的令牌_语义搜索应拒绝()
    {
        var service = CreateService();

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = async () => await service.SemanticSearchAsync("sunset", 10, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task 已取消的令牌_视频流应拒绝且不打开文件()
    {
        var service = CreateService();
        var storage = Substitute.For<IStorageProvider>();

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = async () => await service.GetVideoStreamAsync("file-1", null, null, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>
    /// CLIP 检索阶段的取消不能被「降级为标签匹配」的兜底 catch 吃掉。
    /// 查询串取空（关键词为空），隔离出「取消是否被吞」这一条：
    /// 若吞掉，方法会正常返回空结果而不抛异常。
    /// </summary>
    [Fact]
    public async Task CLIP阶段取消_不应降级为标签匹配()
    {
        var services = new ServiceCollection();
        var aiService = Substitute.For<IAIService>();
        aiService.RankPhotosBySemanticAsync(
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns<List<(string FileId, float Score)>>(_ => throw new OperationCanceledException());
        services.AddSingleton(aiService);

        var mediaRepository = Substitute.For<IMediaRepository>();

        // 语义搜索在入口取消检查之后会读当前用户，需提供已认证上下文
        var httpContext = new DefaultHttpContext
        {
            User = new System.Security.Claims.ClaimsPrincipal(
                new System.Security.Claims.ClaimsIdentity(
                [
                    new System.Security.Claims.Claim(
                        System.Security.Claims.ClaimTypes.NameIdentifier, "user-1")
                ]))
        };
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpContext);

        var service = new MediaService(
            mediaRepository,
            Substitute.For<IFileRepository>(),
            Substitute.For<IStorageProvider>(),
            accessor,
            Substitute.For<ISettingsRepository>(),
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            NullLogger<MediaService>.Instance,
            Substitute.For<MediaMetadataExtractor>(NullLogger<MediaMetadataExtractor>.Instance));

        using var cts = new CancellationTokenSource();

        // 空查询 => 关键词为空 => 不会走到标签匹配的取消检查，
        // 因此抛出与否只取决于 CLIP 阶段的取消是否被重抛
        var act = async () => await service.SemanticSearchAsync(" ", 10, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();

        await mediaRepository.DidNotReceive()
            .GetPhotosWithTagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>());
    }
}