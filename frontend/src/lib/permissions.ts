/**
 * 角色权限映射
 * 
 * 定义系统中各角色的权限列表
 * 
 * Requirements: 4.2
 */

import type { UserRole } from '@/types/user';

/**
 * 权限类型
 */
export type Permission =
  | 'file:read'
  | 'file:write'
  | 'file:delete'
  | 'file:share'
  | 'user:read'
  | 'user:write'
  | 'user:delete'
  | 'system:settings'
  | 'system:backup'
  | 'system:audit';

/**
 * 权限信息
 */
export interface PermissionInfo {
  /** 权限 ID */
  id: Permission;
  /** 权限名称 */
  name: string;
  /** 权限描述 */
  description: string;
  /** 权限分类 */
  category: 'file' | 'user' | 'system';
}

/**
 * 所有权限定义
 */
export const ALL_PERMISSIONS: PermissionInfo[] = [
  // 文件权限
  { id: 'file:read', name: '读取文件', description: '查看和下载文件', category: 'file' },
  { id: 'file:write', name: '写入文件', description: '上传和编辑文件', category: 'file' },
  { id: 'file:delete', name: '删除文件', description: '删除文件和文件夹', category: 'file' },
  { id: 'file:share', name: '分享文件', description: '创建和管理分享链接', category: 'file' },
  // 用户权限
  { id: 'user:read', name: '查看用户', description: '查看用户列表和详情', category: 'user' },
  { id: 'user:write', name: '管理用户', description: '创建和编辑用户', category: 'user' },
  { id: 'user:delete', name: '删除用户', description: '删除用户账号', category: 'user' },
  // 系统权限
  { id: 'system:settings', name: '系统设置', description: '修改系统配置', category: 'system' },
  { id: 'system:backup', name: '备份管理', description: '管理系统备份', category: 'system' },
  { id: 'system:audit', name: '审计日志', description: '查看审计日志', category: 'system' },
];

/**
 * 角色权限映射
 */
const ROLE_PERMISSIONS: Record<UserRole, Permission[]> = {
  admin: [
    'file:read',
    'file:write',
    'file:delete',
    'file:share',
    'user:read',
    'user:write',
    'user:delete',
    'system:settings',
    'system:backup',
    'system:audit',
  ],
  user: [
    'file:read',
    'file:write',
    'file:delete',
    'file:share',
  ],
};

/**
 * 获取角色的权限列表
 * 
 * @param role - 用户角色
 * @returns 权限 ID 列表
 */
export function getRolePermissions(role: UserRole): Permission[] {
  return ROLE_PERMISSIONS[role] || [];
}

/**
 * 获取角色的权限详情列表
 * 
 * @param role - 用户角色
 * @returns 权限详情列表
 */
export function getRolePermissionInfos(role: UserRole): PermissionInfo[] {
  const permissions = getRolePermissions(role);
  return ALL_PERMISSIONS.filter(p => permissions.includes(p.id));
}

/**
 * 检查角色是否拥有指定权限
 * 
 * @param role - 用户角色
 * @param permission - 权限 ID
 * @returns 是否拥有权限
 */
export function hasPermission(role: UserRole, permission: Permission): boolean {
  return getRolePermissions(role).includes(permission);
}

/**
 * 获取权限分类
 */
export function getPermissionsByCategory(role: UserRole): Record<string, PermissionInfo[]> {
  const permissions = getRolePermissionInfos(role);
  return permissions.reduce((acc, perm) => {
    if (!acc[perm.category]) {
      acc[perm.category] = [];
    }
    acc[perm.category].push(perm);
    return acc;
  }, {} as Record<string, PermissionInfo[]>);
}

/**
 * 分类显示名称
 */
export const CATEGORY_LABELS: Record<string, string> = {
  file: '文件管理',
  user: '用户管理',
  system: '系统管理',
};
