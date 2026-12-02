using Nexus.Core.Helpers;

namespace Nexus.Tests.Unit.Helpers;

public class UserOperationLockTests
{
    [Fact]
    public async Task Acquire_同一用户应串行执行()
    {
        var userId = $"user-{Guid.NewGuid():N}";
        var first = await UserOperationLock.AcquireAsync(userId);
        var secondEntered = false;
        var second = Task.Run(async () =>
        {
            using var _ = await UserOperationLock.AcquireAsync(userId);
            secondEntered = true;
        });

        await Task.Delay(100);
        Assert.False(secondEntered);
        first.Dispose();
        await second.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.True(secondEntered);
    }
}
