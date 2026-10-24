using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 备份计划/版本的归属作用域锁定测试。
/// 回归背景（2026-10-24 审计 P2）：备份计划列表、版本文件树、恢复等接口此前
/// 不区分调用者，被授予 BackupCreate 的委托角色可以备份、列名并恢复他人的数据。
/// </summary>
public class BackupServiceOwnershipTests
{
    private static BackupService CreateService(FakeBackupRepository repository) =>
        new(repository, Substitute.For<IExecutionLogService>(), NullLogger<BackupService>.Instance);

    private static async Task<BackupPlan> CreatePlanAsync(
        FakeBackupRepository repository, BackupService service, string name, string owner)
    {
        var dto = await service.CreatePlanAsync(new CreateBackupPlanRequest
        {
            Name = name,
            SourcePath = Path.Combine(Path.GetTempPath(), "owner-scope-src"),
            DestinationPath = Path.Combine(Path.GetTempPath(), "owner-scope-dst"),
            Type = BackupType.Full
        }, owner);

        return await repository.GetPlanByIdAsync(dto.Id) ?? throw new InvalidOperationException("计划未创建");
    }

    [Fact]
    public async Task GetPlansAsync_WithOwnerScope_ShouldReturnOwnPlansOnly()
    {
        var repository = new FakeBackupRepository();
        var service = CreateService(repository);
        await CreatePlanAsync(repository, service, "plan-of-user-1", "user-1");
        await CreatePlanAsync(repository, service, "plan-of-user-2", "user-2");

        var mine = await service.GetPlansAsync(1, 20, "user-1");
        var all = await service.GetPlansAsync(1, 20);

        mine.Items.Should().ContainSingle().Which.Name.Should().Be("plan-of-user-1");
        all.Items.Should().HaveCount(2, "管理员视角仍可见全部计划");
    }

    [Fact]
    public async Task GetPlanByIdAsync_WithOtherOwnersPlan_ShouldReturnNull()
    {
        var repository = new FakeBackupRepository();
        var service = CreateService(repository);
        var otherPlan = await CreatePlanAsync(repository, service, "plan-of-user-2", "user-2");

        (await service.GetPlanByIdAsync(otherPlan.Id, "user-1")).Should().BeNull();
        (await service.GetPlanByIdAsync(otherPlan.Id)).Should().NotBeNull();
    }

    [Fact]
    public async Task RunBackupAsync_WithOtherOwnersPlan_ShouldThrowUnauthorized()
    {
        var repository = new FakeBackupRepository();
        var service = CreateService(repository);
        var otherPlan = await CreatePlanAsync(repository, service, "plan-of-user-2", "user-2");

        var act = async () => await service.RunBackupAsync(otherPlan.Id, "user-1");

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task GetVersionFilesAsync_WithOtherOwnersHistory_ShouldThrowUnauthorized()
    {
        var repository = new FakeBackupRepository();
        var service = CreateService(repository);
        var otherPlan = await CreatePlanAsync(repository, service, "plan-of-user-2", "user-2");

        var history = await repository.CreateHistoryAsync(new BackupHistory
        {
            PlanId = otherPlan.Id,
            BackupPath = Path.Combine(Path.GetTempPath(), "owner-scope-history.zip"),
            Status = "Completed",
            VersionNumber = 1,
            StartTime = DateTime.UtcNow,
            FileCount = 0,
            TotalSize = 0
        });

        var act = async () => await service.GetVersionFilesAsync(history.Id, "user-1");

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task DeletePlanAsync_WithOtherOwnersPlan_ShouldThrowUnauthorized()
    {
        var repository = new FakeBackupRepository();
        var service = CreateService(repository);
        var otherPlan = await CreatePlanAsync(repository, service, "plan-of-user-2", "user-2");

        var act = async () => await service.DeletePlanAsync(otherPlan.Id, "user-1");

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }
}