using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Nexus.Infrastructure.Health;

namespace Nexus.Tests.Unit.Infrastructure.Health;

/// <summary>
/// SignalRHealthCheck 单元测试
/// 验证正常路径、异常路径和超时场景
/// </summary>
public class SignalRHealthCheckTests
{
    private readonly ILogger<SignalRHealthCheck> _mockLogger;

    public SignalRHealthCheckTests()
    {
        _mockLogger = Substitute.For<ILogger<SignalRHealthCheck>>();
    }

    private static HealthCheckContext CreateContext(SignalRHealthCheck sut)
    {
        return new HealthCheckContext
        {
            Registration = new HealthCheckRegistration(
                "signalr", sut, failureStatus: null, tags: null)
        };
    }

    /// <summary>
    /// 创建一个通过 AddSignalR() 正确注册 Hub 服务的 IServiceProvider
    /// 使用真实的 SignalR DI 注册，避免 NSubstitute 对强签名程序集的代理限制
    /// </summary>
    private static IServiceProvider CreateServiceProviderWithSignalR()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSignalR();
        return services.BuildServiceProvider();
    }

    #region 构造函数验证

    [Fact]
    public void 构造函数_ServiceProvider为null_应抛出ArgumentNullException()
    {
        // Act & Assert
        var act = () => new SignalRHealthCheck(null!, _mockLogger);
        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("serviceProvider");
    }

    [Fact]
    public void 构造函数_Logger为null_应抛出ArgumentNullException()
    {
        // Arrange
        var serviceProvider = Substitute.For<IServiceProvider>();

        // Act & Assert
        var act = () => new SignalRHealthCheck(serviceProvider, null!);
        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("logger");
    }

    [Fact]
    public void 构造函数_参数合法_不应抛出异常()
    {
        // Arrange
        var serviceProvider = Substitute.For<IServiceProvider>();

        // Act & Assert
        var act = () => new SignalRHealthCheck(serviceProvider, _mockLogger);
        act.Should().NotThrow();
    }

    #endregion

    #region 正常路径

    [Fact]
    public async Task CheckHealthAsync_所有Hub已注册_应返回Healthy()
    {
        // Arrange
        // 使用真实的 SignalR DI 注册，NotificationHub 是项目中的公开 Hub 类型
        // 但在单元测试中我们使用 TestHub（公开的顶级类）
        var serviceProvider = CreateServiceProviderWithSignalR();

        // AddSignalR() 注册了开放泛型 IHubContext<>，所以任何公开的 Hub 类型都可以解析
        var hubTypes = new[] { typeof(TestHubA), typeof(TestHubB) };
        var sut = new SignalRHealthCheck(serviceProvider, _mockLogger, hubTypes);
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Description.Should().Contain("正常");
        result.Description.Should().Contain("2");
        result.Data.Should().ContainKey("resolvedCount");
        result.Data["resolvedCount"].Should().Be(2);
        result.Data["failedCount"].Should().Be(0);
    }

    [Fact]
    public async Task CheckHealthAsync_单个Hub已注册_应返回Healthy()
    {
        // Arrange
        var serviceProvider = CreateServiceProviderWithSignalR();
        var hubTypes = new[] { typeof(TestHubA) };
        var sut = new SignalRHealthCheck(serviceProvider, _mockLogger, hubTypes);
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Data["resolvedCount"].Should().Be(1);
        result.Data["failedCount"].Should().Be(0);
    }

    [Fact]
    public async Task CheckHealthAsync_Hub已注册_Data应包含完整信息()
    {
        // Arrange
        var serviceProvider = CreateServiceProviderWithSignalR();
        var hubTypes = new[] { typeof(TestHubA) };
        var sut = new SignalRHealthCheck(serviceProvider, _mockLogger, hubTypes);
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Data.Should().ContainKeys(
            "registeredHubs", "failedHubs", "totalChecked",
            "resolvedCount", "failedCount");
        result.Data["totalChecked"].Should().Be(1);
        ((string[])result.Data["registeredHubs"]).Should().Contain("TestHubA");
        ((string[])result.Data["failedHubs"]).Should().BeEmpty();
    }

    [Fact]
    public async Task CheckHealthAsync_未配置Hub类型_应返回Healthy并跳过检查()
    {
        // Arrange
        var serviceProvider = Substitute.For<IServiceProvider>();
        var sut = new SignalRHealthCheck(serviceProvider, _mockLogger);
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Description.Should().Contain("跳过");
    }

    [Fact]
    public async Task CheckHealthAsync_传入空Hub类型列表_应返回Healthy并跳过检查()
    {
        // Arrange
        var serviceProvider = Substitute.For<IServiceProvider>();
        var sut = new SignalRHealthCheck(serviceProvider, _mockLogger, []);
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Description.Should().Contain("跳过");
    }

    #endregion

    #region 异常路径 - Hub 未注册

    [Fact]
    public async Task CheckHealthAsync_Hub未注册_应返回Degraded()
    {
        // Arrange
        // 创建一个空的 ServiceProvider，不注册 SignalR 服务
        var serviceProvider = new ServiceCollection().BuildServiceProvider();
        var hubTypes = new[] { typeof(TestHubA) };
        var sut = new SignalRHealthCheck(serviceProvider, _mockLogger, hubTypes);
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Description.Should().Contain("不可用");
        result.Description.Should().Contain("TestHubA");
        result.Data["failedCount"].Should().Be(1);
    }

    [Fact]
    public async Task CheckHealthAsync_ServiceProvider解析抛出异常_应返回Degraded()
    {
        // Arrange
        var mockServiceProvider = Substitute.For<IServiceProvider>();
        var hubContextType = typeof(IHubContext<>).MakeGenericType(typeof(TestHubA));
        mockServiceProvider.GetService(hubContextType)
            .Returns(_ => throw new InvalidOperationException("DI 容器异常"));

        var hubTypes = new[] { typeof(TestHubA) };
        var sut = new SignalRHealthCheck(mockServiceProvider, _mockLogger, hubTypes);
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Data["failedCount"].Should().Be(1);
    }

    [Fact]
    public async Task CheckHealthAsync_全局异常_应返回Degraded并附带异常信息()
    {
        // Arrange
        var mockServiceProvider = Substitute.For<IServiceProvider>();
        // 让 GetService 对任何类型都抛出异常，模拟全局性故障
        mockServiceProvider.GetService(Arg.Any<Type>())
            .Returns(_ => throw new ObjectDisposedException("ServiceProvider 已释放"));

        var hubTypes = new[] { typeof(TestHubA) };
        var sut = new SignalRHealthCheck(mockServiceProvider, _mockLogger, hubTypes);
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
    }

    #endregion

    #region 超时场景

    [Fact]
    public async Task CheckHealthAsync_CancellationToken已取消_应返回Degraded超时()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel(); // 立即取消

        var serviceProvider = CreateServiceProviderWithSignalR();
        var hubTypes = new[] { typeof(TestHubA) };
        var sut = new SignalRHealthCheck(serviceProvider, _mockLogger, hubTypes);
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context, cts.Token);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Description.Should().Contain("超时");
    }

    [Fact]
    public async Task CheckHealthAsync_无Hub类型但Token已取消_应返回Degraded超时()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var serviceProvider = Substitute.For<IServiceProvider>();
        var hubTypes = new[] { typeof(TestHubA) };
        var sut = new SignalRHealthCheck(serviceProvider, _mockLogger, hubTypes);
        var context = CreateContext(sut);

        // Act
        var result = await sut.CheckHealthAsync(context, cts.Token);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Description.Should().Contain("超时");
    }

    #endregion
}

/// <summary>
/// 用于测试的公开 Hub 类型 A
/// 必须为公开类型，因为 SignalR.Core 是强签名程序集，NSubstitute 无法代理非公开类型
/// </summary>
public class TestHubA : Hub;

/// <summary>
/// 用于测试的公开 Hub 类型 B
/// </summary>
public class TestHubB : Hub;
