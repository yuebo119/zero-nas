using System.Text.Json;

namespace Nexus.Tests.Integration.Fixtures;

/// <summary>
/// 集成测试基类
/// 提供通用的测试辅助方法
/// </summary>
public abstract class IntegrationTestBase : IClassFixture<NexusWebApplicationFactory>
{
    protected readonly HttpClient Client;
    protected readonly NexusWebApplicationFactory Factory;
    
    protected static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    protected IntegrationTestBase(NexusWebApplicationFactory factory)
    {
        Factory = factory;
        Client = factory.CreateClient();
    }

    /// <summary>
    /// 注册测试用户并返回访问令牌
    /// </summary>
    protected async Task<string> RegisterAndLoginAsync(
        string username = "testuser",
        string? email = null,
        string password = "Test@123456")
    {
        email ??= $"{username}@example.com";
        
        // 注册
        var registerResponse = await Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            username,
            email,
            password
        });

        if (registerResponse.IsSuccessStatusCode)
        {
            var registerResult = await registerResponse.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
            return registerResult?.Data?.Tokens?.AccessToken ?? string.Empty;
        }

        // 如果注册失败（用户已存在），尝试登录
        var loginResponse = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            username,
            password,
            rememberMe = false
        });

        var loginResult = await loginResponse.Content.ReadFromJsonAsync<ApiResponse<AuthResult>>(JsonOptions);
        return loginResult?.Data?.Tokens?.AccessToken ?? string.Empty;
    }

    /// <summary>
    /// 设置认证头
    /// </summary>
    protected void SetAuthHeader(string token)
    {
        Client.DefaultRequestHeaders.Authorization = 
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
    }

    /// <summary>
    /// 清除认证头
    /// </summary>
    protected void ClearAuthHeader()
    {
        Client.DefaultRequestHeaders.Authorization = null;
    }

    // API 响应包装类
    protected record ApiResponse<T>(bool Success, T? Data, ApiError? Error);
    protected record ApiError(string Code, string Message);
    protected record AuthResult(UserDto User, TokenInfo Tokens);
    protected record UserDto(string Id, string Username, string Email, string Role);
    protected record TokenInfo(string AccessToken, string RefreshToken, int ExpiresIn);
}
