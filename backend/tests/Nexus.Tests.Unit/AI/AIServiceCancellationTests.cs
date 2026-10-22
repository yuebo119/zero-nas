using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.AI;
using NSubstitute;
using Xunit;

namespace Nexus.Tests.Unit.AI;

/// <summary>
/// AI 照片处理的取消语义测试。
/// 背景：ProcessNewPhotoAsync 原有 catch(Exception) 会把取消异常当成「处理失败」
/// 记录下来然后正常返回，端点因此把中止当成「处理完成」。这条测试锁定取消必须外抛。
/// 模型下载不在范围内：它是后台任务，接口已返回「下载已开始」，
/// 用请求取消去杀下载是错的。
/// </summary>
public class AIServiceCancellationTests
{
    private static AIService CreateService()
    {
        var modelManager = Substitute.For<OnnxModelManager>(NullLogger<OnnxModelManager>.Instance);
        return new AIService(
            NullLogger<AIService>.Instance,
            modelManager,
            Substitute.For<IAIRepository>(),
            Substitute.For<IOcrService>(),
            Substitute.For<IFileRepository>());
    }

    [Fact]
    public async Task 已取消的令牌_照片处理应抛出取消异常()
    {
        var service = CreateService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = async () => await service.ProcessNewPhotoAsync("file-1", cts.Token);

        // 关键语义：取消必须外抛，不能被内部的 catch(Exception) 吃掉
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task 已取消的令牌_单张OCR应抛出取消异常()
    {
        var service = CreateService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = async () => await service.RunOcrForPhotoAsync("file-1", cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}