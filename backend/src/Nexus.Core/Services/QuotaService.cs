using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Nexus.Core.DTOs;
using Nexus.Core.Entities;
using Nexus.Core.Exceptions;
using Nexus.Core.Interfaces;

namespace Nexus.Core.Services;

/// <summary>
/// 配额服务实现
/// 提供存储配额的检查、消费和管理
/// 使用内存缓存提高性能
/// </summary>
public class QuotaService : IQuotaService
{
    private readonly IUserRepository _userRepository;
    private readonly IQuotaRepository _quotaRepository;
    private readonly IFileRepository _fileRepository;
    private readonly IRoleService _roleService;
    private readonly INotificationService _notificationService;
    private readonly IMemoryCache _cache;
    private readonly ILogger<QuotaService> _logger;

    // 缓存键前缀
    private const string UserQuotaCacheKeyPrefix = "quota:user:";
    
    // 缓存过期时间
    private static readonly TimeSpan QuotaCacheExpiration = TimeSpan.FromMinutes(5);

    // 配额警告阈值
    private const double NearLimitThreshold = 0.80; // 80%
    private const double AtLimitThreshold = 0.95;   // 95%

    /// <summary>
    /// 构造函数
    /// </summary>
    public QuotaService(
        IUserRepository userRepository,
        IQuotaRepository quotaRepository,
        IFileRepository fileRepository,
        IRoleService roleService,
        INotificationService notificationService,
        IMemoryCache cache,
        ILogger<QuotaService> logger)
    {
        _userRepository = userRepository;
        _quotaRepository = quotaRepository;
        _fileRepository = fileRepository;
        _roleService = roleService;
        _notificationService = notificationService;
        _cache = cache;
        _logger = logger;
    }

    #region 配额查询

    /// <summary>
    /// 获取用户的配额信息
    /// </summary>
    public async Task<UserQuotaDto> GetUserQuotaAsync(string userId)
    {
        var cacheKey = $"{UserQuotaCacheKeyPrefix}{userId}";

        // 尝试从缓存获取
        if (_cache.TryGetValue(cacheKey, out UserQuotaDto? cachedQuota) && cachedQuota != null)
        {
            _logger.LogDebug("从缓存获取用户配额: UserId={UserId}", userId);
            return cachedQuota;
        }

        // 获取用户和配额信息
        var user = await _userRepository.GetByIdWithQuotaAsync(userId);

        if (user == null)
        {
            throw new UserNotFoundException($"用户不存在: {userId}");
        }

        UserQuotaDto quotaDto;

        if (user.Quota != null)
        {
            quotaDto = new UserQuotaDto(
                UserId: userId,
                StorageLimit: user.Quota.StorageLimit,
                StorageUsed: user.Quota.StorageUsed,
                StorageAvailable: user.Quota.StorageAvailable,
                UsagePercent: user.Quota.UsagePercent,
                SingleFileLimit: user.Quota.SingleFileLimit,
                FileCountLimit: user.Quota.FileCountLimit,
                UnlimitedStorage: user.Quota.UnlimitedStorage,
                LastCalculatedAt: user.Quota.LastCalculatedAt
            );
        }
        else
        {
            // 如果没有配额记录，使用角色默认配额
            var roleQuota = await _roleService.GetRoleQuotaDefaultsAsync(user.Role);
            quotaDto = new UserQuotaDto(
                UserId: userId,
                StorageLimit: roleQuota.StorageLimit,
                StorageUsed: 0,
                StorageAvailable: roleQuota.StorageLimit < 0 ? long.MaxValue : roleQuota.StorageLimit,
                UsagePercent: 0,
                SingleFileLimit: roleQuota.SingleFileLimit,
                FileCountLimit: roleQuota.FileCountLimit,
                UnlimitedStorage: roleQuota.UnlimitedStorage,
                LastCalculatedAt: null
            );
        }

        // 缓存结果
        var cacheOptions = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(QuotaCacheExpiration);
        _cache.Set(cacheKey, quotaDto, cacheOptions);

        _logger.LogDebug("获取用户配额: UserId={UserId}, StorageUsed={StorageUsed}, StorageLimit={StorageLimit}",
            userId, quotaDto.StorageUsed, quotaDto.StorageLimit);

        return quotaDto;
    }

    /// <summary>
    /// 获取用户存储使用趋势（最近 30 天）
    /// </summary>
    public async Task<IEnumerable<StorageUsageTrendDto>> GetStorageUsageTrendAsync(string userId)
    {
        var usageHistory = await _quotaRepository.GetStorageUsageHistoryAsync(userId, 30);

        var history = usageHistory
            .OrderBy(h => h.RecordedAt)
            .Select(h => new StorageUsageTrendDto(h.RecordedAt, h.StorageUsed))
            .ToList();

        _logger.LogDebug("获取用户存储趋势: UserId={UserId}, Records={Count}", userId, history.Count);

        return history;
    }

    /// <summary>
    /// 获取系统配额统计汇总
    /// </summary>
    public async Task<SystemQuotaStatsDto> GetSystemQuotaStatsAsync()
    {
        var users = await _userRepository.GetAllActiveWithQuotaAsync();

        var totalUsers = users.Count;
        var totalStorageAllocated = 0L;
        var totalStorageUsed = 0L;
        var usersNearLimit = 0;
        var usersAtLimit = 0;
        var unlimitedStorageUsers = 0;
        var usersByRole = new Dictionary<string, int>();

        foreach (var user in users)
        {
            // 统计角色
            var roleName = user.Role.ToString();
            usersByRole[roleName] = usersByRole.GetValueOrDefault(roleName, 0) + 1;

            if (user.Quota != null)
            {
                if (user.Quota.UnlimitedStorage || user.Quota.StorageLimit < 0)
                {
                    unlimitedStorageUsers++;
                }
                else
                {
                    totalStorageAllocated += user.Quota.StorageLimit;
                    
                    if (user.Quota.UsagePercent >= AtLimitThreshold * 100)
                    {
                        usersAtLimit++;
                    }
                    else if (user.Quota.UsagePercent >= NearLimitThreshold * 100)
                    {
                        usersNearLimit++;
                    }
                }
                totalStorageUsed += user.Quota.StorageUsed;
            }
        }

        var averageUsagePercent = totalStorageAllocated > 0 
            ? (double)totalStorageUsed / totalStorageAllocated * 100 
            : 0;

        return new SystemQuotaStatsDto(
            TotalUsers: totalUsers,
            TotalStorageAllocated: totalStorageAllocated,
            TotalStorageUsed: totalStorageUsed,
            AverageUsagePercent: averageUsagePercent,
            UsersNearLimit: usersNearLimit,
            UsersAtLimit: usersAtLimit,
            UnlimitedStorageUsers: unlimitedStorageUsers,
            UsersByRole: usersByRole
        );
    }

    #endregion

    #region 配额检查

    /// <summary>
    /// 检查用户是否有足够的存储空间
    /// </summary>
    public async Task<QuotaCheckResult> CheckStorageQuotaAsync(string userId, long requiredBytes)
    {
        _logger.LogDebug("检查存储配额: UserId={UserId}, RequiredBytes={RequiredBytes}", userId, requiredBytes);

        var quota = await GetUserQuotaAsync(userId);

        // 无限存储用户直接允许
        if (quota.UnlimitedStorage || quota.StorageLimit < 0)
        {
            return QuotaCheckResult.Allowed(long.MaxValue, quota.SingleFileLimit);
        }

        // 检查是否有足够空间
        if (quota.StorageAvailable >= requiredBytes)
        {
            return QuotaCheckResult.Allowed(quota.StorageAvailable, quota.SingleFileLimit);
        }

        _logger.LogWarning("存储配额不足: UserId={UserId}, Required={Required}, Available={Available}",
            userId, requiredBytes, quota.StorageAvailable);

        return QuotaCheckResult.StorageQuotaExceeded(requiredBytes, quota.StorageAvailable);
    }

    /// <summary>
    /// 检查文件大小是否超过单文件限制
    /// </summary>
    public async Task<QuotaCheckResult> CheckSingleFileLimitAsync(string userId, long fileSize)
    {
        _logger.LogDebug("检查单文件限制: UserId={UserId}, FileSize={FileSize}", userId, fileSize);

        var quota = await GetUserQuotaAsync(userId);

        // 无限制用户直接允许
        if (quota.SingleFileLimit < 0)
        {
            return QuotaCheckResult.Allowed(quota.StorageAvailable, long.MaxValue);
        }

        // 检查文件大小
        if (fileSize <= quota.SingleFileLimit)
        {
            return QuotaCheckResult.Allowed(quota.StorageAvailable, quota.SingleFileLimit);
        }

        _logger.LogWarning("单文件大小超限: UserId={UserId}, FileSize={FileSize}, Limit={Limit}",
            userId, fileSize, quota.SingleFileLimit);

        return QuotaCheckResult.SingleFileLimitExceeded(fileSize, quota.SingleFileLimit);
    }

    /// <summary>
    /// 预检查上传（同时检查存储配额和单文件限制）
    /// </summary>
    public async Task<QuotaCheckResult> PreCheckUploadAsync(string userId, long fileSize)
    {
        _logger.LogDebug("预检查上传: UserId={UserId}, FileSize={FileSize}", userId, fileSize);

        // 先检查单文件限制
        var singleFileResult = await CheckSingleFileLimitAsync(userId, fileSize);
        if (!singleFileResult.IsAllowed)
        {
            return singleFileResult;
        }

        // 再检查存储配额
        var storageResult = await CheckStorageQuotaAsync(userId, fileSize);
        return storageResult;
    }

    /// <summary>
    /// 批量预检查上传
    /// </summary>
    public async Task<BatchPreCheckUploadResult> BatchPreCheckUploadAsync(string userId, IEnumerable<PreCheckUploadFileInfo> files)
    {
        var fileList = files.ToList();
        var totalSize = fileList.Sum(f => f.FileSize);
        var quota = await GetUserQuotaAsync(userId);
        var results = new List<FilePreCheckResult>();
        var allAllowed = true;

        foreach (var file in fileList)
        {
            var checkResult = await PreCheckUploadAsync(userId, file.FileSize);
            results.Add(new FilePreCheckResult(
                FileName: file.FileName,
                FileSize: file.FileSize,
                IsAllowed: checkResult.IsAllowed,
                ErrorCode: checkResult.ErrorCode,
                ErrorMessage: checkResult.ErrorMessage
            ));

            if (!checkResult.IsAllowed)
            {
                allAllowed = false;
            }
        }

        // 还需要检查总大小是否超过可用空间
        if (allAllowed && !quota.UnlimitedStorage && quota.StorageLimit >= 0)
        {
            if (totalSize > quota.StorageAvailable)
            {
                allAllowed = false;
            }
        }

        return new BatchPreCheckUploadResult(
            IsAllowed: allAllowed,
            TotalSize: totalSize,
            AvailableSpace: quota.UnlimitedStorage ? long.MaxValue : quota.StorageAvailable,
            Results: results
        );
    }

    #endregion

    #region 配额消费和释放

    /// <summary>
    /// 消费存储空间（上传成功后调用）
    /// </summary>
    public async Task ConsumeStorageAsync(string userId, long bytes)
    {
        _logger.LogInformation("消费存储空间: UserId={UserId}, Bytes={Bytes}", userId, bytes);

        var quota = await GetOrCreateUserQuotaAsync(userId);
        quota.StorageUsed += bytes;
        quota.UpdatedAt = DateTime.UtcNow;

        await _quotaRepository.UpdateAsync(quota);

        // 清除缓存
        InvalidateUserQuotaCache(userId);

        _logger.LogDebug("存储空间消费完成: UserId={UserId}, NewUsed={NewUsed}", userId, quota.StorageUsed);
    }

    /// <summary>
    /// 释放存储空间（删除文件后调用）
    /// </summary>
    public async Task ReleaseStorageAsync(string userId, long bytes)
    {
        _logger.LogInformation("释放存储空间: UserId={UserId}, Bytes={Bytes}", userId, bytes);

        var quota = await GetOrCreateUserQuotaAsync(userId);
        quota.StorageUsed = Math.Max(0, quota.StorageUsed - bytes);
        quota.UpdatedAt = DateTime.UtcNow;

        await _quotaRepository.UpdateAsync(quota);

        // 清除缓存
        InvalidateUserQuotaCache(userId);

        _logger.LogDebug("存储空间释放完成: UserId={UserId}, NewUsed={NewUsed}", userId, quota.StorageUsed);
    }

    /// <summary>
    /// 重新计算用户存储使用量
    /// </summary>
    public async Task<long> RecalculateStorageUsedAsync(string userId)
    {
        _logger.LogInformation("重新计算存储使用量: UserId={UserId}", userId);

        // 计算用户所有文件的总大小
        var totalSize = await _fileRepository.CalculateStorageUsedAsync(userId);

        // 更新配额记录
        var quota = await GetOrCreateUserQuotaAsync(userId);
        quota.StorageUsed = totalSize;
        quota.LastCalculatedAt = DateTime.UtcNow;
        quota.UpdatedAt = DateTime.UtcNow;

        await _quotaRepository.UpdateAsync(quota);

        // 清除缓存
        InvalidateUserQuotaCache(userId);

        _logger.LogInformation("存储使用量重新计算完成: UserId={UserId}, TotalSize={TotalSize}", userId, totalSize);

        return totalSize;
    }

    #endregion

    #region 配额管理

    /// <summary>
    /// 更新用户配额设置
    /// </summary>
    public async Task UpdateUserQuotaAsync(string adminId, string userId, UpdateUserQuotaRequest request)
    {
        _logger.LogInformation("更新用户配额: AdminId={AdminId}, UserId={UserId}", adminId, userId);

        // 验证用户存在
        var user = await _userRepository.GetByIdWithQuotaAsync(userId);

        if (user == null)
        {
            throw new UserNotFoundException($"用户不存在: {userId}");
        }

        // 获取或创建配额记录
        var quota = user.Quota ?? await CreateUserQuotaAsync(user);

        // 验证并更新配额值
        if (request.StorageLimit.HasValue)
        {
            ValidateQuotaValue("StorageLimit", request.StorageLimit.Value);
            
            // 不能将配额设置为低于当前使用量（除非是无限）
            if (request.StorageLimit.Value >= 0 && request.StorageLimit.Value < quota.StorageUsed)
            {
                throw new CannotReduceQuotaBelowUsedException(request.StorageLimit.Value, quota.StorageUsed);
            }
            
            quota.StorageLimit = request.StorageLimit.Value;
        }

        if (request.SingleFileLimit.HasValue)
        {
            ValidateQuotaValue("SingleFileLimit", request.SingleFileLimit.Value);
            quota.SingleFileLimit = request.SingleFileLimit.Value;
        }

        if (request.FileCountLimit.HasValue)
        {
            quota.FileCountLimit = request.FileCountLimit.Value;
        }

        if (request.UnlimitedStorage.HasValue)
        {
            quota.UnlimitedStorage = request.UnlimitedStorage.Value;
            if (quota.UnlimitedStorage)
            {
                quota.StorageLimit = -1;
                quota.SingleFileLimit = -1;
            }
        }

        quota.UpdatedAt = DateTime.UtcNow;

        await _quotaRepository.UpdateAsync(quota);

        // 清除缓存
        InvalidateUserQuotaCache(userId);

        _logger.LogInformation("用户配额更新完成: UserId={UserId}, StorageLimit={StorageLimit}, SingleFileLimit={SingleFileLimit}",
            userId, quota.StorageLimit, quota.SingleFileLimit);
    }

    /// <summary>
    /// 初始化用户配额
    /// </summary>
    public async Task InitializeUserQuotaAsync(string userId)
    {
        _logger.LogInformation("初始化用户配额: UserId={UserId}", userId);

        var user = await _userRepository.GetByIdWithQuotaAsync(userId);

        if (user == null)
        {
            throw new UserNotFoundException($"用户不存在: {userId}");
        }

        if (user.Quota == null)
        {
            await CreateUserQuotaAsync(user);
            _logger.LogInformation("用户配额初始化完成: UserId={UserId}", userId);
        }
    }

    #endregion

    #region 配额警告

    /// <summary>
    /// 检查并发送配额警告通知
    /// </summary>
    public async Task CheckAndNotifyQuotaWarningsAsync()
    {
        _logger.LogInformation("开始检查配额警告");

        var allActiveUsers = await _userRepository.GetAllActiveWithQuotaAsync();
        var users = allActiveUsers
            .Where(u => u.Quota != null && !u.Quota.UnlimitedStorage && u.Quota.StorageLimit > 0)
            .ToList();

        var nearLimitCount = 0;
        var atLimitCount = 0;

        foreach (var user in users)
        {
            if (user.Quota == null) continue;

            var usagePercent = user.Quota.UsagePercent;

            if (usagePercent >= AtLimitThreshold * 100)
            {
                atLimitCount++;
                _logger.LogWarning("用户配额达到限制: UserId={UserId}, UsagePercent={UsagePercent:F1}%",
                    user.Id, usagePercent);

                var usedMB = user.Quota!.StorageUsed / (1024.0 * 1024.0);
                var limitMB = user.Quota.StorageLimit / (1024.0 * 1024.0);
                await _notificationService.NotifyUserAsync(
                    user.Id,
                    "存储空间紧急警告",
                    $"您的存储空间已使用 {usagePercent:F1}%（{usedMB:F0} MB / {limitMB:F0} MB），即将耗尽！",
                    NotificationLevel.Error);
                await _notificationService.NotifyAdminsAsync(
                    "用户存储配额紧急",
                    $"用户 {user.Username} 存储使用率达 {usagePercent:F1}%",
                    NotificationLevel.Error);
            }
            else if (usagePercent >= NearLimitThreshold * 100)
            {
                nearLimitCount++;
                _logger.LogWarning("用户配额接近限制: UserId={UserId}, UsagePercent={UsagePercent:F1}%",
                    user.Id, usagePercent);

                var usedMB = user.Quota!.StorageUsed / (1024.0 * 1024.0);
                var limitMB = user.Quota.StorageLimit / (1024.0 * 1024.0);
                await _notificationService.NotifyUserAsync(
                    user.Id,
                    "存储空间警告",
                    $"您的存储空间已使用 {usagePercent:F1}%（{usedMB:F0} MB / {limitMB:F0} MB），请清理文件。",
                    NotificationLevel.Warning);
            }
        }

        _logger.LogInformation("配额警告检查完成: NearLimit={NearLimit}, AtLimit={AtLimit}",
            nearLimitCount, atLimitCount);
    }

    /// <summary>
    /// 检查单个用户的配额警告状态
    /// </summary>
    public async Task<(bool IsNearLimit, bool IsAtLimit)> CheckUserQuotaWarningAsync(string userId)
    {
        var quota = await GetUserQuotaAsync(userId);

        if (quota.UnlimitedStorage || quota.StorageLimit < 0)
        {
            return (false, false);
        }

        var isAtLimit = quota.UsagePercent >= AtLimitThreshold * 100;
        var isNearLimit = !isAtLimit && quota.UsagePercent >= NearLimitThreshold * 100;

        return (isNearLimit, isAtLimit);
    }

    #endregion

    #region 私有辅助方法

    /// <summary>
    /// 获取或创建用户配额记录
    /// </summary>
    private async Task<UserQuota> GetOrCreateUserQuotaAsync(string userId)
    {
        var user = await _userRepository.GetByIdWithQuotaAsync(userId);

        if (user == null)
        {
            throw new UserNotFoundException($"用户不存在: {userId}");
        }

        if (user.Quota != null)
        {
            return user.Quota;
        }

        return await CreateUserQuotaAsync(user);
    }

    /// <summary>
    /// 创建用户配额记录
    /// </summary>
    private async Task<UserQuota> CreateUserQuotaAsync(User user)
    {
        var roleQuota = await _roleService.GetRoleQuotaDefaultsAsync(user.Role);

        var quota = new UserQuota
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id,
            StorageLimit = roleQuota.StorageLimit,
            StorageUsed = 0,
            SingleFileLimit = roleQuota.SingleFileLimit,
            FileCountLimit = roleQuota.FileCountLimit,
            UnlimitedStorage = roleQuota.UnlimitedStorage,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _quotaRepository.CreateAsync(quota);
        user.Quota = quota;

        _logger.LogInformation("创建用户配额记录: UserId={UserId}, StorageLimit={StorageLimit}",
            user.Id, quota.StorageLimit);

        return quota;
    }

    /// <summary>
    /// 验证配额值
    /// </summary>
    private static void ValidateQuotaValue(string fieldName, long value)
    {
        if (value != -1 && value <= 0)
        {
            throw new InvalidQuotaValueException(fieldName, value);
        }
    }

    /// <summary>
    /// 使用户配额缓存失效
    /// </summary>
    private void InvalidateUserQuotaCache(string userId)
    {
        var cacheKey = $"{UserQuotaCacheKeyPrefix}{userId}";
        _cache.Remove(cacheKey);
    }

    #endregion
}
