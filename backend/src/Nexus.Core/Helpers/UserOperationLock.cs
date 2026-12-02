using System.Collections.Concurrent;

namespace Nexus.Core.Helpers;

/// <summary>
/// 用户级写操作闸门。删除用户时独占该用户的写请求，确保在途请求结束后
/// 才执行清理，后续已认证但排队的请求会重新检查账号状态并被拒绝。
/// </summary>
public static class UserOperationLock
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new(StringComparer.Ordinal);

    public static async Task<IDisposable> AcquireAsync(string userId, CancellationToken ct = default)
    {
        var gate = Gates.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        return new Releaser(gate);
    }

    private sealed class Releaser(SemaphoreSlim gate) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                gate.Release();
            }
        }
    }
}
