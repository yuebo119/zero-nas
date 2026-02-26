// Nexus.Tests.Unit/Validators/AuthValidatorsTests.cs
// Auth DTO 验证器单元测试

using FluentValidation.TestHelper;
using Nexus.Core.DTOs;
using Nexus.Core.Validators;

namespace Nexus.Tests.Unit.Validators;

/// <summary>
/// LoginRequestValidator 单元测试
/// </summary>
public class LoginRequestValidatorTests
{
    private readonly LoginRequestValidator _validator = new();

    #region Username 验证

    [Fact]
    public void Username_WhenEmpty_ShouldHaveError()
    {
        // Arrange
        var request = new LoginRequest("", "password123");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Username)
            .WithErrorMessage("用户名不能为空");
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("a")]
    public void Username_WhenTooShort_ShouldHaveError(string username)
    {
        // Arrange
        var request = new LoginRequest(username, "password123");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Username)
            .WithErrorMessage("用户名长度必须在 3-50 个字符之间");
    }

    [Fact]
    public void Username_WhenTooLong_ShouldHaveError()
    {
        // Arrange
        var username = new string('a', 51);
        var request = new LoginRequest(username, "password123");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Username)
            .WithErrorMessage("用户名长度必须在 3-50 个字符之间");
    }

    [Theory]
    [InlineData("validuser")]
    [InlineData("user123")]
    [InlineData("user_name")]
    public void Username_WhenValid_ShouldNotHaveError(string username)
    {
        // Arrange
        var request = new LoginRequest(username, "password123");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveValidationErrorFor(x => x.Username);
    }

    #endregion

    #region Password 验证

    [Fact]
    public void Password_WhenEmpty_ShouldHaveError()
    {
        // Arrange
        var request = new LoginRequest("validuser", "");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Password)
            .WithErrorMessage("密码不能为空");
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("abc")]
    public void Password_WhenTooShort_ShouldHaveError(string password)
    {
        // Arrange
        var request = new LoginRequest("validuser", password);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Password)
            .WithErrorMessage("密码长度至少 6 个字符");
    }

    [Theory]
    [InlineData("password123")]
    [InlineData("123456")]
    public void Password_WhenValid_ShouldNotHaveError(string password)
    {
        // Arrange
        var request = new LoginRequest("validuser", password);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveValidationErrorFor(x => x.Password);
    }

    #endregion

    #region 完整请求验证

    [Fact]
    public void ValidRequest_ShouldPassValidation()
    {
        // Arrange
        var request = new LoginRequest("validuser", "password123");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    #endregion
}

/// <summary>
/// RegisterRequestValidator 单元测试
/// </summary>
public class RegisterRequestValidatorTests
{
    private readonly RegisterRequestValidator _validator = new();

    #region Username 验证

    [Fact]
    public void Username_WhenEmpty_ShouldHaveError()
    {
        // Arrange
        var request = new RegisterRequest("", "test@example.com", "Password1!");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Username)
            .WithErrorMessage("用户名不能为空");
    }

    [Theory]
    [InlineData("user@name")]
    [InlineData("user name")]
    [InlineData("用户名")]
    public void Username_WhenContainsInvalidChars_ShouldHaveError(string username)
    {
        // Arrange
        var request = new RegisterRequest(username, "test@example.com", "Password1!");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Username)
            .WithErrorMessage("用户名只能包含字母、数字、下划线和连字符");
    }

    [Theory]
    [InlineData("valid_user")]
    [InlineData("valid-user")]
    [InlineData("ValidUser123")]
    public void Username_WhenValid_ShouldNotHaveError(string username)
    {
        // Arrange
        var request = new RegisterRequest(username, "test@example.com", "Password1!");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveValidationErrorFor(x => x.Username);
    }

    #endregion

    #region Email 验证

    [Fact]
    public void Email_WhenEmpty_ShouldHaveError()
    {
        // Arrange
        var request = new RegisterRequest("validuser", "", "Password1!");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Email)
            .WithErrorMessage("邮箱不能为空");
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("invalid@")]
    [InlineData("@example.com")]
    public void Email_WhenInvalidFormat_ShouldHaveError(string email)
    {
        // Arrange
        var request = new RegisterRequest("validuser", email, "Password1!");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Email)
            .WithErrorMessage("邮箱格式不正确");
    }

    [Fact]
    public void Email_WhenTooLong_ShouldHaveError()
    {
        // Arrange
        var email = new string('a', 90) + "@example.com"; // 超过 100 字符
        var request = new RegisterRequest("validuser", email, "Password1!");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Email)
            .WithErrorMessage("邮箱长度不能超过 100 个字符");
    }

    [Theory]
    [InlineData("test@example.com")]
    [InlineData("user.name@domain.org")]
    public void Email_WhenValid_ShouldNotHaveError(string email)
    {
        // Arrange
        var request = new RegisterRequest("validuser", email, "Password1!");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveValidationErrorFor(x => x.Email);
    }

    #endregion

    #region Password 验证

    [Fact]
    public void Password_WhenEmpty_ShouldHaveError()
    {
        // Arrange
        var request = new RegisterRequest("validuser", "test@example.com", "");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Password)
            .WithErrorMessage("密码不能为空");
    }

    [Fact]
    public void Password_WhenTooShort_ShouldHaveError()
    {
        // Arrange
        var request = new RegisterRequest("validuser", "test@example.com", "Pass1!");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Password)
            .WithErrorMessage("密码长度至少 8 个字符");
    }

    [Fact]
    public void Password_WhenMissingUppercase_ShouldHaveError()
    {
        // Arrange
        var request = new RegisterRequest("validuser", "test@example.com", "password1!");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Password)
            .WithErrorMessage("密码必须包含至少一个大写字母");
    }

    [Fact]
    public void Password_WhenMissingLowercase_ShouldHaveError()
    {
        // Arrange
        var request = new RegisterRequest("validuser", "test@example.com", "PASSWORD1!");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Password)
            .WithErrorMessage("密码必须包含至少一个小写字母");
    }

    [Fact]
    public void Password_WhenMissingDigit_ShouldHaveError()
    {
        // Arrange
        var request = new RegisterRequest("validuser", "test@example.com", "Password!");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Password)
            .WithErrorMessage("密码必须包含至少一个数字");
    }

    [Fact]
    public void Password_WhenMissingSpecialChar_ShouldHaveError()
    {
        // Arrange
        var request = new RegisterRequest("validuser", "test@example.com", "Password1");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Password)
            .WithErrorMessage("密码必须包含至少一个特殊字符");
    }

    [Theory]
    [InlineData("Password1!")]
    [InlineData("Str0ng@Pass")]
    [InlineData("MyP@ssw0rd")]
    public void Password_WhenValid_ShouldNotHaveError(string password)
    {
        // Arrange
        var request = new RegisterRequest("validuser", "test@example.com", password);

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveValidationErrorFor(x => x.Password);
    }

    #endregion

    #region 完整请求验证

    [Fact]
    public void ValidRequest_ShouldPassValidation()
    {
        // Arrange
        var request = new RegisterRequest("validuser", "test@example.com", "Password1!");

        // Act
        var result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    #endregion
}
