// Nexus.Tests.Unit/Entities/ComposeEntityTests.cs
// Docker Compose 实体单元测试

namespace Nexus.Tests.Unit.Entities;

using Nexus.Core.Entities;

/// <summary>
/// ComposeProject 实体单元测试
/// 验证 Compose 项目实体的属性和默认值
/// </summary>
public class ComposeProjectTests
{
    #region 基本属性测试

    [Fact]
    public void ComposeProject_NewInstance_ShouldHaveDefaultValues()
    {
        // Arrange & Act
        var project = new ComposeProject();

        // Assert
        project.Id.Should().NotBeNullOrEmpty("Id 应该自动生成");
        project.Name.Should().BeEmpty("Name 默认应该为空字符串");
        project.Description.Should().BeNull("Description 默认应该为 null");
        project.ComposeContent.Should().BeEmpty("ComposeContent 默认应该为空字符串");
        project.Status.Should().Be("stopped", "Status 默认应该为 stopped");
        project.CurrentVersion.Should().Be(1, "CurrentVersion 默认应该为 1");
        project.LastDeployedAt.Should().BeNull("LastDeployedAt 默认应该为 null");
        project.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
        project.UpdatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void ComposeProject_Id_ShouldBeValidGuid()
    {
        // Arrange & Act
        var project = new ComposeProject();

        // Assert
        Guid.TryParse(project.Id, out _).Should().BeTrue("Id 应该是有效的 GUID 格式");
    }

    [Fact]
    public void ComposeProject_NavigationProperties_ShouldBeInitialized()
    {
        // Arrange & Act
        var project = new ComposeProject();

        // Assert
        project.Versions.Should().NotBeNull("Versions 集合应该被初始化");
        project.Versions.Should().BeEmpty("Versions 集合默认应该为空");
        project.Environments.Should().NotBeNull("Environments 集合应该被初始化");
        project.Environments.Should().BeEmpty("Environments 集合默认应该为空");
    }

    [Theory]
    [InlineData("running")]
    [InlineData("stopped")]
    [InlineData("partial")]
    [InlineData("error")]
    public void ComposeProject_Status_ShouldAcceptValidValues(string status)
    {
        // Arrange
        var project = new ComposeProject
        {
            // Act
            Status = status
        };

        // Assert
        project.Status.Should().Be(status);
    }

    [Fact]
    public void ComposeProject_WithAllProperties_ShouldStoreCorrectly()
    {
        // Arrange
        var id = Guid.NewGuid().ToString();
        var name = "test-project";
        var description = "Test description";
        var composeContent = "version: '3'\nservices:\n  web:\n    image: nginx";
        var status = "running";
        var currentVersion = 5;
        var lastDeployedAt = DateTime.UtcNow.AddHours(-1);
        var createdAt = DateTime.UtcNow.AddDays(-7);
        var updatedAt = DateTime.UtcNow.AddHours(-2);

        // Act
        var project = new ComposeProject
        {
            Id = id,
            Name = name,
            Description = description,
            ComposeContent = composeContent,
            Status = status,
            CurrentVersion = currentVersion,
            LastDeployedAt = lastDeployedAt,
            CreatedAt = createdAt,
            UpdatedAt = updatedAt
        };

        // Assert
        project.Id.Should().Be(id);
        project.Name.Should().Be(name);
        project.Description.Should().Be(description);
        project.ComposeContent.Should().Be(composeContent);
        project.Status.Should().Be(status);
        project.CurrentVersion.Should().Be(currentVersion);
        project.LastDeployedAt.Should().Be(lastDeployedAt);
        project.CreatedAt.Should().Be(createdAt);
        project.UpdatedAt.Should().Be(updatedAt);
    }

    #endregion
}

/// <summary>
/// ComposeVersion 实体单元测试
/// 验证 Compose 版本历史实体的属性和默认值
/// </summary>
public class ComposeVersionTests
{
    #region 基本属性测试

    [Fact]
    public void ComposeVersion_NewInstance_ShouldHaveDefaultValues()
    {
        // Arrange & Act
        var version = new ComposeVersion();

        // Assert
        version.Id.Should().NotBeNullOrEmpty("Id 应该自动生成");
        version.ProjectId.Should().BeEmpty("ProjectId 默认应该为空字符串");
        version.VersionNumber.Should().Be(0, "VersionNumber 默认应该为 0");
        version.ComposeContent.Should().BeEmpty("ComposeContent 默认应该为空字符串");
        version.EnvSnapshot.Should().BeNull("EnvSnapshot 默认应该为 null");
        version.ChangeSummary.Should().BeNull("ChangeSummary 默认应该为 null");
        version.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void ComposeVersion_Id_ShouldBeValidGuid()
    {
        // Arrange & Act
        var version = new ComposeVersion();

        // Assert
        Guid.TryParse(version.Id, out _).Should().BeTrue("Id 应该是有效的 GUID 格式");
    }

    [Fact]
    public void ComposeVersion_WithAllProperties_ShouldStoreCorrectly()
    {
        // Arrange
        var id = Guid.NewGuid().ToString();
        var projectId = Guid.NewGuid().ToString();
        var versionNumber = 3;
        var composeContent = "version: '3'\nservices:\n  web:\n    image: nginx:1.21";
        var envSnapshot = """{"DB_HOST":"localhost","DB_PORT":"5432"}""";
        var changeSummary = "Updated nginx version";
        var createdAt = DateTime.UtcNow.AddDays(-1);

        // Act
        var version = new ComposeVersion
        {
            Id = id,
            ProjectId = projectId,
            VersionNumber = versionNumber,
            ComposeContent = composeContent,
            EnvSnapshot = envSnapshot,
            ChangeSummary = changeSummary,
            CreatedAt = createdAt
        };

        // Assert
        version.Id.Should().Be(id);
        version.ProjectId.Should().Be(projectId);
        version.VersionNumber.Should().Be(versionNumber);
        version.ComposeContent.Should().Be(composeContent);
        version.EnvSnapshot.Should().Be(envSnapshot);
        version.ChangeSummary.Should().Be(changeSummary);
        version.CreatedAt.Should().Be(createdAt);
    }

    [Fact]
    public void ComposeVersion_NavigationProperty_ShouldBeNullByDefault()
    {
        // Arrange & Act
        var version = new ComposeVersion();

        // Assert
        // 导航属性在未加载时为 null!（使用 null-forgiving 操作符声明）
        // 这是 EF Core 的正常行为
        version.Project.Should().BeNull();
    }

    #endregion
}

/// <summary>
/// ComposeEnvironment 实体单元测试
/// 验证 Compose 环境变量实体的属性和默认值
/// </summary>
public class ComposeEnvironmentTests
{
    #region 基本属性测试

    [Fact]
    public void ComposeEnvironment_NewInstance_ShouldHaveDefaultValues()
    {
        // Arrange & Act
        var env = new ComposeEnvironment();

        // Assert
        env.Id.Should().NotBeNullOrEmpty("Id 应该自动生成");
        env.ProjectId.Should().BeEmpty("ProjectId 默认应该为空字符串");
        env.Key.Should().BeEmpty("Key 默认应该为空字符串");
        env.Value.Should().BeEmpty("Value 默认应该为空字符串");
        env.IsSensitive.Should().BeFalse("IsSensitive 默认应该为 false");
        env.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
        env.UpdatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void ComposeEnvironment_Id_ShouldBeValidGuid()
    {
        // Arrange & Act
        var env = new ComposeEnvironment();

        // Assert
        Guid.TryParse(env.Id, out _).Should().BeTrue("Id 应该是有效的 GUID 格式");
    }

    [Fact]
    public void ComposeEnvironment_WithAllProperties_ShouldStoreCorrectly()
    {
        // Arrange
        var id = Guid.NewGuid().ToString();
        var projectId = Guid.NewGuid().ToString();
        var key = "DATABASE_URL";
        var value = "postgres://localhost:5432/mydb";
        var isSensitive = true;
        var createdAt = DateTime.UtcNow.AddDays(-3);
        var updatedAt = DateTime.UtcNow.AddHours(-1);

        // Act
        var env = new ComposeEnvironment
        {
            Id = id,
            ProjectId = projectId,
            Key = key,
            Value = value,
            IsSensitive = isSensitive,
            CreatedAt = createdAt,
            UpdatedAt = updatedAt
        };

        // Assert
        env.Id.Should().Be(id);
        env.ProjectId.Should().Be(projectId);
        env.Key.Should().Be(key);
        env.Value.Should().Be(value);
        env.IsSensitive.Should().Be(isSensitive);
        env.CreatedAt.Should().Be(createdAt);
        env.UpdatedAt.Should().Be(updatedAt);
    }

    [Theory]
    [InlineData("DB_PASSWORD", true)]
    [InlineData("API_SECRET", true)]
    [InlineData("JWT_KEY", true)]
    [InlineData("AUTH_TOKEN", true)]
    [InlineData("DB_HOST", false)]
    [InlineData("APP_PORT", false)]
    public void ComposeEnvironment_IsSensitive_ShouldBeSetCorrectly(string key, bool expectedSensitive)
    {
        // Arrange & Act
        var env = new ComposeEnvironment
        {
            Key = key,
            IsSensitive = expectedSensitive
        };

        // Assert
        env.IsSensitive.Should().Be(expectedSensitive);
    }

    #endregion
}

/// <summary>
/// ComposeTemplate 实体单元测试
/// 验证 Compose 模板实体的属性和默认值
/// </summary>
public class ComposeTemplateTests
{
    #region 基本属性测试

    [Fact]
    public void ComposeTemplate_NewInstance_ShouldHaveDefaultValues()
    {
        // Arrange & Act
        var template = new ComposeTemplate();

        // Assert
        template.Id.Should().NotBeNullOrEmpty("Id 应该自动生成");
        template.Name.Should().BeEmpty("Name 默认应该为空字符串");
        template.Description.Should().BeEmpty("Description 默认应该为空字符串");
        template.Category.Should().BeEmpty("Category 默认应该为空字符串");
        template.Icon.Should().BeEmpty("Icon 默认应该为空字符串");
        template.ComposeContent.Should().BeEmpty("ComposeContent 默认应该为空字符串");
        template.DefaultEnv.Should().BeNull("DefaultEnv 默认应该为 null");
        template.Parameters.Should().BeNull("Parameters 默认应该为 null");
        template.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
        template.UpdatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void ComposeTemplate_Id_ShouldBeValidGuid()
    {
        // Arrange & Act
        var template = new ComposeTemplate();

        // Assert
        Guid.TryParse(template.Id, out _).Should().BeTrue("Id 应该是有效的 GUID 格式");
    }

    [Theory]
    [InlineData("database")]
    [InlineData("webserver")]
    [InlineData("devtools")]
    [InlineData("platform")]
    public void ComposeTemplate_Category_ShouldAcceptValidValues(string category)
    {
        // Arrange
        var template = new ComposeTemplate
        {
            // Act
            Category = category
        };

        // Assert
        template.Category.Should().Be(category);
    }

    [Fact]
    public void ComposeTemplate_WithAllProperties_ShouldStoreCorrectly()
    {
        // Arrange
        var id = Guid.NewGuid().ToString();
        var name = "MySQL";
        var description = "MySQL Database Server";
        var category = "database";
        var icon = "mysql";
        var composeContent = """
            services:
              mysql:
                image: mysql:8.0
                environment:
                  MYSQL_ROOT_PASSWORD: ${ROOT_PASSWORD}
            """;
        var defaultEnv = """{"MYSQL_VERSION":"8.0"}""";
        var parameters = """[{"name":"ROOT_PASSWORD","label":"Root Password","type":"password"}]""";
        var createdAt = DateTime.UtcNow.AddMonths(-1);
        var updatedAt = DateTime.UtcNow.AddDays(-1);

        // Act
        var template = new ComposeTemplate
        {
            Id = id,
            Name = name,
            Description = description,
            Category = category,
            Icon = icon,
            ComposeContent = composeContent,
            DefaultEnv = defaultEnv,
            Parameters = parameters,
            CreatedAt = createdAt,
            UpdatedAt = updatedAt
        };

        // Assert
        template.Id.Should().Be(id);
        template.Name.Should().Be(name);
        template.Description.Should().Be(description);
        template.Category.Should().Be(category);
        template.Icon.Should().Be(icon);
        template.ComposeContent.Should().Be(composeContent);
        template.DefaultEnv.Should().Be(defaultEnv);
        template.Parameters.Should().Be(parameters);
        template.CreatedAt.Should().Be(createdAt);
        template.UpdatedAt.Should().Be(updatedAt);
    }

    #endregion
}
