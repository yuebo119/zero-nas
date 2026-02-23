using Microsoft.Extensions.Logging;
using Moq;
using Nexus.Infrastructure.Jobs;

namespace Nexus.Tests.Jobs;

public class ChunkCleanupJobTests
{
    private readonly ChunkCleanupJob _job;

    public ChunkCleanupJobTests()
    {
        var logger = new Mock<ILogger<ChunkCleanupJob>>();
        _job = new ChunkCleanupJob(logger.Object);
    }

    [Fact]
    public async Task ExecuteAsync_临时目录不存在_正常完成()
    {
        // 默认 temp 目录下可能没有 nexus-chunks 目录
        // 任务应正常完成不抛异常
        await _job.ExecuteAsync();
    }

    [Fact]
    public async Task ExecuteAsync_多次执行_不抛异常()
    {
        await _job.ExecuteAsync();
        await _job.ExecuteAsync();
    }
}
