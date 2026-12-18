using Microsoft.Extensions.Configuration;
using Nexus.API.Security;

namespace Nexus.Tests.Unit.API;

/// <summary>
/// 生产零配置启动的 JWT 密钥引导测试：
/// 未显式配置时生成并持久化随机密钥（重启复用），显式配置优先，目录不可写时退化为临时密钥。
/// </summary>
public class JwtSecretBootstrapperTests : IDisposable
{
    private readonly string _root;

    public JwtSecretBootstrapperTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"nexus-jwt-secret-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // 清理失败不影响结论
        }
    }

    [Fact]
    public void 未配置密钥_生成并持久化_再次启动复用同一密钥()
    {
        var first = new ConfigurationManager();

        var injected = JwtSecretBootstrapper.Ensure(
            first, _root, out var path, out var persisted);

        injected.Should().BeTrue();
        persisted.Should().BeTrue();
        var secret = first["Jwt:Secret"];
        secret.Should().NotBeNullOrWhiteSpace();
        secret!.Length.Should().BeGreaterThanOrEqualTo(JwtSecretBootstrapper.MinSecretLength);
        path.Should().Be(Path.Combine(Path.GetFullPath(_root), JwtSecretBootstrapper.FileName));
        File.Exists(path).Should().BeTrue();
        File.ReadAllText(path!).Should().Be(secret);

        var second = new ConfigurationManager();
        var injectedAgain = JwtSecretBootstrapper.Ensure(
            second, _root, out var pathAgain, out var persistedAgain);

        injectedAgain.Should().BeTrue();
        persistedAgain.Should().BeTrue();
        second["Jwt:Secret"].Should().Be(secret, "重启后必须复用同一密钥，避免登录会话全部失效");
        pathAgain.Should().Be(path);
    }

    [Fact]
    public void 显式配置JwtSecret_保持原值且不生成文件()
    {
        const string explicitSecret = "explicit-secret-key-at-least-32-characters-long";
        var configuration = new ConfigurationManager();
        configuration["Jwt:Secret"] = explicitSecret;

        var injected = JwtSecretBootstrapper.Ensure(
            configuration, _root, out var path, out var persisted);

        injected.Should().BeFalse();
        configuration["Jwt:Secret"].Should().Be(explicitSecret);
        path.Should().BeNull();
        persisted.Should().BeFalse();
        File.Exists(Path.Combine(_root, JwtSecretBootstrapper.FileName)).Should().BeFalse();
    }

    [Fact]
    public void 已有过短密钥文件_重新生成合法长度密钥()
    {
        var file = Path.Combine(_root, JwtSecretBootstrapper.FileName);
        File.WriteAllText(file, "short");
        var configuration = new ConfigurationManager();

        var injected = JwtSecretBootstrapper.Ensure(
            configuration, _root, out _, out var persisted);

        injected.Should().BeTrue();
        persisted.Should().BeTrue();
        configuration["Jwt:Secret"]!.Length.Should().BeGreaterThanOrEqualTo(JwtSecretBootstrapper.MinSecretLength);
        File.ReadAllText(file).Length.Should().BeGreaterThanOrEqualTo(JwtSecretBootstrapper.MinSecretLength);
    }

    [Fact]
    public void 数据目录不可写_仍注入临时随机密钥()
    {
        var notADirectory = Path.Combine(_root, "not-a-directory");
        File.WriteAllText(notADirectory, "occupied");
        var configuration = new ConfigurationManager();

        var injected = JwtSecretBootstrapper.Ensure(
            configuration, notADirectory, out var path, out var persisted);

        injected.Should().BeTrue();
        persisted.Should().BeFalse();
        path.Should().BeNull();
        configuration["Jwt:Secret"]!.Length.Should().BeGreaterThanOrEqualTo(JwtSecretBootstrapper.MinSecretLength);
    }

    [Fact]
    public void 已有合法密钥文件_直接读取并持久化()
    {
        const string existing = "existing-persisted-secret-key-32-chars-minimum";
        var file = Path.Combine(_root, JwtSecretBootstrapper.FileName);
        File.WriteAllText(file, existing + "\n");
        var configuration = new ConfigurationManager();

        var injected = JwtSecretBootstrapper.Ensure(
            configuration, _root, out var path, out var persisted);

        injected.Should().BeTrue();
        persisted.Should().BeTrue();
        path.Should().Be(file);
        configuration["Jwt:Secret"].Should().Be(existing);
    }
}
