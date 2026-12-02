using Nexus.Core.DTOs;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 备份进度服务接口
/// 用于管理和跟踪备份/恢复任务的实时进度
/// 需求: 3.1, 3.2, 3.3, 3.4
/// </summary>
public interface IBackupProgressService
{
    /// <summary>
    /// 获取指定任务的进度信息
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    /// <returns>备份进度信息，如果任务不存在则返回 null</returns>
    BackupProgressDto? GetProgress(string taskId);
    
    /// <summary>
    /// 更新任务进度
    /// </summary>
    /// <param name="progress">进度信息</param>
    void UpdateProgress(BackupProgressDto progress);
    
    /// <summary>
    /// 开始跟踪新任务
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    /// <param name="planId">备份计划 ID</param>
    /// <param name="planName">备份计划名称</param>
    /// <param name="totalFiles">总文件数</param>
    /// <param name="totalSize">总大小（字节）</param>
    void StartTracking(string taskId, string planId, string planName, int totalFiles, long totalSize);
    
    /// <summary>
    /// 停止跟踪任务
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    void StopTracking(string taskId);

    /// <summary>
    /// 标记终态并释放取消令牌，保留最终进度供客户端读取。
    /// </summary>
    void CompleteTracking(string taskId, BackupStatus status, string? errorMessage = null);
    
    /// <summary>
    /// 获取所有正在运行的任务
    /// </summary>
    /// <returns>运行中任务列表</returns>
    List<RunningTaskDto> GetRunningTasks();
    
    /// <summary>
    /// 检查任务是否正在运行
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    /// <returns>是否正在运行</returns>
    bool IsTaskRunning(string taskId);
    
    /// <summary>
    /// 标记任务为已取消
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    void MarkAsCancelled(string taskId);
    
    /// <summary>
    /// 检查任务是否已被取消
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    /// <returns>是否已取消</returns>
    bool IsCancellationRequested(string taskId);
    
    /// <summary>
    /// 获取任务的取消令牌
    /// </summary>
    /// <param name="taskId">任务 ID</param>
    /// <returns>取消令牌，如果任务不存在则返回 CancellationToken.None</returns>
    CancellationToken GetCancellationToken(string taskId);
}
