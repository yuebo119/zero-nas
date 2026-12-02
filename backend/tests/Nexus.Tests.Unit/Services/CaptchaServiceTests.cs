using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using NSubstitute;

namespace Nexus.Tests.Unit.Services;

public class CaptchaServiceTests
{
    private static SecurityService CreateService(ISettingsService settings, InMemorySecurityRepository repository) =>
        new(NullLogger<SecurityService>.Instance, settings, repository);

    private static int ReadAnswer(CaptchaChallengeDto challenge, InMemorySecurityRepository repository)
    {
        var stored = repository.FindCaptcha(challenge.ChallengeId)!;
        for (var answer = 4; answer <= 40; answer++)
        {
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                Encoding.UTF8.GetBytes($"{stored.Username}:{answer}")));
            if (hash == stored.AnswerHash) return answer;
        }
        throw new InvalidOperationException("未找到验证码答案");
    }

    [Fact]
    public async Task ValidateCaptcha_正确答案只能消费一次()
    {
        var settings = Substitute.For<ISettingsService>();
        var repository = new InMemorySecurityRepository();
        var service = CreateService(settings, repository);
        var challenge = await service.CreateCaptchaChallengeAsync("Alice");

        var answer = ReadAnswer(challenge, repository);
        Assert.True(await service.ValidateCaptchaAsync(challenge.ChallengeId, "alice", answer.ToString()));
        Assert.False(await service.ValidateCaptchaAsync(challenge.ChallengeId, "alice", answer.ToString()));
    }

    [Fact]
    public async Task ValidateCaptcha_错误答案也会消费挑战()
    {
        var repository = new InMemorySecurityRepository();
        var service = CreateService(Substitute.For<ISettingsService>(), repository);
        var challenge = await service.CreateCaptchaChallengeAsync("alice");
        var answer = ReadAnswer(challenge, repository);

        Assert.False(await service.ValidateCaptchaAsync(challenge.ChallengeId, "alice", (answer + 1).ToString()));
        Assert.False(await service.ValidateCaptchaAsync(challenge.ChallengeId, "alice", answer.ToString()));
    }

    [Fact]
    public async Task IsCaptchaRequired_启用后对所有账号统一要求()
    {
        var settings = Substitute.For<ISettingsService>();
        settings.GetSettingAsync(SystemSettingKeys.CaptchaEnabled, false).Returns(true);
        var service = CreateService(settings, new InMemorySecurityRepository());

        Assert.True(await service.IsCaptchaRequiredAsync(0));
        Assert.True(await service.IsCaptchaRequiredAsync(10));
    }
}
