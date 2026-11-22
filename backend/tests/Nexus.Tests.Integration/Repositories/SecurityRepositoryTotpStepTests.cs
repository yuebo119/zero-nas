using FluentAssertions;
using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;

namespace Nexus.Tests.Integration.Repositories;

/// <summary>
/// TOTP 时间步持久化：同一验证码跨请求/进程只能被接受一次。
/// </summary>
public class SecurityRepositoryTotpStepTests : RepositoryTestBase
{
    private static TwoFactorCredential NewCredential(string userId) => new()
    {
        UserId = userId,
        Secret = "JBSWY3DPEHPK3PXP",
        IsEnabled = true,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };

    [Fact]
    public async Task TryAcceptTotpStep_ShouldAcceptStrictlyIncreasingStepsOnly()
    {
        var repository = new SecurityRepository(PalormPool);
        var userId = "totp-step-user";
        await repository.UpsertTwoFactorAsync(NewCredential(userId));

        (await repository.TryAcceptTotpStepAsync(userId, 100)).Should().BeTrue("首次时间步");
        (await repository.TryAcceptTotpStepAsync(userId, 100)).Should().BeFalse("同一步重放必须拒绝");
        (await repository.TryAcceptTotpStepAsync(userId, 99)).Should().BeFalse("更早的时间步必须拒绝");
        (await repository.TryAcceptTotpStepAsync(userId, 101)).Should().BeTrue("下一个时间步应接受");

        var reloaded = await repository.GetTwoFactorAsync(userId);
        reloaded!.LastUsedTimeStep.Should().Be(101, "时间步必须落库，重启后仍然有效");
    }

    [Fact]
    public async Task TryAcceptTotpStep_UnknownUser_ShouldReturnFalse()
    {
        var repository = new SecurityRepository(PalormPool);

        (await repository.TryAcceptTotpStepAsync("missing-user", 100)).Should().BeFalse();
    }
}