using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;
using Xunit;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 审计服务取消语义测试。
/// 背景：审计的读/导出/清理此前完全不接受取消令牌。导出尤其重要——它会把
/// 命中筛选条件的全部日志逐行格式化成 CSV，客户端断开后不该继续跑。
/// 注意 Log* 写入方法刻意不参与取消（审计记录不能因客户端断开而丢失）。
/// </summary>
public class AuditServiceCancellationTests
{
    private static (AuditService Service, IAuditRepository Repository) CreateService()
    {
        var repository = Substitute.For<IAuditRepository>();
        var settings = Substitute.For<ISettingsService>();
        settings.GetSettingAsync(Arg.Any<string>(), Arg.Any<bool>())
            .Returns(ci => ci.Arg<bool>());
        settings.GetSettingAsync(Arg.Any<string>(), Arg.Any<int>())
            .Returns(ci => ci.Arg<int>());

        return (new AuditService(repository, settings, NullLogger<AuditService>.Instance), repository);
    }

    private static AuditLog MakeLog(string id) => new()
    {
        Id = id,
        UserId = "u1",
        Action = "FILE_UPLOAD",
        EntityType = "File",
        Details = "{\"result\":\"success\"}",
        CreatedAt = DateTime.UtcNow
    };

    [Fact]
    public async Task 已取消的令牌_导出CSV应拒绝()
    {
        var (service, repository) = CreateService();
        repository.GetAllForExportAsync(Arg.Any<ExportAuditLogsRequest>(), Arg.Any<CancellationToken>())
            .Returns([MakeLog("1"), MakeLog("2")]);

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = async () => await service.ExportToCsvAsync(new ExportAuditLogsRequest(), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>
    /// 精确锁定「导出循环内」的取消检查：令牌在仓储返回数据之后才取消，
    /// 此时入口检查已通过，只有循环内的检查能拦住逐行格式化。
    /// </summary>
    [Fact]
    public async Task 数据取回后取消_应停止逐行生成()
    {
        var (service, repository) = CreateService();

        using var cts = new CancellationTokenSource();
        repository.GetAllForExportAsync(Arg.Any<ExportAuditLogsRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                // 模拟「数据已取出、客户端随后断开」
                cts.Cancel();
                return [MakeLog("1"), MakeLog("2")];
            });

        var act = async () => await service.ExportToCsvAsync(new ExportAuditLogsRequest(), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task 已取消的令牌_日志查询应拒绝()
    {
        var (service, _) = CreateService();

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = async () => await service.GetLogsAsync(new GetAuditLogsRequest(), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task 已取消的令牌_清理日志应拒绝()
    {
        var (service, _) = CreateService();

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = async () => await service.CleanupLogsAsync(30, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>
    /// 反向断言：审计写入不能因为取消令牌而被跳过。
    /// 传入已取消的令牌，写入仍必须落库（Log* 不接受 CancellationToken）。
    /// </summary>
    [Fact]
    public async Task 审计写入_不受取消令牌影响()
    {
        var (service, repository) = CreateService();
        repository.AddAsync(Arg.Any<AuditLog>(), Arg.Any<CancellationToken>())
            .Returns("id-1");

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await service.LogAsync(new CreateAuditLogRequest(
            UserId: "u1",
            Action: "FILE_UPLOAD",
            EntityType: "File",
            EntityId: "f1",
            Details: null,
            IpAddress: "127.0.0.1",
            UserAgent: "test",
            Result: "success"));

        await repository.Received(1).AddAsync(Arg.Any<AuditLog>(), Arg.Any<CancellationToken>());
    }
}