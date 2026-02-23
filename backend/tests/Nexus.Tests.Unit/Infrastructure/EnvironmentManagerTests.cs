// Nexus.Tests.Unit/Infrastructure/EnvironmentManagerTests.cs
// EnvironmentManager 单元测试和属性测试

using FsCheck;
using FsCheck.Fluent;

namespace Nexus.Tests.Unit.Infrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;
using Nexus.Infrastructure.Docker;

/// <summary>
/// EnvironmentManager 单元测试
/// 验证 .env 文件解析、生成和敏感变量处理的正确性
/// </summary>
public class EnvironmentManagerTests : IDisposable
{
    private readonly AppDbContext _dbContext;
    private readonly EnvironmentManager _manager;

    public EnvironmentManagerTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _dbContext = new AppDbContext(options);
        var logger = Substitute.For<ILogger<EnvironmentManager>>();
        _manager = new EnvironmentManager(new ComposeRepository(_dbContext), logger);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }

    #region ParseEnvFile 测试

    [Fact]
    public void ParseEnvFile_WithEmptyContent_ShouldReturnEmpty()
    {
        // Arrange
        var content = "";

        // Act
        var result = _manager.ParseEnvFile(content);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void ParseEnvFile_WithSimpleKeyValue_ShouldParse()
    {
        // Arrange
        var content = "DB_HOST=localhost";

        // Act
        var result = _manager.ParseEnvFile(content);

        // Assert
        result.Should().HaveCount(1);
        result[0].Key.Should().Be("DB_HOST");
        result[0].Value.Should().Be("localhost");
    }

    [Fact]
    public void ParseEnvFile_WithMultipleLines_ShouldParseAll()
    {
        // Arrange
        var content = """
            DB_HOST=localhost
            DB_PORT=5432
            DB_NAME=myapp
            """;

        // Act
        var result = _manager.ParseEnvFile(content);

        // Assert
        result.Should().HaveCount(3);
        result.Should().Contain(v => v.Key == "DB_HOST" && v.Value == "localhost");
        result.Should().Contain(v => v.Key == "DB_PORT" && v.Value == "5432");
        result.Should().Contain(v => v.Key == "DB_NAME" && v.Value == "myapp");
    }

    [Fact]
    public void ParseEnvFile_WithComments_ShouldIgnoreComments()
    {
        // Arrange
        var content = """
            # This is a comment
            DB_HOST=localhost
            # Another comment
            DB_PORT=5432
            """;

        // Act
        var result = _manager.ParseEnvFile(content);

        // Assert
        result.Should().HaveCount(2);
        result.Should().NotContain(v => v.Key.StartsWith("#"));
    }

    [Fact]
    public void ParseEnvFile_WithEmptyLines_ShouldIgnoreEmptyLines()
    {
        // Arrange
        var content = """
            DB_HOST=localhost

            DB_PORT=5432

            """;

        // Act
        var result = _manager.ParseEnvFile(content);

        // Assert
        result.Should().HaveCount(2);
    }

    [Fact]
    public void ParseEnvFile_WithQuotedValues_ShouldRemoveQuotes()
    {
        // Arrange
        var content = """
            SINGLE_QUOTED='value with spaces'
            DOUBLE_QUOTED="another value"
            """;

        // Act
        var result = _manager.ParseEnvFile(content);

        // Assert
        result.Should().HaveCount(2);
        result.Should().Contain(v => v.Key == "SINGLE_QUOTED" && v.Value == "value with spaces");
        result.Should().Contain(v => v.Key == "DOUBLE_QUOTED" && v.Value == "another value");
    }

    [Fact]
    public void ParseEnvFile_WithEmptyValue_ShouldParseAsEmpty()
    {
        // Arrange
        var content = "EMPTY_VAR=";

        // Act
        var result = _manager.ParseEnvFile(content);

        // Assert
        result.Should().HaveCount(1);
        result[0].Key.Should().Be("EMPTY_VAR");
        result[0].Value.Should().BeEmpty();
    }

    [Fact]
    public void ParseEnvFile_WithInlineComment_ShouldRemoveComment()
    {
        // Arrange
        var content = "DB_HOST=localhost # this is the host";

        // Act
        var result = _manager.ParseEnvFile(content);

        // Assert
        result.Should().HaveCount(1);
        result[0].Value.Should().Be("localhost");
    }

    [Fact]
    public void ParseEnvFile_WithSensitiveKey_ShouldMarkAsSensitive()
    {
        // Arrange
        var content = """
            DB_PASSWORD=secret123
            API_KEY=abc123
            DB_HOST=localhost
            """;

        // Act
        var result = _manager.ParseEnvFile(content);

        // Assert
        result.Should().HaveCount(3);
        result.First(v => v.Key == "DB_PASSWORD").IsSensitive.Should().BeTrue();
        result.First(v => v.Key == "API_KEY").IsSensitive.Should().BeTrue();
        result.First(v => v.Key == "DB_HOST").IsSensitive.Should().BeFalse();
    }

    #endregion

    #region GenerateEnvFile 测试

    [Fact]
    public void GenerateEnvFile_WithEmptyList_ShouldReturnEmpty()
    {
        // Arrange
        var variables = Array.Empty<ComposeEnvVarDto>();

        // Act
        var result = _manager.GenerateEnvFile(variables);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void GenerateEnvFile_WithVariables_ShouldGenerateValidFormat()
    {
        // Arrange
        var variables = new List<ComposeEnvVarDto>
        {
            new("DB_HOST", "localhost", false),
            new("DB_PORT", "5432", false)
        };

        // Act
        var result = _manager.GenerateEnvFile(variables);

        // Assert
        result.Should().Contain("DB_HOST=localhost");
        result.Should().Contain("DB_PORT=5432");
        result.Should().Contain("# Generated by Nexus NAS");
    }

    [Fact]
    public void GenerateEnvFile_WithSpacesInValue_ShouldQuoteValue()
    {
        // Arrange
        var variables = new List<ComposeEnvVarDto>
        {
            new("MESSAGE", "Hello World", false)
        };

        // Act
        var result = _manager.GenerateEnvFile(variables);

        // Assert
        result.Should().Contain("MESSAGE=\"Hello World\"");
    }

    #endregion

    #region IsSensitiveKey 测试

    [Theory]
    [InlineData("DB_PASSWORD", true)]
    [InlineData("API_SECRET", true)]
    [InlineData("JWT_KEY", true)]
    [InlineData("AUTH_TOKEN", true)]
    [InlineData("PRIVATE_KEY", true)]
    [InlineData("CREDENTIAL_FILE", true)]
    [InlineData("db_password", true)]  // 不区分大小写
    [InlineData("DB_HOST", false)]
    [InlineData("APP_PORT", false)]
    [InlineData("NODE_ENV", false)]
    [InlineData("", false)]
    public void IsSensitiveKey_ShouldDetectCorrectly(string key, bool expectedSensitive)
    {
        // Act
        var result = _manager.IsSensitiveKey(key);

        // Assert
        result.Should().Be(expectedSensitive);
    }

    #endregion

    #region MaskSensitiveValue 测试

    [Fact]
    public void MaskSensitiveValue_WithValue_ShouldReturnMask()
    {
        // Arrange
        var value = "my-secret-password";

        // Act
        var result = _manager.MaskSensitiveValue(value);

        // Assert
        result.Should().Be("••••••••");
        result.Should().NotContain("secret");
    }

    [Fact]
    public void MaskSensitiveValue_WithEmptyValue_ShouldReturnEmpty()
    {
        // Arrange
        var value = "";

        // Act
        var result = _manager.MaskSensitiveValue(value);

        // Assert
        result.Should().BeEmpty();
    }

    #endregion

    #region CRUD 操作测试

    [Fact]
    public async Task SetEnvironmentVariablesAsync_ShouldStoreVariables()
    {
        // Arrange
        var projectId = Guid.NewGuid().ToString();
        await CreateTestProject(projectId);

        var variables = new List<ComposeEnvVarDto>
        {
            new("DB_HOST", "localhost", false),
            new("DB_PASSWORD", "secret", true)
        };

        // Act
        await _manager.SetEnvironmentVariablesAsync(projectId, variables);

        // Assert
        var stored = await _dbContext.ComposeEnvironments
            .Where(e => e.ProjectId == projectId)
            .ToListAsync();

        stored.Should().HaveCount(2);
        stored.Should().Contain(e => e.Key == "DB_HOST" && e.Value == "localhost");
        stored.Should().Contain(e => e.Key == "DB_PASSWORD" && e.Value == "secret");
    }

    [Fact]
    public async Task GetEnvironmentVariablesAsync_ShouldReturnStoredVariables()
    {
        // Arrange
        var projectId = Guid.NewGuid().ToString();
        await CreateTestProject(projectId);
        await CreateTestEnvironmentVariable(projectId, "TEST_KEY", "test_value", false);

        // Act
        var result = await _manager.GetEnvironmentVariablesAsync(projectId);

        // Assert
        result.Should().HaveCount(1);
        result[0].Key.Should().Be("TEST_KEY");
        result[0].Value.Should().Be("test_value");
    }

    [Fact]
    public async Task UpsertEnvironmentVariableAsync_NewVariable_ShouldAdd()
    {
        // Arrange
        var projectId = Guid.NewGuid().ToString();
        await CreateTestProject(projectId);

        // Act
        await _manager.UpsertEnvironmentVariableAsync(projectId, "NEW_KEY", "new_value", false);

        // Assert
        var stored = await _dbContext.ComposeEnvironments
            .FirstOrDefaultAsync(e => e.ProjectId == projectId && e.Key == "NEW_KEY");

        stored.Should().NotBeNull();
        stored!.Value.Should().Be("new_value");
    }

    [Fact]
    public async Task UpsertEnvironmentVariableAsync_ExistingVariable_ShouldUpdate()
    {
        // Arrange
        var projectId = Guid.NewGuid().ToString();
        await CreateTestProject(projectId);
        await CreateTestEnvironmentVariable(projectId, "EXISTING_KEY", "old_value", false);

        // Act
        await _manager.UpsertEnvironmentVariableAsync(projectId, "EXISTING_KEY", "new_value", false);

        // Assert
        var stored = await _dbContext.ComposeEnvironments
            .Where(e => e.ProjectId == projectId && e.Key == "EXISTING_KEY")
            .ToListAsync();

        stored.Should().HaveCount(1);
        stored[0].Value.Should().Be("new_value");
    }

    [Fact]
    public async Task DeleteEnvironmentVariableAsync_ShouldRemoveVariable()
    {
        // Arrange
        var projectId = Guid.NewGuid().ToString();
        await CreateTestProject(projectId);
        await CreateTestEnvironmentVariable(projectId, "TO_DELETE", "value", false);

        // Act
        await _manager.DeleteEnvironmentVariableAsync(projectId, "TO_DELETE");

        // Assert
        var stored = await _dbContext.ComposeEnvironments
            .FirstOrDefaultAsync(e => e.ProjectId == projectId && e.Key == "TO_DELETE");

        stored.Should().BeNull();
    }

    [Fact]
    public async Task DeleteAllEnvironmentVariablesAsync_ShouldRemoveAll()
    {
        // Arrange
        var projectId = Guid.NewGuid().ToString();
        await CreateTestProject(projectId);
        await CreateTestEnvironmentVariable(projectId, "KEY1", "value1", false);
        await CreateTestEnvironmentVariable(projectId, "KEY2", "value2", false);

        // Act
        await _manager.DeleteAllEnvironmentVariablesAsync(projectId);

        // Assert
        var count = await _dbContext.ComposeEnvironments
            .CountAsync(e => e.ProjectId == projectId);

        count.Should().Be(0);
    }

    #endregion

    #region 快照测试

    [Fact]
    public async Task CreateSnapshotAsync_ShouldReturnJsonSnapshot()
    {
        // Arrange
        var projectId = Guid.NewGuid().ToString();
        await CreateTestProject(projectId);
        await CreateTestEnvironmentVariable(projectId, "KEY1", "value1", false);
        await CreateTestEnvironmentVariable(projectId, "KEY2", "value2", true);

        // Act
        var snapshot = await _manager.CreateSnapshotAsync(projectId);

        // Assert
        snapshot.Should().NotBeNullOrEmpty();
        snapshot.Should().Contain("KEY1");
        snapshot.Should().Contain("value1");
        snapshot.Should().Contain("KEY2");
    }

    [Fact]
    public async Task RestoreFromSnapshotAsync_ShouldRestoreVariables()
    {
        // Arrange
        var projectId = Guid.NewGuid().ToString();
        await CreateTestProject(projectId);

        var snapshot = """[{"Key":"RESTORED_KEY","Value":"restored_value","IsSensitive":false}]""";

        // Act
        await _manager.RestoreFromSnapshotAsync(projectId, snapshot);

        // Assert
        var stored = await _dbContext.ComposeEnvironments
            .FirstOrDefaultAsync(e => e.ProjectId == projectId && e.Key == "RESTORED_KEY");

        stored.Should().NotBeNull();
        stored!.Value.Should().Be("restored_value");
    }

    #endregion

    #region 辅助方法

    private async Task CreateTestProject(string projectId)
    {
        var project = new ComposeProject
        {
            Id = projectId,
            Name = "test-project",
            ComposeContent = "services:\n  web:\n    image: nginx",
            Status = "stopped"
        };
        await _dbContext.ComposeProjects.AddAsync(project);
        await _dbContext.SaveChangesAsync();
    }

    private async Task CreateTestEnvironmentVariable(string projectId, string key, string value, bool isSensitive)
    {
        var env = new ComposeEnvironment
        {
            ProjectId = projectId,
            Key = key,
            Value = value,
            IsSensitive = isSensitive
        };
        await _dbContext.ComposeEnvironments.AddAsync(env);
        await _dbContext.SaveChangesAsync();
    }

    #endregion
}

/// <summary>
/// EnvironmentManager 属性测试
/// 使用 FsCheck 进行属性测试
/// </summary>
public class EnvironmentManagerPropertyTests
{
    private readonly EnvironmentManager _manager;

    /// <summary>
    /// FsCheck 配置：至少运行 100 次迭代，失败时抛出异常
    /// </summary>
    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    /// <summary>
    /// 敏感变量名列表
    /// </summary>
    private static readonly string[] SensitiveKeys =
    [
        "DB_PASSWORD", "API_SECRET", "JWT_KEY", "AUTH_TOKEN",
        "PRIVATE_KEY", "CREDENTIAL_PATH", "my_password", "secret_key"
    ];

    /// <summary>
    /// 非敏感变量名列表
    /// </summary>
    private static readonly string[] NonSensitiveKeys =
    [
        "DB_HOST", "DB_PORT", "APP_NAME", "LOG_LEVEL",
        "NODE_ENV", "MAX_CONNECTIONS", "TIMEOUT", "DEBUG"
    ];

    /// <summary>
    /// 变量值列表
    /// </summary>
    private static readonly string[] Values = ["localhost", "5432", "myapp", "debug", "100", "true", "false"];

    public EnvironmentManagerPropertyTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        var dbContext = new AppDbContext(options);
        var logger = Substitute.For<ILogger<EnvironmentManager>>();
        _manager = new EnvironmentManager(new ComposeRepository(dbContext), logger);
    }

    /// <summary>
    /// Property 9: .env 文件导入导出 round-trip
    /// 导入后导出应生成语义等价的内容
    /// Feature: docker-compose-support, Property 9: .env 文件导入导出 round-trip
    /// Validates: Requirements 5.4, 5.5
    /// </summary>
    [Fact]
    public void EnvFile_ImportExport_RoundTrip()
    {
        // 生成固定的环境变量列表进行测试
        var varSets = new IReadOnlyList<ComposeEnvVarDto>[]
        {
            new List<ComposeEnvVarDto> { new("DB_HOST", "localhost", false) },
            new List<ComposeEnvVarDto> { new("DB_HOST", "localhost", false), new("DB_PORT", "5432", false) },
            new List<ComposeEnvVarDto> { new("APP_NAME", "myapp", false), new("LOG_LEVEL", "debug", false), new("MAX_CONN", "100", false) },
        };
        var listArb = Arb.From(Gen.Elements(varSets));

        var property = Prop.ForAll(listArb, variables =>
        {
            // 生成 -> 解析 -> 比较
            var generated = _manager.GenerateEnvFile(variables);
            var parsed = _manager.ParseEnvFile(generated);

            // 验证键值对数量一致
            if (parsed.Count != variables.Count)
                return Prop.Label(false, $"数量不匹配: 期望={variables.Count}, 实际={parsed.Count}");

            // 验证每个键值对都存在且值相等
            foreach (var original in variables)
            {
                var found = parsed.FirstOrDefault(p => p.Key == original.Key);
                if (found == null || found.Value != original.Value)
                    return Prop.Label(false, $"键值对不匹配: {original.Key}");
            }

            return Prop.Label(true, "Round-trip 成功");
        });

        Check.One(nameof(EnvFile_ImportExport_RoundTrip), PbtConfig, property);
    }

    /// <summary>
    /// Property 11: 敏感变量掩码
    /// 包含敏感关键词的变量应被掩码，不包含的保持原值
    /// Feature: docker-compose-support, Property 11: 敏感变量掩码
    /// Validates: Requirements 5.6
    /// </summary>
    [Fact]
    public void SensitiveKey_ShouldBeMasked()
    {
        var keyArb = Arb.From(Gen.Elements(SensitiveKeys));

        var property = Prop.ForAll(keyArb, key =>
        {
            var isSensitive = _manager.IsSensitiveKey(key);
            return Prop.Label(isSensitive, $"Key='{key}' 应被识别为敏感变量");
        });

        Check.One(nameof(SensitiveKey_ShouldBeMasked), PbtConfig, property);
    }

    /// <summary>
    /// Property 11: 非敏感变量不应被掩码
    /// Feature: docker-compose-support, Property 11: 敏感变量掩码
    /// Validates: Requirements 5.6
    /// </summary>
    [Fact]
    public void NonSensitiveKey_ShouldNotBeMasked()
    {
        var keyArb = Arb.From(Gen.Elements(NonSensitiveKeys));

        var property = Prop.ForAll(keyArb, key =>
        {
            var isSensitive = _manager.IsSensitiveKey(key);
            return Prop.Label(!isSensitive, $"Key='{key}' 不应被识别为敏感变量");
        });

        Check.One(nameof(NonSensitiveKey_ShouldNotBeMasked), PbtConfig, property);
    }

    /// <summary>
    /// Property 11: 掩码后的值不应包含原始值
    /// Feature: docker-compose-support, Property 11: 敏感变量掩码
    /// Validates: Requirements 5.6
    /// </summary>
    [Fact]
    public void MaskedValue_ShouldNotContainOriginal()
    {
        var values = new[] { "secret123", "password", "my-api-key", "token-abc", "12345" };
        var valueArb = Arb.From(Gen.Elements(values));

        var property = Prop.ForAll(valueArb, value =>
        {
            var masked = _manager.MaskSensitiveValue(value);
            
            // 掩码后的值不应包含原始值（除非原始值就是掩码字符）
            var isProperlyMasked = masked == "••••••••" || !masked.Contains(value);
            return Prop.Label(isProperlyMasked, $"Value='{value}' 掩码后='{masked}'");
        });

        Check.One(nameof(MaskedValue_ShouldNotContainOriginal), PbtConfig, property);
    }
}
