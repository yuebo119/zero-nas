using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;
using Nexus.Core.Services;
using System.Security.Claims;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// 用户语言偏好 API 单元测试
/// 验证语言偏好的读取、更新、验证逻辑
/// **Validates: Requirements 5.2, 5.3**
/// </summary>
public class UserLocaleTests
{
    private readonly IUserRepository _userRepository;
    private readonly IFileRepository _fileRepository;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<UserService> _logger;

    public UserLocaleTests()
    {
        _userRepository = Substitute.For<IUserRepository>();
        _fileRepository = Substitute.For<IFileRepository>();
        _httpContextAccessor = Substitute.For<IHttpContextAccessor>();
        _logger = Substitute.For<ILogger<UserService>>();
    }

    #region GetCurrentUserLocaleAsync 测试

    /// <summary>
    /// 获取当前用户语言偏好 - 返回默认值 zh-CN
    /// </summary>
    [Fact]
    public async Task GetCurrentUserLocale_NewUser_ReturnsDefaultZhCN()
    {
        // Arrange
        var userId = "user-001";
        SetupCurrentUser(userId, "User");

        var user = CreateTestUser(userId);
        _userRepository.GetByIdAsync(userId).Returns(user);

        var service = CreateUserService();

        // Act
        var result = await service.GetCurrentUserLocaleAsync();

        // Assert
        result.Locale.Should().Be("zh-CN");
        result.SupportedLocales.Should().Contain("zh-CN");
        result.SupportedLocales.Should().Contain("en");
        result.SupportedLocales.Should().HaveCount(2);
    }

    /// <summary>
    /// 获取当前用户语言偏好 - 返回已设置的英文偏好
    /// </summary>
    [Fact]
    public async Task GetCurrentUserLocale_UserWithEnLocale_ReturnsEn()
    {
        // Arrange
        var userId = "user-002";
        SetupCurrentUser(userId, "User");

        var user = CreateTestUser(userId, preferredLocale: "en");
        _userRepository.GetByIdAsync(userId).Returns(user);

        var service = CreateUserService();

        // Act
        var result = await service.GetCurrentUserLocaleAsync();

        // Assert
        result.Locale.Should().Be("en");
    }

    /// <summary>
    /// 获取当前用户语言偏好 - 未登录时抛出异常
    /// </summary>
    [Fact]
    public async Task GetCurrentUserLocale_NotLoggedIn_ThrowsUnauthorized()
    {
        // Arrange - 不设置 HttpContext
        var httpContext = new DefaultHttpContext();
        _httpContextAccessor.HttpContext.Returns(httpContext);

        var service = CreateUserService();

        // Act & Assert
        await service.Invoking(s => s.GetCurrentUserLocaleAsync())
            .Should().ThrowAsync<UnauthorizedException>();
    }

    /// <summary>
    /// 获取当前用户语言偏好 - 用户不存在时抛出异常
    /// </summary>
    [Fact]
    public async Task GetCurrentUserLocale_UserNotFound_ThrowsUserNotFound()
    {
        // Arrange
        var userId = "user-nonexistent";
        SetupCurrentUser(userId, "User");

        _userRepository.GetByIdAsync(userId).Returns((User?)null);

        var service = CreateUserService();

        // Act & Assert
        await service.Invoking(s => s.GetCurrentUserLocaleAsync())
            .Should().ThrowAsync<UserNotFoundException>();
    }

    #endregion

    #region UpdateCurrentUserLocaleAsync 测试

    /// <summary>
    /// 更新语言偏好为英文 - 成功
    /// </summary>
    [Fact]
    public async Task UpdateCurrentUserLocale_ValidEn_UpdatesSuccessfully()
    {
        // Arrange
        var userId = "user-003";
        SetupCurrentUser(userId, "User");

        var user = CreateTestUser(userId);
        _userRepository.GetByIdAsync(userId).Returns(user);
        _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        var service = CreateUserService();
        var request = new UpdateUserLocaleRequest("en");

        // Act
        var result = await service.UpdateCurrentUserLocaleAsync(request);

        // Assert
        result.Locale.Should().Be("en");
        result.SupportedLocales.Should().HaveCount(2);
        await _userRepository.Received(1).UpdateAsync(Arg.Is<User>(u =>
            u.PreferredLocale == "en" && u.Id == userId));
    }

    /// <summary>
    /// 更新语言偏好为中文 - 成功
    /// </summary>
    [Fact]
    public async Task UpdateCurrentUserLocale_ValidZhCN_UpdatesSuccessfully()
    {
        // Arrange
        var userId = "user-004";
        SetupCurrentUser(userId, "User");

        var user = CreateTestUser(userId, preferredLocale: "en");
        _userRepository.GetByIdAsync(userId).Returns(user);
        _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        var service = CreateUserService();
        var request = new UpdateUserLocaleRequest("zh-CN");

        // Act
        var result = await service.UpdateCurrentUserLocaleAsync(request);

        // Assert
        result.Locale.Should().Be("zh-CN");
    }

    /// <summary>
    /// 更新语言偏好 - 不支持的语言抛出异常
    /// </summary>
    [Theory]
    [InlineData("fr")]
    [InlineData("ja")]
    [InlineData("de")]
    [InlineData("zh-TW")]
    [InlineData("en-US")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task UpdateCurrentUserLocale_UnsupportedLocale_ThrowsInvalidLocale(string locale)
    {
        // Arrange
        var userId = "user-005";
        SetupCurrentUser(userId, "User");

        var user = CreateTestUser(userId);
        _userRepository.GetByIdAsync(userId).Returns(user);

        var service = CreateUserService();
        var request = new UpdateUserLocaleRequest(locale);

        // Act & Assert
        await service.Invoking(s => s.UpdateCurrentUserLocaleAsync(request))
            .Should().ThrowAsync<InvalidLocaleException>();
    }

    /// <summary>
    /// 更新语言偏好 - 未登录时抛出异常
    /// </summary>
    [Fact]
    public async Task UpdateCurrentUserLocale_NotLoggedIn_ThrowsUnauthorized()
    {
        // Arrange
        var httpContext = new DefaultHttpContext();
        _httpContextAccessor.HttpContext.Returns(httpContext);

        var service = CreateUserService();
        var request = new UpdateUserLocaleRequest("en");

        // Act & Assert
        await service.Invoking(s => s.UpdateCurrentUserLocaleAsync(request))
            .Should().ThrowAsync<UnauthorizedException>();
    }

    /// <summary>
    /// 更新语言偏好 - 用户不存在时抛出异常
    /// </summary>
    [Fact]
    public async Task UpdateCurrentUserLocale_UserNotFound_ThrowsUserNotFound()
    {
        // Arrange
        var userId = "user-nonexistent";
        SetupCurrentUser(userId, "User");

        _userRepository.GetByIdAsync(userId).Returns((User?)null);

        var service = CreateUserService();
        var request = new UpdateUserLocaleRequest("en");

        // Act & Assert
        await service.Invoking(s => s.UpdateCurrentUserLocaleAsync(request))
            .Should().ThrowAsync<UserNotFoundException>();
    }

    /// <summary>
    /// 更新语言偏好 - 验证 UpdatedAt 时间戳被更新
    /// </summary>
    [Fact]
    public async Task UpdateCurrentUserLocale_UpdatesTimestamp()
    {
        // Arrange
        var userId = "user-006";
        SetupCurrentUser(userId, "User");

        var originalTime = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var user = CreateTestUser(userId);
        user.UpdatedAt = originalTime;

        _userRepository.GetByIdAsync(userId).Returns(user);
        _userRepository.UpdateAsync(Arg.Any<User>()).Returns(Task.CompletedTask);

        var service = CreateUserService();
        var request = new UpdateUserLocaleRequest("en");

        // Act
        var beforeUpdate = DateTime.UtcNow;
        await service.UpdateCurrentUserLocaleAsync(request);

        // Assert
        await _userRepository.Received(1).UpdateAsync(Arg.Is<User>(u =>
            u.UpdatedAt >= beforeUpdate));
    }

    #endregion

    #region UserDetailDto PreferredLocale 测试

    /// <summary>
    /// UserDetailDto.FromEntity 应包含 PreferredLocale 字段
    /// </summary>
    [Theory]
    [InlineData("zh-CN")]
    [InlineData("en")]
    public void UserDetailDto_FromEntity_IncludesPreferredLocale(string locale)
    {
        // Arrange
        var user = CreateTestUser("user-dto-test", preferredLocale: locale);

        // Act
        var dto = UserDetailDto.FromEntity(user);

        // Assert
        dto.PreferredLocale.Should().Be(locale);
    }

    /// <summary>
    /// 新用户的 PreferredLocale 默认值应为 zh-CN
    /// </summary>
    [Fact]
    public void User_DefaultPreferredLocale_IsZhCN()
    {
        // Arrange & Act
        var user = new User();

        // Assert
        user.PreferredLocale.Should().Be("zh-CN");
    }

    #endregion

    #region 辅助方法

    private UserService CreateUserService()
    {
        var auditService = Substitute.For<IAuditService>();
        var dataCleaner = Substitute.For<IUserDataCleaner>();
        dataCleaner.DeleteAllUserDataAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(0));
        return new UserService(
            _userRepository,
            _fileRepository,
            _httpContextAccessor,
            auditService,
            dataCleaner,
            _logger);
    }

    private void SetupCurrentUser(string userId, string role)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Role, role)
        };
        var identity = new ClaimsIdentity(claims, "Test");
        var principal = new ClaimsPrincipal(identity);

        var httpContext = new DefaultHttpContext { User = principal };
        _httpContextAccessor.HttpContext.Returns(httpContext);
    }

    private static User CreateTestUser(string userId, string preferredLocale = "zh-CN")
    {
        return new User
        {
            Id = userId,
            Username = $"testuser_{userId}",
            Email = $"{userId}@test.com",
            PasswordHash = "hashed",
            Role = UserRole.User,
            StorageQuota = 10L * 1024 * 1024 * 1024,
            StorageUsed = 0,
            IsActive = true,
            PreferredLocale = preferredLocale,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    #endregion
}
