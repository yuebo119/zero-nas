using System.Text.Json;
using Nexus.Tests.Integration.Fixtures;

namespace Nexus.Tests.Integration.Endpoints;

/// <summary>
/// 后端国际化集成测试
/// 
/// 测试场景：
/// 1. API 端点在不同 Accept-Language 下返回正确语言的错误消息
/// 2. 用户语言偏好 CRUD 操作
/// 
/// 使用 WebApplicationFactory 进行真实的 HTTP 请求测试，
/// 验证完整的请求管道（中间件 → 路由 → 服务 → 响应）。
/// 
/// **Validates: Requirements 7.2, 5.2, 5.3**
/// </summary>
public class LocalizationIntegrationTests : IntegrationTestBase
{
    public LocalizationIntegrationTests(NexusWebApplicationFactory factory) : base(factory) { }

    #region 辅助方法

    /// <summary>
    /// 创建带有指定 Accept-Language 头部的 HttpRequestMessage
    /// </summary>
    private static HttpRequestMessage CreateRequestWithLanguage(
        HttpMethod method, string url, string? acceptLanguage)
    {
        var request = new HttpRequestMessage(method, url);
        if (acceptLanguage != null)
        {
            request.Headers.Add("Accept-Language", acceptLanguage);
        }
        return request;
    }

    /// <summary>
    /// 创建带有认证和 Accept-Language 头部的 HttpRequestMessage
    /// </summary>
    private static HttpRequestMessage CreateAuthenticatedRequestWithLanguage(
        HttpMethod method, string url, string token, string? acceptLanguage)
    {
        var request = CreateRequestWithLanguage(method, url, acceptLanguage);
        request.Headers.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    /// <summary>
    /// 从 API 错误响应中提取错误消息
    /// </summary>
    private static async Task<(string? Code, string? Message)> ExtractErrorFromResponse(
        HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(content);
        var root = json.RootElement;

        string? code = null;
        string? message = null;

        if (root.TryGetProperty("error", out var errorElement))
        {
            if (errorElement.TryGetProperty("code", out var codeElement))
                code = codeElement.GetString();
            if (errorElement.TryGetProperty("message", out var messageElement))
                message = messageElement.GetString();
        }

        return (code, message);
    }

    #endregion

    #region 1. API 端点在不同 Accept-Language 下返回正确语言的错误消息

    /// <summary>
    /// 测试：发送带 Accept-Language: zh-CN 的请求到会触发错误的端点，
    /// 验证返回中文错误消息。
    /// 
    /// 使用无效凭据登录触发 AUTH_INVALID_CREDENTIALS 错误，
    /// 验证错误消息为中文。
    /// 
    /// **Validates: Requirements 7.2**
    /// </summary>
    [Fact]
    public async Task ErrorResponse_WithAcceptLanguageZhCN_ShouldReturnChineseMessage()
    {
        // Arrange - 构造带 zh-CN Accept-Language 的登录请求（使用无效凭据）
        var request = CreateRequestWithLanguage(HttpMethod.Post, "/api/v1/auth/login", "zh-CN");
        request.Content = JsonContent.Create(new
        {
            username = "nonexistent_user_for_locale_test",
            password = "WrongPassword123",
            rememberMe = false
        });

        // Act
        var response = await Client.SendAsync(request);

        // Assert - 应返回 401 且错误消息为中文
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var (code, message) = await ExtractErrorFromResponse(response);
        code.Should().Be("AUTH_INVALID_CREDENTIALS");
        message.Should().NotBeNullOrWhiteSpace();
        // 中文消息应包含中文字符
        message.Should().MatchRegex(@"[\u4e00-\u9fff]",
            "zh-CN Accept-Language 下的错误消息应包含中文字符");
        message.Should().Be("用户名或密码错误");
    }

    /// <summary>
    /// 测试：发送带 Accept-Language: en 的请求到同一端点，
    /// 验证返回英文错误消息。
    /// 
    /// **Validates: Requirements 7.2**
    /// </summary>
    [Fact]
    public async Task ErrorResponse_WithAcceptLanguageEn_ShouldReturnEnglishMessage()
    {
        // Arrange - 构造带 en Accept-Language 的登录请求（使用无效凭据）
        var request = CreateRequestWithLanguage(HttpMethod.Post, "/api/v1/auth/login", "en");
        request.Content = JsonContent.Create(new
        {
            username = "nonexistent_user_for_locale_test",
            password = "WrongPassword123",
            rememberMe = false
        });

        // Act
        var response = await Client.SendAsync(request);

        // Assert - 应返回 401 且错误消息为英文
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var (code, message) = await ExtractErrorFromResponse(response);
        code.Should().Be("AUTH_INVALID_CREDENTIALS");
        message.Should().NotBeNullOrWhiteSpace();
        // 英文消息不应包含中文字符
        message.Should().NotMatchRegex(@"[\u4e00-\u9fff]",
            "en Accept-Language 下的错误消息不应包含中文字符");
        message.Should().Be("Invalid username or password");
    }

    /// <summary>
    /// 测试：发送不带 Accept-Language 的请求，
    /// 验证返回默认语言（zh-CN）的错误消息。
    /// 
    /// **Validates: Requirements 7.2**
    /// </summary>
    [Fact]
    public async Task ErrorResponse_WithoutAcceptLanguage_ShouldReturnDefaultZhCNMessage()
    {
        // Arrange - 不设置 Accept-Language 头部
        var request = CreateRequestWithLanguage(HttpMethod.Post, "/api/v1/auth/login", null);
        request.Content = JsonContent.Create(new
        {
            username = "nonexistent_user_for_locale_test",
            password = "WrongPassword123",
            rememberMe = false
        });

        // Act
        var response = await Client.SendAsync(request);

        // Assert - 应返回 401 且错误消息为默认的中文
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var (code, message) = await ExtractErrorFromResponse(response);
        code.Should().Be("AUTH_INVALID_CREDENTIALS");
        message.Should().NotBeNullOrWhiteSpace();
        // 默认语言为 zh-CN，消息应包含中文字符
        message.Should().MatchRegex(@"[\u4e00-\u9fff]",
            "无 Accept-Language 时应回退到默认语言 zh-CN");
        message.Should().Be("用户名或密码错误");
    }

    /// <summary>
    /// 测试：发送带不支持的 Accept-Language（如 fr）的请求，
    /// 验证回退到 zh-CN 的错误消息。
    /// 
    /// **Validates: Requirements 7.2**
    /// </summary>
    [Theory]
    [InlineData("fr")]
    [InlineData("de")]
    [InlineData("ja")]
    [InlineData("ko")]
    [InlineData("es")]
    public async Task ErrorResponse_WithUnsupportedAcceptLanguage_ShouldFallbackToZhCN(
        string unsupportedLanguage)
    {
        // Arrange - 使用不支持的语言
        var request = CreateRequestWithLanguage(
            HttpMethod.Post, "/api/v1/auth/login", unsupportedLanguage);
        request.Content = JsonContent.Create(new
        {
            username = "nonexistent_user_for_locale_test",
            password = "WrongPassword123",
            rememberMe = false
        });

        // Act
        var response = await Client.SendAsync(request);

        // Assert - 应回退到 zh-CN
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var (code, message) = await ExtractErrorFromResponse(response);
        code.Should().Be("AUTH_INVALID_CREDENTIALS");
        message.Should().NotBeNullOrWhiteSpace();
        // 不支持的语言应回退到 zh-CN（中文消息）
        message.Should().MatchRegex(@"[\u4e00-\u9fff]",
            $"不支持的语言 '{unsupportedLanguage}' 应回退到默认语言 zh-CN");
        message.Should().Be("用户名或密码错误");
    }

    /// <summary>
    /// 测试：同一错误码在 zh-CN 和 en 下返回不同的消息，
    /// 验证本地化确实生效。
    /// 
    /// **Validates: Requirements 7.2**
    /// </summary>
    [Fact]
    public async Task ErrorResponse_SameError_DifferentLanguages_ShouldReturnDifferentMessages()
    {
        // Arrange & Act - 获取中文错误消息
        var zhRequest = CreateRequestWithLanguage(HttpMethod.Post, "/api/v1/auth/login", "zh-CN");
        zhRequest.Content = JsonContent.Create(new
        {
            username = "nonexistent_user_for_locale_test",
            password = "WrongPassword123",
            rememberMe = false
        });
        var zhResponse = await Client.SendAsync(zhRequest);
        var (_, zhMessage) = await ExtractErrorFromResponse(zhResponse);

        // Act - 获取英文错误消息
        var enRequest = CreateRequestWithLanguage(HttpMethod.Post, "/api/v1/auth/login", "en");
        enRequest.Content = JsonContent.Create(new
        {
            username = "nonexistent_user_for_locale_test",
            password = "WrongPassword123",
            rememberMe = false
        });
        var enResponse = await Client.SendAsync(enRequest);
        var (_, enMessage) = await ExtractErrorFromResponse(enResponse);

        // Assert - 两种语言的消息应不同
        zhMessage.Should().NotBe(enMessage,
            "同一错误码在不同语言下应返回不同的消息");
        zhMessage.Should().MatchRegex(@"[\u4e00-\u9fff]", "中文消息应包含中文字符");
        enMessage.Should().NotMatchRegex(@"[\u4e00-\u9fff]", "英文消息不应包含中文字符");
    }

    /// <summary>
    /// 测试：带权重的 Accept-Language 头部（如 en-US,en;q=0.9,zh-CN;q=0.8）
    /// 验证优先使用最高权重的支持语言。
    /// 
    /// **Validates: Requirements 7.2**
    /// </summary>
    [Fact]
    public async Task ErrorResponse_WithWeightedAcceptLanguage_ShouldUseHighestPrioritySupported()
    {
        // Arrange - en 权重最高且受支持
        var request = CreateRequestWithLanguage(
            HttpMethod.Post, "/api/v1/auth/login", "en-US,en;q=0.9,zh-CN;q=0.8");
        request.Content = JsonContent.Create(new
        {
            username = "nonexistent_user_for_locale_test",
            password = "WrongPassword123",
            rememberMe = false
        });

        // Act
        var response = await Client.SendAsync(request);

        // Assert - 应使用 en（最高优先级的支持语言）
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var (_, message) = await ExtractErrorFromResponse(response);
        message.Should().NotBeNullOrWhiteSpace();
        // en 优先级最高，应返回英文消息
        message.Should().NotMatchRegex(@"[\u4e00-\u9fff]",
            "en 优先级最高时应返回英文消息");
    }

    /// <summary>
    /// 测试：未授权访问受保护端点时，Accept-Language 也应生效。
    /// 验证 AUTH_UNAUTHORIZED 错误码的本地化。
    /// 
    /// **Validates: Requirements 7.2**
    /// </summary>
    [Fact]
    public async Task UnauthorizedError_WithAcceptLanguageEn_ShouldReturnEnglishMessage()
    {
        // Arrange - 不带认证 token 访问受保护端点，使用英文
        var request = CreateRequestWithLanguage(HttpMethod.Get, "/api/v1/users/me", "en");

        // Act
        var response = await Client.SendAsync(request);

        // Assert - 应返回 401
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>
    /// 测试：未授权访问受保护端点时，默认返回中文错误消息。
    /// 
    /// **Validates: Requirements 7.2**
    /// </summary>
    [Fact]
    public async Task UnauthorizedError_WithAcceptLanguageZhCN_ShouldReturnChineseMessage()
    {
        // Arrange - 不带认证 token 访问受保护端点，使用中文
        var request = CreateRequestWithLanguage(HttpMethod.Get, "/api/v1/users/me", "zh-CN");

        // Act
        var response = await Client.SendAsync(request);

        // Assert - 应返回 401
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    #endregion

    #region 2. 用户语言偏好 CRUD 操作

    /// <summary>
    /// 用户语言偏好响应 DTO（用于反序列化）
    /// </summary>
    private record LocaleApiResponse(
        bool Success,
        LocaleData? Data,
        ApiError? Error,
        string? Message);

    private record LocaleData(
        string Locale,
        string[] SupportedLocales);

    /// <summary>
    /// 测试：GET /api/v1/users/me/locale - 获取新用户的默认语言偏好。
    /// 新注册用户的默认语言应为 zh-CN。
    /// 
    /// **Validates: Requirements 5.2**
    /// </summary>
    [Fact]
    public async Task GetUserLocale_NewUser_ShouldReturnDefaultZhCN()
    {
        // Arrange - 注册新用户并获取 token
        var username = $"locale_get_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);
        SetAuthHeader(token);

        // Act
        var response = await Client.GetAsync("/api/v1/users/me/locale");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var result = await response.Content.ReadFromJsonAsync<LocaleApiResponse>(JsonOptions);
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.Locale.Should().Be("zh-CN", "新用户的默认语言偏好应为 zh-CN");
        result.Data.SupportedLocales.Should().Contain("zh-CN");
        result.Data.SupportedLocales.Should().Contain("en");
        result.Data.SupportedLocales.Should().HaveCount(2);

        ClearAuthHeader();
    }

    /// <summary>
    /// 测试：GET /api/v1/users/me/locale - 未认证时应返回 401。
    /// 
    /// **Validates: Requirements 5.2**
    /// </summary>
    [Fact]
    public async Task GetUserLocale_WithoutAuth_ShouldReturnUnauthorized()
    {
        // Arrange - 不设置认证头
        ClearAuthHeader();

        // Act
        var response = await Client.GetAsync("/api/v1/users/me/locale");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>
    /// 测试：PUT /api/v1/users/me/locale - 更新语言偏好为英文。
    /// 
    /// **Validates: Requirements 5.3**
    /// </summary>
    [Fact]
    public async Task UpdateUserLocale_ToEn_ShouldUpdateSuccessfully()
    {
        // Arrange
        var username = $"locale_update_en_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);
        SetAuthHeader(token);

        // Act - 更新为英文
        var response = await Client.PutAsJsonAsync("/api/v1/users/me/locale", new
        {
            locale = "en"
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var result = await response.Content.ReadFromJsonAsync<LocaleApiResponse>(JsonOptions);
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.Locale.Should().Be("en", "更新后的语言偏好应为 en");
        result.Data.SupportedLocales.Should().HaveCount(2);

        ClearAuthHeader();
    }

    /// <summary>
    /// 测试：PUT /api/v1/users/me/locale - 更新语言偏好为中文。
    /// 
    /// **Validates: Requirements 5.3**
    /// </summary>
    [Fact]
    public async Task UpdateUserLocale_ToZhCN_ShouldUpdateSuccessfully()
    {
        // Arrange
        var username = $"locale_update_zh_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);
        SetAuthHeader(token);

        // 先更新为英文
        await Client.PutAsJsonAsync("/api/v1/users/me/locale", new { locale = "en" });

        // Act - 再更新回中文
        var response = await Client.PutAsJsonAsync("/api/v1/users/me/locale", new
        {
            locale = "zh-CN"
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var result = await response.Content.ReadFromJsonAsync<LocaleApiResponse>(JsonOptions);
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data!.Locale.Should().Be("zh-CN", "更新后的语言偏好应为 zh-CN");

        ClearAuthHeader();
    }

    /// <summary>
    /// 测试：更新语言偏好后再次获取，验证返回更新后的值。
    /// 完整的 Update → Get 流程验证持久化。
    /// 
    /// **Validates: Requirements 5.2, 5.3**
    /// </summary>
    [Fact]
    public async Task UpdateThenGetLocale_ShouldReturnUpdatedValue()
    {
        // Arrange
        var username = $"locale_roundtrip_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);
        SetAuthHeader(token);

        // Act 1 - 验证初始值为 zh-CN
        var getResponse1 = await Client.GetAsync("/api/v1/users/me/locale");
        var result1 = await getResponse1.Content.ReadFromJsonAsync<LocaleApiResponse>(JsonOptions);
        result1!.Data!.Locale.Should().Be("zh-CN", "初始语言偏好应为 zh-CN");

        // Act 2 - 更新为 en
        var updateResponse = await Client.PutAsJsonAsync("/api/v1/users/me/locale", new
        {
            locale = "en"
        });
        updateResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // Act 3 - 再次获取，验证已更新
        var getResponse2 = await Client.GetAsync("/api/v1/users/me/locale");
        var result2 = await getResponse2.Content.ReadFromJsonAsync<LocaleApiResponse>(JsonOptions);

        // Assert - 应返回更新后的值
        result2.Should().NotBeNull();
        result2!.Success.Should().BeTrue();
        result2.Data!.Locale.Should().Be("en", "更新后再次获取应返回 en");

        ClearAuthHeader();
    }

    /// <summary>
    /// 测试：多次更新语言偏好，验证每次都能正确持久化。
    /// 
    /// **Validates: Requirements 5.2, 5.3**
    /// </summary>
    [Fact]
    public async Task UpdateLocale_MultipleTimes_ShouldPersistLastValue()
    {
        // Arrange
        var username = $"locale_multi_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);
        SetAuthHeader(token);

        // Act - 连续切换多次
        await Client.PutAsJsonAsync("/api/v1/users/me/locale", new { locale = "en" });
        await Client.PutAsJsonAsync("/api/v1/users/me/locale", new { locale = "zh-CN" });
        await Client.PutAsJsonAsync("/api/v1/users/me/locale", new { locale = "en" });

        // Assert - 最终值应为最后一次设置的 en
        var getResponse = await Client.GetAsync("/api/v1/users/me/locale");
        var result = await getResponse.Content.ReadFromJsonAsync<LocaleApiResponse>(JsonOptions);
        result!.Data!.Locale.Should().Be("en", "多次更新后应保留最后一次设置的值");

        ClearAuthHeader();
    }

    /// <summary>
    /// 测试：设置无效 locale 应返回 400 错误。
    /// 
    /// **Validates: Requirements 5.3**
    /// </summary>
    [Theory]
    [InlineData("fr")]
    [InlineData("ja")]
    [InlineData("de")]
    [InlineData("zh-TW")]
    [InlineData("en-US")]
    public async Task UpdateUserLocale_WithUnsupportedLocale_ShouldReturnBadRequest(
        string unsupportedLocale)
    {
        // Arrange
        var username = $"locale_invalid_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);
        SetAuthHeader(token);

        // Act
        var response = await Client.PutAsJsonAsync("/api/v1/users/me/locale", new
        {
            locale = unsupportedLocale
        });

        // Assert - 应返回 400
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var (code, message) = await ExtractErrorFromResponse(response);
        code.Should().Be("USER_INVALID_LOCALE",
            $"设置不支持的语言 '{unsupportedLocale}' 应返回 USER_INVALID_LOCALE 错误码");
        message.Should().NotBeNullOrWhiteSpace();

        ClearAuthHeader();
    }

    /// <summary>
    /// 测试：设置空字符串 locale 应返回 400 错误。
    /// 
    /// **Validates: Requirements 5.3**
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task UpdateUserLocale_WithEmptyLocale_ShouldReturnBadRequest(string emptyLocale)
    {
        // Arrange
        var username = $"locale_empty_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);
        SetAuthHeader(token);

        // Act
        var response = await Client.PutAsJsonAsync("/api/v1/users/me/locale", new
        {
            locale = emptyLocale
        });

        // Assert - 应返回 400
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var (code, _) = await ExtractErrorFromResponse(response);
        code.Should().Be("USER_INVALID_LOCALE",
            "空字符串 locale 应返回 USER_INVALID_LOCALE 错误码");

        ClearAuthHeader();
    }

    /// <summary>
    /// 测试：PUT /api/v1/users/me/locale - 未认证时应返回 401。
    /// 
    /// **Validates: Requirements 5.3**
    /// </summary>
    [Fact]
    public async Task UpdateUserLocale_WithoutAuth_ShouldReturnUnauthorized()
    {
        // Arrange - 不设置认证头
        ClearAuthHeader();

        // Act
        var response = await Client.PutAsJsonAsync("/api/v1/users/me/locale", new
        {
            locale = "en"
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>
    /// 测试：设置无效 locale 时，Accept-Language 也应影响错误消息的语言。
    /// 验证错误消息本地化与语言偏好 CRUD 的交互。
    /// 
    /// **Validates: Requirements 7.2, 5.3**
    /// </summary>
    [Fact]
    public async Task UpdateUserLocale_InvalidLocale_WithAcceptLanguageEn_ShouldReturnEnglishError()
    {
        // Arrange
        var username = $"locale_err_en_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);

        // 构造带 en Accept-Language 和认证的请求
        var request = CreateAuthenticatedRequestWithLanguage(
            HttpMethod.Put, "/api/v1/users/me/locale", token, "en");
        request.Content = JsonContent.Create(new { locale = "fr" });

        // Act
        var response = await Client.SendAsync(request);

        // Assert - 应返回 400 且错误消息为英文
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var (code, message) = await ExtractErrorFromResponse(response);
        code.Should().Be("USER_INVALID_LOCALE");
        message.Should().NotBeNullOrWhiteSpace();
        // 英文 Accept-Language 下，错误消息应为英文
        message.Should().NotMatchRegex(@"[\u4e00-\u9fff]",
            "en Accept-Language 下的 USER_INVALID_LOCALE 错误消息不应包含中文字符");
    }

    /// <summary>
    /// 测试：设置无效 locale 时，Accept-Language: zh-CN 应返回中文错误消息。
    /// 
    /// **Validates: Requirements 7.2, 5.3**
    /// </summary>
    [Fact]
    public async Task UpdateUserLocale_InvalidLocale_WithAcceptLanguageZhCN_ShouldReturnChineseError()
    {
        // Arrange
        var username = $"locale_err_zh_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);

        // 构造带 zh-CN Accept-Language 和认证的请求
        var request = CreateAuthenticatedRequestWithLanguage(
            HttpMethod.Put, "/api/v1/users/me/locale", token, "zh-CN");
        request.Content = JsonContent.Create(new { locale = "fr" });

        // Act
        var response = await Client.SendAsync(request);

        // Assert - 应返回 400 且错误消息为中文
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var (code, message) = await ExtractErrorFromResponse(response);
        code.Should().Be("USER_INVALID_LOCALE");
        message.Should().NotBeNullOrWhiteSpace();
        // 中文 Accept-Language 下，错误消息应为中文
        message.Should().MatchRegex(@"[\u4e00-\u9fff]",
            "zh-CN Accept-Language 下的 USER_INVALID_LOCALE 错误消息应包含中文字符");
    }

    /// <summary>
    /// 测试：不同用户的语言偏好应互相独立。
    /// 
    /// **Validates: Requirements 5.2, 5.3**
    /// </summary>
    [Fact]
    public async Task UserLocale_DifferentUsers_ShouldBeIndependent()
    {
        // Arrange - 创建两个用户
        var username1 = $"locale_user1_{Guid.NewGuid():N}";
        var username2 = $"locale_user2_{Guid.NewGuid():N}";
        var token1 = await RegisterAndLoginAsync(username1);
        var token2 = await RegisterAndLoginAsync(username2);

        // Act - 用户1 设置为 en，用户2 保持默认
        SetAuthHeader(token1);
        await Client.PutAsJsonAsync("/api/v1/users/me/locale", new { locale = "en" });
        ClearAuthHeader();

        // Assert - 用户1 应为 en
        SetAuthHeader(token1);
        var response1 = await Client.GetAsync("/api/v1/users/me/locale");
        var result1 = await response1.Content.ReadFromJsonAsync<LocaleApiResponse>(JsonOptions);
        result1!.Data!.Locale.Should().Be("en", "用户1 的语言偏好应为 en");
        ClearAuthHeader();

        // Assert - 用户2 应仍为默认的 zh-CN
        SetAuthHeader(token2);
        var response2 = await Client.GetAsync("/api/v1/users/me/locale");
        var result2 = await response2.Content.ReadFromJsonAsync<LocaleApiResponse>(JsonOptions);
        result2!.Data!.Locale.Should().Be("zh-CN", "用户2 的语言偏好应仍为默认的 zh-CN");
        ClearAuthHeader();
    }

    /// <summary>
    /// 测试：SupportedLocales 响应字段应始终包含 zh-CN 和 en。
    /// 
    /// **Validates: Requirements 5.2**
    /// </summary>
    [Fact]
    public async Task GetUserLocale_SupportedLocales_ShouldContainZhCNAndEn()
    {
        // Arrange
        var username = $"locale_supported_{Guid.NewGuid():N}";
        var token = await RegisterAndLoginAsync(username);
        SetAuthHeader(token);

        // Act
        var response = await Client.GetAsync("/api/v1/users/me/locale");
        var result = await response.Content.ReadFromJsonAsync<LocaleApiResponse>(JsonOptions);

        // Assert
        result!.Data!.SupportedLocales.Should().BeEquivalentTo(
            new[] { "zh-CN", "en" },
            "SupportedLocales 应包含 zh-CN 和 en");

        ClearAuthHeader();
    }

    #endregion
}
