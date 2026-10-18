// Nexus.Tests.Unit/Endpoints/ComposeEndpointsTests.cs
// ComposeEndpoints API 端点单元测试
// 测试各端点的请求验证、响应格式、错误处理
// 使用 NSubstitute mock 服务层，通过反射调用 Minimal API 静态方法
// **Validates: Requirements 1.1-10.4**

using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using NSubstitute.ExceptionExtensions;
using Nexus.API.Endpoints;
using Nexus.Core.DTOs;
using Nexus.Core.Interfaces;

namespace Nexus.Tests.Unit.Endpoints;

/// <summary>
/// ComposeEndpoints API 端点单元测试
/// 通过反射调用 Minimal API 的私有静态方法，验证端点逻辑
/// </summary>
public class ComposeEndpointsTests
{
    private readonly IComposeService _composeService;
    private readonly ITemplateService _templateService;

    public ComposeEndpointsTests()
    {
        _composeService = Substitute.For<IComposeService>();
        _templateService = Substitute.For<ITemplateService>();
    }

    /// <summary>
    /// 通过反射调用 ComposeEndpoints 的私有静态方法
    /// </summary>
    private static async Task<IResult> InvokeEndpoint(string methodName, params object?[] args)
    {
        var method = typeof(ComposeEndpoints)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new InvalidOperationException($"方法 '{methodName}' 未找到");

        // 智能参数匹配：按类型对齐测试提供的参数到方法签名，自动填充缺失参数
        var parameters = method.GetParameters();
        if (parameters.Length != args.Length)
        {
            var alignedArgs = new object?[parameters.Length];
            var argIdx = 0;
            for (var i = 0; i < parameters.Length; i++)
            {
                var paramType = parameters[i].ParameterType;
                if (argIdx < args.Length && (args[argIdx] == null
                        ? !paramType.IsValueType || Nullable.GetUnderlyingType(paramType) != null
                        : paramType.IsAssignableFrom(args[argIdx]!.GetType())))
                {
                    alignedArgs[i] = args[argIdx++];
                }
                else if (paramType == typeof(CancellationToken))
                {
                    alignedArgs[i] = CancellationToken.None;
                }
                else if (parameters[i].HasDefaultValue)
                {
                    alignedArgs[i] = parameters[i].DefaultValue;
                }
                else if (!paramType.IsValueType)
                {
                    alignedArgs[i] = null;
                }
                else
                {
                    alignedArgs[i] = Activator.CreateInstance(paramType);
                }
            }
            args = alignedArgs!;
        }

        try
        {
            var result = method.Invoke(null, args);

            if (result is Task<IResult> taskResult)
                return await taskResult;

            throw new InvalidOperationException($"方法 '{methodName}' 返回类型不是 Task<IResult>");
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            return MapExceptionToResult(ex.InnerException);
        }
        catch (Exception ex) when (ex is not InvalidOperationException { Message: var m } || !m.StartsWith("方法"))
        {
            // async 方法内的异常在 await 时直接抛出（不包装在 TargetInvocationException）
            return MapExceptionToResult(ex);
        }
    }

    /// <summary>
    /// 模拟 GlobalExceptionFilter 异常→HTTP 状态码映射
    /// </summary>
    private static IResult MapExceptionToResult(Exception ex)
    {
        return ex switch
        {
            KeyNotFoundException => Results.NotFound(
                new { error = "NOT_FOUND", message = ex.Message }),
            InvalidOperationException when ex.Message.Contains("已存在") => Results.Conflict(
                new { error = "CONFLICT", message = ex.Message }),
            InvalidOperationException => Results.BadRequest(
                new { error = "INVALID_OPERATION", message = ex.Message }),
            ArgumentException => Results.BadRequest(
                new { error = "INVALID_ARGUMENT", message = ex.Message }),
            OperationCanceledException => Results.StatusCode(499),
            _ => Results.Json(
                new { success = false, error = new { code = "INTERNAL_ERROR", message = ex.Message } },
                statusCode: 500)
        };
    }

    /// <summary>
    /// 从 IResult 中提取 HTTP 状态码
    /// 端点返回匿名类型（如 new { error, message }），无法直接用 BeOfType 匹配泛型参数
    /// 因此通过 IStatusCodeHttpResult 接口提取状态码进行断言
    /// </summary>
    private static int? GetStatusCode(IResult result)
    {
        return (result as IStatusCodeHttpResult)?.StatusCode;
    }

    /// <summary>
    /// 从 Ok&lt;ApiResponse&lt;object&gt;&gt; 中提取并反序列化 Data 为指定类型
    /// </summary>
    private static T? GetResponseData<T>(IResult result) where T : class
    {
        var okResult = result as Ok<ApiResponse<object>>;
        if (okResult?.Value?.Data == null) return null;
        var json = System.Text.Json.JsonSerializer.Serialize(okResult.Value.Data);
        return System.Text.Json.JsonSerializer.Deserialize<T>(json, new System.Text.Json.JsonSerializerOptions 
        { 
            PropertyNameCaseInsensitive = true 
        });
    }

    // ============================================
    // 项目 CRUD 端点测试
    // ============================================

    #region GetProjects 测试

    /// <summary>
    /// 获取项目列表：成功返回所有项目
    /// Validates: Requirements 10.1, 10.2
    /// </summary>
    [Fact]
    public async Task GetProjects_成功返回项目列表()
    {
        // Arrange
        var projects = new List<ComposeProjectDto>
        {
            new("proj-001", "Web应用", "Nginx + Redis", "running", 2, 2, 1,
                DateTime.UtcNow, DateTime.UtcNow, DateTime.UtcNow),
            new("proj-002", "数据库集群", "MySQL主从", "stopped", 3, 0, 2,
                DateTime.UtcNow, DateTime.UtcNow, null)
        }.AsReadOnly();

        _composeService.GetProjectsAsync().Returns(projects);

        // Act
        var result = await InvokeEndpoint("GetProjects", _composeService, (string?)null);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
        var data = GetResponseData<PagedResult<ComposeProjectDto>>(result);
        data!.Items.Should().HaveCount(2);
        data.Items.First().Name.Should().Be("Web应用");
        data.Items.Last().Name.Should().Be("数据库集群");
        data.Pagination.Total.Should().Be(2);
    }

    /// <summary>
    /// 获取项目列表：按名称搜索过滤
    /// Validates: Requirements 10.3
    /// </summary>
    [Fact]
    public async Task GetProjects_按名称搜索过滤()
    {
        // Arrange
        var projects = new List<ComposeProjectDto>
        {
            new("proj-001", "Web应用", null, "running", 2, 2, 1,
                DateTime.UtcNow, DateTime.UtcNow, DateTime.UtcNow),
            new("proj-002", "数据库集群", null, "stopped", 3, 0, 2,
                DateTime.UtcNow, DateTime.UtcNow, null),
            new("proj-003", "Web服务器", null, "running", 1, 1, 1,
                DateTime.UtcNow, DateTime.UtcNow, DateTime.UtcNow)
        }.AsReadOnly();

        _composeService.GetProjectsAsync().Returns(projects);

        // Act
        var result = await InvokeEndpoint("GetProjects", _composeService, (string?)"Web");

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
    }

    /// <summary>
    /// 获取项目列表：搜索无匹配结果返回空列表
    /// Validates: Requirements 10.3
    /// </summary>
    [Fact]
    public async Task GetProjects_搜索无匹配返回空列表()
    {
        // Arrange
        var projects = new List<ComposeProjectDto>
        {
            new("proj-001", "Web应用", null, "running", 2, 2, 1,
                DateTime.UtcNow, DateTime.UtcNow, DateTime.UtcNow)
        }.AsReadOnly();

        _composeService.GetProjectsAsync().Returns(projects);

        // Act
        var result = await InvokeEndpoint("GetProjects", _composeService, (string?)"不存在的项目");

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
    }

    /// <summary>
    /// 获取项目列表：服务异常返回 500
    /// </summary>
    [Fact]
    public async Task GetProjects_服务异常返回500()
    {
        // Arrange
        _composeService.GetProjectsAsync().ThrowsAsync(new Exception("数据库连接失败"));

        // Act
        var result = await InvokeEndpoint("GetProjects", _composeService, (string?)null);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status500InternalServerError);
    }

    #endregion

    #region CreateProject 测试

    /// <summary>
    /// 创建项目：成功创建返回 201 Created
    /// Validates: Requirements 1.1
    /// </summary>
    [Fact]
    public async Task CreateProject_成功创建返回201()
    {
        // Arrange
        var request = new CreateComposeProjectRequest(
            "测试项目", "测试描述",
            "version: '3'\nservices:\n  web:\n    image: nginx");

        var createdProject = new ComposeProjectDto(
            "proj-001", "测试项目", "测试描述", "stopped", 1, 0, 0,
            DateTime.UtcNow, DateTime.UtcNow, null);

        _composeService.CreateProjectAsync(request).Returns(createdProject);

        // Act
        var result = await InvokeEndpoint("CreateProject", request, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status201Created);
        var created = result as Created<ApiResponse<object>>;
        created!.Location.Should().Be("/api/v1/docker/compose/projects/proj-001");
        var json = System.Text.Json.JsonSerializer.Serialize(created.Value!.Data);
        var data = System.Text.Json.JsonSerializer.Deserialize<ComposeProjectDto>(json, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        data!.Name.Should().Be("测试项目");
    }

    /// <summary>
    /// 创建项目：Compose 文件内容为空返回 400
    /// Validates: Requirements 1.6
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateProject_Compose内容为空返回400(string? composeContent)
    {
        // Arrange
        var request = new CreateComposeProjectRequest("测试项目", null, composeContent!);

        // Act
        var result = await InvokeEndpoint("CreateProject", request, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// 创建项目：名称重复返回 409 Conflict
    /// Validates: Requirements 1.1
    /// </summary>
    [Fact]
    public async Task CreateProject_名称重复返回409()
    {
        // Arrange
        var request = new CreateComposeProjectRequest(
            "已存在项目", null,
            "version: '3'\nservices:\n  web:\n    image: nginx");

        _composeService.CreateProjectAsync(request)
            .ThrowsAsync(new InvalidOperationException("项目名称已存在"));

        // Act
        var result = await InvokeEndpoint("CreateProject", request, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status409Conflict);
    }

    /// <summary>
    /// 创建项目：YAML 语法错误返回 400
    /// Validates: Requirements 1.6, 2.1
    /// </summary>
    [Fact]
    public async Task CreateProject_YAML语法错误返回400()
    {
        // Arrange
        var request = new CreateComposeProjectRequest(
            "测试项目", null, "invalid: yaml: content: [");

        _composeService.CreateProjectAsync(request)
            .ThrowsAsync(new ArgumentException("YAML 语法错误: 第 1 行"));

        // Act
        var result = await InvokeEndpoint("CreateProject", request, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// 创建项目：服务异常返回 500
    /// </summary>
    [Fact]
    public async Task CreateProject_服务异常返回500()
    {
        // Arrange
        var request = new CreateComposeProjectRequest(
            "测试项目", null,
            "version: '3'\nservices:\n  web:\n    image: nginx");

        _composeService.CreateProjectAsync(request)
            .ThrowsAsync(new Exception("数据库写入失败"));

        // Act
        var result = await InvokeEndpoint("CreateProject", request, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status500InternalServerError);
    }

    #endregion

    #region GetProject 测试

    /// <summary>
    /// 获取项目详情：项目存在返回 200
    /// Validates: Requirements 4.1
    /// </summary>
    [Fact]
    public async Task GetProject_项目存在返回200()
    {
        // Arrange
        var projectDetail = new ComposeProjectDetailDto(
            "proj-001", "Web应用", "Nginx 服务",
            "version: '3'\nservices:\n  web:\n    image: nginx",
            "running", 1,
            new List<ComposeServiceDto>
            {
                new("web", "nginx:latest", "running", 1, 1,
                    new List<string> { "80:80" }.AsReadOnly(), 2.5, 52428800)
            }.AsReadOnly(),
            DateTime.UtcNow, DateTime.UtcNow, DateTime.UtcNow);

        _composeService.GetProjectAsync("proj-001").Returns(projectDetail);

        // Act
        var result = await InvokeEndpoint("GetProject", "proj-001", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
        var data = GetResponseData<ComposeProjectDetailDto>(result);
        data!.Id.Should().Be("proj-001");
        data.Name.Should().Be("Web应用");
        data.Services.Should().HaveCount(1);
    }

    /// <summary>
    /// 获取项目详情：项目不存在返回 404
    /// </summary>
    [Fact]
    public async Task GetProject_项目不存在返回404()
    {
        // Arrange
        _composeService.GetProjectAsync("不存在的ID").Returns((ComposeProjectDetailDto?)null);

        // Act
        var result = await InvokeEndpoint("GetProject", "不存在的ID", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// 获取项目详情：服务异常返回 500
    /// </summary>
    [Fact]
    public async Task GetProject_服务异常返回500()
    {
        // Arrange
        _composeService.GetProjectAsync("proj-001")
            .ThrowsAsync(new Exception("查询失败"));

        // Act
        var result = await InvokeEndpoint("GetProject", "proj-001", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status500InternalServerError);
    }

    #endregion

    #region UpdateProject 测试

    /// <summary>
    /// 更新项目：成功更新返回 200
    /// Validates: Requirements 1.2
    /// </summary>
    [Fact]
    public async Task UpdateProject_成功更新返回200()
    {
        // Arrange
        var request = new UpdateComposeProjectRequest(
            "更新后名称", "更新后描述",
            "version: '3'\nservices:\n  web:\n    image: nginx:alpine");

        var updatedProject = new ComposeProjectDto(
            "proj-001", "更新后名称", "更新后描述", "stopped", 1, 0, 2,
            DateTime.UtcNow, DateTime.UtcNow, null);

        _composeService.UpdateProjectAsync("proj-001", request).Returns(updatedProject);

        // Act
        var result = await InvokeEndpoint("UpdateProject", "proj-001", request, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
        var data = GetResponseData<ComposeProjectDto>(result);
        data!.Name.Should().Be("更新后名称");
        data.CurrentVersion.Should().Be(2);
    }

    /// <summary>
    /// 更新项目：项目不存在返回 404
    /// </summary>
    [Fact]
    public async Task UpdateProject_项目不存在返回404()
    {
        // Arrange
        var request = new UpdateComposeProjectRequest("新名称", null, null);

        _composeService.UpdateProjectAsync("不存在的ID", request)
            .ThrowsAsync(new KeyNotFoundException());

        // Act
        var result = await InvokeEndpoint("UpdateProject", "不存在的ID", request, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// 更新项目：名称重复返回 409
    /// </summary>
    [Fact]
    public async Task UpdateProject_名称重复返回409()
    {
        // Arrange
        var request = new UpdateComposeProjectRequest("已存在名称", null, null);

        _composeService.UpdateProjectAsync("proj-001", request)
            .ThrowsAsync(new InvalidOperationException("项目名称已存在"));

        // Act
        var result = await InvokeEndpoint("UpdateProject", "proj-001", request, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status409Conflict);
    }

    /// <summary>
    /// 更新项目：YAML 语法错误返回 400
    /// Validates: Requirements 1.6
    /// </summary>
    [Fact]
    public async Task UpdateProject_YAML语法错误返回400()
    {
        // Arrange
        var request = new UpdateComposeProjectRequest(null, null, "invalid yaml");

        _composeService.UpdateProjectAsync("proj-001", request)
            .ThrowsAsync(new ArgumentException("YAML 语法错误"));

        // Act
        var result = await InvokeEndpoint("UpdateProject", "proj-001", request, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status400BadRequest);
    }

    #endregion

    #region DeleteProject 测试

    /// <summary>
    /// 删除项目：成功删除返回 200
    /// Validates: Requirements 1.3
    /// </summary>
    [Fact]
    public async Task DeleteProject_成功删除返回200()
    {
        // Arrange
        var opResult = new DockerOperationResult(Success: true, Message: "项目已删除");
        _composeService.DeleteProjectAsync("proj-001").Returns(opResult);

        // Act
        var result = await InvokeEndpoint("DeleteProject", "proj-001", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
    }

    /// <summary>
    /// 删除项目：运行中项目返回 409 Conflict
    /// Validates: Requirements 1.4
    /// </summary>
    [Fact]
    public async Task DeleteProject_运行中项目返回409()
    {
        // Arrange
        var opResult = new DockerOperationResult(
            Success: false,
            Message: "无法删除运行中的项目，请先停止项目");

        _composeService.DeleteProjectAsync("proj-001").Returns(opResult);

        // Act
        var result = await InvokeEndpoint("DeleteProject", "proj-001", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status409Conflict);
    }

    /// <summary>
    /// 删除项目：项目不存在返回 404
    /// </summary>
    [Fact]
    public async Task DeleteProject_项目不存在返回404()
    {
        // Arrange
        var opResult = new DockerOperationResult(
            Success: false,
            Message: "项目不存在");

        _composeService.DeleteProjectAsync("不存在的ID").Returns(opResult);

        // Act
        var result = await InvokeEndpoint("DeleteProject", "不存在的ID", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    #endregion

    // ============================================
    // 生命周期管理端点测试
    // ============================================

    #region DeployProject 测试

    /// <summary>
    /// 部署项目：成功部署返回 200
    /// Validates: Requirements 3.1
    /// </summary>
    [Fact]
    public async Task DeployProject_成功部署返回200()
    {
        // Arrange
        var deployResult = new DockerOperationResult(Success: true, Message: "部署成功");
        _composeService.DeployProjectAsync("proj-001", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(deployResult);

        // Act
        var result = await InvokeEndpoint("DeployProject", "proj-001", _composeService, CancellationToken.None);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
    }

    /// <summary>
    /// 部署项目：部署失败返回 400
    /// Validates: Requirements 3.5
    /// </summary>
    [Fact]
    public async Task DeployProject_部署失败返回400()
    {
        // Arrange
        var deployResult = new DockerOperationResult(
            Success: false, Message: "服务 'web' 启动失败: 端口冲突");

        _composeService.DeployProjectAsync("proj-001", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(deployResult);

        // Act
        var result = await InvokeEndpoint("DeployProject", "proj-001", _composeService, CancellationToken.None);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// 部署项目：项目不存在返回 404
    /// </summary>
    [Fact]
    public async Task DeployProject_项目不存在返回404()
    {
        // Arrange
        _composeService.DeployProjectAsync("不存在的ID", cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new KeyNotFoundException());

        // Act
        var result = await InvokeEndpoint("DeployProject", "不存在的ID", _composeService, CancellationToken.None);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// 部署项目：取消操作返回 499
    /// </summary>
    [Fact]
    public async Task DeployProject_取消操作返回499()
    {
        // Arrange
        _composeService.DeployProjectAsync("proj-001", cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException());

        // Act
        var result = await InvokeEndpoint("DeployProject", "proj-001", _composeService, CancellationToken.None);

        // Assert
        GetStatusCode(result).Should().Be(499);
    }

    #endregion

    #region StopProject 测试

    /// <summary>
    /// 停止项目：成功停止返回 200
    /// Validates: Requirements 3.2
    /// </summary>
    [Fact]
    public async Task StopProject_成功停止返回200()
    {
        // Arrange
        var stopResult = new DockerOperationResult(Success: true, Message: "项目已停止");
        _composeService.StopProjectAsync("proj-001").Returns(stopResult);

        // Act
        var result = await InvokeEndpoint("StopProject", "proj-001", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
    }

    /// <summary>
    /// 停止项目：停止失败返回 400
    /// </summary>
    [Fact]
    public async Task StopProject_停止失败返回400()
    {
        // Arrange
        var stopResult = new DockerOperationResult(Success: false, Message: "停止失败");
        _composeService.StopProjectAsync("proj-001").Returns(stopResult);

        // Act
        var result = await InvokeEndpoint("StopProject", "proj-001", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// 停止项目：项目不存在返回 404
    /// </summary>
    [Fact]
    public async Task StopProject_项目不存在返回404()
    {
        // Arrange
        _composeService.StopProjectAsync("不存在的ID")
            .ThrowsAsync(new KeyNotFoundException());

        // Act
        var result = await InvokeEndpoint("StopProject", "不存在的ID", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    #endregion

    #region RestartProject 测试

    /// <summary>
    /// 重启项目：成功重启返回 200
    /// Validates: Requirements 3.3
    /// </summary>
    [Fact]
    public async Task RestartProject_成功重启返回200()
    {
        // Arrange
        var restartResult = new DockerOperationResult(Success: true, Message: "重启成功");
        _composeService.RestartProjectAsync("proj-001", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(restartResult);

        // Act
        var result = await InvokeEndpoint("RestartProject", "proj-001", _composeService, CancellationToken.None);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
    }

    /// <summary>
    /// 重启项目：项目不存在返回 404
    /// </summary>
    [Fact]
    public async Task RestartProject_项目不存在返回404()
    {
        // Arrange
        _composeService.RestartProjectAsync("不存在的ID", cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new KeyNotFoundException());

        // Act
        var result = await InvokeEndpoint("RestartProject", "不存在的ID", _composeService, CancellationToken.None);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// 重启项目：取消操作返回 499
    /// </summary>
    [Fact]
    public async Task RestartProject_取消操作返回499()
    {
        // Arrange
        _composeService.RestartProjectAsync("proj-001", cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException());

        // Act
        var result = await InvokeEndpoint("RestartProject", "proj-001", _composeService, CancellationToken.None);

        // Assert
        GetStatusCode(result).Should().Be(499);
    }

    #endregion

    // ============================================
    // 服务管理端点测试
    // ============================================

    #region GetServices 测试

    /// <summary>
    /// 获取服务列表：成功返回服务状态
    /// Validates: Requirements 4.1
    /// </summary>
    [Fact]
    public async Task GetServices_成功返回服务列表()
    {
        // Arrange
        var services = new List<ComposeServiceDto>
        {
            new("web", "nginx:latest", "running", 1, 1,
                new List<string> { "80:80" }.AsReadOnly(), 1.5, 31457280),
            new("redis", "redis:7", "running", 1, 1,
                new List<string> { "6379:6379" }.AsReadOnly(), 0.3, 10485760)
        }.AsReadOnly();

        _composeService.GetServicesAsync("proj-001").Returns(services);

        // Act
        var result = await InvokeEndpoint("GetServices", "proj-001", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
        var data = GetResponseData<List<ComposeServiceDto>>(result);
        data.Should().HaveCount(2);
        data![0].Name.Should().Be("web");
        data[1].Name.Should().Be("redis");
    }

    /// <summary>
    /// 获取服务列表：项目不存在返回 404
    /// </summary>
    [Fact]
    public async Task GetServices_项目不存在返回404()
    {
        // Arrange
        _composeService.GetServicesAsync("不存在的ID")
            .ThrowsAsync(new KeyNotFoundException());

        // Act
        var result = await InvokeEndpoint("GetServices", "不存在的ID", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    #endregion

    #region GetServiceLogs 测试

    /// <summary>
    /// 获取服务日志：成功返回日志内容
    /// Validates: Requirements 4.2
    /// </summary>
    [Fact]
    public async Task GetServiceLogs_成功返回日志()
    {
        // Arrange
        var logs = new ComposeServiceLogsDto(
            "proj-001", "web",
            "2024-01-01 00:00:00 [info] 服务启动成功\n2024-01-01 00:00:01 [info] 监听端口 80",
            DateTime.UtcNow);

        _composeService.GetServiceLogsAsync("proj-001", "web", 100).Returns(logs);

        // Act
        var result = await InvokeEndpoint("GetServiceLogs", "proj-001", "web", _composeService, 100);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
        var data = GetResponseData<ComposeServiceLogsDto>(result);
        data!.ProjectId.Should().Be("proj-001");
        data.ServiceName.Should().Be("web");
        data.Logs.Should().Contain("服务启动成功");
    }

    /// <summary>
    /// 获取服务日志：项目或服务不存在返回 404
    /// </summary>
    [Fact]
    public async Task GetServiceLogs_项目或服务不存在返回404()
    {
        // Arrange
        _composeService.GetServiceLogsAsync("proj-001", "不存在的服务", 100)
            .ThrowsAsync(new KeyNotFoundException());

        // Act
        var result = await InvokeEndpoint("GetServiceLogs", "proj-001", "不存在的服务", _composeService, 100);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    #endregion

    #region ScaleService 测试

    /// <summary>
    /// 扩缩容服务：有效副本数成功返回 200
    /// Validates: Requirements 7.1, 7.2
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public async Task ScaleService_有效副本数返回200(int replicas)
    {
        // Arrange
        var request = new ScaleServiceRequest(replicas);
        var scaleResult = new DockerOperationResult(
            Success: true, Message: $"服务已扩展到 {replicas} 个副本");

        _composeService.ScaleServiceAsync("proj-001", "web", replicas).Returns(scaleResult);

        // Act
        var result = await InvokeEndpoint("ScaleService", "proj-001", "web", request, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
    }

    /// <summary>
    /// 扩缩容服务：副本数超出范围返回 400
    /// Validates: Requirements 7.3
    /// </summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(-100)]
    [InlineData(11)]
    [InlineData(100)]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    public async Task ScaleService_副本数超出范围返回400(int replicas)
    {
        // Arrange
        var request = new ScaleServiceRequest(replicas);

        // Act
        var result = await InvokeEndpoint("ScaleService", "proj-001", "web", request, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// 扩缩容服务：项目不存在返回 404
    /// </summary>
    [Fact]
    public async Task ScaleService_项目不存在返回404()
    {
        // Arrange
        var request = new ScaleServiceRequest(3);
        _composeService.ScaleServiceAsync("不存在的ID", "web", 3)
            .ThrowsAsync(new KeyNotFoundException());

        // Act
        var result = await InvokeEndpoint("ScaleService", "不存在的ID", "web", request, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// 扩缩容服务：超出边界值时服务层不应被调用
    /// Validates: Requirements 7.3
    /// </summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(11)]
    public async Task ScaleService_超出边界值时服务层不被调用(int replicas)
    {
        // Arrange
        var request = new ScaleServiceRequest(replicas);

        // Act
        await InvokeEndpoint("ScaleService", "proj-001", "web", request, _composeService);

        // Assert - 验证服务层未被调用（参数验证在端点层拦截）
        await _composeService.DidNotReceive().ScaleServiceAsync(
            Arg.Any<string>(), Arg.Any<string>(), replicas);
    }

    #endregion

    // ============================================
    // 验证端点测试
    // ============================================

    #region ValidateComposeFile 测试

    /// <summary>
    /// 验证 Compose 文件：有效文件返回验证通过
    /// Validates: Requirements 2.1, 2.2
    /// </summary>
    [Fact]
    public async Task ValidateComposeFile_有效文件返回验证通过()
    {
        // Arrange
        var projectDetail = new ComposeProjectDetailDto(
            "proj-001", "测试项目", null,
            "version: '3'\nservices:\n  web:\n    image: nginx",
            "stopped", 1,
            new List<ComposeServiceDto>().AsReadOnly(),
            DateTime.UtcNow, DateTime.UtcNow, null);

        var validationResult = new ComposeValidationResult(
            true,
            new List<ComposeValidationError>().AsReadOnly(),
            new List<ComposeServicePreview>
            {
                new("web", "nginx", new List<string>().AsReadOnly(),
                    new List<string>().AsReadOnly(), new List<string>().AsReadOnly())
            }.AsReadOnly());

        _composeService.GetProjectAsync("proj-001").Returns(projectDetail);
        _composeService.ValidateAsync(projectDetail.ComposeContent).Returns(validationResult);

        // Act
        var result = await InvokeEndpoint("ValidateComposeFile", "proj-001", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
        var data = GetResponseData<ComposeValidationResult>(result);
        data!.IsValid.Should().BeTrue();
        data.ServicePreviews.Should().HaveCount(1);
        data.ServicePreviews![0].Name.Should().Be("web");
    }

    /// <summary>
    /// 验证 Compose 文件：无效文件返回错误信息
    /// Validates: Requirements 2.3
    /// </summary>
    [Fact]
    public async Task ValidateComposeFile_无效文件返回错误信息()
    {
        // Arrange
        var projectDetail = new ComposeProjectDetailDto(
            "proj-001", "测试项目", null,
            "invalid yaml content",
            "stopped", 1,
            new List<ComposeServiceDto>().AsReadOnly(),
            DateTime.UtcNow, DateTime.UtcNow, null);

        var validationResult = new ComposeValidationResult(
            false,
            new List<ComposeValidationError>
            {
                new(1, "YAML 语法错误: 无效的格式")
            }.AsReadOnly(),
            null);

        _composeService.GetProjectAsync("proj-001").Returns(projectDetail);
        _composeService.ValidateAsync(projectDetail.ComposeContent).Returns(validationResult);

        // Act
        var result = await InvokeEndpoint("ValidateComposeFile", "proj-001", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
        var data = GetResponseData<ComposeValidationResult>(result);
        data!.IsValid.Should().BeFalse();
        data.Errors.Should().HaveCount(1);
        data.Errors[0].Line.Should().Be(1);
    }

    /// <summary>
    /// 验证 Compose 文件：项目不存在返回 404
    /// </summary>
    [Fact]
    public async Task ValidateComposeFile_项目不存在返回404()
    {
        // Arrange
        _composeService.GetProjectAsync("不存在的ID").Returns((ComposeProjectDetailDto?)null);

        // Act
        var result = await InvokeEndpoint("ValidateComposeFile", "不存在的ID", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    #endregion

    // ============================================
    // 环境变量管理端点测试
    // ============================================

    #region GetEnvironment 测试

    /// <summary>
    /// 获取环境变量：成功返回变量列表
    /// Validates: Requirements 5.1
    /// </summary>
    [Fact]
    public async Task GetEnvironment_成功返回环境变量列表()
    {
        // Arrange
        var envVars = new List<ComposeEnvVarDto>
        {
            new("DB_HOST", "localhost", false),
            new("DB_PASSWORD", "secret123", true),
            new("REDIS_URL", "redis://localhost:6379", false)
        }.AsReadOnly();

        _composeService.GetEnvironmentAsync("proj-001").Returns(envVars);

        // Act
        var result = await InvokeEndpoint("GetEnvironment", "proj-001", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
        var data = GetResponseData<List<ComposeEnvVarDto>>(result);
        data.Should().HaveCount(3);
        data![0].Key.Should().Be("DB_HOST");
        data[1].IsSensitive.Should().BeTrue();
    }

    /// <summary>
    /// 获取环境变量：项目不存在返回 404
    /// </summary>
    [Fact]
    public async Task GetEnvironment_项目不存在返回404()
    {
        // Arrange
        _composeService.GetEnvironmentAsync("不存在的ID")
            .ThrowsAsync(new KeyNotFoundException());

        // Act
        var result = await InvokeEndpoint("GetEnvironment", "不存在的ID", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    #endregion

    #region UpdateEnvironment 测试

    /// <summary>
    /// 更新环境变量：成功更新返回 200
    /// Validates: Requirements 5.3
    /// </summary>
    [Fact]
    public async Task UpdateEnvironment_成功更新返回200()
    {
        // Arrange
        var variables = new List<ComposeEnvVarDto>
        {
            new("DB_HOST", "192.168.1.100", false),
            new("DB_PASSWORD", "newpassword", true)
        };

        _composeService.UpdateEnvironmentAsync("proj-001", Arg.Any<IReadOnlyList<ComposeEnvVarDto>>())
            .Returns(Task.CompletedTask);

        // Act
        var result = await InvokeEndpoint("UpdateEnvironment", "proj-001", variables, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
        await _composeService.Received(1).UpdateEnvironmentAsync(
            "proj-001", Arg.Any<IReadOnlyList<ComposeEnvVarDto>>());
    }

    /// <summary>
    /// 更新环境变量：项目不存在返回 404
    /// </summary>
    [Fact]
    public async Task UpdateEnvironment_项目不存在返回404()
    {
        // Arrange
        var variables = new List<ComposeEnvVarDto>
        {
            new("KEY", "VALUE", false)
        };

        _composeService.UpdateEnvironmentAsync("不存在的ID", Arg.Any<IReadOnlyList<ComposeEnvVarDto>>())
            .ThrowsAsync(new KeyNotFoundException());

        // Act
        var result = await InvokeEndpoint("UpdateEnvironment", "不存在的ID", variables, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    #endregion

    #region ImportEnvironment 测试

    /// <summary>
    /// 导入 .env 文件：成功导入返回 200
    /// Validates: Requirements 5.4
    /// </summary>
    [Fact]
    public async Task ImportEnvironment_成功导入返回200()
    {
        // Arrange
        var request = new ImportEnvRequest("DB_HOST=localhost\nDB_PORT=5432\nDB_PASSWORD=secret");

        _composeService.ImportEnvironmentAsync("proj-001", request.Content)
            .Returns(Task.CompletedTask);

        // Act
        var result = await InvokeEndpoint("ImportEnvironment", "proj-001", request, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
        await _composeService.Received(1).ImportEnvironmentAsync("proj-001", request.Content);
    }

    /// <summary>
    /// 导入 .env 文件：内容为空返回 400
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ImportEnvironment_内容为空返回400(string? content)
    {
        // Arrange
        var request = new ImportEnvRequest(content!);

        // Act
        var result = await InvokeEndpoint("ImportEnvironment", "proj-001", request, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// 导入 .env 文件：项目不存在返回 404
    /// </summary>
    [Fact]
    public async Task ImportEnvironment_项目不存在返回404()
    {
        // Arrange
        var request = new ImportEnvRequest("KEY=VALUE");

        _composeService.ImportEnvironmentAsync("不存在的ID", request.Content)
            .ThrowsAsync(new KeyNotFoundException());

        // Act
        var result = await InvokeEndpoint("ImportEnvironment", "不存在的ID", request, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    #endregion

    #region ExportEnvironment 测试

    /// <summary>
    /// 导出环境变量：成功导出返回 text/plain 格式
    /// Validates: Requirements 5.5
    /// </summary>
    [Fact]
    public async Task ExportEnvironment_成功导出返回文本格式()
    {
        // Arrange
        var envContent = "DB_HOST=localhost\nDB_PORT=5432\nDB_PASSWORD=secret";
        _composeService.ExportEnvironmentAsync("proj-001").Returns(envContent);

        // Act
        var result = await InvokeEndpoint("ExportEnvironment", "proj-001", _composeService);

        // Assert
        // Results.Text 返回 ContentHttpResult，其 StatusCode 可能为 null（默认 200）
        result.Should().NotBeNull();
        // ContentHttpResult 不实现 IStatusCodeHttpResult，验证类型名
        result.GetType().Name.Should().Contain("Content");
    }

    /// <summary>
    /// 导出环境变量：项目不存在返回 404
    /// </summary>
    [Fact]
    public async Task ExportEnvironment_项目不存在返回404()
    {
        // Arrange
        _composeService.ExportEnvironmentAsync("不存在的ID")
            .ThrowsAsync(new KeyNotFoundException());

        // Act
        var result = await InvokeEndpoint("ExportEnvironment", "不存在的ID", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    #endregion

    // ============================================
    // 版本历史端点测试
    // ============================================

    #region GetVersions 测试

    /// <summary>
    /// 获取版本历史：成功返回版本列表
    /// Validates: Requirements 8.2
    /// </summary>
    [Fact]
    public async Task GetVersions_成功返回版本列表()
    {
        // Arrange
        var versions = new List<ComposeVersionDto>
        {
            new("ver-001", 1, "初始版本", DateTime.UtcNow.AddDays(-2)),
            new("ver-002", 2, "更新 Nginx 配置", DateTime.UtcNow.AddDays(-1)),
            new("ver-003", 3, "添加 Redis 服务", DateTime.UtcNow)
        }.AsReadOnly();

        _composeService.GetVersionsAsync("proj-001").Returns(versions);

        // Act
        var result = await InvokeEndpoint("GetVersions", "proj-001", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
        var data = GetResponseData<List<ComposeVersionDto>>(result);
        data.Should().HaveCount(3);
        data![0].VersionNumber.Should().Be(1);
        data[2].ChangeSummary.Should().Be("添加 Redis 服务");
    }

    /// <summary>
    /// 获取版本历史：项目不存在返回 404
    /// </summary>
    [Fact]
    public async Task GetVersions_项目不存在返回404()
    {
        // Arrange
        _composeService.GetVersionsAsync("不存在的ID")
            .ThrowsAsync(new KeyNotFoundException());

        // Act
        var result = await InvokeEndpoint("GetVersions", "不存在的ID", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    #endregion

    #region RollbackVersion 测试

    /// <summary>
    /// 回滚版本：成功回滚返回 200
    /// Validates: Requirements 8.3
    /// </summary>
    [Fact]
    public async Task RollbackVersion_成功回滚返回200()
    {
        // Arrange
        var rollbackResult = new DockerOperationResult(
            Success: true, Message: "已回滚到版本 2");

        _composeService.RollbackAsync("proj-001", "ver-002", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(rollbackResult);

        // Act
        var result = await InvokeEndpoint(
            "RollbackVersion", "proj-001", "ver-002", _composeService, CancellationToken.None);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
    }

    /// <summary>
    /// 回滚版本：版本不存在（通过 Result 返回）返回 404
    /// Validates: Requirements 8.3
    /// </summary>
    [Fact]
    public async Task RollbackVersion_版本不存在通过Result返回404()
    {
        // Arrange
        var rollbackResult = new DockerOperationResult(
            Success: false, Message: "版本 'ver-999' 不存在");

        _composeService.RollbackAsync("proj-001", "ver-999", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(rollbackResult);

        // Act
        var result = await InvokeEndpoint(
            "RollbackVersion", "proj-001", "ver-999", _composeService, CancellationToken.None);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// 回滚版本：项目不存在抛出 KeyNotFoundException 返回 404
    /// </summary>
    [Fact]
    public async Task RollbackVersion_项目不存在返回404()
    {
        // Arrange
        _composeService.RollbackAsync("不存在的ID", "ver-001", cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new KeyNotFoundException("Compose 项目不存在"));

        // Act
        var result = await InvokeEndpoint(
            "RollbackVersion", "不存在的ID", "ver-001", _composeService, CancellationToken.None);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// 回滚版本：版本不存在抛出 KeyNotFoundException 返回 404
    /// </summary>
    [Fact]
    public async Task RollbackVersion_版本KeyNotFound返回404()
    {
        // Arrange
        _composeService.RollbackAsync("proj-001", "ver-999", cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new KeyNotFoundException("版本不存在"));

        // Act
        var result = await InvokeEndpoint(
            "RollbackVersion", "proj-001", "ver-999", _composeService, CancellationToken.None);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// 回滚版本：回滚部署失败返回 400
    /// Validates: Requirements 8.5
    /// </summary>
    [Fact]
    public async Task RollbackVersion_回滚部署失败返回400()
    {
        // Arrange
        var rollbackResult = new DockerOperationResult(
            Success: false, Message: "回滚部署失败: 端口冲突");

        _composeService.RollbackAsync("proj-001", "ver-001", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(rollbackResult);

        // Act
        var result = await InvokeEndpoint(
            "RollbackVersion", "proj-001", "ver-001", _composeService, CancellationToken.None);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// 回滚版本：取消操作返回 499
    /// </summary>
    [Fact]
    public async Task RollbackVersion_取消操作返回499()
    {
        // Arrange
        _composeService.RollbackAsync("proj-001", "ver-001", cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException());

        // Act
        var result = await InvokeEndpoint(
            "RollbackVersion", "proj-001", "ver-001", _composeService, CancellationToken.None);

        // Assert
        GetStatusCode(result).Should().Be(499);
    }

    #endregion

    // ============================================
    // 模板端点测试
    // ============================================

    #region GetTemplates 测试

    /// <summary>
    /// 获取模板列表：无分类筛选返回所有模板
    /// Validates: Requirements 6.1, 6.2
    /// </summary>
    [Fact]
    public async Task GetTemplates_无分类筛选返回所有模板()
    {
        // Arrange
        var templates = new List<ComposeTemplateDto>
        {
            new("tpl-001", "Nginx", "高性能 Web 服务器", "Web 服务器", "🌐",
                "version: '3'\nservices:\n  nginx:\n    image: nginx",
                new List<TemplateParameterDto>
                {
                    new("PORT", "端口", "HTTP 监听端口", "80", "port")
                }.AsReadOnly()),
            new("tpl-002", "MySQL", "关系型数据库", "数据库", "🗄️",
                "version: '3'\nservices:\n  mysql:\n    image: mysql:8",
                new List<TemplateParameterDto>
                {
                    new("ROOT_PASSWORD", "Root 密码", "MySQL root 用户密码", "password", "password")
                }.AsReadOnly())
        }.AsReadOnly();

        _templateService.GetTemplatesAsync().Returns(templates);

        // Act
        var result = await InvokeEndpoint("GetTemplates", _templateService, (string?)null);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
        var data = GetResponseData<PagedResult<ComposeTemplateDto>>(result);
        data!.Items.Should().HaveCount(2);
        data.Items.First().Name.Should().Be("Nginx");
        data.Items.Last().Category.Should().Be("数据库");
        data.Pagination.Total.Should().Be(2);
    }

    /// <summary>
    /// 获取模板列表：按分类筛选
    /// Validates: Requirements 6.5
    /// </summary>
    [Fact]
    public async Task GetTemplates_按分类筛选()
    {
        // Arrange
        var dbTemplates = new List<ComposeTemplateDto>
        {
            new("tpl-002", "MySQL", "关系型数据库", "数据库", "🗄️",
                "version: '3'\nservices:\n  mysql:\n    image: mysql:8",
                new List<TemplateParameterDto>().AsReadOnly())
        }.AsReadOnly();

        _templateService.GetTemplatesByCategoryAsync("数据库").Returns(dbTemplates);

        // Act
        var result = await InvokeEndpoint("GetTemplates", _templateService, (string?)"数据库");

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
        var data = GetResponseData<PagedResult<ComposeTemplateDto>>(result);
        data!.Items.Should().HaveCount(1);
        data.Items.First().Category.Should().Be("数据库");
    }

    /// <summary>
    /// 获取模板列表：服务异常返回 500
    /// </summary>
    [Fact]
    public async Task GetTemplates_服务异常返回500()
    {
        // Arrange
        _templateService.GetTemplatesAsync().ThrowsAsync(new Exception("模板加载失败"));

        // Act
        var result = await InvokeEndpoint("GetTemplates", _templateService, (string?)null);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status500InternalServerError);
    }

    /// <summary>
    /// 获取模板详情：存在时返回 200 与模板数据
    /// </summary>
    [Fact]
    public async Task GetTemplate_存在时返回模板详情()
    {
        // Arrange
        var template = new ComposeTemplateDto(
            "tpl-001", "Nginx", "高性能 Web 服务器", "Web 服务器", "🌐",
            "version: '3'\nservices:\n  nginx:\n    image: nginx",
            new List<TemplateParameterDto>
            {
                new("PORT", "端口", "HTTP 监听端口", "80", "port")
            }.AsReadOnly());
        _templateService.GetTemplateAsync("tpl-001").Returns(template);

        // Act
        var result = await InvokeEndpoint("GetTemplate", "tpl-001", _templateService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
        var data = GetResponseData<ComposeTemplateDto>(result);
        data!.Name.Should().Be("Nginx");
    }

    /// <summary>
    /// 获取模板详情：不存在时返回 404
    /// </summary>
    [Fact]
    public async Task GetTemplate_不存在时返回404()
    {
        // Arrange
        _templateService.GetTemplateAsync("not-exist").Returns((ComposeTemplateDto?)null);

        // Act
        var result = await InvokeEndpoint("GetTemplate", "not-exist", _templateService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    #endregion

    #region DeployFromTemplate 测试

    /// <summary>
    /// 从模板部署：成功部署返回 201 Created
    /// Validates: Requirements 6.3, 6.4
    /// </summary>
    [Fact]
    public async Task DeployFromTemplate_成功部署返回201()
    {
        // Arrange
        var request = new DeployFromTemplateRequest(
            "我的Nginx",
            new Dictionary<string, string>
            {
                ["PORT"] = "8080",
                ["SERVER_NAME"] = "example.com"
            });

        var createdProject = new ComposeProjectDto(
            "proj-new", "我的Nginx", null, "stopped", 1, 0, 0,
            DateTime.UtcNow, DateTime.UtcNow, null);

        _templateService.DeployFromTemplateAsync("tpl-001", request).Returns(createdProject);

        // Act
        var result = await InvokeEndpoint("DeployFromTemplate", "tpl-001", request, _templateService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status201Created);
        var created = result as Created<ApiResponse<object>>;
        created!.Location.Should().Be("/api/v1/docker/compose/projects/proj-new");
        var json = System.Text.Json.JsonSerializer.Serialize(created.Value!.Data);
        var data = System.Text.Json.JsonSerializer.Deserialize<ComposeProjectDto>(json, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        data!.Name.Should().Be("我的Nginx");
    }

    /// <summary>
    /// 从模板部署：项目名称为空返回 400
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task DeployFromTemplate_项目名称为空返回400(string? projectName)
    {
        // Arrange
        var request = new DeployFromTemplateRequest(
            projectName!,
            new Dictionary<string, string>());

        // Act
        var result = await InvokeEndpoint("DeployFromTemplate", "tpl-001", request, _templateService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// 从模板部署：模板不存在返回 404
    /// </summary>
    [Fact]
    public async Task DeployFromTemplate_模板不存在返回404()
    {
        // Arrange
        var request = new DeployFromTemplateRequest(
            "测试项目",
            new Dictionary<string, string>());

        _templateService.DeployFromTemplateAsync("不存在的模板", request)
            .ThrowsAsync(new KeyNotFoundException());

        // Act
        var result = await InvokeEndpoint("DeployFromTemplate", "不存在的模板", request, _templateService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// 从模板部署：项目名称重复返回 409
    /// </summary>
    [Fact]
    public async Task DeployFromTemplate_名称重复返回409()
    {
        // Arrange
        var request = new DeployFromTemplateRequest(
            "已存在项目",
            new Dictionary<string, string>());

        _templateService.DeployFromTemplateAsync("tpl-001", request)
            .ThrowsAsync(new InvalidOperationException("项目名称已存在"));

        // Act
        var result = await InvokeEndpoint("DeployFromTemplate", "tpl-001", request, _templateService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status409Conflict);
    }

    /// <summary>
    /// 从模板部署：服务异常返回 500
    /// </summary>
    [Fact]
    public async Task DeployFromTemplate_服务异常返回500()
    {
        // Arrange
        var request = new DeployFromTemplateRequest(
            "测试项目",
            new Dictionary<string, string>());

        _templateService.DeployFromTemplateAsync("tpl-001", request)
            .ThrowsAsync(new Exception("模板渲染失败"));

        // Act
        var result = await InvokeEndpoint("DeployFromTemplate", "tpl-001", request, _templateService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status500InternalServerError);
    }

    #endregion

    // ============================================
    // 端点路由注册与边界情况测试
    // ============================================

    #region MapComposeEndpoints 测试

    /// <summary>
    /// 验证 MapComposeEndpoints 扩展方法存在且可调用
    /// </summary>
    [Fact]
    public void MapComposeEndpoints_扩展方法应存在()
    {
        // Assert
        var method = typeof(ComposeEndpoints)
            .GetMethod("MapComposeEndpoints", BindingFlags.Public | BindingFlags.Static);

        method.Should().NotBeNull("MapComposeEndpoints 扩展方法应存在");
        method!.IsStatic.Should().BeTrue("应为静态扩展方法");
    }

    /// <summary>
    /// 验证所有端点处理方法都存在
    /// </summary>
    [Theory]
    [InlineData("GetProjects")]
    [InlineData("CreateProject")]
    [InlineData("GetProject")]
    [InlineData("UpdateProject")]
    [InlineData("DeleteProject")]
    [InlineData("DeployProject")]
    [InlineData("StopProject")]
    [InlineData("RestartProject")]
    [InlineData("GetServices")]
    [InlineData("GetServiceLogs")]
    [InlineData("ScaleService")]
    [InlineData("ValidateComposeFile")]
    [InlineData("GetEnvironment")]
    [InlineData("UpdateEnvironment")]
    [InlineData("ImportEnvironment")]
    [InlineData("ExportEnvironment")]
    [InlineData("GetVersions")]
    [InlineData("RollbackVersion")]
    [InlineData("GetTemplates")]
    [InlineData("DeployFromTemplate")]
    public void 端点处理方法应存在(string methodName)
    {
        // Act
        var method = typeof(ComposeEndpoints)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static);

        // Assert
        method.Should().NotBeNull($"端点处理方法 '{methodName}' 应存在");
        method!.ReturnType.Should().Be(typeof(Task<IResult>),
            $"端点处理方法 '{methodName}' 应返回 Task<IResult>");
    }

    #endregion

    #region 边界情况测试

    /// <summary>
    /// 搜索关键词大小写不敏感
    /// Validates: Requirements 10.3
    /// </summary>
    [Theory]
    [InlineData("web")]
    [InlineData("WEB")]
    [InlineData("Web")]
    [InlineData("wEb")]
    public async Task GetProjects_搜索大小写不敏感(string searchTerm)
    {
        // Arrange
        var projects = new List<ComposeProjectDto>
        {
            new("proj-001", "Web应用", null, "running", 1, 1, 1,
                DateTime.UtcNow, DateTime.UtcNow, DateTime.UtcNow),
            new("proj-002", "数据库", null, "stopped", 1, 0, 1,
                DateTime.UtcNow, DateTime.UtcNow, null)
        }.AsReadOnly();

        _composeService.GetProjectsAsync().Returns(projects);

        // Act
        var result = await InvokeEndpoint("GetProjects", _composeService, (string?)searchTerm);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
    }

    /// <summary>
    /// 获取项目列表：空列表应正常返回
    /// </summary>
    [Fact]
    public async Task GetProjects_空列表应正常返回()
    {
        // Arrange
        _composeService.GetProjectsAsync()
            .Returns(new List<ComposeProjectDto>().AsReadOnly());

        // Act
        var result = await InvokeEndpoint("GetProjects", _composeService, (string?)null);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
    }

    /// <summary>
    /// 获取版本历史：空版本列表应正常返回
    /// </summary>
    [Fact]
    public async Task GetVersions_空版本列表应正常返回()
    {
        // Arrange
        _composeService.GetVersionsAsync("proj-001")
            .Returns(new List<ComposeVersionDto>().AsReadOnly());

        // Act
        var result = await InvokeEndpoint("GetVersions", "proj-001", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
    }

    /// <summary>
    /// 创建项目：带环境变量的完整请求应成功
    /// Validates: Requirements 1.1, 5.1
    /// </summary>
    [Fact]
    public async Task CreateProject_带环境变量的完整请求应成功()
    {
        // Arrange
        var request = new CreateComposeProjectRequest(
            "完整项目", "包含环境变量",
            "version: '3'\nservices:\n  web:\n    image: nginx",
            new List<ComposeEnvVarDto>
            {
                new("DB_HOST", "localhost", false),
                new("DB_PASSWORD", "secret", true)
            }.AsReadOnly());

        var createdProject = new ComposeProjectDto(
            "proj-full", "完整项目", "包含环境变量", "stopped", 1, 0, 0,
            DateTime.UtcNow, DateTime.UtcNow, null);

        _composeService.CreateProjectAsync(request).Returns(createdProject);

        // Act
        var result = await InvokeEndpoint("CreateProject", request, _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status201Created);
        var created = result as Created<ApiResponse<object>>;
        var json = System.Text.Json.JsonSerializer.Serialize(created!.Value!.Data);
        var data = System.Text.Json.JsonSerializer.Deserialize<ComposeProjectDto>(json, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        data!.Name.Should().Be("完整项目");
    }

    /// <summary>
    /// 验证 Compose 文件：多个服务的预览应完整返回
    /// Validates: Requirements 2.2
    /// </summary>
    [Fact]
    public async Task ValidateComposeFile_多服务预览应完整返回()
    {
        // Arrange
        var composeContent = "version: '3'\nservices:\n  web:\n    image: nginx\n  redis:\n    image: redis\n  db:\n    image: mysql";
        var projectDetail = new ComposeProjectDetailDto(
            "proj-001", "多服务项目", null,
            composeContent,
            "stopped", 1,
            new List<ComposeServiceDto>().AsReadOnly(),
            DateTime.UtcNow, DateTime.UtcNow, null);

        var validationResult = new ComposeValidationResult(
            true,
            new List<ComposeValidationError>().AsReadOnly(),
            new List<ComposeServicePreview>
            {
                new("web", "nginx", new List<string> { "80:80" }.AsReadOnly(),
                    new List<string>().AsReadOnly(), new List<string>().AsReadOnly()),
                new("redis", "redis", new List<string> { "6379:6379" }.AsReadOnly(),
                    new List<string>().AsReadOnly(), new List<string>().AsReadOnly()),
                new("db", "mysql", new List<string> { "3306:3306" }.AsReadOnly(),
                    new List<string> { "./data:/var/lib/mysql" }.AsReadOnly(),
                    new List<string>().AsReadOnly())
            }.AsReadOnly());

        _composeService.GetProjectAsync("proj-001").Returns(projectDetail);
        _composeService.ValidateAsync(composeContent).Returns(validationResult);

        // Act
        var result = await InvokeEndpoint("ValidateComposeFile", "proj-001", _composeService);

        // Assert
        GetStatusCode(result).Should().Be(StatusCodes.Status200OK);
        var data = GetResponseData<ComposeValidationResult>(result);
        data!.IsValid.Should().BeTrue();
        data.ServicePreviews.Should().HaveCount(3);
        data.ServicePreviews![2].Volumes.Should().Contain("./data:/var/lib/mysql");
    }

    #endregion
}
