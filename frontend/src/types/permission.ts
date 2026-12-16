/**
 * 权限相关类型定义
 * 
 * 包含文件夹权限、权限检查、角色定义等类型
 * 与后端 PermissionDTOs.cs 对应
 */

import { ResourcePermission } from './user';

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
interface FolderPermissionRequest {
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
 * 配额错误消息
 */
const QuotaErrorMessages: Record<string, string> = {
  QUOTA_001: '存储配额不足',
  QUOTA_002: '单文件大小超过限制',
  QUOTA_003: '配额值无效（必须为正数或 -1）',
  QUOTA_004: '用户配额记录不存在',
  QUOTA_005: '不能将配额设置为低于当前使用量',
};

/**
 * 获取配额错误消息
 */
export function getQuotaErrorMessage(errorCode: string): string {
  return QuotaErrorMessages[errorCode] || '配额检查失败';
}
