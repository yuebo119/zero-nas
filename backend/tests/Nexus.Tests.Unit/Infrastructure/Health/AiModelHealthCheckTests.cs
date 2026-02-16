using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Nexus.Infrastructure.AI;
using Nexus.Infrastructure.Health;

namespace Nexus.Tests.Unit.Infrastructure.Health;

/// <summary>
/// AiModelHealthCheck 单元测试
/// 验证正常路径、未初始化路径、异常路径和超时场景
/// </summary>
public class AiModelHealthCheckTests
{
    private readonly OnnxModelManager _mockModelManager;
    private readonly ILogger<AiModelHealthCheck> _mockLogger;
    private readonly AiModelHealthCheck _sut;

    public AiModelHealthCheckTests()
    {
        _mockModelManager = Substitute.For<OnnxModelManager>(
            Substitute.For<ILogger<OnnxModelManager>>());
        _mockLogger = Substitute.For<ILogger<AiModelHealthCheck>>();
        _sut = new AiModelHealthCheck(_mockModelManager, _mockLogger);
    }

    private static HealthCheckContext CreateContext(AiModelHealthCheck sut)
    {
        return new HealthCheckContext
        {
            Registration = new HealthCheckRegistration(
                "ai-model", sut, failureStatus: null, tags: null)
        };
    }

    #region 构造函数验证

    [Fact]
    public void 构造函数_ModelManager为null_应抛出ArgumentNullException()
    {
        // Act & Assert
        var act = () => new AiModelHealthCheck(null!, _mockLogger);
        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("modelManager");
    }

    [Fact]
    public void 构造函数_Logger为null_应抛出ArgumentNullException()
    {
        // Act & Assert
        var act = () => new AiModelHealthCheck(_mockModelManager, null!);
        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("logger");
    }

    #endregion

    #region 正常路径 - 已初始化

    [Fact]
    public async Task CheckHealthAsync_模型已初始化_应返回Healthy()
    {
        // Arrange
        _mockModelManager.IsInitialized.Returns(true);
        _mockModelManager.GetModelStatus().Returns(new Dictionary<string, bool>
        {
            ["FaceDetection"] = true,
            ["FaceRecognition"] = true,
            ["ClipImage"] = true,
            ["ClipText"] = true,
            ["SemanticSearch"] = true
        });

        var context = CreateContext(_sut);

        // Act
        var result = await _sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Description.Should().Contain("正常");
    }

    [Fact]
    public async Task CheckHealthAsync_模型已初始化_Data应包含各模型状态()
    {
        // Arrange
        _mockModelManager.IsInitialized.Returns(true);
        _mockModelManager.GetModelStatus().Returns(new Dictionary<string, bool>
        {
            ["FaceDetection"] = true,
            ["FaceRecognition"] = false,
            ["ClipImage"] = true,
            ["ClipText"] = true,
            ["SemanticSearch"] = true
        });

        var context = CreateContext(_sut);

        // Act
        var result = await _sut.CheckHealthAsync(context);

        // Assert
        result.Data.Should().ContainKey("FaceDetection");
        result.Data["FaceDetection"].Should().Be(true);
        result.Data.Should().ContainKey("FaceRecognition");
        result.Data["FaceRecognition"].Should().Be(false);
        result.Data.Should().ContainKey("ClipImage");
        result.Data["ClipImage"].Should().Be(true);
        result.Data.Should().ContainKey("ClipText");
        result.Data["ClipText"].Should().Be(true);
        result.Data.Should().ContainKey("SemanticSearch");
        result.Data["SemanticSearch"].Should().Be(true);
        result.Data.Should().ContainKey("isInitialized");
        result.Data["isInitialized"].Should().Be(true);
    }

    #endregion

    #region 未初始化路径

    [Fact]
    public async Task CheckHealthAsync_模型未初始化_应返回Degraded()
    {
        // Arrange
        _mockModelManager.IsInitialized.Returns(false);
        _mockModelManager.GetModelStatus().Returns(new Dictionary<string, bool>
        {
            ["FaceDetection"] = false,
            ["FaceRecognition"] = false,
            ["ClipImage"] = false,
            ["ClipText"] = false,
            ["SemanticSearch"] = false
        });

        var context = CreateContext(_sut);

        // Act
        var result = await _sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Description.Should().Contain("未初始化");
    }

    [Fact]
    public async Task CheckHealthAsync_模型未初始化_Data应包含isInitialized为false()
    {
        // Arrange
        _mockModelManager.IsInitialized.Returns(false);
        _mockModelManager.GetModelStatus().Returns(new Dictionary<string, bool>
        {
            ["FaceDetection"] = false,
            ["FaceRecognition"] = false,
            ["ClipImage"] = false,
            ["ClipText"] = false,
            ["SemanticSearch"] = false
        });

        var context = CreateContext(_sut);

        // Act
        var result = await _sut.CheckHealthAsync(context);

        // Assert
        result.Data.Should().ContainKey("isInitialized");
        result.Data["isInitialized"].Should().Be(false);
    }

    #endregion

    #region 异常路径

    [Fact]
    public async Task CheckHealthAsync_GetModelStatus抛出异常_应返回Degraded()
    {
        // Arrange
        var expectedException = new InvalidOperationException("模型管理器内部错误");
        _mockModelManager.GetModelStatus()
            .Returns<Dictionary<string, bool>>(_ => throw expectedException);

        var context = CreateContext(_sut);

        // Act
        var result = await _sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Description.Should().Contain("失败");
        result.Exception.Should().BeSameAs(expectedException);
    }

    [Fact]
    public async Task CheckHealthAsync_IsInitialized抛出异常_应返回Degraded()
    {
        // Arrange
        _mockModelManager.GetModelStatus().Returns(new Dictionary<string, bool>());
        _mockModelManager.IsInitialized.Returns(_ => throw new ObjectDisposedException("OnnxModelManager"));

        var context = CreateContext(_sut);

        // Act
        var result = await _sut.CheckHealthAsync(context);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Exception.Should().BeOfType<ObjectDisposedException>();
    }

    #endregion

    #region 超时场景

    [Fact]
    public async Task CheckHealthAsync_CancellationToken已取消_应返回Degraded超时()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel(); // 立即取消

        var context = CreateContext(_sut);

        // Act
        var result = await _sut.CheckHealthAsync(context, cts.Token);

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Description.Should().Contain("超时");
    }

    #endregion
}
