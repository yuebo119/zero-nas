/**
 * 权限相关类型定义
 * 
 * 包含文件夹权限、权限检查、角色定义等类型
 * 与后端 PermissionDTOs.cs 对应
 */

import { ResourcePermission, UserRole, UserQuota } from './user';

/**
 * 文件夹权限 DTO
 * 用于展示文件夹的权限设置
 */
export interface FolderPermission {
  /** 文件夹 ID */
  folderId: string;
  /** 文件夹名称 */
  folderName: string;
  /** 被授权用户 ID */
  userId: string;
  /** 被授权用户名 */
  username: string;
  /** 权限级别 */
  permission: ResourcePermission;
  /** 授权者用户 ID */
  grantedBy: string;
  /** 授权者用户名 */
  grantedByUsername: string | null;
  /** 授权时间 */
  createdAt: string;
}

/**
 * 设置文件夹权限请求
 */
export interface SetFolderPermissionRequest {
  /** 目标用户 ID */
  userId: string;
  /** 要授予的权限 */
  permission: ResourcePermission;
}

/**
 * 批量设置文件夹权限请求项
 */
export interface FolderPermissionRequest {
  /** 文件夹 ID */
  folderId: string;
  /** 目标用户 ID */
  userId: string;
  /** 要授予的权限 */
  permission: ResourcePermission;
}

/**
 * 批量设置文件夹权限请求
 */
export interface BatchSetFolderPermissionsRequest {
  /** 权限设置列表 */
  permissions: FolderPermissionRequest[];
}

/**
 * 角色定义 DTO
 */
export interface RoleDefinition {
  /** 角色 ID */
  id: string;
  /** 角色名称（英文） */
  name: string;
  /** 角色显示名称（中文） */
  displayName: string;
  /** 角色描述 */
  description: string | null;
  /** 功能权限（位标志值） */
  permissions: number;
  /** 功能权限列表（字符串形式） */
  permissionList: string[];
  /** 默认存储配额（字节） */
  defaultStorageLimit: number;
  /** 默认单文件限制（字节） */
  defaultSingleFileLimit: number;
  /** 是否为系统内置角色 */
  isSystem: boolean;
  /** 创建时间 */
  createdAt: string;
  /** 更新时间 */
  updatedAt: string;
}

/**
 * 更新角色请求
 */
export interface UpdateRoleRequest {
  /** 角色显示名称 */
  displayName?: string;
  /** 角色描述 */
  description?: string;
  /** 功能权限（位标志值） */
  permissions?: number;
  /** 默认存储配额（字节） */
  defaultStorageLimit?: number;
  /** 默认单文件限制（字节） */
  defaultSingleFileLimit?: number;
}

/**
 * 功能权限检查请求
 */
export interface CheckFeaturePermissionRequest {
  /** 要检查的权限 */
  permission: string;
}

/**
 * 资源权限检查请求
 */
export interface CheckResourcePermissionRequest {
  /** 资源 ID */
  resourceId: string;
  /** 要检查的权限 */
  permission: ResourcePermission;
}

/**
 * 权限检查结果
 */
export interface PermissionCheckResult {
  /** 是否拥有权限 */
  hasPermission: boolean;
  /** 检查的权限 */
  permission: string;
  /** 资源 ID（如果是资源权限检查） */
  resourceId?: string;
}

/**
 * 上传预检查请求
 */
export interface PreCheckUploadRequest {
  /** 文件大小（字节） */
  fileSize: number;
  /** 文件名（可选，用于日志） */
  fileName?: string;
}

/**
 * 批量上传预检查请求
 */
export interface BatchPreCheckUploadRequest {
  /** 文件列表 */
  files: PreCheckUploadFileInfo[];
}

/**
 * 预检查文件信息
 */
export interface PreCheckUploadFileInfo {
  /** 文件名 */
  fileName: string;
  /** 文件大小（字节） */
  fileSize: number;
}

/**
 * 单个文件预检查结果
 */
export interface FilePreCheckResult {
  /** 文件名 */
  fileName: string;
  /** 文件大小（字节） */
  fileSize: number;
  /** 是否允许上传 */
  isAllowed: boolean;
  /** 错误码（如果不允许） */
  errorCode: string | null;
  /** 错误消息（如果不允许） */
  errorMessage: string | null;
}

/**
 * 批量上传预检查结果
 */
export interface BatchPreCheckUploadResult {
  /** 是否允许所有文件上传 */
  isAllowed: boolean;
  /** 总文件大小（字节） */
  totalSize: number;
  /** 可用空间（字节） */
  availableSpace: number;
  /** 每个文件的检查结果 */
  results: FilePreCheckResult[];
}

/**
 * 存储使用趋势 DTO
 */
export interface StorageUsageTrend {
  /** 记录日期 */
  date: string;
  /** 当日存储使用量（字节） */
  storageUsed: number;
}

/**
 * 系统配额统计 DTO
 */
export interface SystemQuotaStats {
  /** 总用户数 */
  totalUsers: number;
  /** 已分配的总存储配额（字节） */
  totalStorageAllocated: number;
  /** 已使用的总存储空间（字节） */
  totalStorageUsed: number;
  /** 平均使用百分比 */
  averageUsagePercent: number;
  /** 接近配额限制的用户数（>80%） */
  usersNearLimit: number;
  /** 达到配额限制的用户数（>95%） */
  usersAtLimit: number;
  /** 无限存储用户数 */
  unlimitedStorageUsers: number;
  /** 按角色统计的用户数 */
  usersByRole: Record<string, number>;
}

/**
 * 更新用户配额请求（扩展版）
 */
export interface UpdateUserQuotaExtendedRequest {
  /** 存储配额限制（字节），-1 表示无限 */
  storageLimit?: number;
  /** 单文件大小限制（字节），-1 表示无限 */
  singleFileLimit?: number;
  /** 文件数量限制，null 表示无限 */
  fileCountLimit?: number | null;
  /** 是否启用无限存储 */
  unlimitedStorage?: boolean;
}

/**
 * 权限错误码
 */
export const PermissionErrorCodes = {
  /** 用户没有执行该操作的权限 */
  PERM_001: 'PermissionDenied',
  /** 用户没有访问该资源的权限 */
  PERM_002: 'ResourcePermissionDenied',
  /** 指定的角色不存在或无效 */
  PERM_003: 'InvalidRole',
  /** 用户不能修改自己的角色 */
  PERM_004: 'CannotModifyOwnRole',
  /** 不能撤销资源所有者的权限 */
  PERM_005: 'CannotRevokeOwnerPermission',
  /** 指定的文件夹不存在 */
  PERM_006: 'FolderNotFound',
  /** 指定的用户不存在 */
  PERM_007: 'UserNotFound',
} as const;

/**
 * 配额错误码
 */
export const QuotaErrorCodes = {
  /** 存储配额不足 */
  QUOTA_001: 'StorageQuotaExceeded',
  /** 单文件大小超过限制 */
  QUOTA_002: 'SingleFileLimitExceeded',
  /** 配额值无效 */
  QUOTA_003: 'InvalidQuotaValue',
  /** 用户配额记录不存在 */
  QUOTA_004: 'QuotaNotFound',
  /** 不能将配额设置为低于当前使用量 */
  QUOTA_005: 'CannotReduceQuotaBelowUsed',
} as const;

/**
 * 权限错误消息
 */
export const PermissionErrorMessages: Record<string, string> = {
  PERM_001: '您没有执行该操作的权限',
  PERM_002: '您没有访问该资源的权限',
  PERM_003: '指定的角色不存在或无效',
  PERM_004: '您不能修改自己的角色',
  PERM_005: '不能撤销资源所有者的权限',
  PERM_006: '指定的文件夹不存在',
  PERM_007: '指定的用户不存在',
};

/**
 * 配额错误消息
 */
export const QuotaErrorMessages: Record<string, string> = {
  QUOTA_001: '存储配额不足',
  QUOTA_002: '单文件大小超过限制',
  QUOTA_003: '配额值无效（必须为正数或 -1）',
  QUOTA_004: '用户配额记录不存在',
  QUOTA_005: '不能将配额设置为低于当前使用量',
};

/**
 * 获取权限错误消息
 */
export function getPermissionErrorMessage(errorCode: string): string {
  return PermissionErrorMessages[errorCode] || '权限验证失败';
}

/**
 * 获取配额错误消息
 */
export function getQuotaErrorMessage(errorCode: string): string {
  return QuotaErrorMessages[errorCode] || '配额检查失败';
}
