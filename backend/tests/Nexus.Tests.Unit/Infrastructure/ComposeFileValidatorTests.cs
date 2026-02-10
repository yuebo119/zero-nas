// Nexus.Tests.Unit/Infrastructure/ComposeFileValidatorTests.cs
// ComposeFileValidator 单元测试和属性测试

using FsCheck;
using FsCheck.Fluent;

namespace Nexus.Tests.Unit.Infrastructure;

using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Infrastructure.Docker;

/// <summary>
/// ComposeFileValidator 单元测试
/// 验证 YAML 语法验证和 Compose 规范验证的正确性
/// </summary>
public class ComposeFileValidatorTests
{
    private readonly ComposeFileValidator _validator;

    public ComposeFileValidatorTests()
    {
        var logger = Substitute.For<ILogger<ComposeFileValidator>>();
        _validator = new ComposeFileValidator(logger);
    }

    #region 基本验证测试

    [Fact]
    public void Validate_WithEmptyContent_ShouldReturnError()
    {
        // Arrange
        var content = "";

        // Act
        var result = _validator.Validate(content);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle();
        result.Errors[0].Message.Should().Contain("不能为空");
    }

    [Fact]
    public void Validate_WithWhitespaceContent_ShouldReturnError()
    {
        // Arrange
        var content = "   \n\t  \n  ";

        // Act
        var result = _validator.Validate(content);

        // Assert
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_WithValidSimpleCompose_ShouldReturnSuccess()
    {
        // Arrange
        var content = """
            services:
              web:
                image: nginx:latest
            """;

        // Act
        var result = _validator.Validate(content);

        // Assert
        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
        result.ServicePreviews.Should().NotBeNull();
        result.ServicePreviews.Should().HaveCount(1);
        result.ServicePreviews![0].Name.Should().Be("web");
        result.ServicePreviews[0].Image.Should().Be("nginx:latest");
    }

    [Fact]
    public void Validate_WithMultipleServices_ShouldReturnAllPreviews()
    {
        // Arrange
        var content = """
            services:
              web:
                image: nginx:latest
                ports:
                  - "80:80"
              db:
                image: mysql:8.0
                ports:
                  - "3306:3306"
              redis:
                image: redis:7-alpine
            """;

        // Act
        var result = _validator.Validate(content);

        // Assert
        result.IsValid.Should().BeTrue();
        result.ServicePreviews.Should().HaveCount(3);
        result.ServicePreviews!.Select(s => s.Name).Should().Contain("web", "db", "redis");
    }

    #endregion

    #region YAML 语法验证测试

    [Fact]
    public void ValidateYamlSyntax_WithValidYaml_ShouldReturnNoErrors()
    {
        // Arrange
        var content = """
            key: value
            list:
              - item1
              - item2
            nested:
              child: value
            """;

        // Act
        var errors = _validator.ValidateYamlSyntax(content);

        // Assert
        errors.Should().BeEmpty();
    }

    [Fact]
    public void ValidateYamlSyntax_WithInvalidIndentation_ShouldReturnError()
    {
        // Arrange - 使用真正无效的 YAML 缩进
        var content = """
            services:
              web:
                image: nginx
                  invalid_nested: value
            """;

        // Act
        var errors = _validator.ValidateYamlSyntax(content);

        // Assert
        errors.Should().NotBeEmpty();
        errors[0].Line.Should().BeGreaterThan(0);
    }

    [Fact]
    public void ValidateYamlSyntax_WithInvalidCharacters_ShouldReturnError()
    {
        // Arrange
        var content = """
            services:
              web:
                image: nginx
                ports: [80:80
            """;

        // Act
        var errors = _validator.ValidateYamlSyntax(content);

        // Assert
        errors.Should().NotBeEmpty();
    }

    [Fact]
    public void ValidateYamlSyntax_WithDuplicateKeys_ShouldReturnError()
    {
        // Arrange
        var content = """
            services:
              web:
                image: nginx
                image: apache
            """;

        // Act
        var errors = _validator.ValidateYamlSyntax(content);

        // Assert
        errors.Should().NotBeEmpty();
    }

    #endregion

    #region Compose 规范验证测试

    [Fact]
    public void ValidateComposeSpec_WithoutServices_ShouldReturnError()
    {
        // Arrange
        var content = """
            version: '3'
            networks:
              default:
            """;

        // Act
        var errors = _validator.ValidateComposeSpec(content);

        // Assert
        errors.Should().NotBeEmpty();
        errors.Should().Contain(e => e.Message.Contains("services"));
    }

    [Fact]
    public void ValidateComposeSpec_WithEmptyServices_ShouldReturnError()
    {
        // Arrange - 空的 services 节点（YAML 中 services: 后面没有内容会被解析为 null）
        var content = """
            services:
            """;

        // Act
        var errors = _validator.ValidateComposeSpec(content);

        // Assert
        errors.Should().NotBeEmpty();
        // 空的 services 会被解析为 null，所以会返回 "必须包含 'services' 定义" 的错误
        errors.Should().Contain(e => e.Message.Contains("services"));
    }

    [Fact]
    public void ValidateComposeSpec_WithServiceWithoutImage_ShouldReturnError()
    {
        // Arrange
        var content = """
            services:
              web:
                ports:
                  - "80:80"
            """;

        // Act
        var errors = _validator.ValidateComposeSpec(content);

        // Assert
        errors.Should().NotBeEmpty();
        errors.Should().Contain(e => e.Message.Contains("image") || e.Message.Contains("build"));
    }

    [Fact]
    public void ValidateComposeSpec_WithServiceWithBuild_ShouldBeValid()
    {
        // Arrange
        var content = """
            services:
              web:
                build: .
            """;

        // Act
        var errors = _validator.ValidateComposeSpec(content);

        // Assert
        errors.Should().BeEmpty();
    }

    [Fact]
    public void ValidateComposeSpec_WithUnknownTopLevelKey_ShouldReturnError()
    {
        // Arrange
        var content = """
            services:
              web:
                image: nginx
            unknown_key:
              value: test
            """;

        // Act
        var errors = _validator.ValidateComposeSpec(content);

        // Assert
        errors.Should().NotBeEmpty();
        errors.Should().Contain(e => e.Message.Contains("unknown_key"));
    }

    [Fact]
    public void ValidateComposeSpec_WithUnknownServiceKey_ShouldReturnError()
    {
        // Arrange
        var content = """
            services:
              web:
                image: nginx
                unknown_property: value
            """;

        // Act
        var errors = _validator.ValidateComposeSpec(content);

        // Assert
        errors.Should().NotBeEmpty();
        errors.Should().Contain(e => e.Message.Contains("unknown_property"));
    }

    [Fact]
    public void ValidateComposeSpec_WithAllValidTopLevelKeys_ShouldBeValid()
    {
        // Arrange
        var content = """
            version: '3.8'
            name: my-project
            services:
              web:
                image: nginx
            networks:
              default:
            volumes:
              data:
            """;

        // Act
        var errors = _validator.ValidateComposeSpec(content);

        // Assert
        errors.Should().BeEmpty();
    }

    #endregion

    #region 服务预览解析测试

    [Fact]
    public void ParseServicePreviews_WithPorts_ShouldExtractPorts()
    {
        // Arrange
        var content = """
            services:
              web:
                image: nginx
                ports:
                  - "80:80"
                  - "443:443"
            """;

        // Act
        var previews = _validator.ParseServicePreviews(content);

        // Assert
        previews.Should().NotBeNull();
        previews.Should().HaveCount(1);
        previews![0].Ports.Should().HaveCount(2);
        previews[0].Ports.Should().Contain("80:80");
        previews[0].Ports.Should().Contain("443:443");
    }

    [Fact]
    public void ParseServicePreviews_WithVolumes_ShouldExtractVolumes()
    {
        // Arrange
        var content = """
            services:
              web:
                image: nginx
                volumes:
                  - ./html:/usr/share/nginx/html
                  - ./conf:/etc/nginx/conf.d:ro
            """;

        // Act
        var previews = _validator.ParseServicePreviews(content);

        // Assert
        previews.Should().NotBeNull();
        previews![0].Volumes.Should().HaveCount(2);
        previews[0].Volumes.Should().Contain("./html:/usr/share/nginx/html");
    }

    [Fact]
    public void ParseServicePreviews_WithDependsOnList_ShouldExtractDependencies()
    {
        // Arrange
        var content = """
            services:
              web:
                image: nginx
                depends_on:
                  - db
                  - redis
              db:
                image: mysql
              redis:
                image: redis
            """;

        // Act
        var previews = _validator.ParseServicePreviews(content);

        // Assert
        previews.Should().NotBeNull();
        var webPreview = previews!.First(p => p.Name == "web");
        webPreview.DependsOn.Should().HaveCount(2);
        webPreview.DependsOn.Should().Contain("db");
        webPreview.DependsOn.Should().Contain("redis");
    }

    [Fact]
    public void ParseServicePreviews_WithDependsOnMapping_ShouldExtractDependencies()
    {
        // Arrange
        var content = """
            services:
              web:
                image: nginx
                depends_on:
                  db:
                    condition: service_healthy
                  redis:
                    condition: service_started
              db:
                image: mysql
              redis:
                image: redis
            """;

        // Act
        var previews = _validator.ParseServicePreviews(content);

        // Assert
        previews.Should().NotBeNull();
        var webPreview = previews!.First(p => p.Name == "web");
        webPreview.DependsOn.Should().HaveCount(2);
        webPreview.DependsOn.Should().Contain("db");
        webPreview.DependsOn.Should().Contain("redis");
    }

    [Fact]
    public void ParseServicePreviews_WithBuildService_ShouldShowBuildAsImage()
    {
        // Arrange
        var content = """
            services:
              app:
                build: ./app
            """;

        // Act
        var previews = _validator.ParseServicePreviews(content);

        // Assert
        previews.Should().NotBeNull();
        previews![0].Image.Should().Be("build");
    }

    #endregion

    #region GetServiceNames 测试

    [Fact]
    public void GetServiceNames_WithMultipleServices_ShouldReturnAllNames()
    {
        // Arrange
        var content = """
            services:
              web:
                image: nginx
              db:
                image: mysql
              cache:
                image: redis
            """;

        // Act
        var names = _validator.GetServiceNames(content);

        // Assert
        names.Should().HaveCount(3);
        names.Should().Contain("web", "db", "cache");
    }

    [Fact]
    public void GetServiceNames_WithInvalidYaml_ShouldReturnEmpty()
    {
        // Arrange
        var content = "invalid: [yaml";

        // Act
        var names = _validator.GetServiceNames(content);

        // Assert
        names.Should().BeEmpty();
    }

    [Fact]
    public void GetServiceNames_WithNoServices_ShouldReturnEmpty()
    {
        // Arrange
        var content = """
            version: '3'
            networks:
              default:
            """;

        // Act
        var names = _validator.GetServiceNames(content);

        // Assert
        names.Should().BeEmpty();
    }

    #endregion

    #region GetFirstServiceName 测试

    [Fact]
    public void GetFirstServiceName_WithServices_ShouldReturnFirst()
    {
        // Arrange
        var content = """
            services:
              alpha:
                image: nginx
              beta:
                image: mysql
            """;

        // Act
        var firstName = _validator.GetFirstServiceName(content);

        // Assert
        firstName.Should().Be("alpha");
    }

    [Fact]
    public void GetFirstServiceName_WithNoServices_ShouldReturnNull()
    {
        // Arrange
        var content = """
            version: '3'
            """;

        // Act
        var firstName = _validator.GetFirstServiceName(content);

        // Assert
        firstName.Should().BeNull();
    }

    #endregion

    #region HasValidServices 测试

    [Fact]
    public void HasValidServices_WithServices_ShouldReturnTrue()
    {
        // Arrange
        var content = """
            services:
              web:
                image: nginx
            """;

        // Act
        var hasServices = _validator.HasValidServices(content);

        // Assert
        hasServices.Should().BeTrue();
    }

    [Fact]
    public void HasValidServices_WithoutServices_ShouldReturnFalse()
    {
        // Arrange
        var content = """
            version: '3'
            """;

        // Act
        var hasServices = _validator.HasValidServices(content);

        // Assert
        hasServices.Should().BeFalse();
    }

    #endregion

    #region 边界情况测试

    [Fact]
    public void Validate_WithComplexComposeFile_ShouldBeValid()
    {
        // Arrange
        var content = """
            version: '3.8'
            
            services:
              web:
                image: nginx:1.21
                container_name: my-nginx
                ports:
                  - "80:80"
                  - "443:443"
                volumes:
                  - ./html:/usr/share/nginx/html:ro
                  - ./conf.d:/etc/nginx/conf.d:ro
                environment:
                  - NGINX_HOST=localhost
                  - NGINX_PORT=80
                depends_on:
                  - api
                networks:
                  - frontend
                restart: unless-stopped
                healthcheck:
                  test: ["CMD", "curl", "-f", "http://localhost"]
                  interval: 30s
                  timeout: 10s
                  retries: 3
            
              api:
                image: myapp:latest
                build:
                  context: ./api
                  dockerfile: Dockerfile
                ports:
                  - "3000:3000"
                environment:
                  DATABASE_URL: postgres://db:5432/app
                depends_on:
                  - db
                networks:
                  - frontend
                  - backend
            
              db:
                image: postgres:15
                volumes:
                  - db_data:/var/lib/postgresql/data
                environment:
                  POSTGRES_DB: app
                  POSTGRES_USER: user
                  POSTGRES_PASSWORD: secret
                networks:
                  - backend
            
            networks:
              frontend:
              backend:
            
            volumes:
              db_data:
            """;

        // Act
        var result = _validator.Validate(content);

        // Assert
        result.IsValid.Should().BeTrue();
        result.ServicePreviews.Should().HaveCount(3);
    }

    [Fact]
    public void Validate_WithMinimalValidCompose_ShouldBeValid()
    {
        // Arrange - 最小有效的 Compose 文件
        var content = """
            services:
              app:
                image: alpine
            """;

        // Act
        var result = _validator.Validate(content);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    #endregion
}

/// <summary>
/// ComposeFileValidator 属性测试
/// 使用 FsCheck 进行属性测试
/// </summary>
public class ComposeFileValidatorPropertyTests
{
    private readonly ComposeFileValidator _validator;

    /// <summary>
    /// FsCheck 配置：至少运行 100 次迭代，失败时抛出异常
    /// </summary>
    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    /// <summary>
    /// 有效的服务名称列表
    /// </summary>
    private static readonly string[] ServiceNames = ["web", "api", "db", "cache", "worker", "app", "service"];

    /// <summary>
    /// 有效的镜像列表
    /// </summary>
    private static readonly string[] Images = ["nginx", "mysql:8.0", "redis:7", "postgres:15", "alpine", "node:20"];

    /// <summary>
    /// 无效的 YAML 内容列表
    /// </summary>
    private static readonly string[] InvalidYamls =
    [
        "services:\n  web:\n    image: nginx\n      invalid_indent: value",
        "services:\n  web:\n    image: [unclosed",
        "services:\n  web:\n    image: nginx\n    image: duplicate",
        "key: value\n  bad_indent: here",
        "services:\n  web:\n    ports: {invalid: yaml"
    ];

    /// <summary>
    /// 空或空白内容列表
    /// </summary>
    private static readonly string[] EmptyContents = ["", " ", "\t", "\n", "  \n  \t  \n  ", "\r\n"];

    public ComposeFileValidatorPropertyTests()
    {
        var logger = Substitute.For<ILogger<ComposeFileValidator>>();
        _validator = new ComposeFileValidator(logger);
    }

    /// <summary>
    /// Property 4: Compose 文件验证正确性
    /// 有效的 Compose 文件应返回 IsValid=true，无效文件应返回带行号的错误
    /// Feature: docker-compose-support, Property 4: Compose 文件验证正确性
    /// Validates: Requirements 1.6, 2.1, 2.3
    /// </summary>
    [Fact]
    public void ValidComposeFile_ShouldReturnSuccess()
    {
        var nameGen = Gen.Elements(ServiceNames);
        var imageGen = Gen.Elements(Images);
        var contentGen = Gen.Zip(nameGen, imageGen)
            .Select(pair => $"services:\n  {pair.Item1}:\n    image: {pair.Item2}");
        var contentArb = Arb.From(contentGen);

        var property = Prop.ForAll(contentArb, content =>
        {
            var result = _validator.Validate(content);
            return Prop.Label(
                result.IsValid && result.Errors.Count == 0,
                $"IsValid={result.IsValid}, ErrorCount={result.Errors.Count}");
        });

        Check.One(nameof(ValidComposeFile_ShouldReturnSuccess), PbtConfig, property);
    }

    /// <summary>
    /// Property 4: 无效 YAML 应返回带行号的错误
    /// Feature: docker-compose-support, Property 4: Compose 文件验证正确性
    /// Validates: Requirements 1.6, 2.1, 2.3
    /// </summary>
    [Fact]
    public void InvalidYaml_ShouldReturnErrorWithLineNumber()
    {
        var contentArb = Arb.From(Gen.Elements(InvalidYamls));

        var property = Prop.ForAll(contentArb, content =>
        {
            var result = _validator.Validate(content);
            // 无效 YAML 应该返回 IsValid=false 且错误行号 > 0
            var isInvalid = !result.IsValid;
            var hasErrors = result.Errors.Count > 0;
            var allErrorsHaveLineNumber = result.Errors.All(e => e.Line > 0 && !string.IsNullOrEmpty(e.Message));
            
            return Prop.Label(
                isInvalid && hasErrors && allErrorsHaveLineNumber,
                $"IsValid={result.IsValid}, ErrorCount={result.Errors.Count}");
        });

        Check.One(nameof(InvalidYaml_ShouldReturnErrorWithLineNumber), PbtConfig, property);
    }

    /// <summary>
    /// Property 4: 空内容应返回错误
    /// Feature: docker-compose-support, Property 4: Compose 文件验证正确性
    /// Validates: Requirements 1.6, 2.1, 2.3
    /// </summary>
    [Fact]
    public void EmptyOrWhitespaceContent_ShouldReturnError()
    {
        var contentArb = Arb.From(Gen.Elements(EmptyContents));

        var property = Prop.ForAll(contentArb, content =>
        {
            var result = _validator.Validate(content);
            return Prop.Label(
                !result.IsValid && result.Errors.Count > 0,
                $"IsValid={result.IsValid}, ErrorCount={result.Errors.Count}");
        });

        Check.One(nameof(EmptyOrWhitespaceContent_ShouldReturnError), PbtConfig, property);
    }
}

/// <summary>
/// ComposeFileValidator 服务预览解析属性测试
/// Feature: docker-compose-support, Property 5: 服务预览解析正确性
/// Validates: Requirements 2.2
/// </summary>
public class ComposeFileValidatorServicePreviewPropertyTests
{
    private readonly ComposeFileValidator _validator;

    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    /// <summary>
    /// 服务名称集合列表
    /// </summary>
    private static readonly string[][] ServiceNameSets =
    [
        ["web"],
        ["web", "db"],
        ["frontend", "backend", "database"],
        ["app", "redis", "postgres", "nginx"]
    ];

    public ComposeFileValidatorServicePreviewPropertyTests()
    {
        var logger = Substitute.For<ILogger<ComposeFileValidator>>();
        _validator = new ComposeFileValidator(logger);
    }

    /// <summary>
    /// Property 5: 服务预览解析正确性
    /// 解析返回的服务数量应等于文件中定义的服务数量
    /// Feature: docker-compose-support, Property 5: 服务预览解析正确性
    /// Validates: Requirements 2.2
    /// </summary>
    [Fact]
    public void ServicePreviewCount_ShouldMatchDefinedServices()
    {
        var countGen = Gen.Choose(1, 5);
        var pairGen = countGen.Select(count =>
        {
            var services = string.Join("\n", Enumerable.Range(1, count)
                .Select(i => $"  service{i}:\n    image: alpine"));
            var content = $"services:\n{services}";
            return (Content: content, ExpectedCount: count);
        });
        var pairArb = Arb.From(pairGen);

        var property = Prop.ForAll(pairArb, pair =>
        {
            var result = _validator.Validate(pair.Content);
            var countMatches = result.IsValid && 
                               result.ServicePreviews != null && 
                               result.ServicePreviews.Count == pair.ExpectedCount;
            
            return Prop.Label(
                countMatches,
                $"Expected={pair.ExpectedCount}, Actual={result.ServicePreviews?.Count ?? 0}");
        });

        Check.One(nameof(ServicePreviewCount_ShouldMatchDefinedServices), PbtConfig, property);
    }

    /// <summary>
    /// Property 5: 服务名称应与定义一致
    /// Feature: docker-compose-support, Property 5: 服务预览解析正确性
    /// Validates: Requirements 2.2
    /// </summary>
    [Fact]
    public void ServiceNames_ShouldMatchDefinition()
    {
        var namesGen = Gen.Elements(ServiceNameSets);
        var pairGen = namesGen.Select(names =>
        {
            var services = string.Join("\n", names
                .Select(name => $"  {name}:\n    image: alpine"));
            var content = $"services:\n{services}";
            return (Content: content, ExpectedNames: names);
        });
        var pairArb = Arb.From(pairGen);

        var property = Prop.ForAll(pairArb, pair =>
        {
            var result = _validator.Validate(pair.Content);
            if (!result.IsValid || result.ServicePreviews == null)
                return Prop.Label(false, "验证失败或服务预览为空");

            var actualNames = result.ServicePreviews.Select(s => s.Name).ToHashSet();
            var allNamesMatch = pair.ExpectedNames.All(name => actualNames.Contains(name));
            
            return Prop.Label(
                allNamesMatch,
                $"Expected={string.Join(",", pair.ExpectedNames)}, Actual={string.Join(",", actualNames)}");
        });

        Check.One(nameof(ServiceNames_ShouldMatchDefinition), PbtConfig, property);
    }
}
