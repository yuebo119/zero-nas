using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Nexus.Core.Configuration;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 认证服务实现
/// 提供用户登录、注册、Token 管理等功能
/// </summary>
public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly JwtSettings _jwtSettings;
    private readonly AuthSettings _authSettings;
    private readonly ILogger<AuthService> _logger;
    private readonly IHttpContextAccessor _httpContextAccessor;

    // 密码强度正则：至少8字符，包含大小写字母和数字
    private static readonly Regex PasswordRegex = new(
        @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{8,}$",
        RegexOptions.Compiled);

    public AuthService(
        IUserRepository userRepository,
        IOptions<JwtSettings> jwtSettings,
        IOptions<AuthSettings> authSettings,
        ILogger<AuthService> logger,
        IHttpContextAccessor httpContextAccessor)
    {
        _userRepository = userRepository;
        _jwtSettings = jwtSettings.Value;
        _authSettings = authSettings.Value;
        _logger = logger;
        _httpContextAccessor = httpContextAccessor;
    }

    /// <summary>
    /// 用户登录
    /// </summary>
    public async Task<AuthResult> LoginAsync(LoginRequest request)
    {
        _logger.LogInformation("用户尝试登录: {Username}", request.Username);

        // 查找用户
        var user = await _userRepository.GetByUsernameAsync(request.Username);
        if (user == null)
        {
            _logger.LogWarning("登录失败: 用户不存在 - {Username}", request.Username);
            throw new InvalidCredentialsException();
        }

        // 检查账号是否被锁定
        if (user.IsLockedOut)
        {
            _logger.LogWarning("登录失败: 账号已锁定 - {Username}, 剩余 {Minutes} 分钟", 
                request.Username, user.LockoutRemainingMinutes);
            throw new AccountLockedException($"账号已锁定，请在 {user.LockoutRemainingMinutes} 分钟后重试");
        }

        // 检查账号是否激活
        if (!user.IsActive)
        {
            _logger.LogWarning("登录失败: 账号已禁用 - {Username}", request.Username);
            throw new AccountLockedException("账号已被禁用，请联系管理员");
        }

        // 验证密码
        if (!VerifyPassword(request.Password, user.PasswordHash))
        {
            await HandleFailedLoginAsync(user);
            _logger.LogWarning("登录失败: 密码错误 - {Username}, 失败次数: {Count}", 
                request.Username, user.FailedLoginAttempts);
            throw new InvalidCredentialsException();
        }

        // 登录成功，重置失败计数
        await HandleSuccessfulLoginAsync(user, request.RememberMe);

        // 生成 Token
        var tokens = GenerateTokens(user, request.RememberMe);

        // 保存 Refresh Token
        user.RefreshToken = tokens.RefreshToken;
        user.RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(
            request.RememberMe ? _jwtSettings.RefreshTokenExpirationDays * 2 : _jwtSettings.RefreshTokenExpirationDays);
        await _userRepository.UpdateAsync(user);

        _logger.LogInformation("用户登录成功: {Username}", request.Username);

        return new AuthResult(UserDto.FromEntity(user), tokens);
    }

    /// <summary>
    /// 用户注册
    /// </summary>
    public async Task<AuthResult> RegisterAsync(RegisterRequest request)
    {
        _logger.LogInformation("用户尝试注册: {Username}, {Email}", request.Username, request.Email);

        // 验证密码强度
        ValidatePasswordStrength(request.Password);

        // 检查用户名是否已存在
        if (await _userRepository.ExistsByUsernameAsync(request.Username))
        {
            _logger.LogWarning("注册失败: 用户名已存在 - {Username}", request.Username);
            throw new UsernameExistsException();
        }

        // 检查邮箱是否已存在
        if (await _userRepository.ExistsByEmailAsync(request.Email))
        {
            _logger.LogWarning("注册失败: 邮箱已存在 - {Email}", request.Email);
            throw new EmailExistsException();
        }

        // 创建用户
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = request.Username,
            Email = request.Email.ToLowerInvariant(),
            PasswordHash = HashPassword(request.Password),
            Role = UserRole.User,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        // 生成 Token
        var tokens = GenerateTokens(user, false);
        user.RefreshToken = tokens.RefreshToken;
        user.RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpirationDays);

        await _userRepository.CreateAsync(user);

        _logger.LogInformation("用户注册成功: {Username}", request.Username);

        return new AuthResult(UserDto.FromEntity(user), tokens);
    }

    /// <summary>
    /// 刷新 Token
    /// </summary>
    public async Task<TokenResult> RefreshTokenAsync(string refreshToken)
    {
        _logger.LogDebug("尝试刷新 Token");

        // 查找拥有此 Refresh Token 的用户
        var user = await _userRepository.GetByRefreshTokenAsync(refreshToken);
        if (user == null)
        {
            _logger.LogWarning("刷新 Token 失败: Token 无效");
            throw new TokenExpiredException("Refresh Token 无效");
        }

        // 检查 Refresh Token 是否过期
        if (user.RefreshTokenExpiresAt < DateTime.UtcNow)
        {
            _logger.LogWarning("刷新 Token 失败: Token 已过期 - {Username}", user.Username);
            throw new TokenExpiredException("Refresh Token 已过期，请重新登录");
        }

        // 检查账号状态
        if (!user.IsActive || user.IsLockedOut)
        {
            _logger.LogWarning("刷新 Token 失败: 账号状态异常 - {Username}", user.Username);
            throw new AccountLockedException("账号状态异常，请重新登录");
        }

        // 生成新的 Token
        var tokens = GenerateTokens(user, false);

        // 更新 Refresh Token（Token 轮换策略）
        user.RefreshToken = tokens.RefreshToken;
        user.RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpirationDays);
        user.UpdatedAt = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user);

        _logger.LogInformation("Token 刷新成功: {Username}", user.Username);

        return tokens;
    }

    /// <summary>
    /// 用户登出
    /// </summary>
    public async Task LogoutAsync(string userId)
    {
        _logger.LogInformation("用户登出: {UserId}", userId);

        var user = await _userRepository.GetByIdAsync(userId);
        if (user != null)
        {
            // 清除 Refresh Token
            user.RefreshToken = null;
            user.RefreshTokenExpiresAt = null;
            user.UpdatedAt = DateTime.UtcNow;
            await _userRepository.UpdateAsync(user);
        }
    }

    /// <summary>
    /// 验证 Token 有效性
    /// </summary>
    public async Task<bool> ValidateTokenAsync(string token)
    {
        try
        {
            var tokenHandler = new JwtSecurityTokenHandler();
            var key = Encoding.UTF8.GetBytes(_jwtSettings.Secret);

            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(key),
                ValidateIssuer = true,
                ValidIssuer = _jwtSettings.Issuer,
                ValidateAudience = true,
                ValidAudience = _jwtSettings.Audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            };

            var principal = await Task.Run(() => 
                tokenHandler.ValidateToken(token, validationParameters, out _));

            return principal != null;
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Token 验证失败: {Message}", ex.Message);
            return false;
        }
    }

    /// <summary>
    /// 获取当前用户
    /// </summary>
    public async Task<User?> GetCurrentUserAsync()
    {
        var userId = _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        return await _userRepository.GetByIdAsync(userId);
    }


    #region 私有方法

    /// <summary>
    /// 验证密码强度
    /// 要求：至少8字符，包含大小写字母和数字
    /// </summary>
    private void ValidatePasswordStrength(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || !PasswordRegex.IsMatch(password))
        {
            throw new WeakPasswordException();
        }
    }

    /// <summary>
    /// 使用 BCrypt 哈希密码
    /// </summary>
    private static string HashPassword(string password)
    {
        return BCrypt.Net.BCrypt.HashPassword(password, BCrypt.Net.BCrypt.GenerateSalt(12));
    }

    /// <summary>
    /// 验证密码
    /// </summary>
    private static bool VerifyPassword(string password, string passwordHash)
    {
        return BCrypt.Net.BCrypt.Verify(password, passwordHash);
    }

    /// <summary>
    /// 生成 JWT Token 对
    /// </summary>
    private TokenResult GenerateTokens(User user, bool rememberMe)
    {
        var accessToken = GenerateAccessToken(user);
        var refreshToken = GenerateRefreshToken();
        var expiresIn = _jwtSettings.AccessTokenExpirationMinutes * 60; // 转换为秒

        return new TokenResult(accessToken, refreshToken, expiresIn);
    }

    /// <summary>
    /// 生成 Access Token (JWT)
    /// </summary>
    private string GenerateAccessToken(User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString()),
            new("jti", Guid.NewGuid().ToString()) // JWT ID，用于防止重放攻击
        };

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwtSettings.AccessTokenExpirationMinutes),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>
    /// 生成 Refresh Token（安全随机字符串）
    /// </summary>
    private static string GenerateRefreshToken()
    {
        var randomBytes = new byte[64];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomBytes);
        return Convert.ToBase64String(randomBytes);
    }

    /// <summary>
    /// 处理登录失败
    /// </summary>
    private async Task HandleFailedLoginAsync(User user)
    {
        user.FailedLoginAttempts++;
        user.UpdatedAt = DateTime.UtcNow;

        // 检查是否需要锁定账号
        if (user.FailedLoginAttempts >= _authSettings.MaxFailedAttempts)
        {
            user.LockoutEnd = DateTime.UtcNow.AddMinutes(_authSettings.LockoutDurationMinutes);
            _logger.LogWarning("账号已锁定: {Username}, 锁定至 {LockoutEnd}", 
                user.Username, user.LockoutEnd);
        }

        await _userRepository.UpdateAsync(user);
    }

    /// <summary>
    /// 处理登录成功
    /// </summary>
    private async Task HandleSuccessfulLoginAsync(User user, bool rememberMe)
    {
        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;
        user.LastLoginAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;

        await _userRepository.UpdateAsync(user);
    }

    #endregion
}
