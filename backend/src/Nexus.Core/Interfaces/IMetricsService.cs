namespace Nexus.Core.Interfaces;

/// <summary>
/// 指标服务接口
/// 提供 HTTP 请求指标、业务指标、Hangfire 指标和 SignalR 指标的收集能力
/// 基于 System.Diagnostics.Metrics 实现，通过 OpenTelemetry 导出到 Prometheus
/// </summary>
public interface IMetricsService
{
    /// <summary>
    /// 记录 HTTP 请求指标
    /// 更新请求总数计数器、请求持续时间直方图和活跃请求数
    /// </summary>
    /// <param name="method">HTTP 方法（GET、POST 等）</param>
    /// <param name="path">请求路径模板（非具体路径，避免高基数）</param>
    /// <param name="statusCode">HTTP 响应状态码</param>
    /// <param name="durationMs">请求持续时间（毫秒）</param>
    void RecordHttpRequest(string method, string path, int statusCode, double durationMs);

    /// <summary>
    /// 递增当前活跃 HTTP 请求数
    /// 在请求开始时调用
    /// </summary>
    void IncrementActiveRequests();

    /// <summary>
    /// 递减当前活跃 HTTP 请求数
    /// 在请求结束时调用（必须在 finally 块中确保执行）
    /// </summary>
    void DecrementActiveRequests();

    /// <summary>
    /// 递增文件操作计数器
    /// </summary>
    /// <param name="operation">操作类型：upload、download、delete</param>
    void IncrementFileOperation(string operation);

    /// <summary>
    /// 设置当前活跃用户会话数
    /// </summary>
    /// <param name="count">活跃会话数</param>
    void SetActiveUserSessions(int count);

    /// <summary>
    /// 设置当前存储使用量（字节）
    /// </summary>
    /// <param name="bytes">存储使用量（字节）</param>
    void SetStorageUsedBytes(long bytes);

    /// <summary>
    /// 设置 Hangfire 任务队列深度
    /// </summary>
    /// <param name="queue">队列名称</param>
    /// <param name="depth">队列深度</param>
    void SetHangfireQueueDepth(string queue, int depth);

    /// <summary>
    /// 设置 Hangfire 任务状态计数
    /// </summary>
    /// <param name="status">任务状态（如 Enqueued、Processing、Succeeded、Failed）</param>
    /// <param name="count">该状态的任务数量</param>
    void SetHangfireJobStatus(string status, int count);

    /// <summary>
    /// 设置 SignalR 当前连接数
    /// </summary>
    /// <param name="hub">Hub 名称</param>
    /// <param name="count">连接数</param>
    void SetSignalRConnections(string hub, int count);

    /// <summary>
    /// 递增 SignalR 消息计数器
    /// </summary>
    /// <param name="hub">Hub 名称</param>
    /// <param name="direction">消息方向：send 或 receive</param>
    void IncrementSignalRMessages(string hub, string direction);
}
