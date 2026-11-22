// Nexus.Tests.Unit/Infrastructure/ComposeExecutorTests.cs
// ComposeExecutor 单元测试和属性测试

using FsCheck;
using FsCheck.Fluent;

namespace Nexus.Tests.Unit.Infrastructure;

using Nexus.Infrastructure.Docker;

/// <summary>
/// ComposeExecutor 单元测试
/// 验证命令构建和项目名称处理的正确性
/// </summary>
public class ComposeExecutorTests
{
    #region BuildProjectArgs 测试

    [Fact]
    public void BuildProjectArgs_WithBasicCommand_ShouldBuildCorrectly()
    {
        // Arrange
        var projectName = "my-project";
        var command = "up";

        // Act
        var args = ComposeExecutor.BuildProjectArgs(projectName, command);

        // Assert
        args.Should().HaveCount(3);
        args[0].Should().Be("-p");
        args[1].Should().Be("my-project");
        args[2].Should().Be("up");
    }

    [Fact]
    public void BuildProjectArgs_WithAdditionalArgs_ShouldIncludeAll()
    {
        // Arrange
        var projectName = "my-project";
        var command = "up";
        var additionalArgs = new[] { "-d", "--remove-orphans" };

        // Act
        var args = ComposeExecutor.BuildProjectArgs(projectName, command, additionalArgs);

        // Assert
        args.Should().HaveCount(5);
        args.Should().ContainInOrder("-p", "my-project", "up", "-d", "--remove-orphans");
    }

    [Fact]
    public void BuildProjectArgs_ForDown_ShouldBuildCorrectly()
    {
        // Arrange
        var projectName = "test-project";

        // Act
        var args = ComposeExecutor.BuildProjectArgs(projectName, "down", "--remove-orphans");

        // Assert
        args.Should().Contain("-p");
        args.Should().Contain("test-project");
        args.Should().Contain("down");
        args.Should().Contain("--remove-orphans");
    }

    [Fact]
    public void BuildProjectArgs_ForScale_ShouldBuildCorrectly()
    {
        // Arrange
        var projectName = "scale-project";
        var serviceName = "web";
        var replicas = 3;

        // Act
        var args = ComposeExecutor.BuildProjectArgs(projectName, "up", "-d", "--scale", $"{serviceName}={replicas}");

        // Assert
        args.Should().Contain("--scale");
        args.Should().Contain("web=3");
    }

    #endregion

    #region IsValidProjectName 测试

    [Theory]
    [InlineData("my-project", true)]
    [InlineData("myproject", true)]
    [InlineData("my_project", true)]
    [InlineData("project123", true)]
    [InlineData("123project", true)]
    [InlineData("a", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("   ", false)]
    public void IsValidProjectName_ShouldValidateCorrectly(string? projectName, bool expectedValid)
    {
        // Act
        var result = ComposeExecutor.IsValidProjectName(projectName!);

        // Assert
        result.Should().Be(expectedValid);
    }

    [Fact]
    public void IsValidProjectName_WithSpecialCharacters_ShouldReturnFalse()
    {
        // Arrange
        var invalidNames = new[] { "my project", "my.project", "my@project", "my/project", "my:project" };

        // Act & Assert
        foreach (var name in invalidNames)
        {
            ComposeExecutor.IsValidProjectName(name).Should().BeFalse($"'{name}' should be invalid");
        }
    }

    #endregion

    #region NormalizeProjectName 测试

    [Theory]
    [InlineData("My Project", "my-project")]
    [InlineData("MY_PROJECT", "my-project")]
    [InlineData("my-project", "my-project")]
    [InlineData("  spaces  ", "spaces")]
    [InlineData("special@chars!", "specialchars")]
    [InlineData("multiple---dashes", "multiple-dashes")]
    [InlineData("-leading-dash", "leading-dash")]
    [InlineData("trailing-dash-", "trailing-dash")]
    [InlineData("", "project")]
    [InlineData("   ", "project")]
    public void NormalizeProjectName_ShouldNormalizeCorrectly(string input, string expected)
    {
        // Act
        var result = ComposeExecutor.NormalizeProjectName(input);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void NormalizeProjectName_WithMixedCase_ShouldConvertToLowercase()
    {
        // Arrange
        var input = "MyProjectName";

        // Act
        var result = ComposeExecutor.NormalizeProjectName(input);

        // Assert
        result.Should().Be("myprojectname");
        result.Should().NotContainAny("M", "P", "N");
    }

    [Fact]
    public void NormalizeProjectName_WithNumbers_ShouldPreserveNumbers()
    {
        // Arrange
        var input = "project123";

        // Act
        var result = ComposeExecutor.NormalizeProjectName(input);

        // Assert
        result.Should().Be("project123");
    }

    #endregion

    #region 参数传递安全（ArgumentList）

    /// <summary>
    /// 每个参数必须是独立的 argv 元素。
    /// 缺陷背景：原实现把参数拼成一个字符串塞进 ProcessStartInfo.Arguments，
    /// 服务名里出现空格就会被运行时重新切分成多个参数，注入额外 compose 参数。
    /// </summary>
    [Fact]
    public void CreateStartInfo_ShouldPassEachArgumentSeparately()
    {
        var psi = ComposeExecutor.CreateStartInfo(
            "/tmp/project",
            ["compose", "up", "-d", "--scale", "web", "=2"]);

        psi.ArgumentList.Should().Equal(["compose", "up", "-d", "--scale", "web", "=2"]);
        // 关键回归断言：不再使用整体参数字符串
        psi.Arguments.Should().BeEmpty();
        psi.FileName.Should().Be("docker");
    }

    [Fact]
    public void CreateStartInfo_ServiceNameWithSpaces_ShouldStaySingleArgument()
    {
        const string malicious = "web --remove-orphans";

        var psi = ComposeExecutor.CreateStartInfo(
            "/tmp/project",
            ["compose", "-p", "proj", "up", "-d", "--scale", $"{malicious}=2"]);

        psi.ArgumentList.Should().HaveCount(7);
        psi.ArgumentList.Last().Should().Be("web --remove-orphans=2");
        psi.ArgumentList.Should().NotContain("--remove-orphans");
    }

    [Fact]
    public void FormatArgsForLog_ShouldStripControlCharactersAndQuoteWhitespace()
    {
        var formatted = ComposeExecutor.FormatArgsForLog(
            ["compose", "up", "-d", "web --remove-orphans", "line1\nline2"]);

        formatted.Should().NotContain("\n");
        formatted.Should().Contain("\"web --remove-orphans\"");
        formatted.Should().Contain("line1 line2");
    }

    [Fact]
    public void FormatArgsForLog_ShouldTruncateLongArguments()
    {
        var formatted = ComposeExecutor.FormatArgsForLog([new string('x', 1000)]);

        formatted.Length.Should().BeLessThanOrEqualTo(303); // 300 + "..."
        formatted.Should().EndWith("...");
    }

    #endregion
}

/// <summary>
/// ComposeExecutor 属性测试
/// 使用 FsCheck 进行属性测试
/// </summary>
public class ComposeExecutorPropertyTests
{
    /// <summary>
    /// FsCheck 配置：至少运行 100 次迭代，失败时抛出异常
    /// </summary>
    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    /// <summary>
    /// 有效的项目名称列表
    /// </summary>
    private static readonly string[] ValidProjectNames =
    [
        "my-project", "myproject", "project123", "web-app", "api-service",
        "db", "cache", "worker", "frontend", "backend"
    ];

    /// <summary>
    /// 命令列表
    /// </summary>
    private static readonly string[] Commands = ["up", "down", "ps", "logs", "config", "restart", "stop", "start"];

    /// <summary>
    /// Property 6: ComposeExecutor 命令构建正确性
    /// 构建的命令参数应包含正确的子命令和项目目录路径
    /// Feature: docker-compose-support, Property 6: ComposeExecutor 命令构建正确性
    /// Validates: Requirements 3.1, 3.2, 3.3, 7.1
    /// </summary>
    [Fact]
    public void BuildProjectArgs_ShouldAlwaysIncludeProjectFlag()
    {
        var projectNameGen = Gen.Elements(ValidProjectNames);
        var commandGen = Gen.Elements(Commands);
        var pairGen = Gen.Zip(projectNameGen, commandGen);
        var pairArb = Arb.From(pairGen);

        var property = Prop.ForAll(pairArb, pair =>
        {
            var (projectName, command) = pair;
            var args = ComposeExecutor.BuildProjectArgs(projectName, command);
            
            // 验证参数包含 -p 和项目名称
            var hasProjectFlag = args.Length >= 2 && args[0] == "-p" && args[1] == projectName;
            var hasCommand = args.Length >= 3 && args[2] == command;
            
            return Prop.Label(
                hasProjectFlag && hasCommand,
                $"ProjectFlag={hasProjectFlag}, Command={hasCommand}");
        });

        Check.One(nameof(BuildProjectArgs_ShouldAlwaysIncludeProjectFlag), PbtConfig, property);
    }

    /// <summary>
    /// Property 6: 规范化后的项目名称应该是有效的
    /// Feature: docker-compose-support, Property 6: ComposeExecutor 命令构建正确性
    /// Validates: Requirements 3.1, 3.2, 3.3, 7.1
    /// </summary>
    [Fact]
    public void NormalizedProjectName_ShouldBeValid()
    {
        // 使用各种字符串输入
        var inputs = new[] { "My Project", "test_app", "DEMO", "app-123", "  spaces  ", "special@chars!" };
        var inputArb = Arb.From(Gen.Elements(inputs));

        var property = Prop.ForAll(inputArb, input =>
        {
            var normalized = ComposeExecutor.NormalizeProjectName(input);
            
            // 规范化后的名称应该是有效的
            return Prop.Label(
                ComposeExecutor.IsValidProjectName(normalized),
                $"Input='{input}', Normalized='{normalized}'");
        });

        Check.One(nameof(NormalizedProjectName_ShouldBeValid), PbtConfig, property);
    }

    /// <summary>
    /// Property 6: 规范化应该是幂等的
    /// Feature: docker-compose-support, Property 6: ComposeExecutor 命令构建正确性
    /// Validates: Requirements 3.1, 3.2, 3.3, 7.1
    /// </summary>
    [Fact]
    public void NormalizeProjectName_ShouldBeIdempotent()
    {
        var inputs = new[] { "My Project", "test_app", "DEMO", "app-123", "  spaces  ", "special@chars!" };
        var inputArb = Arb.From(Gen.Elements(inputs));

        var property = Prop.ForAll(inputArb, input =>
        {
            var normalized1 = ComposeExecutor.NormalizeProjectName(input);
            var normalized2 = ComposeExecutor.NormalizeProjectName(normalized1);
            
            // 规范化两次应该得到相同的结果
            return Prop.Label(
                normalized1 == normalized2,
                $"First='{normalized1}', Second='{normalized2}'");
        });

        Check.One(nameof(NormalizeProjectName_ShouldBeIdempotent), PbtConfig, property);
    }

    /// <summary>
    /// Property 6: 有效的项目名称规范化后应保持不变
    /// Feature: docker-compose-support, Property 6: ComposeExecutor 命令构建正确性
    /// Validates: Requirements 3.1, 3.2, 3.3, 7.1
    /// </summary>
    [Fact]
    public void ValidProjectName_ShouldRemainUnchangedAfterNormalization()
    {
        var projectNameArb = Arb.From(Gen.Elements(ValidProjectNames));

        var property = Prop.ForAll(projectNameArb, projectName =>
        {
            var normalized = ComposeExecutor.NormalizeProjectName(projectName);
            
            // 已经有效的小写项目名称应该保持不变
            return Prop.Label(
                normalized == projectName.ToLowerInvariant(),
                $"Original='{projectName}', Normalized='{normalized}'");
        });

        Check.One(nameof(ValidProjectName_ShouldRemainUnchangedAfterNormalization), PbtConfig, property);
    }
}
