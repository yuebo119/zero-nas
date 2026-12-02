using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;

namespace Nexus.Tests.Unit.Services;

public class ChunkQuotaReservationsTests
{
    [Fact]
    public async Task 同一FileId不同用户不得复用预留()
    {
        var quota = Substitute.For<IQuotaService>();
        quota.TryReserveStorageAsync(Arg.Any<string>(), Arg.Any<long>()).Returns(true);

        Assert.True(await ChunkQuotaReservations.TryReserveAsync("f1", "u1", 10, quota));
        Assert.True(await ChunkQuotaReservations.TryReserveAsync("f1", "u2", 10, quota));
        await quota.Received(2).TryReserveStorageAsync(Arg.Any<string>(), 10);

        await ChunkQuotaReservations.ReleaseAsync("f1", "u1", quota);
        await ChunkQuotaReservations.ReleaseAsync("f1", "u2", quota);
    }

    [Fact]
    public async Task 同一任务大小变化应先释放旧预留再重新预留()
    {
        var quota = Substitute.For<IQuotaService>();
        quota.TryReserveStorageAsync("u1", Arg.Any<long>()).Returns(true);
        Assert.True(await ChunkQuotaReservations.TryReserveAsync("f1", "u1", 10, quota));

        Assert.True(await ChunkQuotaReservations.TryReserveAsync("f1", "u1", 100, quota));

        await quota.Received(1).ReleaseStorageReservationAsync("u1", 10);
        await quota.Received(1).TryReserveStorageAsync("u1", 100);
        await ChunkQuotaReservations.ReleaseAsync("f1", "u1", quota);
    }
}
