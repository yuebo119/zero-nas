using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nexus.Core.Configuration;

namespace Nexus.Tests.Unit.Configuration;

/// <summary>
/// ObservabilityOptions 单元测试
/// 验证默认值、合法配置绑定、非法值回退和缺失配置节处理
/// </summary>
public class ObservabilityOptionsTests
{
    #region 默认值验证

    [Fact]
    public void 默认构造_所有字段应为预定义默认值()
    {
        // Arrange & Act
        var options = new ObservabilityOptions();

        // Assert
        options.ServiceName.Should().Be(ObservabilityOptions.DefaultServiceName);
        options.ServiceVersion.Should().Be(ObservabilityOptions.DefaultServiceVersion);
        options.EnableTracing.Should().Be(ObservabilityOptions.DefaultEnableTracing);
        options.EnableMetrics.Should().Be(ObservabilityOptions.DefaultEnableMetrics);
        options.SlowRequestThresholdMs.Should().Be(ObservabilityOptions.DefaultSlowRequestThresholdMs);
        options.OtlpEndpoint.Should().BeNull();
        options.OtlpProtocol.Should().Be(ObservabilityOptions.DefaultOtlpProtocol);
        options.MetricsApiKey.Should().BeNull();
    }

    [Fact]
    public void 默认值常量_应为预期值()
    {
        ObservabilityOptions.DefaultServiceName.Should().Be("nexus-nas");
        ObservabilityOptions.DefaultServiceVersion.Should().Be("1.0.0");
        ObservabilityOptions.DefaultEnableTracing.Should().BeTrue();
        ObservabilityOptions.DefaultEnableMetrics.Should().BeTrue();
        ObservabilityOptions.DefaultSlowRequestThresholdMs.Should().Be(1000);
        ObservabilityOptions.DefaultOtlpProtocol.Should().Be("grpc");
    }

    [Fact]
    public void SectionName_应为Observability()
    {
        ObservabilityOptions.SectionName.Should().Be("Observability");
    }

    #endregion

    #region SlowRequestThresholdMs 验证

    [Theory]
    [InlineData(1.0)]
    [InlineData(500.5)]
    [InlineData(1000.0)]
    [InlineData(5000.0)]
    [InlineData(double.MaxValue)]
    public void SlowRequestThresholdMs_设置正数_应保留原值(double value)
    {
        var options = new ObservabilityOptions { SlowRequestThresholdMs = value };
        options.SlowRequestThresholdMs.Should().Be(value);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(-999.9)]
    [InlineData(double.MinValue)]
    public void SlowRequestThresholdMs_设置非法值_应回退到默认值(double invalidValue)
    {
        var options = new ObservabilityOptions { SlowRequestThresholdMs = invalidValue };
        options.SlowRequestThresholdMs.Should().Be(ObservabilityOptions.DefaultSlowRequestThresholdMs);
    }

    #endregion

    #region OtlpProtocol 验证

    [Theory]
    [InlineData("grpc", "grpc")]
    [InlineData("http", "http")]
    [InlineData("GRPC", "grpc")]
    [InlineData("HTTP", "http")]
    [InlineData("Grpc", "grpc")]
    [InlineData("Http", "http")]
    public void OtlpProtocol_设置合法值_应保留并转为小写(string input, string expected)
    {
        var options = new ObservabilityOptions { OtlpProtocol = input };
        options.OtlpProtocol.Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("tcp")]
    [InlineData("websocket")]
    [InlineData("invalid")]
    [InlineData("GRPC ")]  // 带空格
    public void OtlpProtocol_设置非法值_应回退到默认值(string invalidValue)
    {
        var options = new ObservabilityOptions { OtlpProtocol = invalidValue };
        options.OtlpProtocol.Should().Be(ObservabilityOptions.DefaultOtlpProtocol);
    }

    [Fact]
    public void OtlpProtocol_设置null_应回退到默认值()
    {
        var options = new ObservabilityOptions { OtlpProtocol = null! };
        options.OtlpProtocol.Should().Be(ObservabilityOptions.DefaultOtlpProtocol);
    }

    #endregion

    #region 字符串属性验证

    [Fact]
    public void ServiceName_设置自定义值_应保留()
    {
        var options = new ObservabilityOptions { ServiceName = "my-service" };
        options.ServiceName.Should().Be("my-service");
    }

    [Fact]
    public void ServiceVersion_设置自定义值_应保留()
    {
        var options = new ObservabilityOptions { ServiceVersion = "2.0.0" };
        options.ServiceVersion.Should().Be("2.0.0");
    }

    [Fact]
    public void OtlpEndpoint_设置值_应保留()
    {
        var options = new ObservabilityOptions { OtlpEndpoint = "http://localhost:4317" };
        options.OtlpEndpoint.Should().Be("http://localhost:4317");
    }

    [Fact]
    public void MetricsApiKey_设置值_应保留()
    {
        var options = new ObservabilityOptions { MetricsApiKey = "secret-key-123" };
        options.MetricsApiKey.Should().Be("secret-key-123");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EnableTracing_设置值_应保留(bool value)
    {
        var options = new ObservabilityOptions { EnableTracing = value };
        options.EnableTracing.Should().Be(value);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EnableMetrics_设置值_应保留(bool value)
    {
        var options = new ObservabilityOptions { EnableMetrics = value };
        options.EnableMetrics.Should().Be(value);
    }

    #endregion

    #region 配置绑定集成测试

    [Fact]
    public void 配置绑定_合法JSON配置_应正确绑定所有字段()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Observability:ServiceName"] = "test-service",
                ["Observability:ServiceVersion"] = "3.0.0",
                ["Observability:EnableTracing"] = "false",
                ["Observability:EnableMetrics"] = "false",
                ["Observability:SlowRequestThresholdMs"] = "2000",
                ["Observability:OtlpEndpoint"] = "http://otel:4317",
                ["Observability:OtlpProtocol"] = "http",
                ["Observability:MetricsApiKey"] = "my-api-key",
            })
            .Build();

        // Act
        var options = new ObservabilityOptions();
        config.GetSection(ObservabilityOptions.SectionName).Bind(options);

        // Assert
        options.ServiceName.Should().Be("test-service");
        options.ServiceVersion.Should().Be("3.0.0");
        options.EnableTracing.Should().BeFalse();
        options.EnableMetrics.Should().BeFalse();
        options.SlowRequestThresholdMs.Should().Be(2000);
        options.OtlpEndpoint.Should().Be("http://otel:4317");
        options.OtlpProtocol.Should().Be("http");
        options.MetricsApiKey.Should().Be("my-api-key");
    }

    [Fact]
    public void 配置绑定_缺失配置节_应使用默认值()
    {
        // Arrange — 空配置
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        // Act
        var options = new ObservabilityOptions();
        config.GetSection(ObservabilityOptions.SectionName).Bind(options);

        // Assert
        options.ServiceName.Should().Be(ObservabilityOptions.DefaultServiceName);
        options.ServiceVersion.Should().Be(ObservabilityOptions.DefaultServiceVersion);
        options.EnableTracing.Should().Be(ObservabilityOptions.DefaultEnableTracing);
        options.EnableMetrics.Should().Be(ObservabilityOptions.DefaultEnableMetrics);
        options.SlowRequestThresholdMs.Should().Be(ObservabilityOptions.DefaultSlowRequestThresholdMs);
        options.OtlpEndpoint.Should().BeNull();
        options.OtlpProtocol.Should().Be(ObservabilityOptions.DefaultOtlpProtocol);
        options.MetricsApiKey.Should().BeNull();
    }

    [Fact]
    public void 配置绑定_部分缺失_缺失字段应使用默认值()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Observability:ServiceName"] = "partial-service",
                ["Observability:SlowRequestThresholdMs"] = "500",
            })
            .Build();

        // Act
        var options = new ObservabilityOptions();
        config.GetSection(ObservabilityOptions.SectionName).Bind(options);

        // Assert
        options.ServiceName.Should().Be("partial-service");
        options.SlowRequestThresholdMs.Should().Be(500);
        // 其余字段应为默认值
        options.ServiceVersion.Should().Be(ObservabilityOptions.DefaultServiceVersion);
        options.EnableTracing.Should().Be(ObservabilityOptions.DefaultEnableTracing);
        options.EnableMetrics.Should().Be(ObservabilityOptions.DefaultEnableMetrics);
        options.OtlpProtocol.Should().Be(ObservabilityOptions.DefaultOtlpProtocol);
    }

    [Fact]
    public void 配置绑定_DI容器_IOptions应正确解析()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Observability:ServiceName"] = "di-test",
                ["Observability:OtlpProtocol"] = "HTTP",
            })
            .Build();

        var services = new ServiceCollection();
        services.Configure<ObservabilityOptions>(config.GetSection(ObservabilityOptions.SectionName));
        var provider = services.BuildServiceProvider();

        // Act
        var options = provider.GetRequiredService<IOptions<ObservabilityOptions>>().Value;

        // Assert
        options.ServiceName.Should().Be("di-test");
        options.OtlpProtocol.Should().Be("http");
        options.SlowRequestThresholdMs.Should().Be(ObservabilityOptions.DefaultSlowRequestThresholdMs);
    }

    #endregion

    #region ValidateAndLog 测试

    [Fact]
    public void ValidateAndLog_所有值合法_不应记录警告()
    {
        // Arrange
        var logger = Substitute.For<ILogger>();

        // Act
        ObservabilityOptions.ValidateAndLog(logger, 1000, "grpc");

        // Assert
        logger.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public void ValidateAndLog_阈值为负数_应记录警告()
    {
        // Arrange
        var logger = Substitute.For<ILogger>();

        // Act
        ObservabilityOptions.ValidateAndLog(logger, -1.0, "grpc");

        // Assert
        logger.ReceivedCalls().Should().NotBeEmpty();
    }

    [Fact]
    public void ValidateAndLog_协议非法_应记录警告()
    {
        // Arrange
        var logger = Substitute.For<ILogger>();

        // Act
        ObservabilityOptions.ValidateAndLog(logger, 1000, "invalid");

        // Assert
        logger.ReceivedCalls().Should().NotBeEmpty();
    }

    [Fact]
    public void ValidateAndLog_所有值为null_不应记录警告()
    {
        // Arrange
        var logger = Substitute.For<ILogger>();

        // Act
        ObservabilityOptions.ValidateAndLog(logger, null, null);

        // Assert
        logger.ReceivedCalls().Should().BeEmpty();
    }

    #endregion
}
