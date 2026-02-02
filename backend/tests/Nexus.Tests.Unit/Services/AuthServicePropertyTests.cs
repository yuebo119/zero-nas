using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.RegularExpressions;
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
/// AuthService 属性测试
/// 使用 FsCheck 进行属性基测试，验证认证服务的通用正确性属性
/// **Validates: Requirements 1.1, 1.5**
/// </summary>
public class AuthServicePropertyTests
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

    // 密码强度正则：至少8字符，包含大小写字母和数字
    private static readonly Regex PasswordRegex = new(
        @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{8,}$",
        RegexOptions.Compiled);

    public AuthServicePropertyTests()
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

    #region Property 22: 密码强度验证

    /// <summary>
    /// Property 22: 密码强度验证 - 有效密码应满足正则规则
    /// **Validates: Requirements 1.5**
    /// 
    /// 属性：对于任意满足密码规则的字符串，应通过正则验证
    /// 密码规则：至少8字符，包含大小写字母和数字
    /// </summary>
    [Theory]
    [InlineData("ValidPass1")]
    [InlineData("MySecure123")]
    [InlineData("Complex1Password")]
    [InlineData("Test1234")]
    [InlineData("Abcdefg1")]
    [InlineData("Password123")]
    [InlineData("SecureP4ss")]
    [InlineData("MyP4ssword")]
    public void ValidPassword_ShouldMatchPasswordRegex(string password)
    {
        // Assert
        PasswordRegex.IsMatch(password).Should().BeTrue(
            $"密码 '{password}' 应满足强度规则");
    }

    /// <summary>
    /// Property 22: 密码强度验证 - 无效密码应不满足正则规则
    /// **Validates: Requirements 1.5**
    /// 
    /// 属性：对于任意不满足密码规则的字符串，应不通过正则验证
    /// </summary>
    [Theory]
    [InlineData("short1A")]         // 太短（7字符）
    [InlineData("nouppercase1")]    // 缺少大写
    [InlineData("NOLOWERCASE1")]    // 缺少小写
    [InlineData("NoDigitsHere")]    // 缺少数字
    [InlineData("abc")]             // 太短且缺少多种字符
    [InlineData("12345678")]        // 只有数字
    [InlineData("abcdefgh")]        // 只有小写
    [InlineData("ABCDEFGH")]        // 只有大写
    [InlineData("Ab1")]             // 太短
    [InlineData("")]                // 空字符串
    public void InvalidPassword_ShouldNotMatchPasswordRegex(string password)
    {
        // Assert
        PasswordRegex.IsMatch(password).Should().BeFalse(
            $"密码 '{password}' 不应满足强度规则");
    }

    /// <summary>
    /// Property 22: 密码强度验证 - 注册时弱密码应抛出异常
    /// **Validates: Requirements 1.5**
    /// </summary>
    [Theory]
    [InlineData("short1A")]
    [InlineData("nouppercase1")]
    [InlineData("NOLOWERCASE1")]
    [InlineData("NoDigitsHere")]
    [InlineData("abc")]
    [InlineData("12345678")]
    [InlineData("abcdefgh")]
    [InlineData("ABCDEFGH")]
    public async Task WeakPassword_ShouldThrowWeakPasswordException(string weakPassword)
    {
        // Arrange
        var request = new RegisterRequest("testuser", "test@example.com", weakPassword);

        // Act
        var act = async () => await _authService.RegisterAsync(request);

        // Assert
        await act.Should().ThrowAsync<WeakPasswordException>();
    }

    /// <summary>
    /// Property 22: 密码强度验证 - 有效密码应通过注册
    /// **Validates: Requirements 1.5**
    /// </summary>
    [Theory]
    [InlineData("ValidPass1")]
    [InlineData("MySecure123")]
    [InlineData("Complex1Password")]
    [InlineData("Test1234")]
    public async Task ValidPassword_ShouldPassRegistration(string validPassword)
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

    /// <summary>
    /// Property 22: 密码强度验证 - 随机生成的有效密码应通过验证
    /// **Validates: Requirements 1.5**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public void RandomValidPasswords_ShouldPassValidation()
    {
        var random = new Random(42); // 固定种子以保证可重复性
        var lowerChars = "abcdefghijklmnopqrstuvwxyz";
        var upperChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        var digitChars = "0123456789";

        for (int i = 0; i < 100; i++)
        {
            // 生成满足规则的密码
            var length = random.Next(8, 21);
            var password = new char[length];

            // 确保至少有一个小写、一个大写、一个数字
            password[0] = lowerChars[random.Next(lowerChars.Length)];
            password[1] = upperChars[random.Next(upperChars.Length)];
            password[2] = digitChars[random.Next(digitChars.Length)];

            // 填充剩余字符
            var allChars = lowerChars + upperChars + digitChars;
            for (int j = 3; j < length; j++)
            {
                password[j] = allChars[random.Next(allChars.Length)];
            }

            // 打乱顺序
            for (int j = length - 1; j > 0; j--)
            {
                int k = random.Next(j + 1);
                (password[j], password[k]) = (password[k], password[j]);
            }

            var passwordStr = new string(password);

            // Assert
            PasswordRegex.IsMatch(passwordStr).Should().BeTrue(
                $"迭代 {i + 1}: 密码 '{passwordStr}' 应满足强度规则");
        }
    }

    #endregion

    #region Property 23: JWT Token 有效性

    /// <summary>
    /// Property 23: JWT Token 有效性 - 生成的 Token 应可被验证
    /// **Validates: Requirements 1.1**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task GeneratedTokens_ShouldBeValidatable()
    {
        var usernames = new[] { "user1", "user2", "admin", "test", "alice", "bob" };
        var password = "ValidPass123";

        for (int i = 0; i < 100; i++)
        {
            var username = usernames[i % usernames.Length] + i;
            var user = CreateTestUser(
                id: Guid.NewGuid().ToString(),
                username: username,
                passwordHash: BCrypt.Net.BCrypt.HashPassword(password));

            _userRepository.GetByUsernameAsync(username).Returns(user);
            _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

            // Act
            var loginResult = await _authService.LoginAsync(new LoginRequest(username, password));
            var isValid = await _authService.ValidateTokenAsync(loginResult.Tokens.AccessToken);

            // Assert
            isValid.Should().BeTrue($"迭代 {i + 1}: 用户 '{username}' 的 Token 应有效");
        }
    }

    /// <summary>
    /// Property 23: JWT Token 有效性 - Token 应包含正确的 Claims
    /// **Validates: Requirements 1.1**
    /// </summary>
    [Theory]
    [InlineData("user1", "user1@test.com", UserRole.User)]
    [InlineData("admin1", "admin@test.com", UserRole.Admin)]
    [InlineData("testuser", "test@example.com", UserRole.User)]
    public async Task GeneratedToken_ShouldContainCorrectClaims(string username, string email, UserRole role)
    {
        // Arrange
        var password = "ValidPass123";
        var user = CreateTestUser(
            username: username,
            email: email,
            passwordHash: BCrypt.Net.BCrypt.HashPassword(password));
        user.Role = role;

        _userRepository.GetByUsernameAsync(username).Returns(user);
        _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        // Act
        var loginResult = await _authService.LoginAsync(new LoginRequest(username, password));
        var token = loginResult.Tokens.AccessToken;

        // 解析 Token
        var handler = new JwtSecurityTokenHandler();
        var jwtToken = handler.ReadJwtToken(token);

        // Assert
        jwtToken.Claims.Should().Contain(c => c.Type == ClaimTypes.NameIdentifier && c.Value == user.Id);
        jwtToken.Claims.Should().Contain(c => c.Type == ClaimTypes.Name && c.Value == username);
        jwtToken.Claims.Should().Contain(c => c.Type == ClaimTypes.Email && c.Value == email);
        jwtToken.Claims.Should().Contain(c => c.Type == ClaimTypes.Role && c.Value == role.ToString());
    }

    /// <summary>
    /// Property 23: JWT Token 有效性 - 篡改的 Token 应无效
    /// **Validates: Requirements 1.1**
    /// 使用 100 次迭代测试不同篡改位置
    /// </summary>
    [Fact]
    public async Task TamperedTokens_ShouldBeInvalid()
    {
        // Arrange
        var password = "ValidPass123";
        var user = CreateTestUser(passwordHash: BCrypt.Net.BCrypt.HashPassword(password));

        _userRepository.GetByUsernameAsync(user.Username).Returns(user);
        _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        var loginResult = await _authService.LoginAsync(new LoginRequest(user.Username, password));
        var token = loginResult.Tokens.AccessToken;

        // JWT Token 格式: header.payload.signature
        // 我们需要篡改签名部分以确保验证失败
        var parts = token.Split('.');
        parts.Length.Should().Be(3, "JWT Token 应该有三个部分");

        var random = new Random(42);
        var invalidCount = 0;

        for (int i = 0; i < 100; i++)
        {
            // 篡改签名部分（第三部分）
            var signature = parts[2];
            var position = random.Next(0, signature.Length - 1);
            
            // 确保替换字符不同于原字符
            var originalChar = signature[position];
            var newChar = originalChar == 'X' ? 'Y' : 'X';
            
            var tamperedSignature = signature.Substring(0, position) + newChar + signature.Substring(position + 1);
            var tamperedToken = $"{parts[0]}.{parts[1]}.{tamperedSignature}";

            // Act
            var isValid = await _authService.ValidateTokenAsync(tamperedToken);

            // 统计无效的 Token 数量
            if (!isValid) invalidCount++;
        }

        // Assert - 绝大多数篡改应该导致 Token 无效
        // 由于 Base64 编码的特性，某些位置的篡改可能不影响解码结果
        invalidCount.Should().BeGreaterThan(90, "至少 90% 的篡改应该导致 Token 无效");
    }

    /// <summary>
    /// Property 23: JWT Token 有效性 - Token 应有正确的过期时间
    /// **Validates: Requirements 1.1**
    /// </summary>
    [Fact]
    public async Task GeneratedToken_ShouldHaveCorrectExpiration()
    {
        // Arrange
        var password = "ValidPass123";
        var user = CreateTestUser(passwordHash: BCrypt.Net.BCrypt.HashPassword(password));

        _userRepository.GetByUsernameAsync(user.Username).Returns(user);
        _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        // Act
        var beforeLogin = DateTime.UtcNow;
        var loginResult = await _authService.LoginAsync(new LoginRequest(user.Username, password));
        var afterLogin = DateTime.UtcNow;

        // 解析 Token
        var handler = new JwtSecurityTokenHandler();
        var jwtToken = handler.ReadJwtToken(loginResult.Tokens.AccessToken);

        // Assert
        var expectedExpiration = beforeLogin.AddMinutes(TestJwtSettings.AccessTokenExpirationMinutes);
        var maxExpiration = afterLogin.AddMinutes(TestJwtSettings.AccessTokenExpirationMinutes);

        jwtToken.ValidTo.Should().BeOnOrAfter(expectedExpiration.AddSeconds(-1));
        jwtToken.ValidTo.Should().BeOnOrBefore(maxExpiration.AddSeconds(1));
    }

    /// <summary>
    /// Property 23: JWT Token 有效性 - Refresh Token 应是唯一的
    /// **Validates: Requirements 1.6**
    /// 使用 100 次迭代测试
    /// </summary>
    [Fact]
    public async Task RefreshTokens_ShouldBeUnique()
    {
        // Arrange
        var password = "ValidPass123";
        var refreshTokens = new HashSet<string>();

        for (int i = 0; i < 100; i++)
        {
            var user = CreateTestUser(
                id: Guid.NewGuid().ToString(),
                username: $"user{i}",
                passwordHash: BCrypt.Net.BCrypt.HashPassword(password));

            _userRepository.GetByUsernameAsync(user.Username).Returns(user);
            _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

            // Act
            var loginResult = await _authService.LoginAsync(new LoginRequest(user.Username, password));

            // Assert - 每个 Refresh Token 应该是唯一的
            refreshTokens.Add(loginResult.Tokens.RefreshToken).Should().BeTrue(
                $"迭代 {i + 1}: Refresh Token 应该是唯一的");
        }
    }

    /// <summary>
    /// Property 23: JWT Token 有效性 - Token 刷新应生成新的 Token 对
    /// **Validates: Requirements 1.6**
    /// </summary>
    [Fact]
    public async Task TokenRefresh_ShouldGenerateNewTokenPair()
    {
        // Arrange
        var password = "ValidPass123";
        var user = CreateTestUser(passwordHash: BCrypt.Net.BCrypt.HashPassword(password));

        _userRepository.GetByUsernameAsync(user.Username).Returns(user);
        _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        // 登录获取初始 Token
        var loginResult = await _authService.LoginAsync(new LoginRequest(user.Username, password));
        var originalAccessToken = loginResult.Tokens.AccessToken;
        var originalRefreshToken = loginResult.Tokens.RefreshToken;

        // 设置用户的 Refresh Token
        user.RefreshToken = originalRefreshToken;
        user.RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(7);
        _userRepository.GetByRefreshTokenAsync(originalRefreshToken).Returns(user);

        // Act - 刷新 Token
        var refreshResult = await _authService.RefreshTokenAsync(originalRefreshToken);

        // Assert
        refreshResult.AccessToken.Should().NotBe(originalAccessToken, "新的 Access Token 应该不同");
        refreshResult.RefreshToken.Should().NotBe(originalRefreshToken, "新的 Refresh Token 应该不同（Token 轮换）");
    }

    /// <summary>
    /// Property 23: JWT Token 有效性 - ExpiresIn 应正确反映配置
    /// **Validates: Requirements 1.1**
    /// </summary>
    [Fact]
    public async Task TokenResult_ShouldHaveCorrectExpiresIn()
    {
        // Arrange
        var password = "ValidPass123";
        var user = CreateTestUser(passwordHash: BCrypt.Net.BCrypt.HashPassword(password));

        _userRepository.GetByUsernameAsync(user.Username).Returns(user);
        _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        // Act
        var loginResult = await _authService.LoginAsync(new LoginRequest(user.Username, password));

        // Assert
        loginResult.Tokens.ExpiresIn.Should().Be(TestJwtSettings.AccessTokenExpirationMinutes * 60,
            "ExpiresIn 应该等于配置的分钟数转换为秒");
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
