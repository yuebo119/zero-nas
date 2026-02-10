// Nexus.Tests.Unit/DTOs/ComposeDTOTests.cs
// Docker Compose DTO 单元测试

namespace Nexus.Tests.Unit.DTOs;

using Nexus.Core.DTOs;

/// <summary>
/// Compose DTO 单元测试
/// 验证 DTO record 类型的创建和属性访问
/// </summary>
public class ComposeDTOTests
{
    #region ComposeProjectDto 测试

    [Fact]
    public void ComposeProjectDto_ShouldCreateWithAllProperties()
    {
        // Arrange
        var id = Guid.NewGuid().ToString();
        var name = "test-project";
        var description = "Test description";
        var status = "running";
        var serviceCount = 3;
        var runningServiceCount = 2;
        var currentVersion = 5;
        var createdAt = DateTime.UtcNow.AddDays(-7);
        var updatedAt = DateTime.UtcNow.AddHours(-1);
        var lastDeployedAt = DateTime.UtcNow.AddHours(-2);

        // Act
        var dto = new ComposeProjectDto(
            Id: id,
            Name: name,
            Description: description,
            Status: status,
            ServiceCount: serviceCount,
            RunningServiceCount: runningServiceCount,
            CurrentVersion: currentVersion,
            CreatedAt: createdAt,
            UpdatedAt: updatedAt,
            LastDeployedAt: lastDeployedAt
        );

        // Assert
        dto.Id.Should().Be(id);
        dto.Name.Should().Be(name);
        dto.Description.Should().Be(description);
        dto.Status.Should().Be(status);
        dto.ServiceCount.Should().Be(serviceCount);
        dto.RunningServiceCount.Should().Be(runningServiceCount);
        dto.CurrentVersion.Should().Be(currentVersion);
        dto.CreatedAt.Should().Be(createdAt);
        dto.UpdatedAt.Should().Be(updatedAt);
        dto.LastDeployedAt.Should().Be(lastDeployedAt);
    }

    [Fact]
    public void ComposeProjectDto_WithNullDescription_ShouldBeValid()
    {
        // Arrange & Act
        var dto = new ComposeProjectDto(
            Id: "test-id",
            Name: "test",
            Description: null,
            Status: "stopped",
            ServiceCount: 0,
            RunningServiceCount: 0,
            CurrentVersion: 1,
            CreatedAt: DateTime.UtcNow,
            UpdatedAt: DateTime.UtcNow,
            LastDeployedAt: null
        );

        // Assert
        dto.Description.Should().BeNull();
        dto.LastDeployedAt.Should().BeNull();
    }

    [Fact]
    public void ComposeProjectDto_Equality_ShouldWorkCorrectly()
    {
        // Arrange
        var createdAt = DateTime.UtcNow;
        var dto1 = new ComposeProjectDto("id1", "name", null, "stopped", 1, 0, 1, createdAt, createdAt, null);
        var dto2 = new ComposeProjectDto("id1", "name", null, "stopped", 1, 0, 1, createdAt, createdAt, null);
        var dto3 = new ComposeProjectDto("id2", "name", null, "stopped", 1, 0, 1, createdAt, createdAt, null);

        // Assert
        dto1.Should().Be(dto2, "相同属性的 record 应该相等");
        dto1.Should().NotBe(dto3, "不同 Id 的 record 应该不相等");
    }

    #endregion

    #region ComposeProjectDetailDto 测试

    [Fact]
    public void ComposeProjectDetailDto_ShouldCreateWithServices()
    {
        // Arrange
        var services = new List<ComposeServiceDto>
        {
            new("web", "nginx:latest", "running", 1, 1, new[] { "80:80" }, 5.5, 1024 * 1024 * 100),
            new("db", "mysql:8.0", "running", 1, 1, new[] { "3306:3306" }, 10.2, 1024 * 1024 * 500)
        };

        // Act
        var dto = new ComposeProjectDetailDto(
            Id: "test-id",
            Name: "test-project",
            Description: "Test",
            ComposeContent: "version: '3'",
            Status: "running",
            CurrentVersion: 1,
            Services: services,
            CreatedAt: DateTime.UtcNow,
            UpdatedAt: DateTime.UtcNow,
            LastDeployedAt: DateTime.UtcNow
        );

        // Assert
        dto.Services.Should().HaveCount(2);
        dto.Services[0].Name.Should().Be("web");
        dto.Services[1].Name.Should().Be("db");
    }

    #endregion

    #region ComposeServiceDto 测试

    [Fact]
    public void ComposeServiceDto_ShouldCreateWithAllProperties()
    {
        // Arrange & Act
        var dto = new ComposeServiceDto(
            Name: "web",
            Image: "nginx:1.21",
            Status: "running",
            Replicas: 3,
            RunningReplicas: 2,
            Ports: new[] { "80:80", "443:443" },
            CpuPercent: 15.5,
            MemoryUsage: 1024 * 1024 * 256
        );

        // Assert
        dto.Name.Should().Be("web");
        dto.Image.Should().Be("nginx:1.21");
        dto.Status.Should().Be("running");
        dto.Replicas.Should().Be(3);
        dto.RunningReplicas.Should().Be(2);
        dto.Ports.Should().HaveCount(2);
        dto.CpuPercent.Should().Be(15.5);
        dto.MemoryUsage.Should().Be(1024 * 1024 * 256);
    }

    [Fact]
    public void ComposeServiceDto_WithNullResourceUsage_ShouldBeValid()
    {
        // Arrange & Act
        var dto = new ComposeServiceDto(
            Name: "web",
            Image: "nginx",
            Status: "stopped",
            Replicas: 1,
            RunningReplicas: 0,
            Ports: Array.Empty<string>(),
            CpuPercent: null,
            MemoryUsage: null
        );

        // Assert
        dto.CpuPercent.Should().BeNull();
        dto.MemoryUsage.Should().BeNull();
    }

    #endregion

    #region ComposeEnvVarDto 测试

    [Fact]
    public void ComposeEnvVarDto_ShouldCreateCorrectly()
    {
        // Arrange & Act
        var dto = new ComposeEnvVarDto(
            Key: "DATABASE_URL",
            Value: "postgres://localhost:5432/db",
            IsSensitive: true
        );

        // Assert
        dto.Key.Should().Be("DATABASE_URL");
        dto.Value.Should().Be("postgres://localhost:5432/db");
        dto.IsSensitive.Should().BeTrue();
    }

    [Theory]
    [InlineData("DB_PASSWORD", "secret123", true)]
    [InlineData("APP_PORT", "8080", false)]
    [InlineData("API_KEY", "abc123", true)]
    public void ComposeEnvVarDto_WithVariousValues_ShouldStoreCorrectly(
        string key, string value, bool isSensitive)
    {
        // Arrange & Act
        var dto = new ComposeEnvVarDto(key, value, isSensitive);

        // Assert
        dto.Key.Should().Be(key);
        dto.Value.Should().Be(value);
        dto.IsSensitive.Should().Be(isSensitive);
    }

    #endregion

    #region ComposeValidationResult 测试

    [Fact]
    public void ComposeValidationResult_ValidFile_ShouldHaveNoErrors()
    {
        // Arrange
        var servicePreviews = new List<ComposeServicePreview>
        {
            new("web", "nginx", new[] { "80:80" }, new[] { "./html:/usr/share/nginx/html" }, Array.Empty<string>())
        };

        // Act
        var result = new ComposeValidationResult(
            IsValid: true,
            Errors: Array.Empty<ComposeValidationError>(),
            ServicePreviews: servicePreviews
        );

        // Assert
        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
        result.ServicePreviews.Should().HaveCount(1);
    }

    [Fact]
    public void ComposeValidationResult_InvalidFile_ShouldHaveErrors()
    {
        // Arrange
        var errors = new List<ComposeValidationError>
        {
            new(Line: 5, Message: "Invalid YAML syntax"),
            new(Line: 10, Message: "Unknown property 'imagee'")
        };

        // Act
        var result = new ComposeValidationResult(
            IsValid: false,
            Errors: errors,
            ServicePreviews: null
        );

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().HaveCount(2);
        result.Errors[0].Line.Should().Be(5);
        result.Errors[1].Message.Should().Contain("imagee");
        result.ServicePreviews.Should().BeNull();
    }

    #endregion

    #region ComposeValidationError 测试

    [Fact]
    public void ComposeValidationError_ShouldStoreLineAndMessage()
    {
        // Arrange & Act
        var error = new ComposeValidationError(Line: 15, Message: "Syntax error at line 15");

        // Assert
        error.Line.Should().Be(15);
        error.Message.Should().Be("Syntax error at line 15");
    }

    [Theory]
    [InlineData(1, "First line error")]
    [InlineData(100, "Error at line 100")]
    [InlineData(0, "Unknown line")]
    public void ComposeValidationError_WithVariousLines_ShouldStoreCorrectly(int line, string message)
    {
        // Arrange & Act
        var error = new ComposeValidationError(line, message);

        // Assert
        error.Line.Should().Be(line);
        error.Message.Should().Be(message);
    }

    #endregion

    #region ComposeServicePreview 测试

    [Fact]
    public void ComposeServicePreview_ShouldStoreAllProperties()
    {
        // Arrange & Act
        var preview = new ComposeServicePreview(
            Name: "web",
            Image: "nginx:1.21",
            Ports: new[] { "80:80", "443:443" },
            Volumes: new[] { "./html:/usr/share/nginx/html", "./conf:/etc/nginx/conf.d" },
            DependsOn: new[] { "db", "redis" }
        );

        // Assert
        preview.Name.Should().Be("web");
        preview.Image.Should().Be("nginx:1.21");
        preview.Ports.Should().HaveCount(2);
        preview.Volumes.Should().HaveCount(2);
        preview.DependsOn.Should().HaveCount(2);
        preview.DependsOn.Should().Contain("db");
        preview.DependsOn.Should().Contain("redis");
    }

    [Fact]
    public void ComposeServicePreview_WithEmptyCollections_ShouldBeValid()
    {
        // Arrange & Act
        var preview = new ComposeServicePreview(
            Name: "simple",
            Image: "alpine",
            Ports: Array.Empty<string>(),
            Volumes: Array.Empty<string>(),
            DependsOn: Array.Empty<string>()
        );

        // Assert
        preview.Ports.Should().BeEmpty();
        preview.Volumes.Should().BeEmpty();
        preview.DependsOn.Should().BeEmpty();
    }

    #endregion

    #region ComposeVersionDto 测试

    [Fact]
    public void ComposeVersionDto_ShouldStoreAllProperties()
    {
        // Arrange
        var id = Guid.NewGuid().ToString();
        var createdAt = DateTime.UtcNow.AddDays(-1);

        // Act
        var dto = new ComposeVersionDto(
            Id: id,
            VersionNumber: 5,
            ChangeSummary: "Updated nginx version to 1.21",
            CreatedAt: createdAt
        );

        // Assert
        dto.Id.Should().Be(id);
        dto.VersionNumber.Should().Be(5);
        dto.ChangeSummary.Should().Be("Updated nginx version to 1.21");
        dto.CreatedAt.Should().Be(createdAt);
    }

    [Fact]
    public void ComposeVersionDto_WithNullChangeSummary_ShouldBeValid()
    {
        // Arrange & Act
        var dto = new ComposeVersionDto(
            Id: "test-id",
            VersionNumber: 1,
            ChangeSummary: null,
            CreatedAt: DateTime.UtcNow
        );

        // Assert
        dto.ChangeSummary.Should().BeNull();
    }

    #endregion

    #region ComposeTemplateDto 测试

    [Fact]
    public void ComposeTemplateDto_ShouldStoreAllProperties()
    {
        // Arrange
        var parameters = new List<TemplateParameterDto>
        {
            new("MYSQL_VERSION", "MySQL 版本", "MySQL 镜像版本", "8.0", "text"),
            new("ROOT_PASSWORD", "Root 密码", "MySQL root 密码", "", "password")
        };

        // Act
        var dto = new ComposeTemplateDto(
            Id: "template-mysql",
            Name: "MySQL",
            Description: "MySQL Database Server",
            Category: "database",
            Icon: "mysql",
            ComposeContent: "services:\n  mysql:\n    image: mysql:${MYSQL_VERSION}",
            Parameters: parameters
        );

        // Assert
        dto.Id.Should().Be("template-mysql");
        dto.Name.Should().Be("MySQL");
        dto.Description.Should().Be("MySQL Database Server");
        dto.Category.Should().Be("database");
        dto.Icon.Should().Be("mysql");
        dto.ComposeContent.Should().Contain("mysql");
        dto.Parameters.Should().HaveCount(2);
    }

    #endregion

    #region TemplateParameterDto 测试

    [Fact]
    public void TemplateParameterDto_ShouldStoreAllProperties()
    {
        // Arrange & Act
        var param = new TemplateParameterDto(
            Name: "DB_PASSWORD",
            Label: "数据库密码",
            Description: "MySQL 数据库密码",
            DefaultValue: "",
            Type: "password"
        );

        // Assert
        param.Name.Should().Be("DB_PASSWORD");
        param.Label.Should().Be("数据库密码");
        param.Description.Should().Be("MySQL 数据库密码");
        param.DefaultValue.Should().BeEmpty();
        param.Type.Should().Be("password");
    }

    [Theory]
    [InlineData("text")]
    [InlineData("password")]
    [InlineData("number")]
    [InlineData("port")]
    public void TemplateParameterDto_Type_ShouldAcceptValidValues(string type)
    {
        // Arrange & Act
        var param = new TemplateParameterDto("TEST", "Test", "Test param", "default", type);

        // Assert
        param.Type.Should().Be(type);
    }

    #endregion

    #region CreateComposeProjectRequest 测试

    [Fact]
    public void CreateComposeProjectRequest_ShouldStoreAllProperties()
    {
        // Arrange
        var envVars = new List<ComposeEnvVarDto>
        {
            new("DB_HOST", "localhost", false),
            new("DB_PASSWORD", "secret", true)
        };

        // Act
        var request = new CreateComposeProjectRequest(
            Name: "my-project",
            Description: "My test project",
            ComposeContent: "version: '3'\nservices:\n  web:\n    image: nginx",
            Environment: envVars
        );

        // Assert
        request.Name.Should().Be("my-project");
        request.Description.Should().Be("My test project");
        request.ComposeContent.Should().Contain("nginx");
        request.Environment.Should().HaveCount(2);
    }

    [Fact]
    public void CreateComposeProjectRequest_WithNullOptionalFields_ShouldBeValid()
    {
        // Arrange & Act
        var request = new CreateComposeProjectRequest(
            Name: null,
            Description: null,
            ComposeContent: "version: '3'",
            Environment: null
        );

        // Assert
        request.Name.Should().BeNull();
        request.Description.Should().BeNull();
        request.Environment.Should().BeNull();
    }

    #endregion

    #region UpdateComposeProjectRequest 测试

    [Fact]
    public void UpdateComposeProjectRequest_ShouldAllowPartialUpdate()
    {
        // Arrange & Act - 只更新名称
        var request1 = new UpdateComposeProjectRequest(
            Name: "new-name",
            Description: null,
            ComposeContent: null
        );

        // Assert
        request1.Name.Should().Be("new-name");
        request1.Description.Should().BeNull();
        request1.ComposeContent.Should().BeNull();
    }

    #endregion

    #region ComposeDeployProgressDto 测试

    [Fact]
    public void ComposeDeployProgressDto_ShouldStoreAllProperties()
    {
        // Arrange & Act
        var progress = new ComposeDeployProgressDto(
            ProjectId: "project-123",
            Stage: "pulling",
            Message: "Pulling image nginx:latest...",
            ProgressPercent: 45
        );

        // Assert
        progress.ProjectId.Should().Be("project-123");
        progress.Stage.Should().Be("pulling");
        progress.Message.Should().Contain("nginx");
        progress.ProgressPercent.Should().Be(45);
    }

    [Theory]
    [InlineData("pulling", 10)]
    [InlineData("creating", 30)]
    [InlineData("starting", 60)]
    [InlineData("completed", 100)]
    [InlineData("failed", 50)]
    public void ComposeDeployProgressDto_Stages_ShouldBeValid(string stage, int percent)
    {
        // Arrange & Act
        var progress = new ComposeDeployProgressDto("proj", stage, "Message", percent);

        // Assert
        progress.Stage.Should().Be(stage);
        progress.ProgressPercent.Should().Be(percent);
    }

    #endregion

    #region ComposeLogEntryDto 测试

    [Fact]
    public void ComposeLogEntryDto_ShouldStoreAllProperties()
    {
        // Arrange
        var timestamp = DateTime.UtcNow;

        // Act
        var entry = new ComposeLogEntryDto(
            ProjectId: "project-123",
            ServiceName: "web",
            Line: "2024-01-15 10:30:00 [INFO] Server started on port 80",
            Timestamp: timestamp
        );

        // Assert
        entry.ProjectId.Should().Be("project-123");
        entry.ServiceName.Should().Be("web");
        entry.Line.Should().Contain("Server started");
        entry.Timestamp.Should().Be(timestamp);
    }

    #endregion

    #region ComposeExecutionResult 测试

    [Fact]
    public void ComposeExecutionResult_Success_ShouldHaveCorrectProperties()
    {
        // Arrange & Act
        var result = new ComposeExecutionResult(
            Success: true,
            ExitCode: 0,
            Output: "Container started successfully",
            Error: "",
            Duration: TimeSpan.FromSeconds(5.5)
        );

        // Assert
        result.Success.Should().BeTrue();
        result.ExitCode.Should().Be(0);
        result.Output.Should().Contain("successfully");
        result.Error.Should().BeEmpty();
        result.Duration.Should().Be(TimeSpan.FromSeconds(5.5));
    }

    [Fact]
    public void ComposeExecutionResult_Failure_ShouldHaveErrorInfo()
    {
        // Arrange & Act
        var result = new ComposeExecutionResult(
            Success: false,
            ExitCode: 1,
            Output: "",
            Error: "Error: image not found",
            Duration: TimeSpan.FromSeconds(2.0)
        );

        // Assert
        result.Success.Should().BeFalse();
        result.ExitCode.Should().Be(1);
        result.Error.Should().Contain("image not found");
    }

    #endregion

    #region ScaleServiceRequest 测试

    [Fact]
    public void ScaleServiceRequest_ShouldStoreReplicas()
    {
        // Arrange & Act
        var request = new ScaleServiceRequest(Replicas: 5);

        // Assert
        request.Replicas.Should().Be(5);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void ScaleServiceRequest_WithValidReplicas_ShouldStore(int replicas)
    {
        // Arrange & Act
        var request = new ScaleServiceRequest(replicas);

        // Assert
        request.Replicas.Should().Be(replicas);
    }

    #endregion

    #region DeployFromTemplateRequest 测试

    [Fact]
    public void DeployFromTemplateRequest_ShouldStoreAllProperties()
    {
        // Arrange
        var parameters = new Dictionary<string, string>
        {
            ["MYSQL_VERSION"] = "8.0",
            ["ROOT_PASSWORD"] = "secret123",
            ["DATABASE"] = "myapp"
        };

        // Act
        var request = new DeployFromTemplateRequest(
            ProjectName: "my-mysql",
            Parameters: parameters
        );

        // Assert
        request.ProjectName.Should().Be("my-mysql");
        request.Parameters.Should().HaveCount(3);
        request.Parameters["MYSQL_VERSION"].Should().Be("8.0");
        request.Parameters["ROOT_PASSWORD"].Should().Be("secret123");
    }

    #endregion
}
