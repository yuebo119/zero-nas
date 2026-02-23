using Nexus.Core.DTOs;
using Nexus.Core.Entities;

namespace Nexus.Core.Interfaces;

/// <summary>
/// 用户管理服务接口
/// 提供用户 CRUD、角色权限检查、存储配额管理等功能
/// </summary>
public interface IUserService
{
    #region 用户 CRUD 操作

    /// <summary>
    /// 获取用户列表（分页）
    /// </summary>
    /// <param name="request">查询请求</param>
    /// <returns>用户列表响应</returns>
    Task<UserListResponse> GetUsersAsync(GetUsersRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// 根据 ID 获取用户详情
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>用户详情</returns>
    Task<UserDetailDto> GetUserByIdAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取当前登录用户信息
    /// </summary>
    /// <returns>当前用户详情</returns>
    Task<UserDetailDto> GetCurrentUserAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 创建新用户（管理员操作）
    /// </summary>
    /// <param name="request">创建用户请求</param>
    /// <returns>创建的用户详情</returns>
    Task<UserDetailDto> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// 更新用户信息
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="request">更新请求</param>
    /// <returns>更新后的用户详情</returns>
    Task<UserDetailDto> UpdateUserAsync(string userId, UpdateUserRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// 更新当前用户信息
    /// </summary>
    /// <param name="request">更新请求</param>
    /// <returns>更新后的用户详情</returns>
    Task<UserDetailDto> UpdateCurrentUserAsync(UpdateUserRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// 删除用户（管理员操作）
    /// </summary>
    /// <param name="userId">用户 ID</param>
    Task DeleteUserAsync(string userId, CancellationToken cancellationToken = default);

    #endregion

    #region 角色权限管理

    /// <summary>
    /// 更新用户角色（管理员操作）
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="request">角色更新请求</param>
    /// <returns>更新后的用户详情</returns>
    Task<UserDetailDto> UpdateUserRoleAsync(string userId, UpdateUserRoleRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// 更新用户状态（启用/禁用）
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="request">状态更新请求</param>
    /// <returns>更新后的用户详情</returns>
    Task<UserDetailDto> UpdateUserStatusAsync(string userId, UpdateUserStatusRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// 检查当前用户是否为管理员
    /// </summary>
    /// <returns>是否为管理员</returns>
    Task<bool> IsCurrentUserAdminAsync();

    /// <summary>
    /// 检查用户是否有权限访问指定资源
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="resourceOwnerId">资源所有者 ID</param>
    /// <returns>是否有权限</returns>
    Task<bool> HasAccessToResourceAsync(string userId, string resourceOwnerId);

    /// <summary>
    /// 解锁用户账号（管理员操作）
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>解锁后的用户详情</returns>
    Task<UserDetailDto> UnlockUserAsync(string userId, CancellationToken cancellationToken = default);

    #endregion

    #region 存储配额管理

    /// <summary>
    /// 更新用户存储配额（管理员操作）
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="request">配额更新请求</param>
    /// <returns>更新后的用户详情</returns>
    Task<UserDetailDto> UpdateUserQuotaAsync(string userId, UpdateQuotaRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// 检查用户存储配额
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>配额检查结果</returns>
    Task<StorageQuotaCheckResult> CheckStorageQuotaAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// 检查用户是否有足够的存储空间
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="requiredBytes">需要的字节数</param>
    /// <returns>是否有足够空间</returns>
    Task<bool> HasSufficientStorageAsync(string userId, long requiredBytes, CancellationToken cancellationToken = default);

    /// <summary>
    /// 验证并消费存储空间（上传文件时调用）
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="bytes">消费的字节数</param>
    /// <exception cref="Exceptions.StorageQuotaExceededException">存储空间不足时抛出</exception>
    Task ConsumeStorageAsync(string userId, long bytes, CancellationToken cancellationToken = default);

    /// <summary>
    /// 释放存储空间（删除文件时调用）
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="bytes">释放的字节数</param>
    Task ReleaseStorageAsync(string userId, long bytes, CancellationToken cancellationToken = default);

    /// <summary>
    /// 重新计算用户存储使用量
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>重新计算后的使用量</returns>
    Task<long> RecalculateStorageUsedAsync(string userId, CancellationToken cancellationToken = default);

    #endregion

    #region 密码管理

    /// <summary>
    /// 修改当前用户密码
    /// </summary>
    /// <param name="request">修改密码请求</param>
    Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// 重置用户密码（管理员操作）
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="request">重置密码请求</param>
    Task ResetPasswordAsync(string userId, ResetPasswordRequest request, CancellationToken cancellationToken = default);

    #endregion

    #region 批量操作

    /// <summary>
    /// 批量用户操作
    /// </summary>
    /// <param name="request">批量操作请求</param>
    /// <param name="currentUserId">当前用户 ID（用于排除）</param>
    /// <returns>批量操作响应</returns>
    Task<UserBatchOperationResponse> BatchOperationAsync(BatchUserOperationRequest request, string currentUserId, CancellationToken cancellationToken = default);

    #endregion

    #region 语言偏好

    /// <summary>
    /// 获取当前用户的语言偏好
    /// </summary>
    /// <returns>用户语言偏好响应</returns>
    Task<UserLocaleResponse> GetCurrentUserLocaleAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 更新当前用户的语言偏好
    /// </summary>
    /// <param name="request">更新语言偏好请求</param>
    /// <returns>更新后的语言偏好响应</returns>
    Task<UserLocaleResponse> UpdateCurrentUserLocaleAsync(UpdateUserLocaleRequest request, CancellationToken cancellationToken = default);

    #endregion
}
