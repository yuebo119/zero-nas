using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Events;
using Serilog.Sinks.InMemory;

namespace Nexus.Tests.Unit.Infrastructure;

/// <summary>
/// 日志配置单元测试
/// 验证 Serilog 配置正确加载和日志可以正常写入
/// </summary>
public class LoggingConfigurationTests : IDisposable
{
    private readonly ILogger _logger;
    private readonly InMemorySink _inMemorySink;

    public LoggingConfigurationTests()
    {
        // 创建内存 Sink 用于捕获日志
        _inMemorySink = new InMemorySink();
        
        // 配置测试用的 Logger
        _logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.Sink(_inMemorySink)
            .CreateLogger();
    }

    public void Dispose()
    {
        (_logger as IDisposable)?.Dispose();
        _inMemorySink.Dispose();
    }

    /// <summary>
    /// 测试：验证日志可以正常写入
    /// </summary>
    [Fact]
    public void Logger_ShouldWriteInformationLog_WhenLogInformationCalled()
    {
        // Arrange
        const string testMessage = "测试信息日志";

        // Act
        _logger.Information(testMessage);

        // Assert
        _inMemorySink.LogEvents.Should().ContainSingle();
        _inMemorySink.LogEvents.First().Level.Should().Be(LogEventLevel.Information);
        _inMemorySink.LogEvents.First().RenderMessage().Should().Contain(testMessage);
    }

    /// <summary>
    /// 测试：验证不同日志级别都能正常写入
    /// </summary>
    [Theory]
    [InlineData(LogEventLevel.Debug, "调试日志")]
    [InlineData(LogEventLevel.Information, "信息日志")]
    [InlineData(LogEventLevel.Warning, "警告日志")]
    [InlineData(LogEventLevel.Error, "错误日志")]
    [InlineData(LogEventLevel.Fatal, "致命错误日志")]
    public void Logger_ShouldWriteLog_AtDifferentLevels(LogEventLevel level, string message)
    {
        // Act
        switch (level)
        {
            case LogEventLevel.Debug:
                _logger.Debug(message);
                break;
            case LogEventLevel.Information:
                _logger.Information(message);
                break;
            case LogEventLevel.Warning:
                _logger.Warning(message);
                break;
            case LogEventLevel.Error:
                _logger.Error(message);
                break;
            case LogEventLevel.Fatal:
                _logger.Fatal(message);
                break;
        }

        // Assert
        _inMemorySink.LogEvents.Should().ContainSingle();
        _inMemorySink.LogEvents.First().Level.Should().Be(level);
        _inMemorySink.LogEvents.First().RenderMessage().Should().Contain(message);
    }

    /// <summary>
    /// 测试：验证日志可以包含结构化属性
    /// </summary>
    [Fact]
    public void Logger_ShouldIncludeStructuredProperties_WhenPropertiesProvided()
    {
        // Arrange
        const string userId = "user-123";
        const string action = "FileUpload";

        // Act
        _logger.Information("用户 {UserId} 执行了 {Action} 操作", userId, action);

        // Assert
        var logEvent = _inMemorySink.LogEvents.First();
        logEvent.Properties.Should().ContainKey("UserId");
        logEvent.Properties.Should().ContainKey("Action");
        logEvent.Properties["UserId"].ToString().Should().Contain(userId);
        logEvent.Properties["Action"].ToString().Should().Contain(action);
    }

    /// <summary>
    /// 测试：验证异常信息可以正确记录
    /// </summary>
    [Fact]
    public void Logger_ShouldIncludeException_WhenExceptionProvided()
    {
        // Arrange
        var exception = new InvalidOperationException("测试异常");

        // Act
        _logger.Error(exception, "发生错误");

        // Assert
        var logEvent = _inMemorySink.LogEvents.First();
        logEvent.Exception.Should().NotBeNull();
        logEvent.Exception.Should().BeOfType<InvalidOperationException>();
        logEvent.Exception!.Message.Should().Be("测试异常");
    }

    /// <summary>
    /// 测试：验证从配置文件加载 Serilog 配置
    /// </summary>
    [Fact]
    public void SerilogConfiguration_ShouldLoadFromConfiguration()
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Serilog:MinimumLevel:Default"] = "Information",
                ["Serilog:MinimumLevel:Override:Microsoft"] = "Warning",
                ["Serilog:MinimumLevel:Override:System"] = "Warning"
            })
            .Build();

        var inMemorySink = new InMemorySink();
        
        // Act
        var logger = new LoggerConfiguration()
            .ReadFrom.Configuration(configuration)
            .WriteTo.Sink(inMemorySink)
            .CreateLogger();

        logger.Information("测试信息");
        logger.Debug("测试调试"); // 应该被过滤掉

        // Assert
        // 只有 Information 级别的日志应该被记录（Debug 被过滤）
        inMemorySink.LogEvents.Should().ContainSingle();
        inMemorySink.LogEvents.First().Level.Should().Be(LogEventLevel.Information);

        // 清理
        (logger as IDisposable)?.Dispose();
        inMemorySink.Dispose();
    }

    /// <summary>
    /// 测试：验证日志最小级别过滤
    /// </summary>
    [Fact]
    public void Logger_ShouldFilterLogs_BelowMinimumLevel()
    {
        // Arrange
        var inMemorySink = new InMemorySink();
        var logger = new LoggerConfiguration()
            .MinimumLevel.Warning() // 只记录 Warning 及以上级别
            .WriteTo.Sink(inMemorySink)
            .CreateLogger();

        // Act
        logger.Debug("调试日志");
        logger.Information("信息日志");
        logger.Warning("警告日志");
        logger.Error("错误日志");

        // Assert
        inMemorySink.LogEvents.Should().HaveCount(2); // 只有 Warning 和 Error
        inMemorySink.LogEvents.Should().OnlyContain(e => 
            e.Level >= LogEventLevel.Warning);

        // 清理
        (logger as IDisposable)?.Dispose();
        inMemorySink.Dispose();
    }

    /// <summary>
    /// 测试：验证日志上下文丰富器
    /// </summary>
    [Fact]
    public void Logger_ShouldEnrichWithContext_WhenEnrichersConfigured()
    {
        // Arrange
        var inMemorySink = new InMemorySink();
        var logger = new LoggerConfiguration()
            .Enrich.WithProperty("Application", "NexusNAS")
            .Enrich.WithProperty("Environment", "Test")
            .WriteTo.Sink(inMemorySink)
            .CreateLogger();

        // Act
        logger.Information("测试日志");

        // Assert
        var logEvent = _inMemorySink.LogEvents.FirstOrDefault();
        // 注意：这里使用新创建的 inMemorySink
        var newLogEvent = inMemorySink.LogEvents.First();
        newLogEvent.Properties.Should().ContainKey("Application");
        newLogEvent.Properties.Should().ContainKey("Environment");

        // 清理
        (logger as IDisposable)?.Dispose();
        inMemorySink.Dispose();
    }

    /// <summary>
    /// 测试：验证多条日志可以正确记录
    /// </summary>
    [Fact]
    public void Logger_ShouldRecordMultipleLogs_InCorrectOrder()
    {
        // Arrange & Act
        _logger.Information("第一条日志");
        _logger.Warning("第二条日志");
        _logger.Error("第三条日志");

        // Assert
        var logEvents = _inMemorySink.LogEvents.ToList();
        logEvents.Should().HaveCount(3);
        logEvents[0].RenderMessage().Should().Contain("第一条日志");
        logEvents[1].RenderMessage().Should().Contain("第二条日志");
        logEvents[2].RenderMessage().Should().Contain("第三条日志");
    }
}
