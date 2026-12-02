using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Helpers;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 用户管理服务实现
/// 提供用户 CRUD、角色权限检查、存储配额管理等功能
/// </summary>
public class UserService(
    IUserRepository userRepository,
    IFileRepository fileRepository,
    IHttpContextAccessor httpContextAccessor,
    IAuditService auditService,
    IUserDataCleaner userDataCleaner,
    ILogger<UserService> logger,
    ISecurityService? securityService = null,
    IPermissionService? permissionService = null) : IUserService
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IFileRepository _fileRepository = fileRepository;
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;
    private readonly IAuditService _auditService = auditService;
    private readonly IUserDataCleaner _userDataCleaner = userDataCleaner;
    private readonly ILogger<UserService> _logger = logger;
    private readonly ISecurityService? _securityService = securityService;
    private readonly IPermissionService? _permissionService = permissionService;

    // 密码强度正则：至少8字符，包含大小写字母和数字
    private static readonly Regex PasswordRegex = new(
        @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{8,}$",
        RegexOptions.Compiled);

    // 默认存储配额：10GB
    private const long DefaultStorageQuota = 10L * 1024 * 1024 * 1024;

    #region 用户 CRUD 操作

    /// <summary>
    /// 获取用户列表（分页）
    /// </summary>
    public async Task<UserListResponse> GetUsersAsync(GetUsersRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("获取用户列表: Page={Page}, PageSize={PageSize}, Search={Search}",
            request.Page, request.PageSize, request.Search);

        // 验证当前用户是否为管理员
        await EnsureAdminAsync();

        // 解析角色过滤（在 DB 层执行，确保 total 准确）
        UserRole? roleFilter = null;
        if (!string.IsNullOrEmpty(request.Role) && 
            Enum.TryParse<UserRole>(request.Role, ignoreCase: true, out var parsedRole))
        {
            roleFilter = parsedRole;
        }

        var (users, total) = await _userRepository.GetAllAsync(
            request.Page,
            request.PageSize,
            request.Search,
            roleFilter,
            request.IsActive,
            cancellationToken);

        var items = users.Select(UserListItemDto.FromEntity).ToList();
        var totalPages = (int)Math.Ceiling((double)total / request.PageSize);

        return new UserListResponse(items, total, request.Page, request.PageSize, totalPages);
    }

    /// <summary>
    /// 根据 ID 获取用户详情
    /// </summary>
    public async Task<UserDetailDto> GetUserByIdAsync(string userId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("获取用户详情: UserId={UserId}", userId);

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new UserNotFoundException();

        // 检查权限：管理员可以查看任何用户，普通用户只能查看自己
        var currentUserId = GetCurrentUserId();
        var isAdmin = await IsCurrentUserAdminAsync();

        if (!isAdmin && currentUserId != userId)
        {
            throw new PermissionDeniedException("无权查看其他用户信息");
        }

        return UserDetailDto.FromEntity(user);
    }

    /// <summary>
    /// 获取当前登录用户信息
    /// </summary>
    public async Task<UserDetailDto> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
        {
            throw new UnauthorizedException("用户未登录");
        }

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new UserNotFoundException();
        return UserDetailDto.FromEntity(user);
    }

    /// <summary>
    /// 创建新用户（管理员操作）
    /// </summary>
    public async Task<UserDetailDto> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("创建用户: Username={Username}, Email={Email}, Role={Role}",
            request.Username, request.Email, request.Role);

        // 验证当前用户是否为管理员
        await EnsureAdminAsync();

        // 验证密码强度
        ValidatePasswordStrength(request.Password);

        // 验证角色
        if (!Enum.TryParse<UserRole>(request.Role, ignoreCase: true, out var role))
        {
            throw new InvalidRoleException(request.Role);
        }

        // 检查用户名是否已存在
        if (await _userRepository.ExistsByUsernameAsync(request.Username, cancellationToken))
        {
            throw new UsernameExistsException();
        }

        // 检查邮箱是否已存在
        if (await _userRepository.ExistsByEmailAsync(request.Email, cancellationToken))
        {
            throw new EmailExistsException();
        }

        // 创建用户
        var user = new User
        {
            Id = Guid.NewGuid().ToString(),
            Username = request.Username,
            Email = request.Email.ToLowerInvariant(),
            PasswordHash = HashPassword(request.Password),
            Role = role,
            StorageQuota = request.StorageQuota ?? DefaultStorageQuota,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _userRepository.CreateAsync(user, cancellationToken);

        _logger.LogInformation("用户创建成功: UserId={UserId}, Username={Username}",
            user.Id, user.Username);

        return UserDetailDto.FromEntity(user);
    }

    /// <summary>
    /// 更新用户信息
    /// </summary>
    public async Task<UserDetailDto> UpdateUserAsync(string userId, UpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("更新用户信息: UserId={UserId}", userId);

        // 验证当前用户是否为管理员
        await EnsureAdminAsync();

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new UserNotFoundException();

        // 更新用户名
        if (!string.IsNullOrEmpty(request.Username) && request.Username != user.Username)
        {
            if (await _userRepository.ExistsByUsernameAsync(request.Username, cancellationToken))
            {
                throw new UsernameExistsException();
            }
            user.Username = request.Username;
        }

        // 更新邮箱
        if (!string.IsNullOrEmpty(request.Email) && request.Email.ToLowerInvariant() != user.Email)
        {
            if (await _userRepository.ExistsByEmailAsync(request.Email, cancellationToken))
            {
                throw new EmailExistsException();
            }
            user.Email = request.Email.ToLowerInvariant();
        }

        // 更新头像
        if (request.Avatar != null)
        {
            user.Avatar = request.Avatar;
        }

        user.UpdatedAt = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, cancellationToken);

        _logger.LogInformation("用户信息更新成功: UserId={UserId}", userId);

        return UserDetailDto.FromEntity(user);
    }

    /// <summary>
    /// 更新当前用户信息
    /// </summary>
    public async Task<UserDetailDto> UpdateCurrentUserAsync(UpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
        {
            throw new UnauthorizedException("用户未登录");
        }

        _logger.LogInformation("更新当前用户信息: UserId={UserId}", userId);

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new UserNotFoundException();

        // 更新用户名
        if (!string.IsNullOrEmpty(request.Username) && request.Username != user.Username)
        {
            if (await _userRepository.ExistsByUsernameAsync(request.Username, cancellationToken))
            {
                throw new UsernameExistsException();
            }
            user.Username = request.Username;
        }

        // 更新邮箱
        if (!string.IsNullOrEmpty(request.Email) && request.Email.ToLowerInvariant() != user.Email)
        {
            if (await _userRepository.ExistsByEmailAsync(request.Email, cancellationToken))
            {
                throw new EmailExistsException();
            }
            user.Email = request.Email.ToLowerInvariant();
        }

        // 更新头像
        if (request.Avatar != null)
        {
            user.Avatar = request.Avatar;
        }

        user.UpdatedAt = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, cancellationToken);

        _logger.LogInformation("当前用户信息更新成功: UserId={UserId}", userId);

        return UserDetailDto.FromEntity(user);
    }

    /// <summary>
    /// 删除用户（管理员操作）
    /// </summary>
    public async Task DeleteUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("删除用户: UserId={UserId}", userId);

        // 验证当前用户是否为管理员
        await EnsureAdminAsync();

        // 不能删除自己
        var currentUserId = GetCurrentUserId();
        if (currentUserId == userId)
        {
            throw new CannotDeleteSelfException();
        }

        using var userLock = await UserOperationLock.AcquireAsync(userId, cancellationToken);
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new UserNotFoundException();

        // 独占该用户写请求后再封禁并撤销凭据，排队请求拿锁后会重新检查账号状态。
        user.IsActive = false;
        user.UpdatedAt = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, cancellationToken);
        if (_securityService != null)
        {
            await _securityService.TerminateAllSessionsAsync(userId, null, cancellationToken);
        }

        // 先清该用户全部数据（单事务 DB + best-effort 物理文件）再删用户行——
        // 顺序反过来的话清理 SQL 按 OwnerId/UserId 就找不到记录了。
        // SQLite 除 UserPreferences 外无外键声明，级联全靠这一下。
        var physicalDeleted = await _userDataCleaner.DeleteAllUserDataAsync(userId, cancellationToken);
        await _userRepository.DeleteAsync(userId, cancellationToken);

        _logger.LogInformation("用户删除成功: UserId={UserId}, Username={Username}, 物理文件删除={PhysicalDeleted}",
            userId, user.Username, physicalDeleted);
    }

    #endregion

    #region 角色权限管理

    /// <summary>
    /// 更新用户角色（管理员操作）
    /// </summary>
    public async Task<UserDetailDto> UpdateUserRoleAsync(string userId, UpdateUserRoleRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("更新用户角色: UserId={UserId}, NewRole={Role}", userId, request.Role);

        // 验证当前用户是否为管理员
        await EnsureAdminAsync();

        // 不能修改自己的角色
        var currentUserId = GetCurrentUserId();
        if (currentUserId == userId)
        {
            throw new CannotChangeOwnRoleException();
        }

        // 验证角色
        if (!Enum.TryParse<UserRole>(request.Role, ignoreCase: true, out var role))
        {
            throw new InvalidRoleException(request.Role);
        }

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new UserNotFoundException();
        user.Role = role;
        user.UpdatedAt = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, cancellationToken);

        // 角色写在 access token 的 claim 里：不踢会话会导致降权后旧令牌仍是管理员。
        if (_securityService != null)
        {
            await _securityService.TerminateAllSessionsAsync(userId, null, cancellationToken);
        }
        if (_permissionService != null)
        {
            await _permissionService.RefreshUserPermissionCacheAsync(userId);
        }

        _logger.LogInformation("用户角色更新成功: UserId={UserId}, NewRole={Role}",
            userId, role);

        return UserDetailDto.FromEntity(user);
    }

    /// <summary>
    /// 更新用户状态（启用/禁用）
    /// </summary>
    public async Task<UserDetailDto> UpdateUserStatusAsync(string userId, UpdateUserStatusRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("更新用户状态: UserId={UserId}, IsActive={IsActive}",
            userId, request.IsActive);

        // 验证当前用户是否为管理员
        await EnsureAdminAsync();

        // 不能禁用自己
        var currentUserId = GetCurrentUserId();
        if (currentUserId == userId && !request.IsActive)
        {
            throw new PermissionDeniedException("无法禁用自己的账号");
        }

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new UserNotFoundException();
        user.IsActive = request.IsActive;
        user.UpdatedAt = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, cancellationToken);

        // 禁用后必须立刻失效：否则被禁用账号可用旧 access token 继续操作。
        if (!request.IsActive && _securityService != null)
        {
            await _securityService.TerminateAllSessionsAsync(userId, null, cancellationToken);
        }

        _logger.LogInformation("用户状态更新成功: UserId={UserId}, IsActive={IsActive}",
            userId, request.IsActive);

        return UserDetailDto.FromEntity(user);
    }

    /// <summary>
    /// 检查当前用户是否为管理员
    /// </summary>
    public Task<bool> IsCurrentUserAdminAsync()
    {
        var role = _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.Role)?.Value;
        return Task.FromResult(string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// 检查用户是否有权限访问指定资源
    /// </summary>
    public async Task<bool> HasAccessToResourceAsync(string userId, string resourceOwnerId)
    {
        // 资源所有者可以访问
        if (userId == resourceOwnerId)
        {
            return true;
        }

        // 管理员可以访问所有资源
        var user = await _userRepository.GetByIdAsync(userId);
        return user?.Role == UserRole.Admin;
    }

    /// <summary>
    /// 解锁用户账号（管理员操作）
    /// </summary>
    public async Task<UserDetailDto> UnlockUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("解锁用户账号: UserId={UserId}", userId);

        // 验证当前用户是否为管理员
        await EnsureAdminAsync();

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new UserNotFoundException();
        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;
        user.UpdatedAt = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, cancellationToken);

        _logger.LogInformation("用户账号解锁成功: UserId={UserId}", userId);

        return UserDetailDto.FromEntity(user);
    }

    #endregion

    #region 存储配额管理

    /// <summary>
    /// 更新用户存储配额（管理员操作）
    /// </summary>
    public async Task<UserDetailDto> UpdateUserQuotaAsync(string userId, UpdateQuotaRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("更新用户存储配额: UserId={UserId}, NewQuota={Quota}",
            userId, request.StorageQuota);

        // 验证当前用户是否为管理员
        await EnsureAdminAsync();

        // 验证配额值
        if (request.StorageQuota <= 0)
        {
            throw new InvalidQuotaException();
        }

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new UserNotFoundException();
        user.StorageQuota = request.StorageQuota;
        user.UpdatedAt = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, cancellationToken);

        _logger.LogInformation("用户存储配额更新成功: UserId={UserId}, NewQuota={Quota}",
            userId, request.StorageQuota);

        return UserDetailDto.FromEntity(user);
    }

    /// <summary>
    /// 检查用户存储配额
    /// </summary>
    public async Task<StorageQuotaCheckResult> CheckStorageQuotaAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new UserNotFoundException();

        // 负数配额表示无限存储：没有剩余额度概念，HasQuota 恒为 true，可用空间按 long.MaxValue 表达
        if (user.StorageQuota < 0)
        {
            return new StorageQuotaCheckResult(
                HasQuota: true,
                StorageQuota: user.StorageQuota,
                StorageUsed: user.StorageUsed,
                AvailableSpace: long.MaxValue,
                UsagePercent: 0
            );
        }

        var availableSpace = user.StorageQuota - user.StorageUsed;
        var usagePercent = user.StorageQuota > 0
            ? (double)user.StorageUsed / user.StorageQuota * 100
            : 0;

        return new StorageQuotaCheckResult(
            HasQuota: availableSpace > 0,
            StorageQuota: user.StorageQuota,
            StorageUsed: user.StorageUsed,
            AvailableSpace: Math.Max(0, availableSpace),
            UsagePercent: usagePercent
        );
    }

    /// <summary>
    /// 检查用户是否有足够的存储空间
    /// </summary>
    public async Task<bool> HasSufficientStorageAsync(string userId, long requiredBytes, CancellationToken cancellationToken = default)
    {
        var quotaCheck = await CheckStorageQuotaAsync(userId, cancellationToken);
        return quotaCheck.AvailableSpace >= requiredBytes;
    }

    /// <summary>
    /// 验证并消费存储空间（上传文件时调用）
    /// Requirements: 11.4 - WHEN 用户存储使用量超过配额 THEN File_Service SHALL 拒绝新的上传请求
    /// </summary>
    public async Task ConsumeStorageAsync(string userId, long bytes, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("消费存储空间: UserId={UserId}, Bytes={Bytes}", userId, bytes);

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new UserNotFoundException();
        var availableSpace = user.StorageQuota - user.StorageUsed;
        if (availableSpace < bytes)
        {
            _logger.LogWarning("存储空间不足: UserId={UserId}, Required={Required}, Available={Available}",
                userId, bytes, availableSpace);
            throw new StorageQuotaExceededException(bytes, availableSpace);
        }

        user.StorageUsed += bytes;
        user.UpdatedAt = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, cancellationToken);

        _logger.LogDebug("存储空间消费成功: UserId={UserId}, NewUsed={Used}",
            userId, user.StorageUsed);
    }

    /// <summary>
    /// 释放存储空间（删除文件时调用）
    /// </summary>
    public async Task ReleaseStorageAsync(string userId, long bytes, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("释放存储空间: UserId={UserId}, Bytes={Bytes}", userId, bytes);

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new UserNotFoundException();
        user.StorageUsed = Math.Max(0, user.StorageUsed - bytes);
        user.UpdatedAt = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, cancellationToken);

        _logger.LogDebug("存储空间释放成功: UserId={UserId}, NewUsed={Used}",
            userId, user.StorageUsed);
    }

    /// <summary>
    /// 重新计算用户存储使用量
    /// </summary>
    public async Task<long> RecalculateStorageUsedAsync(string userId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("重新计算用户存储使用量: UserId={UserId}", userId);

        // 验证用户存在
        _ = await _userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new UserNotFoundException();

        // 从文件仓储计算实际使用量
        var actualUsed = await _fileRepository.CalculateStorageUsedAsync(userId);

        // 直接更新指定字段，避免 AsNoTracking 后全量 UPDATE
        await _userRepository.UpdateStorageUsedAsync(userId, actualUsed, cancellationToken);

        _logger.LogInformation("用户存储使用量重新计算完成: UserId={UserId}, StorageUsed={Used}",
            userId, actualUsed);

        return actualUsed;
    }

    #endregion

    #region 密码管理

    /// <summary>
    /// 修改当前用户密码
    /// </summary>
    public async Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken = default)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
        {
            throw new UnauthorizedException("用户未登录");
        }

        _logger.LogInformation("修改用户密码: UserId={UserId}", userId);

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new UserNotFoundException();

        // 验证当前密码
        if (!VerifyPassword(request.CurrentPassword, user.PasswordHash))
        {
            throw new InvalidCredentialsException("当前密码错误");
        }

        // 验证新密码强度
        ValidatePasswordStrength(request.NewPassword);

        // 更新密码
        user.PasswordHash = HashPassword(request.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, cancellationToken);
        if (_securityService != null)
        {
            await _securityService.TerminateAllSessionsAsync(userId, null, cancellationToken);
        }

        // 审计日志
        await _auditService.LogAsync(new CreateAuditLogRequest(
            UserId: userId,
            Action: "USER_PASSWORD_CHANGED",
            EntityType: "User",
            EntityId: userId,
            IpAddress: GetClientIpAddress()
        ));

        _logger.LogInformation("用户密码修改成功: UserId={UserId}", userId);
    }

    /// <summary>
    /// 重置用户密码（管理员操作）
    /// </summary>
    public async Task ResetPasswordAsync(string userId, ResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("重置用户密码: UserId={UserId}", userId);

        // 验证当前用户是否为管理员
        await EnsureAdminAsync();

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new UserNotFoundException();

        // 验证新密码强度
        ValidatePasswordStrength(request.NewPassword);

        // 更新密码
        user.PasswordHash = HashPassword(request.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, cancellationToken);
        if (_securityService != null)
        {
            await _securityService.TerminateAllSessionsAsync(userId, null, cancellationToken);
        }

        // 审计日志
        var adminId = GetCurrentUserId();
        await _auditService.LogAsync(new CreateAuditLogRequest(
            UserId: adminId ?? "",
            Action: "USER_PASSWORD_RESET",
            EntityType: "User",
            EntityId: userId,
            Details: new Dictionary<string, object> { ["targetUser"] = user.Username },
            IpAddress: GetClientIpAddress()
        ));

        _logger.LogInformation("用户密码重置成功: UserId={UserId}", userId);
    }

    #endregion

    #region 批量操作

    /// <summary>
    /// 批量用户操作
    /// </summary>
    public async Task<UserBatchOperationResponse> BatchOperationAsync(BatchUserOperationRequest request, string currentUserId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("批量用户操作: Operation={Operation}, UserCount={Count}",
            request.Operation, request.UserIds.Count);

        // 验证当前用户是否为管理员
        await EnsureAdminAsync();

        var successCount = 0;
        var errors = new List<UserBatchOperationError>();

        // 排除当前用户
        var userIds = request.UserIds.Where(id => id != currentUserId).ToList();

        // 一次批量取数（原逐人 GetByIdAsync 是 N+1）
        var users = await _userRepository.GetByIdsAsync(userIds, cancellationToken);
        var userMap = users.ToDictionary(u => u.Id, StringComparer.Ordinal);

        foreach (var userId in userIds)
        {
            try
            {
                if (!userMap.TryGetValue(userId, out var user))
                {
                    errors.Add(new UserBatchOperationError(userId, "未知", "用户不存在"));
                    continue;
                }

                switch (request.Operation.ToLowerInvariant())
                {
                    case "enable":
                        user.IsActive = true;
                        user.UpdatedAt = DateTime.UtcNow;
                        await _userRepository.UpdateAsync(user, cancellationToken);
                        break;

                    case "disable":
                        user.IsActive = false;
                        user.UpdatedAt = DateTime.UtcNow;
                        await _userRepository.UpdateAsync(user, cancellationToken);
                        if (_securityService != null)
                        {
                            await _securityService.TerminateAllSessionsAsync(userId, null, cancellationToken);
                        }
                        break;

                    case "delete":
                        // 与 DeleteUserAsync 同一链路：先独占写请求、封禁撤销，再清数据与删行。
                        using (await UserOperationLock.AcquireAsync(userId, cancellationToken))
                        {
                        user.IsActive = false;
                        user.UpdatedAt = DateTime.UtcNow;
                        await _userRepository.UpdateAsync(user, cancellationToken);
                        if (_securityService != null)
                        {
                            await _securityService.TerminateAllSessionsAsync(userId, null, cancellationToken);
                        }
                        await _userDataCleaner.DeleteAllUserDataAsync(userId, cancellationToken);
                        await _userRepository.DeleteAsync(userId, cancellationToken);
                        }
                        break;

                    case "change-role":
                        if (string.IsNullOrEmpty(request.NewRole) ||
                            !Enum.TryParse<UserRole>(request.NewRole, ignoreCase: true, out var role))
                        {
                            errors.Add(new UserBatchOperationError(userId, user.Username, "无效的角色"));
                            continue;
                        }
                        user.Role = role;
                        user.UpdatedAt = DateTime.UtcNow;
                        await _userRepository.UpdateAsync(user, cancellationToken);
                        if (_securityService != null)
                        {
                            await _securityService.TerminateAllSessionsAsync(userId, null, cancellationToken);
                        }
                        if (_permissionService != null)
                        {
                            await _permissionService.RefreshUserPermissionCacheAsync(userId);
                        }
                        break;

                    default:
                        errors.Add(new UserBatchOperationError(userId, user.Username, "不支持的操作"));
                        continue;
                }

                successCount++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "批量操作失败: UserId={UserId}", userId);
                errors.Add(new UserBatchOperationError(userId, "未知", ex.Message));
            }
        }

        _logger.LogInformation("批量操作完成: Success={Success}, Failure={Failure}",
            successCount, errors.Count);

        return new UserBatchOperationResponse(successCount, errors.Count, errors);
    }

    #endregion

    #region 语言偏好

    /// <summary>
    /// 支持的语言列表
    /// </summary>
    private static readonly string[] SupportedLocales = ["zh-CN", "en"];

    /// <summary>
    /// 获取当前用户的语言偏好
    /// </summary>
    public async Task<UserLocaleResponse> GetCurrentUserLocaleAsync(CancellationToken cancellationToken = default)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
        {
            throw new UnauthorizedException("用户未登录");
        }

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new UserNotFoundException();
        return new UserLocaleResponse(user.PreferredLocale, SupportedLocales);
    }

    /// <summary>
    /// 更新当前用户的语言偏好
    /// </summary>
    public async Task<UserLocaleResponse> UpdateCurrentUserLocaleAsync(UpdateUserLocaleRequest request, CancellationToken cancellationToken = default)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
        {
            throw new UnauthorizedException("用户未登录");
        }

        // 验证语言是否受支持
        if (string.IsNullOrWhiteSpace(request.Locale) || !SupportedLocales.Contains(request.Locale))
        {
            throw new InvalidLocaleException(request.Locale ?? "", SupportedLocales);
        }

        _logger.LogInformation("更新用户语言偏好: UserId={UserId}, Locale={Locale}", userId, request.Locale);

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken) ?? throw new UserNotFoundException();
        user.PreferredLocale = request.Locale;
        user.UpdatedAt = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, cancellationToken);

        _logger.LogInformation("用户语言偏好更新成功: UserId={UserId}, Locale={Locale}", userId, request.Locale);

        return new UserLocaleResponse(user.PreferredLocale, SupportedLocales);
    }

    #endregion

    #region 私有方法

    /// <summary>
    /// 获取当前用户 ID
    /// </summary>
    private string? GetCurrentUserId()
    {
        return _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    }

    /// <summary>
    /// 获取客户端 IP 地址
    /// </summary>
    private string? GetClientIpAddress()
    {
        return _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
    }

    /// <summary>
    /// 确保当前用户是管理员
    /// </summary>
    private async Task EnsureAdminAsync()
    {
        if (!await IsCurrentUserAdminAsync())
        {
            throw new PermissionDeniedException("需要管理员权限");
        }
    }

    /// <summary>
    /// 验证密码强度
    /// 要求：至少8字符，包含大小写字母和数字
    /// </summary>
    private static void ValidatePasswordStrength(string password)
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

    #endregion
}
