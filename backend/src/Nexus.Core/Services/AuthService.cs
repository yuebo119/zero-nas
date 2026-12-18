using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Nexus.Core.Configuration;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 认证服务实现
/// 提供用户登录、注册、Token 管理等功能
/// </summary>
public class AuthService(
    IUserRepository userRepository,
    IOptions<JwtSettings> jwtSettings,
    ISettingsService settingsService,
    ILogger<AuthService> logger,
    IHttpContextAccessor httpContextAccessor,
    IRefreshTokenRepository? refreshTokenRepository = null,
    IPermissionService? permissionService = null,
    IQuotaService? quotaService = null,
    IMetricsService? metricsService = null,
    ISecurityService? securityService = null) : IAuthService
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IRefreshTokenRepository? _refreshTokenRepository = refreshTokenRepository;
    private readonly IPermissionService? _permissionService = permissionService;
    private readonly IQuotaService? _quotaService = quotaService;
    private readonly ISettingsService _settingsService = settingsService;
    private readonly ISecurityService? _securityService = securityService;
    private readonly JwtSettings _jwtSettings = jwtSettings.Value;
    private readonly ILogger<AuthService> _logger = logger;
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;
    private readonly IMetricsService? _metricsService = metricsService;

    // 活跃会话计数器（线程安全）
    private static int _activeSessionCount;

    // 刷新令牌家族级串行锁（64 个分片，控制内存占用）
    private static readonly SemaphoreSlim[] RefreshFamilyLocks =
        Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    private static SemaphoreSlim GetRefreshFamilyLock(string? familyId)
    {
        var hash = (uint)StringComparer.Ordinal.GetHashCode(familyId ?? string.Empty);
        return RefreshFamilyLocks[hash % (uint)RefreshFamilyLocks.Length];
    }

    // 不存在用户时也做一次等价 BCrypt 校验：否则"用户不存在"立即返回、
    // "密码错误"要等 BCrypt，响应时间差可用来枚举有效用户名。
    private static readonly string DummyPasswordHash =
        PasswordHelper.Hash("nexus-dummy-password");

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
            // 与真实用户路径耗时对齐，降低用户名枚举的时序信号
            PasswordHelper.Verify(request.Password, DummyPasswordHash);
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

        if (_securityService != null && await _securityService.IsCaptchaRequiredAsync(user.FailedLoginAttempts))
        {
            if (string.IsNullOrWhiteSpace(request.CaptchaId) || string.IsNullOrWhiteSpace(request.CaptchaAnswer))
            {
                throw new CaptchaRequiredException();
            }

            if (!await _securityService.ValidateCaptchaAsync(request.CaptchaId, user.Username, request.CaptchaAnswer))
            {
                await HandleFailedLoginAsync(user);
                throw new CaptchaInvalidException();
            }
        }

        // 验证密码
        if (!PasswordHelper.Verify(request.Password, user.PasswordHash))
        {
            await HandleFailedLoginAsync(user);
            _logger.LogWarning("登录失败: 密码错误 - {Username}, 失败次数: {Count}", 
                request.Username, user.FailedLoginAttempts);
            throw new InvalidCredentialsException();
        }

        // 两步验证：启用后密码只算第一因素，未通过校验一律不签发令牌。
        // 缺字段时返回 AUTH_2FA_REQUIRED（不消耗失败次数，用户只是还没填）；
        // 填了但不对才计一次失败，防止暴力猜 6 位码。
        if (_securityService != null && await _securityService.IsTwoFactorEnabledAsync(user.Id))
        {
            if (string.IsNullOrWhiteSpace(request.TwoFactorCode))
            {
                _logger.LogInformation("登录需要两步验证: {Username}", request.Username);
                throw new TwoFactorRequiredException();
            }

            var verified = await _securityService.VerifyTwoFactorCodeAsync(user.Id, request.TwoFactorCode);
            if (!verified)
            {
                await HandleFailedLoginAsync(user);
                _logger.LogWarning("登录失败: 两步验证码无效 - {Username}, 失败次数: {Count}",
                    request.Username, user.FailedLoginAttempts);
                throw new TwoFactorInvalidException();
            }
        }

        // 登录成功，重置失败计数
        await HandleSuccessfulLoginAsync(user);

        _logger.LogInformation("用户登录成功: {Username}", request.Username);

        // 更新活跃会话指标
        var sessionCount = Interlocked.Increment(ref _activeSessionCount);
        _metricsService?.SetActiveUserSessions(sessionCount);

        // 先获取权限信息，再生成 Token（将权限位编码进 JWT）
        UserPermissionInfoDto? permissions = null;
        long? permissionBits = null;
        if (_permissionService != null && _quotaService != null)
        {
            try
            {
                var featurePermissions = await _permissionService.GetUserFeaturePermissionsAsync(user.Id);
                var quota = await _quotaService.GetUserQuotaAsync(user.Id);
                var permissionList = GetPermissionList(featurePermissions);
                permissionBits = (long)featurePermissions;

                permissions = new UserPermissionInfoDto(
                    UserId: user.Id,
                    Role: user.Role,
                    FeaturePermissions: permissionBits.Value,
                    FeaturePermissionList: permissionList,
                    Quota: quota
                );
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "获取用户权限信息失败: {UserId}", user.Id);
            }
        }

        // 记住我：refresh token 有效期用专用配置（默认 14 天，等价于原 7*2）
        var refreshTokenExpiry = DateTime.UtcNow.AddDays(
            request.RememberMe
                ? _jwtSettings.RememberMeRefreshTokenExpirationDays
                : _jwtSettings.RefreshTokenExpirationDays);

        var httpContext = _httpContextAccessor.HttpContext;
        var tokenFamilyId = Guid.NewGuid().ToString();

        // 先登记会话，把 sessionId 编进 access token 的 sid claim，
        // 登出与「踢下线」才能精确定位这一个会话，而不是影响该用户全部设备。
        string? sessionId = null;
        if (_securityService != null)
        {
            try
            {
                var session = await _securityService.RegisterSessionAsync(
                    user.Id,
                    user.Username,
                    httpContext?.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    httpContext?.Request.Headers.UserAgent.ToString() ?? "unknown",
                    refreshTokenExpiry,
                    tokenFamilyId);
                sessionId = session.Id;
            }
            catch (Exception ex)
            {
                // 会话登记失败不应阻断登录本身
                _logger.LogWarning(ex, "登记活跃会话失败: {UserId}", user.Id);
            }
        }

        // 生成 Token（包含权限位标志与会话 ID）
        var tokens = await GenerateTokens(user, permissionBits, sessionId);

        // 保存 Refresh Token 到独立表
        if (_refreshTokenRepository != null)
        {
            await _refreshTokenRepository.CreateAsync(new Entities.RefreshToken
            {
                UserId = user.Id,
                TokenHash = HashToken(tokens.RefreshToken),
                FamilyId = tokenFamilyId,
                ExpiresAt = refreshTokenExpiry,
                DeviceInfo = httpContext?.Request.Headers.UserAgent.ToString(),
                IpAddress = httpContext?.Connection.RemoteIpAddress?.ToString()
            });
        }

        // 创建包含权限信息的 UserDto
        var userDto = permissions != null
            ? UserDto.FromEntityWithPermissions(user, permissions.FeaturePermissionList)
            : UserDto.FromEntity(user);

        return new AuthResult(userDto, tokens, permissions);
    }

    /// <summary>
    /// 用户注册
    /// </summary>
    public async Task<AuthResult> RegisterAsync(RegisterRequest request)
    {
        _logger.LogInformation("用户尝试注册: {Username}, {Email}", request.Username, request.Email);

        // 管理员可在系统设置中关闭自助注册。此前该开关无任何调用点，等于关闭无效。
        if (!await _settingsService.IsRegistrationAllowedAsync())
        {
            throw new RegistrationDisabledException();
        }

        // 验证密码强度
        PasswordHelper.ValidateStrength(request.Password);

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

        // 自助注册只能创建普通用户。客户端传入的任何角色字段都不再被读取，
        // 管理员建号必须走 /api/v1/users（服务层 EnsureAdminAsync 双层校验）。
        var role = UserRole.User;

        // 获取角色默认配额
        var defaultQuota = RoleQuotaDefaults.GetByRole(role);

        // 创建用户
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = request.Username,
            Email = request.Email.ToLowerInvariant(),
            PasswordHash = PasswordHelper.Hash(request.Password),
            Role = role,
            StorageQuota = defaultQuota.StorageLimit,
            StorageUsed = 0,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _userRepository.CreateAsync(user);

        // 注册即登录：与 LoginAsync 一致地登记会话，否则新用户的会话列表为空
        var refreshTokenExpiry = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpirationDays);
        var registerHttpContext = _httpContextAccessor.HttpContext;
        var registerFamilyId = Guid.NewGuid().ToString();
        string? registerSessionId = null;
        if (_securityService != null)
        {
            try
            {
                var session = await _securityService.RegisterSessionAsync(
                    user.Id,
                    user.Username,
                    registerHttpContext?.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    registerHttpContext?.Request.Headers.UserAgent.ToString() ?? "unknown",
                    refreshTokenExpiry,
                    registerFamilyId);
                registerSessionId = session.Id;
            }
            catch (Exception ex)
            {
                // 会话登记失败不应阻断登录本身
                _logger.LogWarning(ex, "登记活跃会话失败: {UserId}", user.Id);
            }
        }

        // 生成 Token
        var tokens = await GenerateTokens(user, sessionId: registerSessionId);

        // 保存 Refresh Token 到独立表
        if (_refreshTokenRepository != null)
        {
            await _refreshTokenRepository.CreateAsync(new Entities.RefreshToken
            {
                UserId = user.Id,
                TokenHash = HashToken(tokens.RefreshToken),
                FamilyId = registerFamilyId,
                ExpiresAt = refreshTokenExpiry,
                DeviceInfo = registerHttpContext?.Request.Headers.UserAgent.ToString(),
                IpAddress = registerHttpContext?.Connection.RemoteIpAddress?.ToString()
            });
        }

        _logger.LogInformation("用户注册成功: {Username}, Role: {Role}", request.Username, role);

        // 获取完整权限信息
        UserPermissionInfoDto? permissions = null;
        if (_permissionService != null && _quotaService != null)
        {
            try
            {
                var featurePermissions = await _permissionService.GetUserFeaturePermissionsAsync(user.Id);
                var quota = await _quotaService.GetUserQuotaAsync(user.Id);
                var permissionList = GetPermissionList(featurePermissions);

                permissions = new UserPermissionInfoDto(
                    UserId: user.Id,
                    Role: user.Role,
                    FeaturePermissions: (long)featurePermissions,
                    FeaturePermissionList: permissionList,
                    Quota: quota
                );
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "获取用户权限信息失败: {UserId}", user.Id);
            }
        }

        var userDto = permissions != null
            ? UserDto.FromEntityWithPermissions(user, permissions.FeaturePermissionList)
            : UserDto.FromEntity(user);

        return new AuthResult(userDto, tokens, permissions);
    }

    /// <summary>
    /// 刷新 Token
    /// 优先使用独立表（含重放检测），回退到 User 表
    /// </summary>
    public async Task<TokenResult> RefreshTokenAsync(string refreshToken)
    {
        _logger.LogDebug("尝试刷新 Token");

        if (_refreshTokenRepository == null)
        {
            throw new InvalidOperationException("RefreshTokenRepository 未配置，无法刷新 Token");
        }

        return await RefreshTokenViaTableAsync(refreshToken);
    }

    /// <summary>
    /// 通过独立表刷新 Token（含重放检测）
    /// </summary>
    private async Task<TokenResult> RefreshTokenViaTableAsync(string refreshToken)
    {
        var tokenHash = HashToken(refreshToken);
        var initialToken = await _refreshTokenRepository!.GetByTokenHashAsync(tokenHash);

        if (initialToken == null)
        {
            _logger.LogWarning("刷新 Token 失败: Token 不存在（独立表）");
            throw new TokenExpiredException("Refresh Token 无效");
        }

        // 进程内按家族分片加锁：并发刷新同一家族时串行执行，确保失败方的家族撤销
        // 一定发生在成功方创建新 Token 之后（条件 UPDATE 仍负责跨进程互斥）。
        var gate = GetRefreshFamilyLock(initialToken.FamilyId);
        await gate.WaitAsync();
        try
        {
            return await RefreshTokenUnderFamilyLockAsync(tokenHash);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<TokenResult> RefreshTokenUnderFamilyLockAsync(string tokenHash)
    {
        // 进锁后重读：等待期间并发的同家族刷新可能已经完成轮换
        var storedToken = await _refreshTokenRepository!.GetByTokenHashAsync(tokenHash);

        if (storedToken == null)
        {
            _logger.LogWarning("刷新 Token 失败: Token 不存在（独立表）");
            throw new TokenExpiredException("Refresh Token 无效");
        }

        // 重放检测：如果 Token 已被撤销，说明可能被盗用，撤销整个家族
        if (storedToken.RevokedAt != null)
        {
            _logger.LogWarning("检测到 Token 重放攻击! FamilyId={FamilyId}, UserId={UserId}",
                storedToken.FamilyId, storedToken.UserId);
            await _refreshTokenRepository.RevokeTokenFamilyAsync(storedToken.FamilyId);
            throw new TokenExpiredException("检测到异常登录，已撤销所有会话，请重新登录");
        }

        // 检查是否过期
        if (!storedToken.IsActive)
        {
            _logger.LogWarning("刷新 Token 失败: Token 已过期");
            throw new TokenExpiredException("Refresh Token 已过期，请重新登录");
        }

        // 获取用户
        var user = storedToken.User ?? await _userRepository.GetByIdAsync(storedToken.UserId);
        if (user == null || !user.IsActive || user.IsLockedOut)
        {
            _logger.LogWarning("刷新 Token 失败: 用户不存在或账号异常");
            throw new AccountLockedException("账号状态异常，请重新登录");
        }

        // 刷新时重新获取权限
        long? permissionBits = null;
        if (_permissionService != null)
        {
            try
            {
                var featurePermissions = await _permissionService.GetUserFeaturePermissionsAsync(user.Id);
                permissionBits = (long)featurePermissions;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "刷新 Token 时获取权限失败: {UserId}", user.Id);
            }
        }

        // 生成新 Token（把原会话 sid 续到新 access token，
        // 否则刷新后的令牌不含 sid，登出/踢下线无法使其失效）
        string? refreshSessionId = null;
        if (_securityService != null)
        {
            refreshSessionId = await _securityService.GetSessionIdByFamilyAsync(storedToken.FamilyId);
            if (string.IsNullOrEmpty(refreshSessionId))
            {
                throw new TokenExpiredException("会话已终止，请重新登录");
            }
        }
        var tokens = await GenerateTokens(user, permissionBits, refreshSessionId);
        var newExpiry = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpirationDays);

        // 撤销旧 Token，创建新 Token（同一家族）
        var newTokenEntity = new Entities.RefreshToken
        {
            UserId = user.Id,
            TokenHash = HashToken(tokens.RefreshToken),
            FamilyId = storedToken.FamilyId, // 同一家族
            ExpiresAt = newExpiry,
            DeviceInfo = _httpContextAccessor.HttpContext?.Request.Headers.UserAgent.ToString(),
            IpAddress = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString()
        };

        // 条件撤销旧 Token：并发刷新时只有一个请求成功，另一个按重放处理
        var revoked = await _refreshTokenRepository.TryRevokeAsync(
            storedToken.Id, DateTime.UtcNow, newTokenEntity.Id);
        if (!revoked)
        {
            _logger.LogWarning(
                "检测到并发刷新/重放，撤销整个令牌家族: FamilyId={FamilyId}, UserId={UserId}",
                storedToken.FamilyId, storedToken.UserId);
            await _refreshTokenRepository.RevokeTokenFamilyAsync(storedToken.FamilyId);
            throw new TokenExpiredException("检测到异常登录，已撤销所有会话，请重新登录");
        }

        await _refreshTokenRepository.CreateAsync(newTokenEntity);

        _logger.LogInformation("Token 刷新成功（独立表）: {Username}", user.Username);
        return tokens;
    }

    /// <summary>
    /// 用户登出
    /// </summary>
    public async Task LogoutAsync(string userId)
    {
        _logger.LogInformation("用户登出: {UserId}", userId);

        // 撤销独立表中该用户的所有 Token
        if (_refreshTokenRepository != null)
        {
            await _refreshTokenRepository.RevokeAllUserTokensAsync(userId);
        }

        // 会话记录必须与 Token 撤销口径一致：上面撤的是该用户全部 Token，
        // 只删当前会话会让其它设备在列表里显示为「活跃」但实际已无法刷新，
        // 属于两份事实源漂移。
        if (_securityService != null)
        {
            await _securityService.TerminateAllSessionsAsync(userId);
        }

        // RefreshToken 已从 User 表移除，仅通过 RefreshTokens 独立表管理

        // 更新活跃会话指标（递减，最小为 0）
        var sessionCount = Interlocked.Decrement(ref _activeSessionCount);
        _metricsService?.SetActiveUserSessions(Math.Max(0, sessionCount));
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

    /// <summary>
    /// 校验用户名密码（Basic 认证端点用）
    /// 不计失败次数，避免文件管理器频繁重试误锁账号
    /// </summary>
    public async Task<User?> ValidateCredentialsAsync(string username, string password, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            return null;
        }

        var user = await _userRepository.GetByUsernameAsync(username);
        if (user == null || !user.IsActive || user.IsLockedOut)
        {
            return null;
        }

        return PasswordHelper.Verify(password, user.PasswordHash) ? user : null;
    }

    /// <summary>
    /// 记录 Basic 认证失败（WebDAV）。只对已存在用户累计，避免为无效用户名写库。
    /// </summary>
    public async Task RecordFailedBasicAuthAsync(string username, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return;
        }

        var user = await _userRepository.GetByUsernameAsync(username);
        if (user == null)
        {
            return;
        }

        await HandleFailedLoginAsync(user);
    }

    /// <summary>
    /// 为已通过其他方式验证的用户签发令牌（Passkey 登录用）
    /// </summary>
    public async Task<TokenResult> IssueTokensForUserAsync(User user, CancellationToken ct = default)
    {
        // 统一账号状态闸门：任何签发路径都不得为禁用/锁定账号出令牌。
        if (!user.IsActive || user.IsLockedOut)
        {
            throw new AccountLockedException("账号已被禁用或锁定，无法登录");
        }

        long? permissionBits = null;
        if (_permissionService != null)
        {
            try
            {
                var featurePermissions = await _permissionService.GetUserFeaturePermissionsAsync(user.Id);
                permissionBits = (long)featurePermissions;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "签发令牌时获取权限失败: {UserId}", user.Id);
            }
        }

        // 与口令登录同一套会话与 refresh 持久化：
        // 此前 passkey 只 GenerateTokens，不登记会话、不落 refresh 表，
        // 导致“踢下线”不生效且 refresh 端查不到哈希而 401。
        var refreshTokenExpiry = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpirationDays);
        var httpContext = _httpContextAccessor.HttpContext;
        var tokenFamilyId = Guid.NewGuid().ToString();

        string? sessionId = null;
        if (_securityService != null)
        {
            try
            {
                var session = await _securityService.RegisterSessionAsync(
                    user.Id,
                    user.Username,
                    httpContext?.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    httpContext?.Request.Headers.UserAgent.ToString() ?? "unknown",
                    refreshTokenExpiry,
                    tokenFamilyId,
                    ct);
                sessionId = session.Id;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "登记活跃会话失败: {UserId}", user.Id);
            }
        }

        var tokens = await GenerateTokens(user, permissionBits, sessionId);

        if (_refreshTokenRepository != null)
        {
            await _refreshTokenRepository.CreateAsync(new Entities.RefreshToken
            {
                UserId = user.Id,
                TokenHash = HashToken(tokens.RefreshToken),
                FamilyId = tokenFamilyId,
                ExpiresAt = refreshTokenExpiry,
                DeviceInfo = httpContext?.Request.Headers.UserAgent.ToString(),
                IpAddress = httpContext?.Connection.RemoteIpAddress?.ToString()
            });
        }

        return tokens;
    }


    #region 私有方法

    /// <summary>
    /// 使用 SHA256 哈希 Refresh Token（用于安全存储）
    /// </summary>
    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }

    /// <summary>
    /// 生成 JWT Token 对
    /// 访问令牌时长优先取系统设置 security.session_timeout（安全设置面板可配），
    /// 未配置时回退到 appsettings 的 Jwt:AccessTokenExpirationMinutes
    /// </summary>
    private async Task<TokenResult> GenerateTokens(User user, long? featurePermissions = null, string? sessionId = null)
    {
        var accessToken = await GenerateAccessToken(user, featurePermissions, sessionId);
        var refreshToken = GenerateRefreshToken();
        var expiresIn = await ResolveAccessTokenExpirationMinutesAsync() * 60; // 转换为秒

        return new TokenResult(accessToken, refreshToken, expiresIn);
    }

    /// <summary>
    /// 解析访问令牌有效期（分钟）：系统设置优先，未设置时用配置文件值
    /// </summary>
    private async Task<int> ResolveAccessTokenExpirationMinutesAsync()
    {
        var configured = await _settingsService.GetSettingAsync<int?>(SystemSettingKeys.SessionTimeout, null);
        return configured is > 0 ? configured.Value : _jwtSettings.AccessTokenExpirationMinutes;
    }

    /// <summary>
    /// 生成 Access Token (JWT)
    /// </summary>
    private async Task<string> GenerateAccessToken(User user, long? featurePermissions = null, string? sessionId = null)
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

        // 会话 ID：登出时据此只清理当前会话
        if (!string.IsNullOrEmpty(sessionId))
        {
            claims.Add(new Claim("sid", sessionId));
        }

        // 将权限位标志写入 Claims，消除 PermissionMiddleware 每请求查库
        if (featurePermissions.HasValue)
        {
            claims.Add(new Claim("permissions", featurePermissions.Value.ToString()));
        }

        var expiresAt = DateTime.UtcNow.AddMinutes(await ResolveAccessTokenExpirationMinutesAsync());
        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: expiresAt,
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
    /// 锁定策略以系统设置为单一事实源（安全中心「登录保护」面板配置），重启不丢失
    /// </summary>
    private async Task HandleFailedLoginAsync(User user)
    {
        user.FailedLoginAttempts++;
        user.UpdatedAt = DateTime.UtcNow;

        // 登录保护关闭时不锁定账号（仅累计失败次数）
        var protectionEnabled = await _settingsService.GetSettingAsync(
            SystemSettingKeys.LoginProtectionEnabled, true);
        if (protectionEnabled)
        {
            var maxFailedAttempts = await _settingsService.GetSettingAsync(
                SystemSettingKeys.MaxLoginAttempts, 5);
            if (user.FailedLoginAttempts >= maxFailedAttempts)
            {
                var lockoutMinutes = await _settingsService.GetSettingAsync(
                    SystemSettingKeys.LockoutDuration, 15);
                user.LockoutEnd = DateTime.UtcNow.AddMinutes(lockoutMinutes);
                _logger.LogWarning("账号已锁定: {Username}, 锁定至 {LockoutEnd}",
                    user.Username, user.LockoutEnd);
            }
        }

        await _userRepository.UpdateAsync(user);
    }

    /// <summary>
    /// 处理登录成功
    /// </summary>
    private async Task HandleSuccessfulLoginAsync(User user)
    {
        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;
        user.LastLoginAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;

        await _userRepository.UpdateAsync(user);
    }

    /// <summary>
    /// 将权限位标志转换为字符串列表
    /// </summary>
    private static List<string> GetPermissionList(FeaturePermission permissions)
    {
        var list = new List<string>();
        
        foreach (FeaturePermission value in Enum.GetValues<FeaturePermission>())
        {
            if (value != FeaturePermission.None && 
                value != FeaturePermission.AdminAll &&
                value != FeaturePermission.PowerUser &&
                value != FeaturePermission.StandardUser &&
                value != FeaturePermission.GuestUser &&
                permissions.HasFlag(value))
            {
                list.Add(value.ToString());
            }
        }
        
        return list;
    }

    #endregion
}
