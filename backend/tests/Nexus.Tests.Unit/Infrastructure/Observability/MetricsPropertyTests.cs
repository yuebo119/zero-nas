using System.Diagnostics.Metrics;
using Microsoft.Extensions.Options;
using Nexus.Core.Configuration;
using Nexus.Infrastructure.Observability;

namespace Nexus.Tests.Unit.Infrastructure.Observability;

/// <summary>
/// MetricsService Property-Based 测试
/// 使用 FsCheck 验证指标服务的核心正确性属性
/// </summary>
public class MetricsPropertyTests
{
    /// <summary>
    /// 可用的 HTTP 方法列表
    /// </summary>
    private static readonly string[] HttpMethods = ["GET", "POST", "PUT", "DELETE", "PATCH"];

    /// <summary>
    /// 可用的请求路径列表
    /// </summary>
    private static readonly string[] Paths =
    [
        "/api/v1/files",
        "/api/v1/users",
        "/api/v1/auth",
        "/api/v1/settings",
        "/api/v1/shares"
    ];

    /// <summary>
    /// 可用的 HTTP 状态码列表
    /// </summary>
    private static readonly int[] StatusCodes = [200, 201, 400, 401, 404, 500];

    /// <summary>
    /// 可用的文件操作类型列表
    /// </summary>
    private static readonly string[] FileOperations = ["upload", "download", "delete"];

    #region Property 3: HTTP 请求指标一致性

    /// <summary>
    /// Property 3: HTTP 请求指标一致性
    /// 使用 FsCheck 生成随机的 HTTP 方法/路径/状态码组合，
    /// 调用 RecordHttpRequest N 次，验证计数器值为 N。
    /// **Validates: Requirements 2.2**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool HTTP请求指标计数应与调用次数一致(
        byte methodIdx, byte pathIdx, byte statusIdx, byte rawCount)
    {
        // 将随机 byte 映射到合法值
        var method = HttpMethods[methodIdx % HttpMethods.Length];
        var path = Paths[pathIdx % Paths.Length];
        var statusCode = StatusCodes[statusIdx % StatusCodes.Length];

        // 调用次数限制在 1-50 范围内
        var count = (rawCount % 50) + 1;

        // 每次测试使用唯一的 Meter 名称，避免跨测试干扰
        var meterName = $"pbt-http-{Guid.NewGuid():N}";
        var options = Options.Create(new ObservabilityOptions { ServiceName = meterName });
        using var service = new MetricsService(options);

        // 创建 MeterListener 监听 nexus_http_requests_total
        long capturedValue = 0;
        using var listener = new MeterListener();

        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Name == "nexus_http_requests_total" && instrument.Meter.Name == meterName)
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };

        listener.SetMeasurementEventCallback<long>((instrument, measurement, tags, state) =>
        {
            Interlocked.Add(ref capturedValue, measurement);
        });

        listener.Start();

        // 调用 RecordHttpRequest N 次
        for (var i = 0; i < count; i++)
        {
            service.RecordHttpRequest(method, path, statusCode, Random.Shared.NextDouble() * 1000);
        }

        // 验证计数器值为 N
        return Interlocked.Read(ref capturedValue) == count;
    }

    /// <summary>
    /// Property 3: 混合不同 HTTP 方法/路径/状态码的请求，总计数应一致
    /// **Validates: Requirements 2.2**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool 混合HTTP请求的总计数应与调用次数一致(byte[] rawRequests)
    {
        if (rawRequests == null || rawRequests.Length == 0)
            return true;

        // 限制请求数量在合理范围内（1-50）
        var requestCount = Math.Min(rawRequests.Length, 50);

        var meterName = $"pbt-http-mix-{Guid.NewGuid():N}";
        var options = Options.Create(new ObservabilityOptions { ServiceName = meterName });
        using var service = new MetricsService(options);

        long capturedValue = 0;
        using var listener = new MeterListener();

        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Name == "nexus_http_requests_total" && instrument.Meter.Name == meterName)
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };

        listener.SetMeasurementEventCallback<long>((instrument, measurement, tags, state) =>
        {
            Interlocked.Add(ref capturedValue, measurement);
        });

        listener.Start();

        // 使用随机 byte 生成不同的请求参数组合
        for (var i = 0; i < requestCount; i++)
        {
            var b = rawRequests[i];
            var method = HttpMethods[b % HttpMethods.Length];
            var path = Paths[(b / 5) % Paths.Length];
            var statusCode = StatusCodes[(b / 25) % StatusCodes.Length];
            service.RecordHttpRequest(method, path, statusCode, 100.0);
        }

        return Interlocked.Read(ref capturedValue) == requestCount;
    }

    #endregion

    #region Property 4: 业务指标递增正确性

    /// <summary>
    /// Property 4: 业务指标递增正确性
    /// 使用 FsCheck 生成随机的操作类型和次数 N，
    /// 调用 IncrementFileOperation N 次，验证计数器递增 N。
    /// **Validates: Requirements 2.4**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool 文件操作计数应与调用次数一致(byte operationIdx, byte rawCount)
    {
        // 将随机 byte 映射到合法的操作类型
        var operation = FileOperations[operationIdx % FileOperations.Length];

        // 调用次数限制在 1-50 范围内
        var count = (rawCount % 50) + 1;

        var meterName = $"pbt-file-{Guid.NewGuid():N}";
        var options = Options.Create(new ObservabilityOptions { ServiceName = meterName });
        using var service = new MetricsService(options);

        long capturedValue = 0;
        using var listener = new MeterListener();

        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Name == "nexus_file_operations_total" && instrument.Meter.Name == meterName)
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };

        listener.SetMeasurementEventCallback<long>((instrument, measurement, tags, state) =>
        {
            Interlocked.Add(ref capturedValue, measurement);
        });

        listener.Start();

        // 调用 IncrementFileOperation N 次
        for (var i = 0; i < count; i++)
        {
            service.IncrementFileOperation(operation);
        }

        // 验证计数器值为 N
        return Interlocked.Read(ref capturedValue) == count;
    }

    /// <summary>
    /// Property 4: 混合不同操作类型的递增，总计数应一致
    /// **Validates: Requirements 2.4**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool 混合文件操作的总计数应与调用次数一致(byte[] rawOperations)
    {
        if (rawOperations == null || rawOperations.Length == 0)
            return true;

        // 限制操作数量在合理范围内（1-50）
        var operationCount = Math.Min(rawOperations.Length, 50);

        var meterName = $"pbt-file-mix-{Guid.NewGuid():N}";
        var options = Options.Create(new ObservabilityOptions { ServiceName = meterName });
        using var service = new MetricsService(options);

        long capturedValue = 0;
        using var listener = new MeterListener();

        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Name == "nexus_file_operations_total" && instrument.Meter.Name == meterName)
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };

        listener.SetMeasurementEventCallback<long>((instrument, measurement, tags, state) =>
        {
            Interlocked.Add(ref capturedValue, measurement);
        });

        listener.Start();

        // 使用随机 byte 生成不同的操作类型
        for (var i = 0; i < operationCount; i++)
        {
            var operation = FileOperations[rawOperations[i] % FileOperations.Length];
            service.IncrementFileOperation(operation);
        }

        return Interlocked.Read(ref capturedValue) == operationCount;
    }

    #endregion
}
