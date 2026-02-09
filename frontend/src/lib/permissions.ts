/**
 * 权限工具函数
 * 
 * 提供权限检查、角色映射等功能
 * 支持四种角色：Admin、Power、User、Guest
 * 
 * Requirements: 8.2
 */

import {
  UserRole,
  FeaturePermission,
  ResourcePermission,
  RolePermissions,
  UserRoleDisplayName,
  UserRoleDescription,
} from '@/types/user';

// ============================================================================
// 权限类型定义
// ============================================================================

/**
 * 权限信息
 */
export interface PermissionInfo {
  /** 权限 ID */
  id: FeaturePermission;
  /** 权限名称 */
  name: string;
  /** 权限描述 */
  description: string;
  /** 权限分类 */
  category: PermissionCategory;
}

/**
 * 权限分类
 */
export type PermissionCategory =
  | 'file'
  | 'share'
  | 'download'
  | 'ai'
  | 'docker'
  | 'user'
  | 'settings'
  | 'backup'
  | 'audit';

/**
 * 分类显示名称
 */
export const CATEGORY_LABELS: Record<PermissionCategory, string> = {
  file: '文件管理',
  share: '分享管理',
  download: '下载中心',
  ai: 'AI 相册',
  docker: 'Docker 管理',
  user: '用户管理',
  settings: '系统设置',
  backup: '备份恢复',
  audit: '审计日志',
};

// ============================================================================
// 权限定义
// ============================================================================

/**
 * 所有功能权限定义
 */
export const ALL_PERMISSIONS: PermissionInfo[] = [
  // 文件管理权限
  {
    id: FeaturePermission.FileRead,
    name: '读取文件',
    description: '查看和下载文件',
    category: 'file',
  },
  {
    id: FeaturePermission.FileWrite,
    name: '写入文件',
    description: '上传和编辑文件',
    category: 'file',
  },
  {
    id: FeaturePermission.FileDelete,
    name: '删除文件',
    description: '删除文件和文件夹',
    category: 'file',
  },
  {
    id: FeaturePermission.FileShare,
    name: '分享文件',
    description: '创建文件分享链接',
    category: 'file',
  },

  // 分享管理权限
  {
    id: FeaturePermission.ShareCreate,
    name: '创建分享',
    description: '创建分享链接',
    category: 'share',
  },
  {
    id: FeaturePermission.ShareManage,
    name: '管理分享',
    description: '管理所有分享链接',
    category: 'share',
  },

  // 下载中心权限
  {
    id: FeaturePermission.DownloadView,
    name: '查看下载',
    description: '查看下载任务',
    category: 'download',
  },
  {
    id: FeaturePermission.DownloadCreate,
    name: '创建下载',
    description: '创建下载任务',
    category: 'download',
  },
  {
    id: FeaturePermission.DownloadManage,
    name: '管理下载',
    description: '管理所有下载任务',
    category: 'download',
  },

  // AI 相册权限
  {
    id: FeaturePermission.AIAlbumView,
    name: '查看 AI 相册',
    description: '查看 AI 相册和人脸识别结果',
    category: 'ai',
  },
  {
    id: FeaturePermission.AIAlbumManage,
    name: '管理 AI 相册',
    description: '管理 AI 模型和处理任务',
    category: 'ai',
  },

  // Docker 管理权限
  {
    id: FeaturePermission.DockerView,
    name: '查看 Docker',
    description: '查看 Docker 容器和镜像',
    category: 'docker',
  },
  {
    id: FeaturePermission.DockerManage,
    name: '管理 Docker',
    description: '管理 Docker 容器和镜像',
    category: 'docker',
  },

  // 用户管理权限
  {
    id: FeaturePermission.UserView,
    name: '查看用户',
    description: '查看用户列表和详情',
    category: 'user',
  },
  {
    id: FeaturePermission.UserCreate,
    name: '创建用户',
    description: '创建新用户',
    category: 'user',
  },
  {
    id: FeaturePermission.UserEdit,
    name: '编辑用户',
    description: '编辑用户信息',
    category: 'user',
  },
  {
    id: FeaturePermission.UserDelete,
    name: '删除用户',
    description: '删除用户账号',
    category: 'user',
  },

  // 系统设置权限
  {
    id: FeaturePermission.SettingsView,
    name: '查看设置',
    description: '查看系统设置',
    category: 'settings',
  },
  {
    id: FeaturePermission.SettingsEdit,
    name: '编辑设置',
    description: '修改系统设置',
    category: 'settings',
  },

  // 备份恢复权限
  {
    id: FeaturePermission.BackupView,
    name: '查看备份',
    description: '查看备份计划和历史',
    category: 'backup',
  },
  {
    id: FeaturePermission.BackupCreate,
    name: '创建备份',
    description: '创建备份任务',
    category: 'backup',
  },
  {
    id: FeaturePermission.BackupRestore,
    name: '恢复备份',
    description: '从备份恢复数据',
    category: 'backup',
  },

  // 审计日志权限
  {
    id: FeaturePermission.AuditView,
    name: '查看审计',
    description: '查看审计日志',
    category: 'audit',
  },
  {
    id: FeaturePermission.AuditExport,
    name: '导出审计',
    description: '导出审计日志',
    category: 'audit',
  },
];

// ============================================================================
// 角色权限映射
// ============================================================================

/**
 * 角色默认权限映射
 */
export const ROLE_PERMISSIONS: Record<UserRole, number> = {
  admin: RolePermissions.AdminAll,
  power: RolePermissions.PowerUser,
  user: RolePermissions.StandardUser,
  guest: RolePermissions.GuestUser,
};

/**
 * 获取角色的权限值
 */
export function getRolePermissionValue(role: UserRole): number {
  return ROLE_PERMISSIONS[role];
}

/**
 * 获取角色的权限列表
 */
export function getRolePermissions(role: UserRole): FeaturePermission[] {
  const permissionValue = ROLE_PERMISSIONS[role];

  // 管理员拥有所有权限
  if (role === 'admin') {
    return ALL_PERMISSIONS.map((p) => p.id);
  }

  return ALL_PERMISSIONS.filter((p) => (permissionValue & p.id) === p.id).map(
    (p) => p.id
  );
}

/**
 * 获取角色的权限详情列表
 */
export function getRolePermissionInfos(role: UserRole): PermissionInfo[] {
  const permissions = getRolePermissions(role);
  return ALL_PERMISSIONS.filter((p) => permissions.includes(p.id));
}

// ============================================================================
// 权限检查函数
// ============================================================================

/**
 * 检查权限值是否包含指定权限
 */
export function hasPermission(
  permissionValue: number,
  permission: FeaturePermission
): boolean {
  // -1 表示所有权限（管理员）
  if (permissionValue === -1) {
    return true;
  }
  return (permissionValue & permission) === permission;
}

/**
 * 检查权限值是否包含任意一个指定权限
 */
export function hasAnyPermission(
  permissionValue: number,
  permissions: FeaturePermission[]
): boolean {
  if (permissionValue === -1) {
    return true;
  }
  return permissions.some((p) => (permissionValue & p) === p);
}

/**
 * 检查权限值是否包含所有指定权限
 */
export function hasAllPermissions(
  permissionValue: number,
  permissions: FeaturePermission[]
): boolean {
  if (permissionValue === -1) {
    return true;
  }
  return permissions.every((p) => (permissionValue & p) === p);
}

/**
 * 检查角色是否拥有指定权限
 */
export function roleHasPermission(
  role: UserRole,
  permission: FeaturePermission
): boolean {
  return hasPermission(ROLE_PERMISSIONS[role], permission);
}

/**
 * 检查角色是否拥有任意一个指定权限
 */
export function roleHasAnyPermission(
  role: UserRole,
  permissions: FeaturePermission[]
): boolean {
  return hasAnyPermission(ROLE_PERMISSIONS[role], permissions);
}

/**
 * 检查角色是否拥有所有指定权限
 */
export function roleHasAllPermissions(
  role: UserRole,
  permissions: FeaturePermission[]
): boolean {
  return hasAllPermissions(ROLE_PERMISSIONS[role], permissions);
}

// ============================================================================
// 资源权限检查函数
// ============================================================================

/**
 * 检查资源权限值是否包含指定权限
 */
export function hasResourcePermission(
  permissionValue: ResourcePermission,
  permission: ResourcePermission
): boolean {
  return (permissionValue & permission) === permission;
}

/**
 * 获取资源权限显示名称
 */
export function getResourcePermissionName(permission: ResourcePermission): string {
  const names: string[] = [];

  if (permission & ResourcePermission.Read) names.push('读取');
  if (permission & ResourcePermission.Write) names.push('写入');
  if (permission & ResourcePermission.Delete) names.push('删除');
  if (permission & ResourcePermission.Share) names.push('分享');
  if (permission & ResourcePermission.Admin) names.push('管理');

  return names.join('、') || '无权限';
}

// ============================================================================
// 角色工具函数
// ============================================================================

/**
 * 角色优先级（数值越小权限越高）
 */
const ROLE_PRIORITY: Record<UserRole, number> = {
  admin: 0,
  power: 1,
  user: 2,
  guest: 3,
};

/**
 * 检查角色是否至少为指定级别
 */
export function hasRoleAtLeast(role: UserRole, minRole: UserRole): boolean {
  return ROLE_PRIORITY[role] <= ROLE_PRIORITY[minRole];
}

/**
 * 比较两个角色的优先级
 * 返回负数表示 role1 权限更高，正数表示 role2 权限更高，0 表示相同
 */
export function compareRoles(role1: UserRole, role2: UserRole): number {
  return ROLE_PRIORITY[role1] - ROLE_PRIORITY[role2];
}

/**
 * 获取角色显示名称
 */
export function getRoleDisplayName(role: UserRole): string {
  return UserRoleDisplayName[role];
}

/**
 * 获取角色描述
 */
export function getRoleDescription(role: UserRole): string {
  return UserRoleDescription[role];
}

/**
 * 获取所有角色列表
 */
export function getAllRoles(): UserRole[] {
  return ['admin', 'power', 'user', 'guest'];
}

/**
 * 角色选项（用于下拉框）
 */
export const ROLE_OPTIONS = getAllRoles().map((role) => ({
  value: role,
  label: getRoleDisplayName(role),
  description: getRoleDescription(role),
}));

// ============================================================================
// 权限分组函数
// ============================================================================

/**
 * 按分类获取权限
 */
export function getPermissionsByCategory(
  role?: UserRole
): Record<PermissionCategory, PermissionInfo[]> {
  const permissions = role ? getRolePermissionInfos(role) : ALL_PERMISSIONS;

  return permissions.reduce(
    (acc, perm) => {
      if (!acc[perm.category]) {
        acc[perm.category] = [];
      }
      acc[perm.category].push(perm);
      return acc;
    },
    {} as Record<PermissionCategory, PermissionInfo[]>
  );
}

/**
 * 获取权限分类列表
 */
export function getPermissionCategories(): PermissionCategory[] {
  return Object.keys(CATEGORY_LABELS) as PermissionCategory[];
}

/**
 * 获取权限分类显示名称
 */
export function getCategoryLabel(category: PermissionCategory): string {
  return CATEGORY_LABELS[category];
}

// ============================================================================
// 权限转换函数
// ============================================================================

/**
 * 将权限值转换为权限列表
 */
export function permissionValueToList(value: number): FeaturePermission[] {
  if (value === -1) {
    return ALL_PERMISSIONS.map((p) => p.id);
  }
  return ALL_PERMISSIONS.filter((p) => (value & p.id) === p.id).map((p) => p.id);
}

/**
 * 将权限列表转换为权限值
 */
export function permissionListToValue(permissions: FeaturePermission[]): number {
  return permissions.reduce((acc, p) => acc | p, 0);
}

/**
 * 将权限值转换为权限名称列表
 */
export function permissionValueToNames(value: number): string[] {
  const permissions = permissionValueToList(value);
  return permissions.map((p) => {
    const info = ALL_PERMISSIONS.find((i) => i.id === p);
    return info?.name || String(p);
  });
}

// ============================================================================
// 导出旧版兼容类型（向后兼容）
// ============================================================================

/**
 * @deprecated 使用 FeaturePermission 代替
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
 * @deprecated 使用 roleHasPermission 代替
 */
export function hasLegacyPermission(role: UserRole, permission: Permission): boolean {
  const permissionMap: Record<Permission, FeaturePermission> = {
    'file:read': FeaturePermission.FileRead,
    'file:write': FeaturePermission.FileWrite,
    'file:delete': FeaturePermission.FileDelete,
    'file:share': FeaturePermission.FileShare,
    'user:read': FeaturePermission.UserView,
    'user:write': FeaturePermission.UserEdit,
    'user:delete': FeaturePermission.UserDelete,
    'system:settings': FeaturePermission.SettingsEdit,
    'system:backup': FeaturePermission.BackupCreate,
    'system:audit': FeaturePermission.AuditView,
  };

  return roleHasPermission(role, permissionMap[permission]);
}
