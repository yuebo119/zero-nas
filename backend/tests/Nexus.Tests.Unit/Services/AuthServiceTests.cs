using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nexus.Core.Configuration;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// AuthService 单元测试
/// 验证认证服务的登录、注册、Token 管理等功能
/// </summary>
public class AuthServiceTests
{
    private readonly IUserRepository _userRepository;
    private readonly IOptions<JwtSettings> _jwtSettings;
    private readonly IOptions<AuthSettings> _authSettings;
    private readonly ILogger<AuthService> _logger;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly AuthService _authService;

    // 测试用的 JWT 配置
    private static readonly JwtSettings TestJwtSettings = new()
    {
        Secret = "NexusNAS-Super-Secret-Key-For-JWT-Token-Generation-2024-Must-Be-At-Least-256-Bits",
        Issuer = "NexusNAS",
        Audience = "NexusNAS-Users",
        AccessTokenExpirationMinutes = 60,
        RefreshTokenExpirationDays = 7
    };

    // 测试用的认证配置
    private static readonly AuthSettings TestAuthSettings = new()
    {
        MaxFailedAttempts = 5,
        LockoutDurationMinutes = 15
    };

    public AuthServiceTests()
    {
        _userRepository = Substitute.For<IUserRepository>();
        _jwtSettings = Options.Create(TestJwtSettings);
        _authSettings = Options.Create(TestAuthSettings);
        _logger = Substitute.For<ILogger<AuthService>>();
        _httpContextAccessor = Substitute.For<IHttpContextAccessor>();

        _authService = new AuthService(
            _userRepository,
            _jwtSettings,
            _authSettings,
            _logger,
            _httpContextAccessor);
    }

    #region 登录测试

    /// <summary>
    /// 测试：有效凭据应返回 JWT Token
    /// Validates: Requirements 1.1
    /// </summary>
    [Fact]
    public async Task LoginAsync_WithValidCredentials_ShouldReturnAuthResult()
    {
        // Arrange
        var password = "ValidPass123";
        var passwordHash = BCrypt.Net.BCrypt.HashPassword(password);
        var user = CreateTestUser(passwordHash: passwordHash);

        _userRepository.GetByUsernameAsync(user.Username).Returns(user);
        _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        var request = new LoginRequest(user.Username, password);

        // Act
        var result = await _authService.LoginAsync(request);

        // Assert
        result.Should().NotBeNull();
        result.User.Should().NotBeNull();
        result.User.Username.Should().Be(user.Username);
        result.Tokens.Should().NotBeNull();
        result.Tokens.AccessToken.Should().NotBeNullOrEmpty();
        result.Tokens.RefreshToken.Should().NotBeNullOrEmpty();
        result.Tokens.ExpiresIn.Should().Be(TestJwtSettings.AccessTokenExpirationMinutes * 60);
    }

    /// <summary>
    /// 测试：无效用户名应抛出 InvalidCredentialsException
    /// Validates: Requirements 1.2
    /// </summary>
    [Fact]
    public async Task LoginAsync_WithInvalidUsername_ShouldThrowInvalidCredentialsException()
    {
        // Arrange
        _userRepository.GetByUsernameAsync("nonexistent").Returns((User?)null);
        var request = new LoginRequest("nonexistent", "anypassword");

        // Act
        var act = async () => await _authService.LoginAsync(request);

        // Assert
        await act.Should().ThrowAsync<InvalidCredentialsException>();
    }

    /// <summary>
    /// 测试：无效密码应抛出 InvalidCredentialsException
    /// Validates: Requirements 1.2
    /// </summary>
    [Fact]
    public async Task LoginAsync_WithInvalidPassword_ShouldThrowInvalidCredentialsException()
    {
        // Arrange
        var user = CreateTestUser(passwordHash: BCrypt.Net.BCrypt.HashPassword("CorrectPass123"));
        _userRepository.GetByUsernameAsync(user.Username).Returns(user);
        _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        var request = new LoginRequest(user.Username, "WrongPass123");

        // Act
        var act = async () => await _authService.LoginAsync(request);

        // Assert
        await act.Should().ThrowAsync<InvalidCredentialsException>();
    }

    /// <summary>
    /// 测试：锁定账号应抛出 AccountLockedException
    /// Validates: Requirements 1.7
    /// </summary>
    [Fact]
    public async Task LoginAsync_WithLockedAccount_ShouldThrowAccountLockedException()
    {
        // Arrange
        var user = CreateTestUser();
        user.LockoutEnd = DateTime.UtcNow.AddMinutes(10); // 账号锁定中
        _userRepository.GetByUsernameAsync(user.Username).Returns(user);

        var request = new LoginRequest(user.Username, "anypassword");

        // Act
        var act = async () => await _authService.LoginAsync(request);

        // Assert
        await act.Should().ThrowAsync<AccountLockedException>();
    }

    /// <summary>
    /// 测试：禁用账号应抛出 AccountLockedException
    /// </summary>
    [Fact]
    public async Task LoginAsync_WithDisabledAccount_ShouldThrowAccountLockedException()
    {
        // Arrange
        var user = CreateTestUser();
        user.IsActive = false;
        _userRepository.GetByUsernameAsync(user.Username).Returns(user);

        var request = new LoginRequest(user.Username, "anypassword");

        // Act
        var act = async () => await _authService.LoginAsync(request);

        // Assert
        await act.Should().ThrowAsync<AccountLockedException>();
    }

    /// <summary>
    /// 测试：连续登录失败5次应锁定账号15分钟
    /// Validates: Requirements 1.7
    /// </summary>
    [Fact]
    public async Task LoginAsync_After5FailedAttempts_ShouldLockAccount()
    {
        // Arrange
        var password = "CorrectPass123";
        var user = CreateTestUser(passwordHash: BCrypt.Net.BCrypt.HashPassword(password));
        user.FailedLoginAttempts = 4; // 已经失败4次

        _userRepository.GetByUsernameAsync(user.Username).Returns(user);
        _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        var request = new LoginRequest(user.Username, "WrongPass123");

        // Act
        var act = async () => await _authService.LoginAsync(request);

        // Assert
        await act.Should().ThrowAsync<InvalidCredentialsException>();
        
        // 验证账号被锁定
        await _userRepository.Received(1).UpdateAsync(Arg.Is<User>(u => 
            u.LockoutEnd != null && 
            u.LockoutEnd > DateTime.UtcNow &&
            u.FailedLoginAttempts == 5));
    }

    /// <summary>
    /// 测试：登录成功应重置失败计数
    /// </summary>
    [Fact]
    public async Task LoginAsync_OnSuccess_ShouldResetFailedAttempts()
    {
        // Arrange
        var password = "ValidPass123";
        var user = CreateTestUser(passwordHash: BCrypt.Net.BCrypt.HashPassword(password));
        user.FailedLoginAttempts = 3; // 之前有3次失败

        _userRepository.GetByUsernameAsync(user.Username).Returns(user);
        _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        var request = new LoginRequest(user.Username, password);

        // Act
        await _authService.LoginAsync(request);

        // Assert - 验证失败计数被重置
        await _userRepository.Received().UpdateAsync(Arg.Is<User>(u => 
            u.FailedLoginAttempts == 0 && 
            u.LockoutEnd == null));
    }

    #endregion

    #region 注册测试

    /// <summary>
    /// 测试：有效注册请求应创建用户并返回 Token
    /// </summary>
    [Fact]
    public async Task RegisterAsync_WithValidRequest_ShouldCreateUserAndReturnTokens()
    {
        // Arrange
        var request = new RegisterRequest("newuser", "newuser@example.com", "ValidPass123");
        
        _userRepository.ExistsByUsernameAsync(request.Username).Returns(false);
        _userRepository.ExistsByEmailAsync(request.Email).Returns(false);
        _userRepository.CreateAsync(Arg.Any<User>()).Returns(callInfo => callInfo.Arg<User>());

        // Act
        var result = await _authService.RegisterAsync(request);

        // Assert
        result.Should().NotBeNull();
        result.User.Username.Should().Be(request.Username);
        result.User.Email.Should().Be(request.Email.ToLowerInvariant());
        result.Tokens.AccessToken.Should().NotBeNullOrEmpty();
        result.Tokens.RefreshToken.Should().NotBeNullOrEmpty();
    }

    /// <summary>
    /// 测试：用户名已存在应抛出 UsernameExistsException
    /// Validates: Requirements 1.3
    /// </summary>
    [Fact]
    public async Task RegisterAsync_WithExistingUsername_ShouldThrowUsernameExistsException()
    {
        // Arrange
        var request = new RegisterRequest("existinguser", "new@example.com", "ValidPass123");
        _userRepository.ExistsByUsernameAsync(request.Username).Returns(true);

        // Act
        var act = async () => await _authService.RegisterAsync(request);

        // Assert
        await act.Should().ThrowAsync<UsernameExistsException>();
    }

    /// <summary>
    /// 测试：邮箱已存在应抛出 EmailExistsException
    /// Validates: Requirements 1.4
    /// </summary>
    [Fact]
    public async Task RegisterAsync_WithExistingEmail_ShouldThrowEmailExistsException()
    {
        // Arrange
        var request = new RegisterRequest("newuser", "existing@example.com", "ValidPass123");
        _userRepository.ExistsByUsernameAsync(request.Username).Returns(false);
        _userRepository.ExistsByEmailAsync(request.Email).Returns(true);

        // Act
        var act = async () => await _authService.RegisterAsync(request);

        // Assert
        await act.Should().ThrowAsync<EmailExistsException>();
    }

    /// <summary>
    /// 测试：密码少于8字符应抛出 WeakPasswordException
    /// Validates: Requirements 1.5
    /// </summary>
    [Theory]
    [InlineData("Short1")]      // 少于8字符
    [InlineData("Ab1")]         // 太短
    [InlineData("1234567")]     // 只有数字，少于8字符
    public async Task RegisterAsync_WithShortPassword_ShouldThrowWeakPasswordException(string weakPassword)
    {
        // Arrange
        var request = new RegisterRequest("newuser", "new@example.com", weakPassword);

        // Act
        var act = async () => await _authService.RegisterAsync(request);

        // Assert
        await act.Should().ThrowAsync<WeakPasswordException>();
    }

    /// <summary>
    /// 测试：密码缺少大写字母应抛出 WeakPasswordException
    /// Validates: Requirements 1.5
    /// </summary>
    [Theory]
    [InlineData("lowercase123")]    // 缺少大写
    [InlineData("alllowercase1")]   // 缺少大写
    public async Task RegisterAsync_WithoutUppercase_ShouldThrowWeakPasswordException(string weakPassword)
    {
        // Arrange
        var request = new RegisterRequest("newuser", "new@example.com", weakPassword);

        // Act
        var act = async () => await _authService.RegisterAsync(request);

        // Assert
        await act.Should().ThrowAsync<WeakPasswordException>();
    }

    /// <summary>
    /// 测试：密码缺少小写字母应抛出 WeakPasswordException
    /// Validates: Requirements 1.5
    /// </summary>
    [Theory]
    [InlineData("UPPERCASE123")]    // 缺少小写
    [InlineData("ALLUPPERCASE1")]   // 缺少小写
    public async Task RegisterAsync_WithoutLowercase_ShouldThrowWeakPasswordException(string weakPassword)
    {
        // Arrange
        var request = new RegisterRequest("newuser", "new@example.com", weakPassword);

        // Act
        var act = async () => await _authService.RegisterAsync(request);

        // Assert
        await act.Should().ThrowAsync<WeakPasswordException>();
    }

    /// <summary>
    /// 测试：密码缺少数字应抛出 WeakPasswordException
    /// Validates: Requirements 1.5
    /// </summary>
    [Theory]
    [InlineData("NoNumbersHere")]   // 缺少数字
    [InlineData("AbcDefGhIj")]      // 缺少数字
    public async Task RegisterAsync_WithoutDigit_ShouldThrowWeakPasswordException(string weakPassword)
    {
        // Arrange
        var request = new RegisterRequest("newuser", "new@example.com", weakPassword);

        // Act
        var act = async () => await _authService.RegisterAsync(request);

        // Assert
        await act.Should().ThrowAsync<WeakPasswordException>();
    }

    /// <summary>
    /// 测试：有效密码应通过验证
    /// Validates: Requirements 1.5
    /// </summary>
    [Theory]
    [InlineData("ValidPass1")]      // 最小有效密码
    [InlineData("MySecure123")]     // 标准密码
    [InlineData("Complex1Password")]// 复杂密码
    [InlineData("Test1234")]        // 8字符密码
    public async Task RegisterAsync_WithValidPassword_ShouldSucceed(string validPassword)
    {
        // Arrange
        var request = new RegisterRequest("newuser", "new@example.com", validPassword);
        _userRepository.ExistsByUsernameAsync(request.Username).Returns(false);
        _userRepository.ExistsByEmailAsync(request.Email).Returns(false);
        _userRepository.CreateAsync(Arg.Any<User>()).Returns(callInfo => callInfo.Arg<User>());

        // Act
        var result = await _authService.RegisterAsync(request);

        // Assert
        result.Should().NotBeNull();
        result.User.Should().NotBeNull();
    }

    #endregion

    #region Token 刷新测试

    /// <summary>
    /// 测试：有效 Refresh Token 应返回新的 Token 对
    /// Validates: Requirements 1.6
    /// </summary>
    [Fact]
    public async Task RefreshTokenAsync_WithValidToken_ShouldReturnNewTokens()
    {
        // Arrange
        var refreshToken = "valid-refresh-token";
        var user = CreateTestUser();
        user.RefreshToken = refreshToken;
        user.RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(1);

        _userRepository.GetByRefreshTokenAsync(refreshToken).Returns(user);
        _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        // Act
        var result = await _authService.RefreshTokenAsync(refreshToken);

        // Assert
        result.Should().NotBeNull();
        result.AccessToken.Should().NotBeNullOrEmpty();
        result.RefreshToken.Should().NotBeNullOrEmpty();
        result.RefreshToken.Should().NotBe(refreshToken); // Token 轮换
    }

    /// <summary>
    /// 测试：无效 Refresh Token 应抛出 TokenExpiredException
    /// </summary>
    [Fact]
    public async Task RefreshTokenAsync_WithInvalidToken_ShouldThrowTokenExpiredException()
    {
        // Arrange
        _userRepository.GetByRefreshTokenAsync("invalid-token").Returns((User?)null);

        // Act
        var act = async () => await _authService.RefreshTokenAsync("invalid-token");

        // Assert
        await act.Should().ThrowAsync<TokenExpiredException>();
    }

    /// <summary>
    /// 测试：过期 Refresh Token 应抛出 TokenExpiredException
    /// Validates: Requirements 1.6
    /// </summary>
    [Fact]
    public async Task RefreshTokenAsync_WithExpiredToken_ShouldThrowTokenExpiredException()
    {
        // Arrange
        var refreshToken = "expired-refresh-token";
        var user = CreateTestUser();
        user.RefreshToken = refreshToken;
        user.RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(-1); // 已过期

        _userRepository.GetByRefreshTokenAsync(refreshToken).Returns(user);

        // Act
        var act = async () => await _authService.RefreshTokenAsync(refreshToken);

        // Assert
        await act.Should().ThrowAsync<TokenExpiredException>();
    }

    /// <summary>
    /// 测试：锁定账号的 Refresh Token 应抛出 AccountLockedException
    /// </summary>
    [Fact]
    public async Task RefreshTokenAsync_WithLockedAccount_ShouldThrowAccountLockedException()
    {
        // Arrange
        var refreshToken = "valid-refresh-token";
        var user = CreateTestUser();
        user.RefreshToken = refreshToken;
        user.RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(1);
        user.LockoutEnd = DateTime.UtcNow.AddMinutes(10); // 账号锁定中

        _userRepository.GetByRefreshTokenAsync(refreshToken).Returns(user);

        // Act
        var act = async () => await _authService.RefreshTokenAsync(refreshToken);

        // Assert
        await act.Should().ThrowAsync<AccountLockedException>();
    }

    #endregion

    #region 登出测试

    /// <summary>
    /// 测试：登出应清除 Refresh Token
    /// </summary>
    [Fact]
    public async Task LogoutAsync_ShouldClearRefreshToken()
    {
        // Arrange
        var user = CreateTestUser();
        user.RefreshToken = "some-refresh-token";
        user.RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(1);

        _userRepository.GetByIdAsync(user.Id).Returns(user);
        _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        // Act
        await _authService.LogoutAsync(user.Id);

        // Assert
        await _userRepository.Received(1).UpdateAsync(Arg.Is<User>(u => 
            u.RefreshToken == null && 
            u.RefreshTokenExpiresAt == null));
    }

    /// <summary>
    /// 测试：登出不存在的用户应静默处理
    /// </summary>
    [Fact]
    public async Task LogoutAsync_WithNonExistentUser_ShouldNotThrow()
    {
        // Arrange
        _userRepository.GetByIdAsync("nonexistent").Returns((User?)null);

        // Act
        var act = async () => await _authService.LogoutAsync("nonexistent");

        // Assert
        await act.Should().NotThrowAsync();
    }

    #endregion

    #region Token 验证测试

    /// <summary>
    /// 测试：有效 Token 应返回 true
    /// </summary>
    [Fact]
    public async Task ValidateTokenAsync_WithValidToken_ShouldReturnTrue()
    {
        // Arrange - 先生成一个有效的 Token
        var password = "ValidPass123";
        var user = CreateTestUser(passwordHash: BCrypt.Net.BCrypt.HashPassword(password));
        
        _userRepository.GetByUsernameAsync(user.Username).Returns(user);
        _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        var loginResult = await _authService.LoginAsync(new LoginRequest(user.Username, password));
        var token = loginResult.Tokens.AccessToken;

        // Act
        var isValid = await _authService.ValidateTokenAsync(token);

        // Assert
        isValid.Should().BeTrue();
    }

    /// <summary>
    /// 测试：无效 Token 应返回 false
    /// </summary>
    [Fact]
    public async Task ValidateTokenAsync_WithInvalidToken_ShouldReturnFalse()
    {
        // Act
        var isValid = await _authService.ValidateTokenAsync("invalid-token");

        // Assert
        isValid.Should().BeFalse();
    }

    /// <summary>
    /// 测试：篡改的 Token 应返回 false
    /// </summary>
    [Fact]
    public async Task ValidateTokenAsync_WithTamperedToken_ShouldReturnFalse()
    {
        // Arrange - 先生成一个有效的 Token
        var password = "ValidPass123";
        var user = CreateTestUser(passwordHash: BCrypt.Net.BCrypt.HashPassword(password));
        
        _userRepository.GetByUsernameAsync(user.Username).Returns(user);
        _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        var loginResult = await _authService.LoginAsync(new LoginRequest(user.Username, password));
        var token = loginResult.Tokens.AccessToken;
        
        // 篡改 Token
        var tamperedToken = token.Substring(0, token.Length - 5) + "XXXXX";

        // Act
        var isValid = await _authService.ValidateTokenAsync(tamperedToken);

        // Assert
        isValid.Should().BeFalse();
    }

    #endregion

    #region 辅助方法

    /// <summary>
    /// 创建测试用户
    /// </summary>
    private static User CreateTestUser(
        string? id = null,
        string? username = null,
        string? email = null,
        string? passwordHash = null)
    {
        return new User
        {
            Id = id ?? Guid.NewGuid().ToString(),
            Username = username ?? "testuser",
            Email = email ?? "test@example.com",
            PasswordHash = passwordHash ?? BCrypt.Net.BCrypt.HashPassword("DefaultPass123"),
            Role = UserRole.User,
            IsActive = true,
            FailedLoginAttempts = 0,
            LockoutEnd = null,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    #endregion
}
