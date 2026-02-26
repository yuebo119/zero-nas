// Nexus.Tests.Unit/Validators/ShareValidatorsTests.cs
// Share DTO 验证器单元测试

using FluentValidation.TestHelper;
using Nexus.Core.DTOs;
using Nexus.Core.Validators;

namespace Nexus.Tests.Unit.Validators;

/// <summary>
/// CreateShareRequestValidator 单元测试
/// </summary>
public class CreateShareRequestValidatorTests
{
    private readonly CreateShareRequestValidator _validator = new();

    [Fact]
    public void FileId_WhenEmpty_ShouldHaveError()
    {
        // Arrange
        var request = new CreateShareRequest("");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.FileId)
            .WithErrorMessage("文件 ID 不能为空");
    }

    [Fact]
    public void ExpiresAt_WhenInPast_ShouldHaveError()
    {
        // Arrange
        var request = new CreateShareRequest("file-id", DateTime.UtcNow.AddHours(-1));

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.ExpiresAt)
            .WithErrorMessage("过期时间必须大于当前时间");
    }

    [Fact]
    public void ExpiresAt_WhenInFuture_ShouldNotHaveError()
    {
        // Arrange
        var request = new CreateShareRequest("file-id", DateTime.UtcNow.AddDays(7));

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveValidationErrorFor(x => x.ExpiresAt);
    }

    [Fact]
    public void ExpiresAt_WhenNull_ShouldNotHaveError()
    {
        // Arrange
        var request = new CreateShareRequest("file-id");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveValidationErrorFor(x => x.ExpiresAt);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("12")]
    public void Password_WhenTooShort_ShouldHaveError(string password)
    {
        // Arrange
        var request = new CreateShareRequest("file-id", null, password);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Password)
            .WithErrorMessage("密码长度至少 4 个字符");
    }

    [Fact]
    public void Password_WhenTooLong_ShouldHaveError()
    {
        // Arrange
        var password = new string('a', 33);
        var request = new CreateShareRequest("file-id", null, password);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Password)
            .WithErrorMessage("密码长度不能超过 32 个字符");
    }

    [Theory]
    [InlineData("1234")]
    [InlineData("password")]
    public void Password_WhenValid_ShouldNotHaveError(string password)
    {
        // Arrange
        var request = new CreateShareRequest("file-id", null, password);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveValidationErrorFor(x => x.Password);
    }

    [Fact]
    public void Password_WhenNull_ShouldNotHaveError()
    {
        // Arrange
        var request = new CreateShareRequest("file-id");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveValidationErrorFor(x => x.Password);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void MaxDownloads_WhenZeroOrNegative_ShouldHaveError(int maxDownloads)
    {
        // Arrange
        var request = new CreateShareRequest("file-id", null, null, maxDownloads);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.MaxDownloads)
            .WithErrorMessage("最大下载次数必须大于 0");
    }

    [Fact]
    public void MaxDownloads_WhenTooLarge_ShouldHaveError()
    {
        // Arrange
        var request = new CreateShareRequest("file-id", null, null, 10001);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.MaxDownloads)
            .WithErrorMessage("最大下载次数不能超过 10000");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    [InlineData(10000)]
    public void MaxDownloads_WhenValid_ShouldNotHaveError(int maxDownloads)
    {
        // Arrange
        var request = new CreateShareRequest("file-id", null, null, maxDownloads);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveValidationErrorFor(x => x.MaxDownloads);
    }

    [Fact]
    public void ValidRequest_ShouldPassValidation()
    {
        // Arrange
        var request = new CreateShareRequest(
            "file-id",
            DateTime.UtcNow.AddDays(7),
            "password",
            100);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }
}

/// <summary>
/// CreateBatchShareRequestValidator 单元测试
/// </summary>
public class CreateBatchShareRequestValidatorTests
{
    private readonly CreateBatchShareRequestValidator _validator = new();

    [Fact]
    public void FileIds_WhenEmpty_ShouldHaveError()
    {
        // Arrange
        var request = new CreateBatchShareRequest(new List<string>());

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.FileIds)
            .WithErrorMessage("请选择要分享的文件");
    }

    [Fact]
    public void FileIds_WhenTooMany_ShouldHaveError()
    {
        // Arrange
        var ids = Enumerable.Range(1, 101).Select(i => $"id-{i}").ToList();
        var request = new CreateBatchShareRequest(ids);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.FileIds)
            .WithErrorMessage("单次最多分享 100 个文件");
    }

    [Fact]
    public void ValidRequest_ShouldPassValidation()
    {
        // Arrange
        var request = new CreateBatchShareRequest(
            new List<string> { "id-1", "id-2" },
            DateTime.UtcNow.AddDays(7),
            "password",
            100);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }
}

/// <summary>
/// UpdateShareRequestValidator 单元测试
/// </summary>
public class UpdateShareRequestValidatorTests
{
    private readonly UpdateShareRequestValidator _validator = new();

    [Fact]
    public void ExpiresAt_WhenInPast_ShouldHaveError()
    {
        // Arrange
        var request = new UpdateShareRequest(DateTime.UtcNow.AddHours(-1));

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.ExpiresAt)
            .WithErrorMessage("过期时间必须大于当前时间");
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("12")]
    public void Password_WhenTooShort_ShouldHaveError(string password)
    {
        // Arrange
        var request = new UpdateShareRequest(null, password);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Password)
            .WithErrorMessage("密码长度至少 4 个字符");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void MaxDownloads_WhenZeroOrNegative_ShouldHaveError(int maxDownloads)
    {
        // Arrange
        var request = new UpdateShareRequest(null, null, maxDownloads);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.MaxDownloads)
            .WithErrorMessage("最大下载次数必须大于 0");
    }

    [Fact]
    public void ValidRequest_WithAllNulls_ShouldPassValidation()
    {
        // Arrange
        var request = new UpdateShareRequest();

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void ValidRequest_WithAllFields_ShouldPassValidation()
    {
        // Arrange
        var request = new UpdateShareRequest(
            DateTime.UtcNow.AddDays(7),
            "newpassword",
            500);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }
}
