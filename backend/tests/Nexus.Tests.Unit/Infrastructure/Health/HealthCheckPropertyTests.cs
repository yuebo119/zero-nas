using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace Nexus.Tests.Unit.Infrastructure.Health;

/// <summary>
/// 健康检查 Property-Based 测试
/// 使用 FsCheck 验证健康检查系统的核心正确性属性
/// </summary>
public class HealthCheckPropertyTests
{
    /// <summary>
    /// 五个健康检查组件的名称，与实际注册名称一致
    /// </summary>
    private static readonly string[] ComponentNames =
    [
        "sqlite",
        "hangfire",
        "signalr",
        "disk-space",
        "ai-model"
    ];

    /// <summary>
    /// 所有合法的 HealthStatus 值
    /// </summary>
    private static readonly HealthStatus[] ValidStatuses =
    [
        HealthStatus.Healthy,
        HealthStatus.Degraded,
        HealthStatus.Unhealthy
    ];

    #region Property 1: 健康检查报告组件完整性

    /// <summary>
    /// Property 1: 健康检查报告组件完整性
    /// 对任意 5 个随机 HealthStatus 值的组合，注册到 HealthCheckService 后，
    /// 报告 SHALL 包含所有 5 个组件，且每个组件的状态值为合法的 HealthStatus。
    /// **Validates: Requirements 1.5**
    /// </summary>
    [Property(MaxTest = 100)]
    public void 报告应包含所有五个组件且状态值合法(byte s0, byte s1, byte s2, byte s3, byte s4)
    {
        // 将随机 byte 映射到合法的 HealthStatus（0=Healthy, 1=Degraded, 2=Unhealthy）
        var statuses = new[]
        {
            ValidStatuses[s0 % 3],
            ValidStatuses[s1 % 3],
            ValidStatuses[s2 % 3],
            ValidStatuses[s3 % 3],
            ValidStatuses[s4 % 3]
        };

        // 构建 HealthReport
        var entries = new Dictionary<string, HealthReportEntry>();
        for (var i = 0; i < ComponentNames.Length; i++)
        {
            entries[ComponentNames[i]] = new HealthReportEntry(
                status: statuses[i],
                description: $"测试组件 {ComponentNames[i]}",
                duration: TimeSpan.FromMilliseconds(Random.Shared.Next(1, 500)),
                exception: null,
                data: null,
                tags: null);
        }

        var report = new HealthReport(entries, TimeSpan.FromSeconds(1));

        // 验证：报告包含所有 5 个组件
        report.Entries.Should().HaveCount(5);

        foreach (var name in ComponentNames)
        {
            report.Entries.Should().ContainKey(name,
                $"报告应包含组件 '{name}'");
        }

        // 验证：每个组件的状态值为合法的 HealthStatus
        foreach (var entry in report.Entries.Values)
        {
            ValidStatuses.Should().Contain(entry.Status,
                "组件状态值应为 Healthy、Degraded 或 Unhealthy 之一");
        }
    }


    /// <summary>
    /// Property 1: 使用真实的 HealthCheckService 验证组件完整性
    /// 注册 5 个 mock IHealthCheck 到 DI 容器，通过 HealthCheckService 执行检查，
    /// 验证返回的 HealthReport 包含所有 5 个组件且状态值合法。
    /// **Validates: Requirements 1.5**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool 通过HealthCheckService验证报告包含所有组件(byte s0, byte s1, byte s2, byte s3, byte s4)
    {
        // 将随机 byte 映射到合法的 HealthStatus
        var statuses = new[]
        {
            ValidStatuses[s0 % 3],
            ValidStatuses[s1 % 3],
            ValidStatuses[s2 % 3],
            ValidStatuses[s3 % 3],
            ValidStatuses[s4 % 3]
        };

        // 构建 ServiceCollection 并注册必要的依赖和 5 个 mock 健康检查
        var services = new ServiceCollection();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.None));
        var builder = services.AddHealthChecks();

        for (var i = 0; i < ComponentNames.Length; i++)
        {
            var status = statuses[i];
            var name = ComponentNames[i];

            builder.Add(new HealthCheckRegistration(
                name: name,
                factory: _ => new StubHealthCheck(status, $"组件 {name} 状态: {status}"),
                failureStatus: null,
                tags: null));
        }

        using var provider = services.BuildServiceProvider();
        var healthCheckService = provider.GetRequiredService<HealthCheckService>();

        // 同步执行健康检查（FsCheck 3.x [Property] 不支持 async）
        var report = healthCheckService.CheckHealthAsync().GetAwaiter().GetResult();

        // 验证：报告包含所有 5 个组件且状态值合法
        if (report.Entries.Count != 5)
            return false;

        foreach (var name in ComponentNames)
        {
            if (!report.Entries.ContainsKey(name))
                return false;
        }

        foreach (var entry in report.Entries.Values)
        {
            if (entry.Status != HealthStatus.Healthy &&
                entry.Status != HealthStatus.Degraded &&
                entry.Status != HealthStatus.Unhealthy)
                return false;
        }

        return true;
    }

    #endregion

    #region Property 2: 健康状态聚合正确性

    /// <summary>
    /// Property 2: 健康状态聚合正确性
    /// 对任意一组组件健康检查结果：
    /// - 有 Unhealthy → 整体 Unhealthy
    /// - 无 Unhealthy 有 Degraded → 整体 Degraded
    /// - 全 Healthy → 整体 Healthy
    /// **Validates: Requirements 1.6**
    /// </summary>
    [Property(MaxTest = 100)]
    public void 聚合状态应遵循最差状态优先规则(byte[] rawStatuses)
    {
        // 确保至少有 1 个元素
        if (rawStatuses == null || rawStatuses.Length == 0)
            return;

        var statuses = rawStatuses.Select(b => ValidStatuses[b % 3]).ToArray();

        // 构建 HealthReport
        var entries = new Dictionary<string, HealthReportEntry>();
        for (var i = 0; i < statuses.Length; i++)
        {
            entries[$"component-{i}"] = new HealthReportEntry(
                status: statuses[i],
                description: null,
                duration: TimeSpan.FromMilliseconds(1),
                exception: null,
                data: null,
                tags: null);
        }

        var report = new HealthReport(entries, TimeSpan.FromSeconds(1));

        // 计算期望的聚合状态
        var expectedStatus = ComputeExpectedAggregateStatus(statuses);

        // 验证 HealthReport.Status 的聚合结果
        report.Status.Should().Be(expectedStatus,
            $"给定状态 [{string.Join(", ", statuses)}]，聚合结果应为 {expectedStatus}");
    }

    /// <summary>
    /// Property 2: 使用真实的 HealthCheckService 验证聚合正确性
    /// **Validates: Requirements 1.6**
    /// </summary>
    [Property(MaxTest = 100)]
    public bool 通过HealthCheckService验证聚合状态正确性(byte s0, byte s1, byte s2, byte s3, byte s4)
    {
        var statuses = new[]
        {
            ValidStatuses[s0 % 3],
            ValidStatuses[s1 % 3],
            ValidStatuses[s2 % 3],
            ValidStatuses[s3 % 3],
            ValidStatuses[s4 % 3]
        };

        // 构建 ServiceCollection 并注册必要的依赖和 5 个 mock 健康检查
        var services = new ServiceCollection();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.None));
        var builder = services.AddHealthChecks();

        for (var i = 0; i < ComponentNames.Length; i++)
        {
            var status = statuses[i];
            var name = ComponentNames[i];

            builder.Add(new HealthCheckRegistration(
                name: name,
                factory: _ => new StubHealthCheck(status, $"组件 {name}"),
                failureStatus: null,
                tags: null));
        }

        using var provider = services.BuildServiceProvider();
        var healthCheckService = provider.GetRequiredService<HealthCheckService>();

        // 同步执行健康检查
        var report = healthCheckService.CheckHealthAsync().GetAwaiter().GetResult();

        // 计算期望的聚合状态并验证
        var expectedStatus = ComputeExpectedAggregateStatus(statuses);
        return report.Status == expectedStatus;
    }

    /// <summary>
    /// Property 2: 全 Healthy 输入应产生 Healthy 聚合结果
    /// **Validates: Requirements 1.6**
    /// </summary>
    [Property(MaxTest = 100)]
    public void 全Healthy输入应聚合为Healthy(PositiveInt count)
    {
        // 限制数组长度在合理范围内
        var length = (count.Get % 20) + 1;
        var statuses = Enumerable.Repeat(HealthStatus.Healthy, length).ToArray();

        var entries = new Dictionary<string, HealthReportEntry>();
        for (var i = 0; i < statuses.Length; i++)
        {
            entries[$"component-{i}"] = new HealthReportEntry(
                status: statuses[i],
                description: null,
                duration: TimeSpan.FromMilliseconds(1),
                exception: null,
                data: null,
                tags: null);
        }

        var report = new HealthReport(entries, TimeSpan.FromSeconds(1));

        report.Status.Should().Be(HealthStatus.Healthy,
            "所有组件都为 Healthy 时，聚合结果应为 Healthy");
    }

    /// <summary>
    /// Property 2: 包含 Unhealthy 的输入应聚合为 Unhealthy
    /// **Validates: Requirements 1.6**
    /// </summary>
    [Property(MaxTest = 100)]
    public void 包含Unhealthy应聚合为Unhealthy(byte[] otherStatuses)
    {
        if (otherStatuses == null || otherStatuses.Length == 0)
            return;

        // 确保至少有一个 Unhealthy
        var statuses = otherStatuses
            .Select(b => ValidStatuses[b % 3])
            .Append(HealthStatus.Unhealthy)
            .ToArray();

        var entries = new Dictionary<string, HealthReportEntry>();
        for (var i = 0; i < statuses.Length; i++)
        {
            entries[$"component-{i}"] = new HealthReportEntry(
                status: statuses[i],
                description: null,
                duration: TimeSpan.FromMilliseconds(1),
                exception: null,
                data: null,
                tags: null);
        }

        var report = new HealthReport(entries, TimeSpan.FromSeconds(1));

        report.Status.Should().Be(HealthStatus.Unhealthy,
            "包含 Unhealthy 组件时，聚合结果应为 Unhealthy");
    }

    /// <summary>
    /// Property 2: 无 Unhealthy 但包含 Degraded 应聚合为 Degraded
    /// **Validates: Requirements 1.6**
    /// </summary>
    [Property(MaxTest = 100)]
    public void 无Unhealthy有Degraded应聚合为Degraded(byte[] healthyOrDegraded)
    {
        if (healthyOrDegraded == null || healthyOrDegraded.Length == 0)
            return;

        // 只生成 Healthy 或 Degraded（排除 Unhealthy）
        var healthyDegradedStatuses = new[] { HealthStatus.Healthy, HealthStatus.Degraded };
        var statuses = healthyOrDegraded
            .Select(b => healthyDegradedStatuses[b % 2])
            .Append(HealthStatus.Degraded) // 确保至少有一个 Degraded
            .ToArray();

        var entries = new Dictionary<string, HealthReportEntry>();
        for (var i = 0; i < statuses.Length; i++)
        {
            entries[$"component-{i}"] = new HealthReportEntry(
                status: statuses[i],
                description: null,
                duration: TimeSpan.FromMilliseconds(1),
                exception: null,
                data: null,
                tags: null);
        }

        var report = new HealthReport(entries, TimeSpan.FromSeconds(1));

        report.Status.Should().Be(HealthStatus.Degraded,
            "无 Unhealthy 但有 Degraded 时，聚合结果应为 Degraded");
    }

    #endregion

    #region 辅助方法和类型

    /// <summary>
    /// 计算期望的聚合状态
    /// 规则：有 Unhealthy → Unhealthy，有 Degraded → Degraded，全 Healthy → Healthy
    /// </summary>
    private static HealthStatus ComputeExpectedAggregateStatus(HealthStatus[] statuses)
    {
        if (statuses.Any(s => s == HealthStatus.Unhealthy))
            return HealthStatus.Unhealthy;

        if (statuses.Any(s => s == HealthStatus.Degraded))
            return HealthStatus.Degraded;

        return HealthStatus.Healthy;
    }

    /// <summary>
    /// 桩健康检查实现，返回预设的状态
    /// 用于 Property 测试中注册到 HealthCheckService
    /// </summary>
    private sealed class StubHealthCheck : IHealthCheck
    {
        private readonly HealthStatus _status;
        private readonly string _description;

        public StubHealthCheck(HealthStatus status, string description)
        {
            _status = status;
            _description = description;
        }

        public Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = default)
        {
            var result = _status switch
            {
                HealthStatus.Healthy => HealthCheckResult.Healthy(_description),
                HealthStatus.Degraded => HealthCheckResult.Degraded(_description),
                HealthStatus.Unhealthy => HealthCheckResult.Unhealthy(_description),
                _ => HealthCheckResult.Unhealthy($"未知状态: {_status}")
            };

            return Task.FromResult(result);
        }
    }

    #endregion
}
