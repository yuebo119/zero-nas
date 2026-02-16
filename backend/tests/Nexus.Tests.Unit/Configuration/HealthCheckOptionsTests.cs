using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nexus.Core.Configuration;

namespace Nexus.Tests.Unit.Configuration;

/// <summary>
/// HealthCheckOptions 单元测试
/// 验证默认值、合法配置绑定、非法值回退和缺失配置节处理
/// </summary>
public class HealthCheckOptionsTests
{
    #region 默认值验证

    [Fact]
    public void 默认构造_所有字段应为预定义默认值()
    {
        // Arrange & Act
        var options = new HealthCheckOptions();

        // Assert
        options.DefaultTimeoutSeconds.Should().Be(HealthCheckOptions.DefaultDefaultTimeoutSeconds);
        options.CheckIntervalSeconds.Should().Be(HealthCheckOptions.DefaultCheckIntervalSeconds);
        options.DiskSpaceWarningThresholdMB.Should().Be(HealthCheckOptions.DefaultDiskSpaceWarningThresholdMB);
        options.DiskSpaceCriticalThresholdMB.Should().Be(HealthCheckOptions.DefaultDiskSpaceCriticalThresholdMB);
    }

    [Fact]
    public void 默认值常量_应为正数()
    {
        HealthCheckOptions.DefaultDefaultTimeoutSeconds.Should().Be(5);
        HealthCheckOptions.DefaultCheckIntervalSeconds.Should().Be(30);
        HealthCheckOptions.DefaultDiskSpaceWarningThresholdMB.Should().Be(1024);
        HealthCheckOptions.DefaultDiskSpaceCriticalThresholdMB.Should().Be(256);
    }

    [Fact]
    public void SectionName_应为HealthChecks()
    {
        HealthCheckOptions.SectionName.Should().Be("HealthChecks");
    }

    #endregion

    #region 合法配置值绑定

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(60)]
    [InlineData(int.MaxValue)]
    public void DefaultTimeoutSeconds_设置正数_应保留原值(int value)
    {
        var options = new HealthCheckOptions { DefaultTimeoutSeconds = value };
        options.DefaultTimeoutSeconds.Should().Be(value);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(15)]
    [InlineData(120)]
    [InlineData(int.MaxValue)]
    public void CheckIntervalSeconds_设置正数_应保留原值(int value)
    {
        var options = new HealthCheckOptions { CheckIntervalSeconds = value };
        options.CheckIntervalSeconds.Should().Be(value);
    }

    [Theory]
    [InlineData(1L)]
    [InlineData(512L)]
    [InlineData(2048L)]
    [InlineData(long.MaxValue)]
    public void DiskSpaceWarningThresholdMB_设置正数_应保留原值(long value)
    {
        var options = new HealthCheckOptions { DiskSpaceWarningThresholdMB = value };
        options.DiskSpaceWarningThresholdMB.Should().Be(value);
    }

    [Theory]
    [InlineData(1L)]
    [InlineData(128L)]
    [InlineData(512L)]
    [InlineData(long.MaxValue)]
    public void DiskSpaceCriticalThresholdMB_设置正数_应保留原值(long value)
    {
        var options = new HealthCheckOptions { DiskSpaceCriticalThresholdMB = value };
        options.DiskSpaceCriticalThresholdMB.Should().Be(value);
    }

    #endregion

    #region 非法值回退

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    [InlineData(int.MinValue)]
    public void DefaultTimeoutSeconds_设置非法值_应回退到默认值(int invalidValue)
    {
        var options = new HealthCheckOptions { DefaultTimeoutSeconds = invalidValue };
        options.DefaultTimeoutSeconds.Should().Be(HealthCheckOptions.DefaultDefaultTimeoutSeconds);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-999)]
    [InlineData(int.MinValue)]
    public void CheckIntervalSeconds_设置非法值_应回退到默认值(int invalidValue)
    {
        var options = new HealthCheckOptions { CheckIntervalSeconds = invalidValue };
        options.CheckIntervalSeconds.Should().Be(HealthCheckOptions.DefaultCheckIntervalSeconds);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(-1024L)]
    [InlineData(long.MinValue)]
    public void DiskSpaceWarningThresholdMB_设置非法值_应回退到默认值(long invalidValue)
    {
        var options = new HealthCheckOptions { DiskSpaceWarningThresholdMB = invalidValue };
        options.DiskSpaceWarningThresholdMB.Should().Be(HealthCheckOptions.DefaultDiskSpaceWarningThresholdMB);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(-256L)]
    [InlineData(long.MinValue)]
    public void DiskSpaceCriticalThresholdMB_设置非法值_应回退到默认值(long invalidValue)
    {
        var options = new HealthCheckOptions { DiskSpaceCriticalThresholdMB = invalidValue };
        options.DiskSpaceCriticalThresholdMB.Should().Be(HealthCheckOptions.DefaultDiskSpaceCriticalThresholdMB);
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
                ["HealthChecks:DefaultTimeoutSeconds"] = "10",
                ["HealthChecks:CheckIntervalSeconds"] = "60",
                ["HealthChecks:DiskSpaceWarningThresholdMB"] = "2048",
                ["HealthChecks:DiskSpaceCriticalThresholdMB"] = "512",
            })
            .Build();

        // Act
        var options = new HealthCheckOptions();
        config.GetSection(HealthCheckOptions.SectionName).Bind(options);

        // Assert
        options.DefaultTimeoutSeconds.Should().Be(10);
        options.CheckIntervalSeconds.Should().Be(60);
        options.DiskSpaceWarningThresholdMB.Should().Be(2048);
        options.DiskSpaceCriticalThresholdMB.Should().Be(512);
    }

    [Fact]
    public void 配置绑定_缺失配置节_应使用默认值()
    {
        // Arrange — 空配置
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        // Act
        var options = new HealthCheckOptions();
        config.GetSection(HealthCheckOptions.SectionName).Bind(options);

        // Assert
        options.DefaultTimeoutSeconds.Should().Be(HealthCheckOptions.DefaultDefaultTimeoutSeconds);
        options.CheckIntervalSeconds.Should().Be(HealthCheckOptions.DefaultCheckIntervalSeconds);
        options.DiskSpaceWarningThresholdMB.Should().Be(HealthCheckOptions.DefaultDiskSpaceWarningThresholdMB);
        options.DiskSpaceCriticalThresholdMB.Should().Be(HealthCheckOptions.DefaultDiskSpaceCriticalThresholdMB);
    }

    [Fact]
    public void 配置绑定_部分缺失_缺失字段应使用默认值()
    {
        // Arrange — 只配置部分字段
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HealthChecks:DefaultTimeoutSeconds"] = "15",
            })
            .Build();

        // Act
        var options = new HealthCheckOptions();
        config.GetSection(HealthCheckOptions.SectionName).Bind(options);

        // Assert
        options.DefaultTimeoutSeconds.Should().Be(15);
        options.CheckIntervalSeconds.Should().Be(HealthCheckOptions.DefaultCheckIntervalSeconds);
        options.DiskSpaceWarningThresholdMB.Should().Be(HealthCheckOptions.DefaultDiskSpaceWarningThresholdMB);
        options.DiskSpaceCriticalThresholdMB.Should().Be(HealthCheckOptions.DefaultDiskSpaceCriticalThresholdMB);
    }

    [Fact]
    public void 配置绑定_DI容器_IOptions应正确解析()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HealthChecks:DefaultTimeoutSeconds"] = "8",
                ["HealthChecks:CheckIntervalSeconds"] = "45",
            })
            .Build();

        var services = new ServiceCollection();
        services.Configure<HealthCheckOptions>(config.GetSection(HealthCheckOptions.SectionName));
        var provider = services.BuildServiceProvider();

        // Act
        var options = provider.GetRequiredService<IOptions<HealthCheckOptions>>().Value;

        // Assert
        options.DefaultTimeoutSeconds.Should().Be(8);
        options.CheckIntervalSeconds.Should().Be(45);
        options.DiskSpaceWarningThresholdMB.Should().Be(HealthCheckOptions.DefaultDiskSpaceWarningThresholdMB);
        options.DiskSpaceCriticalThresholdMB.Should().Be(HealthCheckOptions.DefaultDiskSpaceCriticalThresholdMB);
    }

    #endregion

    #region ValidateAndLog 测试

    [Fact]
    public void ValidateAndLog_所有值合法_不应记录警告()
    {
        // Arrange
        var logger = Substitute.For<ILogger>();

        // Act
        HealthCheckOptions.ValidateAndLog(logger, 10, 30, 1024, 256);

        // Assert — 不应有任何 Warning 级别日志
        logger.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public void ValidateAndLog_超时为负数_应记录警告()
    {
        // Arrange
        var logger = Substitute.For<ILogger>();

        // Act
        HealthCheckOptions.ValidateAndLog(logger, -1, 30, 1024, 256);

        // Assert — 应有日志调用
        logger.ReceivedCalls().Should().NotBeEmpty();
    }

    [Fact]
    public void ValidateAndLog_所有值为null_不应记录警告()
    {
        // Arrange
        var logger = Substitute.For<ILogger>();

        // Act
        HealthCheckOptions.ValidateAndLog(logger, null, null, null, null);

        // Assert
        logger.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public void ValidateAndLog_零值_应记录警告()
    {
        // Arrange
        var logger = Substitute.For<ILogger>();

        // Act
        HealthCheckOptions.ValidateAndLog(logger, 0, 0, 0, 0);

        // Assert — 应有多次日志调用
        logger.ReceivedCalls().Should().NotBeEmpty();
    }

    #endregion
}
