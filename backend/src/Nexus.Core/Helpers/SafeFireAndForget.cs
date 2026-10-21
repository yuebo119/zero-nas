using Microsoft.Extensions.Logging;

namespace Nexus.Core.Helpers;

/// <summary>
/// 安全的 Fire-and-Forget 辅助方法
/// 确保后台任务的异常被正确记录而非被 GC 吞掉
/// </summary>
public static class SafeFireAndForget
{
    /// <summary>
    /// 安全执行异步任务，捕获并记录异常
    /// </summary>
    public static void Run(Func<Task> action, ILogger logger, string taskDescription = "background task")
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await action();
            }
            catch (OperationCanceledException)
            {
                // 取消是正常流程，不记录为错误
                logger.LogDebug("后台任务已取消: {TaskDescription}", taskDescription);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "后台任务失败: {TaskDescription}", taskDescription);
            }
        });
    }

    /// <summary>
    /// 安全执行已有的 Task，捕获异常并调用自定义处理回调。
    /// 刻意不写成 async void：async void 的异常无法被调用方观察，
    /// 一旦在 await 之外抛出就会沿着 SynchronizationContext 冲垮进程。
    /// 这里改用异步局部函数包住全部异常边界，方法本身保持 void 语义（fire-and-forget）。
    /// </summary>
    public static void Observe(Task task, Action<Exception>? onError = null)
    {
        _ = ObserveAsync(task);

        async Task ObserveAsync(Task inner)
        {
            try
            {
                await inner;
            }
            catch (OperationCanceledException)
            {
                // 取消是正常流程
            }
            catch (Exception ex)
            {
                onError?.Invoke(ex);
            }
        }
    }

    /// <summary>
    /// 安全执行已有的 Task，捕获并记录异常（用于不需要 Task.Run 的场景）
    /// </summary>
    public static void Observe(Task task, ILogger logger, string taskDescription = "background task")
    {
        _ = ObserveAsync(task);

        async Task ObserveAsync(Task inner)
        {
            try
            {
                await inner;
            }
            catch (OperationCanceledException)
            {
                logger.LogDebug("后台任务已取消: {TaskDescription}", taskDescription);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "后台任务失败: {TaskDescription}", taskDescription);
            }
        }
    }
}
