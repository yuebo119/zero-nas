using Microsoft.Extensions.Logging;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.RemoteAccess;
using NSubstitute;

namespace Nexus.Tests.Unit.RemoteAccess;

/// <summary>
/// 外网访问服务测试（P1-5 锁定测试）
/// 覆盖：frpc.toml 生成格式、配置校验、未配置启动拒绝、状态上报
/// </summary>
public class RemoteAccessServiceTests
{
    private readonly ISettingsService _settingsService;

    public RemoteAccessServiceTests()
    {
        _settingsService = Substitute.For<ISettingsService>();
        _settingsService.GetSettingAsync("remoteAccess.config", Arg.Any<string>())
            .Returns(Task.FromResult(string.Empty));
    }

    private RemoteAccessService CreateService() =>
        new(_settingsService, Substitute.For<ILogger<RemoteAccessService>>());

    [Fact]
    public void GenerateConfigToml_ShouldProduceValidFrpcFormat()
    {
        var service = CreateService();
        var config = new RemoteAccessConfig
        {
            ServerAddr = "frp.example.com",
            ServerPort = 7000,
            Token = "secret-token",
            LocalPort = 5000,
            RemotePort = 6000
        };

        var toml = service.GenerateConfigToml(config);

        toml.Should().Contain("serverAddr = \"frp.example.com\"");
        toml.Should().Contain("serverPort = 7000");
        toml.Should().Contain("auth.method = \"token\"");
        toml.Should().Contain("auth.token = \"secret-token\"");
        toml.Should().Contain("[[proxies]]");
        toml.Should().Contain("name = \"nexus-web\"");
        toml.Should().Contain("type = \"tcp\"");
        toml.Should().Contain("localIP = \"127.0.0.1\"");
        toml.Should().Contain("localPort = 5000");
        toml.Should().Contain("remotePort = 6000");
    }

    [Fact]
    public void GenerateConfigToml_ShouldEscapeSpecialCharacters()
    {
        var service = CreateService();
        var config = new RemoteAccessConfig
        {
            ServerAddr = "a\"b",
            Token = "c\\d"
        };

        var toml = service.GenerateConfigToml(config);

        toml.Should().Contain("serverAddr = \"a\\\"b\"");
        toml.Should().Contain("auth.token = \"c\\\\d\"");
    }

    [Fact]
    public async Task SaveConfig_WithEmptyServerAddr_ShouldThrow()
    {
        var service = CreateService();

        var act = async () => await service.SaveConfigAsync(new RemoteAccessConfig { Token = "t" });

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task SaveConfig_WithEmptyToken_ShouldThrow()
    {
        var service = CreateService();

        var act = async () => await service.SaveConfigAsync(new RemoteAccessConfig { ServerAddr = "x.com" });

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task SaveConfig_WithInvalidPort_ShouldThrow()
    {
        var service = CreateService();

        var act = async () => await service.SaveConfigAsync(new RemoteAccessConfig
        {
            ServerAddr = "x.com",
            Token = "t",
            ServerPort = 99999
        });

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Start_WithoutConfig_ShouldThrow()
    {
        var service = CreateService();

        var act = async () => await service.StartAsync();

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task GetStatus_WithoutConfig_ShouldReportNotConfigured()
    {
        var service = CreateService();

        var status = await service.GetStatusAsync();

        status.Configured.Should().BeFalse();
        status.Running.Should().BeFalse();
        status.ConfigPath.Should().EndWith("frpc.toml");
    }

    [Fact]
    public async Task Stop_WhenNotRunning_ShouldNotThrow()
    {
        var service = CreateService();

        var act = async () => await service.StopAsync();

        await act.Should().NotThrowAsync();
    }

    /// <summary>
    /// 配置路径必须是独立的 argv 元素。
    /// 原实现手拼 `-c "路径"`：路径含引号或空格会破坏参数边界。
    /// </summary>
    [Fact]
    public void CreateStartInfo_ShouldPassConfigPathAsSingleArgument()
    {
        var configPath = Path.Combine(Path.GetTempPath(), "data with space", "frpc.toml");

        var psi = RemoteAccessService.CreateStartInfo("frpc", configPath);

        psi.FileName.Should().Be("frpc");
        psi.ArgumentList.Should().Equal(["-c", configPath]);
        psi.Arguments.Should().BeEmpty();
    }
}
