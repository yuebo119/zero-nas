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
    /// 安全执行已有的 Task，捕获异常并调用自定义处理回调
    /// </summary>
    public static async void Observe(Task task, Action<Exception>? onError = null)
    {
        try
        {
            await task;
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

    /// <summary>
    /// 安全执行已有的 Task，捕获并记录异常（用于不需要 Task.Run 的场景）
    /// </summary>
    public static async void Observe(Task task, ILogger logger, string taskDescription = "background task")
    {
        try
        {
            await task;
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
