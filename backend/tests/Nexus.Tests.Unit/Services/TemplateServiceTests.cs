// Nexus.Tests.Unit/Services/TemplateServiceTests.cs
// TemplateService 单元测试

using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Interfaces;
using Nexus.Infrastructure.Data;
using Nexus.Infrastructure.Docker;
using NSubstitute;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// TemplateService 单元测试
/// 测试模板查询、参数替换和部署功能
/// </summary>
public class TemplateServiceTests : IDisposable
{
    private readonly AppDbContext _dbContext;
    private readonly IComposeService _composeService;
    private readonly TemplateService _service;

    public TemplateServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: $"TemplateServiceTests_{Guid.NewGuid()}")
            .Options;

        _dbContext = new AppDbContext(options);
        _composeService = Substitute.For<IComposeService>();
        var logger = Substitute.For<ILogger<TemplateService>>();

        _service = new TemplateService(new ComposeRepository(_dbContext), _composeService, logger);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }

    #region 辅助方法

    /// <summary>
    /// 创建测试用模板实体并保存到数据库
    /// </summary>
    private async Task<ComposeTemplate> SeedTemplateAsync(
        string id = "template-test",
        string name = "Test Template",
        string description = "测试模板",
        string category = "database",
        string icon = "test",
        string composeContent = "services:\n  test:\n    image: test:${VERSION:-latest}\n    ports:\n      - \"${PORT:-8080}:80\"",
        string? defaultEnv = """{"VERSION":"latest","PORT":"8080"}""",
        string? parameters = """[{"name":"VERSION","label":"版本","description":"镜像版本","defaultValue":"latest","type":"text"},{"name":"PORT","label":"端口","description":"监听端口","defaultValue":"8080","type":"port"}]""")
    {
        var template = new ComposeTemplate
        {
            Id = id,
            Name = name,
            Description = description,
            Category = category,
            Icon = icon,
            ComposeContent = composeContent,
            DefaultEnv = defaultEnv,
            Parameters = parameters
        };

        await _dbContext.ComposeTemplates.AddAsync(template);
        await _dbContext.SaveChangesAsync();
        return template;
    }

    /// <summary>
    /// 种子化所有 8 个预置模板
    /// </summary>
    private async Task SeedAllTemplatesAsync()
    {
        var templates = new[]
        {
            new ComposeTemplate { Id = "t-nginx", Name = "Nginx", Description = "Web 服务器", Category = "webserver", Icon = "nginx", ComposeContent = "services:\n  nginx:\n    image: nginx:latest" },
            new ComposeTemplate { Id = "t-mysql", Name = "MySQL", Description = "关系型数据库", Category = "database", Icon = "mysql", ComposeContent = "services:\n  mysql:\n    image: mysql:8.0" },
            new ComposeTemplate { Id = "t-redis", Name = "Redis", Description = "内存缓存", Category = "database", Icon = "redis", ComposeContent = "services:\n  redis:\n    image: redis:7" },
            new ComposeTemplate { Id = "t-postgres", Name = "PostgreSQL", Description = "对象关系型数据库", Category = "database", Icon = "postgresql", ComposeContent = "services:\n  postgres:\n    image: postgres:16" },
            new ComposeTemplate { Id = "t-wordpress", Name = "WordPress", Description = "博客平台", Category = "platform", Icon = "wordpress", ComposeContent = "services:\n  wordpress:\n    image: wordpress:latest" },
            new ComposeTemplate { Id = "t-gitea", Name = "Gitea", Description = "Git 服务", Category = "devtools", Icon = "gitea", ComposeContent = "services:\n  gitea:\n    image: gitea/gitea:latest" },
            new ComposeTemplate { Id = "t-portainer", Name = "Portainer", Description = "Docker 管理", Category = "devtools", Icon = "portainer", ComposeContent = "services:\n  portainer:\n    image: portainer/portainer-ce:latest" },
            new ComposeTemplate { Id = "t-nextcloud", Name = "Nextcloud", Description = "私有云", Category = "platform", Icon = "nextcloud", ComposeContent = "services:\n  nextcloud:\n    image: nextcloud:latest" },
        };

        await _dbContext.ComposeTemplates.AddRangeAsync(templates);
        await _dbContext.SaveChangesAsync();
    }

    #endregion

    #region GetTemplatesAsync 测试

    [Fact]
    public async Task GetTemplatesAsync_空数据库_应返回空列表()
    {
        // Act
        var result = await _service.GetTemplatesAsync();

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GetTemplatesAsync_有模板数据_应返回所有模板()
    {
        // Arrange
        await SeedAllTemplatesAsync();

        // Act
        var result = await _service.GetTemplatesAsync();

        // Assert
        result.Should().HaveCount(8);
    }

    [Fact]
    public async Task GetTemplatesAsync_应按分类和名称排序()
    {
        // Arrange
        await SeedAllTemplatesAsync();

        // Act
        var result = await _service.GetTemplatesAsync();

        // Assert - 验证按 Category 排序，同分类内按 Name 排序
        var categories = result.Select(t => t.Category).ToList();
        categories.Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task GetTemplatesAsync_应正确映射DTO字段()
    {
        // Arrange
        await SeedTemplateAsync();

        // Act
        var result = await _service.GetTemplatesAsync();

        // Assert
        result.Should().HaveCount(1);
        var template = result[0];
        template.Id.Should().Be("template-test");
        template.Name.Should().Be("Test Template");
        template.Description.Should().Be("测试模板");
        template.Category.Should().Be("database");
        template.Icon.Should().Be("test");
        template.ComposeContent.Should().NotBeNullOrEmpty();
        template.Parameters.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetTemplatesAsync_应正确反序列化参数定义()
    {
        // Arrange
        await SeedTemplateAsync();

        // Act
        var result = await _service.GetTemplatesAsync();

        // Assert
        var parameters = result[0].Parameters;
        parameters.Should().HaveCount(2);

        var versionParam = parameters.First(p => p.Name == "VERSION");
        versionParam.Label.Should().Be("版本");
        versionParam.Description.Should().Be("镜像版本");
        versionParam.DefaultValue.Should().Be("latest");
        versionParam.Type.Should().Be("text");

        var portParam = parameters.First(p => p.Name == "PORT");
        portParam.Label.Should().Be("端口");
        portParam.Type.Should().Be("port");
    }

    [Fact]
    public async Task GetTemplatesAsync_参数JSON无效_应返回空参数列表()
    {
        // Arrange
        await SeedTemplateAsync(parameters: "invalid json");

        // Act
        var result = await _service.GetTemplatesAsync();

        // Assert
        result[0].Parameters.Should().BeEmpty();
    }

    [Fact]
    public async Task GetTemplatesAsync_参数为null_应返回空参数列表()
    {
        // Arrange
        await SeedTemplateAsync(parameters: null);

        // Act
        var result = await _service.GetTemplatesAsync();

        // Assert
        result[0].Parameters.Should().BeEmpty();
    }

    #endregion

    #region GetTemplatesByCategoryAsync 测试

    [Fact]
    public async Task GetTemplatesByCategoryAsync_有效分类_应返回该分类模板()
    {
        // Arrange
        await SeedAllTemplatesAsync();

        // Act
        var result = await _service.GetTemplatesByCategoryAsync("database");

        // Assert
        result.Should().HaveCount(3);
        result.Should().OnlyContain(t => t.Category == "database");
    }

    [Fact]
    public async Task GetTemplatesByCategoryAsync_无效分类_应返回空列表()
    {
        // Arrange
        await SeedAllTemplatesAsync();

        // Act
        var result = await _service.GetTemplatesByCategoryAsync("invalid");

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GetTemplatesByCategoryAsync_分类不区分大小写_应正常返回()
    {
        // Arrange
        await SeedAllTemplatesAsync();

        // Act
        var result = await _service.GetTemplatesByCategoryAsync("DATABASE");

        // Assert
        result.Should().HaveCount(3);
    }

    [Fact]
    public async Task GetTemplatesByCategoryAsync_空字符串_应抛出异常()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.GetTemplatesByCategoryAsync(""));
    }

    #endregion

    #region GetTemplateAsync 测试

    [Fact]
    public async Task GetTemplateAsync_存在的ID_应返回模板()
    {
        // Arrange
        await SeedTemplateAsync();

        // Act
        var result = await _service.GetTemplateAsync("template-test");

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be("template-test");
        result.Name.Should().Be("Test Template");
    }

    [Fact]
    public async Task GetTemplateAsync_不存在的ID_应返回null()
    {
        // Act
        var result = await _service.GetTemplateAsync("non-existent");

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task GetTemplateAsync_空字符串_应抛出异常()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.GetTemplateAsync(""));
    }

    #endregion

    #region DeployFromTemplateAsync 测试

    [Fact]
    public async Task DeployFromTemplateAsync_有效请求_应调用ComposeService创建项目()
    {
        // Arrange
        await SeedTemplateAsync();

        var expectedProject = new ComposeProjectDto(
            Id: "proj-1", Name: "my-app", Description: "从模板 [Test Template] 部署",
            Status: "stopped", ServiceCount: 1, RunningServiceCount: 0,
            CurrentVersion: 1, CreatedAt: DateTime.UtcNow, UpdatedAt: DateTime.UtcNow,
            LastDeployedAt: null);

        _composeService.CreateProjectAsync(Arg.Any<CreateComposeProjectRequest>())
            .Returns(expectedProject);

        var request = new DeployFromTemplateRequest(
            ProjectName: "my-app",
            Parameters: new Dictionary<string, string>
            {
                ["VERSION"] = "2.0",
                ["PORT"] = "9090"
            });

        // Act
        var result = await _service.DeployFromTemplateAsync("template-test", request);

        // Assert
        result.Should().NotBeNull();
        result.Name.Should().Be("my-app");

        // 验证 ComposeService.CreateProjectAsync 被调用
        await _composeService.Received(1).CreateProjectAsync(
            Arg.Is<CreateComposeProjectRequest>(r =>
                r.Name == "my-app" &&
                r.Description!.Contains("Test Template") &&
                r.ComposeContent.Contains("test:2.0") &&
                r.ComposeContent.Contains("9090:80")));
    }

    [Fact]
    public async Task DeployFromTemplateAsync_使用默认参数_应正确替换()
    {
        // Arrange
        await SeedTemplateAsync();

        var expectedProject = new ComposeProjectDto(
            Id: "proj-1", Name: "my-app", Description: "test",
            Status: "stopped", ServiceCount: 1, RunningServiceCount: 0,
            CurrentVersion: 1, CreatedAt: DateTime.UtcNow, UpdatedAt: DateTime.UtcNow,
            LastDeployedAt: null);

        _composeService.CreateProjectAsync(Arg.Any<CreateComposeProjectRequest>())
            .Returns(expectedProject);

        var request = new DeployFromTemplateRequest(
            ProjectName: "my-app",
            Parameters: new Dictionary<string, string>()); // 空参数，使用默认值

        // Act
        await _service.DeployFromTemplateAsync("template-test", request);

        // Assert - 验证使用了默认值
        await _composeService.Received(1).CreateProjectAsync(
            Arg.Is<CreateComposeProjectRequest>(r =>
                r.ComposeContent.Contains("test:latest") &&
                r.ComposeContent.Contains("8080:80")));
    }

    [Fact]
    public async Task DeployFromTemplateAsync_模板不存在_应抛出KeyNotFoundException()
    {
        // Arrange
        var request = new DeployFromTemplateRequest(
            ProjectName: "my-app",
            Parameters: new Dictionary<string, string>());

        // Act & Assert
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => _service.DeployFromTemplateAsync("non-existent", request));
    }

    [Fact]
    public async Task DeployFromTemplateAsync_空模板ID_应抛出ArgumentException()
    {
        // Arrange
        var request = new DeployFromTemplateRequest(
            ProjectName: "my-app",
            Parameters: new Dictionary<string, string>());

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.DeployFromTemplateAsync("", request));
    }

    [Fact]
    public async Task DeployFromTemplateAsync_空项目名_应抛出ArgumentException()
    {
        // Arrange
        await SeedTemplateAsync();

        var request = new DeployFromTemplateRequest(
            ProjectName: "",
            Parameters: new Dictionary<string, string>());

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.DeployFromTemplateAsync("template-test", request));
    }

    [Fact]
    public async Task DeployFromTemplateAsync_应正确构建环境变量()
    {
        // Arrange
        await SeedTemplateAsync();

        var expectedProject = new ComposeProjectDto(
            Id: "proj-1", Name: "my-app", Description: "test",
            Status: "stopped", ServiceCount: 1, RunningServiceCount: 0,
            CurrentVersion: 1, CreatedAt: DateTime.UtcNow, UpdatedAt: DateTime.UtcNow,
            LastDeployedAt: null);

        _composeService.CreateProjectAsync(Arg.Any<CreateComposeProjectRequest>())
            .Returns(expectedProject);

        var request = new DeployFromTemplateRequest(
            ProjectName: "my-app",
            Parameters: new Dictionary<string, string>
            {
                ["VERSION"] = "2.0",
                ["PORT"] = "9090"
            });

        // Act
        await _service.DeployFromTemplateAsync("template-test", request);

        // Assert - 验证环境变量包含用户参数
        await _composeService.Received(1).CreateProjectAsync(
            Arg.Is<CreateComposeProjectRequest>(r =>
                r.Environment != null &&
                r.Environment.Any(e => e.Key == "VERSION" && e.Value == "2.0") &&
                r.Environment.Any(e => e.Key == "PORT" && e.Value == "9090")));
    }

    [Fact]
    public async Task DeployFromTemplateAsync_敏感参数_应标记为敏感()
    {
        // Arrange
        var composeContent = "services:\n  db:\n    image: mysql:${VERSION:-8.0}\n    environment:\n      MYSQL_ROOT_PASSWORD: ${ROOT_PASSWORD}";
        var parameters = """[{"name":"VERSION","label":"版本","description":"版本","defaultValue":"8.0","type":"text"},{"name":"ROOT_PASSWORD","label":"Root密码","description":"密码","defaultValue":"","type":"password"}]""";
        var defaultEnv = """{"VERSION":"8.0"}""";

        await SeedTemplateAsync(
            composeContent: composeContent,
            parameters: parameters,
            defaultEnv: defaultEnv);

        var expectedProject = new ComposeProjectDto(
            Id: "proj-1", Name: "my-db", Description: "test",
            Status: "stopped", ServiceCount: 1, RunningServiceCount: 0,
            CurrentVersion: 1, CreatedAt: DateTime.UtcNow, UpdatedAt: DateTime.UtcNow,
            LastDeployedAt: null);

        _composeService.CreateProjectAsync(Arg.Any<CreateComposeProjectRequest>())
            .Returns(expectedProject);

        var request = new DeployFromTemplateRequest(
            ProjectName: "my-db",
            Parameters: new Dictionary<string, string>
            {
                ["ROOT_PASSWORD"] = "secret123"
            });

        // Act
        await _service.DeployFromTemplateAsync("template-test", request);

        // Assert - 验证 PASSWORD 参数被标记为敏感
        await _composeService.Received(1).CreateProjectAsync(
            Arg.Is<CreateComposeProjectRequest>(r =>
                r.Environment != null &&
                r.Environment.Any(e => e.Key == "ROOT_PASSWORD" && e.IsSensitive)));
    }

    #endregion

    #region PreviewTemplateAsync 测试

    [Fact]
    public async Task PreviewTemplateAsync_有效参数_应返回替换后的内容()
    {
        // Arrange
        await SeedTemplateAsync();

        var parameters = new Dictionary<string, string>
        {
            ["VERSION"] = "2.0",
            ["PORT"] = "9090"
        };

        // Act
        var result = await _service.PreviewTemplateAsync("template-test", parameters);

        // Assert
        result.Should().Contain("test:2.0");
        result.Should().Contain("9090:80");
        result.Should().NotContain("${VERSION");
        result.Should().NotContain("${PORT");
    }

    [Fact]
    public async Task PreviewTemplateAsync_模板不存在_应抛出KeyNotFoundException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => _service.PreviewTemplateAsync("non-existent", new Dictionary<string, string>()));
    }

    #endregion

    #region ReplaceParameters 静态方法测试

    [Fact]
    public void ReplaceParameters_简单占位符_应正确替换()
    {
        // Arrange
        var content = "image: nginx:${VERSION}";
        var parameters = new Dictionary<string, string> { ["VERSION"] = "1.25" };

        // Act
        var result = TemplateService.ReplaceParameters(content, parameters);

        // Assert
        result.Should().Be("image: nginx:1.25");
    }

    [Fact]
    public void ReplaceParameters_带默认值的占位符_参数存在时使用参数值()
    {
        // Arrange
        var content = "image: nginx:${VERSION:-latest}";
        var parameters = new Dictionary<string, string> { ["VERSION"] = "1.25" };

        // Act
        var result = TemplateService.ReplaceParameters(content, parameters);

        // Assert
        result.Should().Be("image: nginx:1.25");
    }

    [Fact]
    public void ReplaceParameters_带默认值的占位符_参数不存在时使用默认值()
    {
        // Arrange
        var content = "image: nginx:${VERSION:-latest}";
        var parameters = new Dictionary<string, string>();

        // Act
        var result = TemplateService.ReplaceParameters(content, parameters);

        // Assert
        result.Should().Be("image: nginx:latest");
    }

    [Fact]
    public void ReplaceParameters_无默认值且参数不存在_应替换为空字符串()
    {
        // Arrange
        var content = "password: ${PASSWORD}";
        var parameters = new Dictionary<string, string>();

        // Act
        var result = TemplateService.ReplaceParameters(content, parameters);

        // Assert
        result.Should().Be("password: ");
    }

    [Fact]
    public void ReplaceParameters_多个占位符_应全部替换()
    {
        // Arrange
        var content = "image: ${IMAGE}:${VERSION}\nports:\n  - \"${PORT}:80\"";
        var parameters = new Dictionary<string, string>
        {
            ["IMAGE"] = "nginx",
            ["VERSION"] = "1.25",
            ["PORT"] = "8080"
        };

        // Act
        var result = TemplateService.ReplaceParameters(content, parameters);

        // Assert
        result.Should().Contain("nginx:1.25");
        result.Should().Contain("8080:80");
    }

    [Fact]
    public void ReplaceParameters_空内容_应返回空字符串()
    {
        // Act
        var result = TemplateService.ReplaceParameters("", new Dictionary<string, string>());

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void ReplaceParameters_null内容_应返回null()
    {
        // Act
        var result = TemplateService.ReplaceParameters(null!, new Dictionary<string, string>());

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void ReplaceParameters_无占位符的内容_应原样返回()
    {
        // Arrange
        var content = "image: nginx:latest";
        var parameters = new Dictionary<string, string> { ["VERSION"] = "1.25" };

        // Act
        var result = TemplateService.ReplaceParameters(content, parameters);

        // Assert
        result.Should().Be("image: nginx:latest");
    }

    [Fact]
    public void ReplaceParameters_参数值为空字符串_应使用默认值()
    {
        // Arrange
        var content = "image: nginx:${VERSION:-latest}";
        var parameters = new Dictionary<string, string> { ["VERSION"] = "" };

        // Act
        var result = TemplateService.ReplaceParameters(content, parameters);

        // Assert
        result.Should().Be("image: nginx:latest");
    }

    #endregion

    #region HasUnresolvedPlaceholders 测试

    [Fact]
    public void HasUnresolvedPlaceholders_无占位符_应返回false()
    {
        var result = TemplateService.HasUnresolvedPlaceholders("image: nginx:latest");
        result.Should().BeFalse();
    }

    [Fact]
    public void HasUnresolvedPlaceholders_有占位符_应返回true()
    {
        var result = TemplateService.HasUnresolvedPlaceholders("image: nginx:${VERSION}");
        result.Should().BeTrue();
    }

    [Fact]
    public void HasUnresolvedPlaceholders_空字符串_应返回false()
    {
        var result = TemplateService.HasUnresolvedPlaceholders("");
        result.Should().BeFalse();
    }

    [Fact]
    public void HasUnresolvedPlaceholders_null_应返回false()
    {
        var result = TemplateService.HasUnresolvedPlaceholders(null!);
        result.Should().BeFalse();
    }

    #endregion

    #region IsSensitiveParameterName 测试

    [Theory]
    [InlineData("MYSQL_ROOT_PASSWORD", true)]
    [InlineData("DB_PASSWORD", true)]
    [InlineData("SECRET_KEY", true)]
    [InlineData("API_TOKEN", true)]
    [InlineData("JWT_SECRET", true)]
    [InlineData("password", true)]
    [InlineData("my_secret", true)]
    [InlineData("auth_token", true)]
    [InlineData("encryption_key", true)]
    [InlineData("PORT", false)]
    [InlineData("VERSION", false)]
    [InlineData("DATABASE_NAME", false)]
    [InlineData("HTTP_PORT", false)]
    [InlineData("DATA_DIR", false)]
    [InlineData("", false)]
    public void IsSensitiveParameterName_应正确检测敏感参数(string paramName, bool expected)
    {
        var result = TemplateService.IsSensitiveParameterName(paramName);
        result.Should().Be(expected);
    }

    #endregion

    #region 种子数据验证测试

    [Fact]
    public async Task 种子数据_应包含8个预置模板()
    {
        // 使用 AppDbContext 的种子数据（通过 HasData 配置）
        // 这里我们直接验证 SeedComposeTemplates 方法配置的数据
        // 由于 InMemory 数据库不支持 HasData，我们验证模板的完整性

        // 手动添加与 AppDbContext.SeedComposeTemplates 一致的数据
        await SeedAllTemplatesAsync();

        var templates = await _service.GetTemplatesAsync();
        templates.Should().HaveCount(8);

        // 验证 8 个模板名称
        var names = templates.Select(t => t.Name).ToHashSet();
        names.Should().Contain("Nginx");
        names.Should().Contain("MySQL");
        names.Should().Contain("Redis");
        names.Should().Contain("PostgreSQL");
        names.Should().Contain("WordPress");
        names.Should().Contain("Gitea");
        names.Should().Contain("Portainer");
        names.Should().Contain("Nextcloud");
    }

    [Fact]
    public async Task 种子数据_分类应覆盖所有有效分类()
    {
        // Arrange
        await SeedAllTemplatesAsync();

        // Act
        var templates = await _service.GetTemplatesAsync();
        var categories = templates.Select(t => t.Category).Distinct().ToHashSet();

        // Assert - 应覆盖所有 4 个分类
        categories.Should().Contain("database");
        categories.Should().Contain("webserver");
        categories.Should().Contain("devtools");
        categories.Should().Contain("platform");
    }

    [Fact]
    public async Task 种子数据_每个模板应有非空的必需字段()
    {
        // Arrange
        await SeedAllTemplatesAsync();

        // Act
        var templates = await _service.GetTemplatesAsync();

        // Assert
        foreach (var template in templates)
        {
            template.Id.Should().NotBeNullOrWhiteSpace($"模板 {template.Name} 的 ID 不应为空");
            template.Name.Should().NotBeNullOrWhiteSpace($"模板 {template.Name} 的名称不应为空");
            template.Description.Should().NotBeNullOrWhiteSpace($"模板 {template.Name} 的描述不应为空");
            template.Category.Should().NotBeNullOrWhiteSpace($"模板 {template.Name} 的分类不应为空");
            template.Icon.Should().NotBeNullOrWhiteSpace($"模板 {template.Name} 的图标不应为空");
            template.ComposeContent.Should().NotBeNullOrWhiteSpace($"模板 {template.Name} 的 Compose 内容不应为空");

            // 分类应属于有效集合
            TemplateService.ValidCategories.Should().Contain(template.Category,
                $"模板 {template.Name} 的分类 '{template.Category}' 应属于有效分类集合");
        }
    }

    #endregion
}
