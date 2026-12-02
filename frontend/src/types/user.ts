/**
 * 用户相关类型定义
 */

/**
 * 用户角色枚举
 * 定义系统中的四级角色层级
 * 与后端 UserRole 枚举对应
 */
export type UserRole = "admin" | "power" | "user" | "guest";

/**
 * 用户角色数值映射
 * 用于与后端 API 交互时的数值转换
 */
export const UserRoleValue = {
  admin: 0,
  power: 1,
  user: 2,
  guest: 3,
} as const;

/**
 * 用户角色显示名称
 */
export const UserRoleDisplayName: Record<UserRole, string> = {
  admin: "管理员",
  power: "高级用户",
  user: "普通用户",
  guest: "访客",
};

/**
 * 用户角色描述
 */
export const UserRoleDescription: Record<UserRole, string> = {
  admin: "拥有所有权限，无存储限制",
  power: "拥有大部分功能权限，500GB 存储",
  user: "基本功能权限，100GB 存储",
  guest: "只读权限，1GB 存储",
};

/**
 * 功能权限枚举（位标志）
 * 使用位运算支持权限组合
 * 与后端 FeaturePermission 枚举对应
 */
export enum FeaturePermission {
  None = 0,

  // 文件管理权限
  FileRead = 1 << 0,
  FileWrite = 1 << 1,
  FileDelete = 1 << 2,
  FileShare = 1 << 3,

  // 分享管理权限
  ShareCreate = 1 << 4,
  ShareManage = 1 << 5,

  // 下载中心权限
  DownloadView = 1 << 6,
  DownloadCreate = 1 << 7,
  DownloadManage = 1 << 8,

  // AI 相册权限
  AIAlbumView = 1 << 9,
  AIAlbumManage = 1 << 10,

  // Docker 管理权限
  DockerView = 1 << 11,
  DockerManage = 1 << 12,

  // 用户管理权限
  UserView = 1 << 13,
  UserCreate = 1 << 14,
  UserEdit = 1 << 15,
  UserDelete = 1 << 16,

  // 系统设置权限
  SettingsView = 1 << 17,
  SettingsEdit = 1 << 18,

  // 备份恢复权限
  BackupView = 1 << 19,
  BackupCreate = 1 << 20,
  BackupRestore = 1 << 21,

  // 审计日志权限
  AuditView = 1 << 22,
  AuditExport = 1 << 23,
}

/**
 * 功能权限名称映射
 */
export const FeaturePermissionName: Record<number, string> = {
  [FeaturePermission.FileRead]: "文件读取",
  [FeaturePermission.FileWrite]: "文件写入",
  [FeaturePermission.FileDelete]: "文件删除",
  [FeaturePermission.FileShare]: "文件分享",
  [FeaturePermission.ShareCreate]: "创建分享",
  [FeaturePermission.ShareManage]: "管理分享",
  [FeaturePermission.DownloadView]: "查看下载",
  [FeaturePermission.DownloadCreate]: "创建下载",
  [FeaturePermission.DownloadManage]: "管理下载",
  [FeaturePermission.AIAlbumView]: "查看AI相册",
  [FeaturePermission.AIAlbumManage]: "管理AI相册",
  [FeaturePermission.DockerView]: "查看Docker",
  [FeaturePermission.DockerManage]: "管理Docker",
  [FeaturePermission.UserView]: "查看用户",
  [FeaturePermission.UserCreate]: "创建用户",
  [FeaturePermission.UserEdit]: "编辑用户",
  [FeaturePermission.UserDelete]: "删除用户",
  [FeaturePermission.SettingsView]: "查看设置",
  [FeaturePermission.SettingsEdit]: "编辑设置",
  [FeaturePermission.BackupView]: "查看备份",
  [FeaturePermission.BackupCreate]: "创建备份",
  [FeaturePermission.BackupRestore]: "恢复备份",
  [FeaturePermission.AuditView]: "查看审计",
  [FeaturePermission.AuditExport]: "导出审计",
};

/**
 * 预定义角色权限组合
 */
export const RolePermissions = {
  /** 管理员权限 - 拥有所有权限 */
  AdminAll: -1, // ~0 在 JavaScript 中
  /** 高级用户权限 */
  PowerUser:
    FeaturePermission.FileRead |
    FeaturePermission.FileWrite |
    FeaturePermission.FileDelete |
    FeaturePermission.FileShare |
    FeaturePermission.ShareCreate |
    FeaturePermission.ShareManage |
    FeaturePermission.DownloadView |
    FeaturePermission.DownloadCreate |
    FeaturePermission.DownloadManage |
    FeaturePermission.AIAlbumView |
    FeaturePermission.AIAlbumManage,
  /** 普通用户权限 */
  StandardUser:
    FeaturePermission.FileRead |
    FeaturePermission.FileWrite |
    FeaturePermission.FileDelete |
    FeaturePermission.FileShare |
    FeaturePermission.ShareCreate |
    FeaturePermission.AIAlbumView,
  /** 访客权限 */
  GuestUser: FeaturePermission.FileRead | FeaturePermission.ShareCreate,
} as const;

/**
 * 资源权限枚举（位标志）
 * 用于文件/文件夹级别的权限控制
 * 与后端 ResourcePermission 枚举对应
 */
export enum ResourcePermission {
  None = 0,
  Read = 1 << 0,
  Write = 1 << 1,
  Delete = 1 << 2,
  Share = 1 << 3,
  Admin = 1 << 4,

  // 预定义组合
  ReadOnly = Read,
  ReadWrite = Read | Write,
  Full = Read | Write | Delete | Share,
  Owner = Read | Write | Delete | Share | Admin,
}

/**
 * 资源权限名称映射
 */
export const ResourcePermissionName: Record<number, string> = {
  [ResourcePermission.Read]: "读取",
  [ResourcePermission.Write]: "写入",
  [ResourcePermission.Delete]: "删除",
  [ResourcePermission.Share]: "分享",
  [ResourcePermission.Admin]: "管理",
};

/**
 * 用户配额信息
 * 与后端 UserQuotaDto 对应
 */
export interface UserQuota {
  /** 用户 ID */
  userId: string;
  /** 存储配额限制（字节），-1 表示无限 */
  storageLimit: number;
  /** 已使用存储空间（字节） */
  storageUsed: number;
  /** 可用存储空间（字节） */
  storageAvailable: number;
  /** 使用百分比（0-100） */
  usagePercent: number;
  /** 单文件大小限制（字节），-1 表示无限 */
  singleFileLimit: number;
  /** 文件数量限制，null 表示无限 */
  fileCountLimit: number | null;
  /** 是否为无限存储 */
  unlimitedStorage: boolean;
  /** 最后计算时间 */
  lastCalculatedAt: string | null;
}

/**
 * 配额检查结果
 * 与后端 QuotaCheckResult 对应
 */
export interface QuotaCheckResult {
  /** 是否允许操作 */
  isAllowed: boolean;
  /** 错误码（如果不允许） */
  errorCode: string | null;
  /** 错误消息（如果不允许） */
  errorMessage: string | null;
  /** 所需空间（字节） */
  requiredSpace: number | null;
  /** 可用空间（字节） */
  availableSpace: number | null;
  /** 允许的最大文件大小（字节） */
  maxAllowedSize: number | null;
}

/**
 * 角色默认配额设置
 */
export interface RoleQuotaDefaults {
  /** 默认存储配额（字节），-1 表示无限 */
  storageLimit: number;
  /** 默认单文件限制（字节），-1 表示无限 */
  singleFileLimit: number;
  /** 默认文件数量限制，null 表示无限 */
  fileCountLimit: number | null;
  /** 是否默认无限存储 */
  unlimitedStorage: boolean;
}

/**
 * 各角色默认配额
 */
export const DefaultRoleQuotas: Record<UserRole, RoleQuotaDefaults> = {
  admin: {
    storageLimit: -1,
    singleFileLimit: -1,
    fileCountLimit: null,
    unlimitedStorage: true,
  },
  power: {
    storageLimit: 500 * 1024 * 1024 * 1024, // 500GB
    singleFileLimit: 10 * 1024 * 1024 * 1024, // 10GB
    fileCountLimit: null,
    unlimitedStorage: false,
  },
  user: {
    storageLimit: 100 * 1024 * 1024 * 1024, // 100GB
    singleFileLimit: 2 * 1024 * 1024 * 1024, // 2GB
    fileCountLimit: null,
    unlimitedStorage: false,
  },
  guest: {
    storageLimit: 1 * 1024 * 1024 * 1024, // 1GB
    singleFileLimit: 100 * 1024 * 1024, // 100MB
    fileCountLimit: null,
    unlimitedStorage: false,
  },
};

/**
 * 用户权限信息
 * 与后端 UserPermissionInfoDto 对应
 */
export interface UserPermissionInfo {
  /** 用户 ID */
  userId: string;
  /** 用户角色 */
  role: UserRole;
  /** 功能权限（位标志值） */
  featurePermissions: number;
  /** 功能权限列表（字符串形式） */
  featurePermissionList: string[];
  /** 配额信息 */
  quota: UserQuota;
}

/**
 * 主题类型
 */
export type ThemeType = "spaceos" | "apple" | "minimal";

/**
 * 颜色模式
 */
export type ColorMode = "light" | "dark" | "system";

/**
 * 用户偏好设置
 */
export interface UserPreferences {
  /** 主题类型 */
  theme: ThemeType;
  /** 颜色模式 */
  colorMode: ColorMode;
  /** 语言 */
  language: string;
  /** 是否启用通知 */
  notifications: boolean;
}

/**
 * 用户信息
 */
export interface User {
  /** 用户 ID */
  id: string;
  /** 用户名 */
  username: string;
  /** 邮箱 */
  email: string;
  /** 头像 URL */
  avatar?: string;
  /** 用户角色 */
  role: UserRole;
  /** 存储配额（字节） */
  storageQuota: number;
  /** 已使用存储（字节） */
  storageUsed: number;
  /** 存储使用百分比 */
  storageUsagePercent: number;
  /** 用户偏好设置 */
  preferences: UserPreferences;
  /** 是否激活 */
  isActive: boolean;
  /** 创建时间 */
  createdAt: string;
  /** 更新时间 */
  updatedAt: string;
}

/**
 * 登录请求
 */
export interface LoginRequest {
  /** 用户名 */
  username: string;
  /** 密码 */
  password: string;
  /** 记住我 */
  rememberMe?: boolean;
  /**
   * 两步验证码。账号启用 2FA 时必填：
   * 首次请求不带，服务端返回 AUTH_2FA_REQUIRED，前端补传后重新提交。
   */
  twoFactorCode?: string;
  /** 登录失败达到阈值后的一次性验证码挑战 */
  captchaId?: string;
  captchaAnswer?: string;
}

/**
 * 注册请求
 */
export interface RegisterRequest {
  /** 用户名 */
  username: string;
  /** 邮箱 */
  email: string;
  /** 密码 */
  password: string;
  /** 确认密码 */
  confirmPassword: string;
}

/**
 * Token 信息
 */
export interface TokenInfo {
  /** Access Token */
  accessToken: string;
  /** Refresh Token */
  refreshToken: string;
  /** 过期时间（秒） */
  expiresIn: number;
}

/**
 * 认证结果
 */
export interface AuthResult {
  /** 用户信息 */
  user: User;
  /** Token 信息 */
  tokens: TokenInfo;
  /** 完整权限信息（登录/注册响应携带） */
  permissions?: UserPermissionInfo | null;
}

/**
 * 更新用户请求
 */
export interface UpdateUserRequest {
  /** 用户名 */
  username?: string;
  /** 邮箱 */
  email?: string;
  /** 头像 URL */
  avatar?: string;
  /** 偏好设置 */
  preferences?: Partial<UserPreferences>;
}

/**
 * 修改密码请求
 * 与后端 ChangePasswordRequest 对齐：确认密码只在前端做一致性校验，不下发
 */
export interface ChangePasswordRequest {
  /** 当前密码 */
  currentPassword: string;
  /** 新密码 */
  newPassword: string;
}

/**
 * 用户详情（管理员视图）
 */
export interface UserDetail {
  /** 用户 ID */
  id: string;
  /** 用户名 */
  username: string;
  /** 邮箱 */
  email: string;
  /** 头像 URL */
  avatar?: string;
  /** 用户角色 */
  role: UserRole;
  /** 存储配额（字节） */
  storageQuota: number;
  /** 已使用存储（字节） */
  storageUsed: number;
  /** 存储使用百分比 */
  storageUsagePercent: number;
  /** 是否激活 */
  isActive: boolean;
  /** 是否被锁定 */
  isLockedOut: boolean;
  /** 锁定剩余分钟数 */
  lockoutRemainingMinutes?: number;
  /** 最后登录时间 */
  lastLoginAt?: string;
  /** 创建时间 */
  createdAt: string;
  /** 更新时间 */
  updatedAt: string;
}

/**
 * 用户列表项
 */
export interface UserListItem {
  /** 用户 ID */
  id: string;
  /** 用户名 */
  username: string;
  /** 邮箱 */
  email: string;
  /** 头像 URL */
  avatar?: string;
  /** 用户角色 */
  role: UserRole;
  /** 存储配额（字节） */
  storageQuota: number;
  /** 已使用存储（字节） */
  storageUsed: number;
  /** 存储使用百分比 */
  storageUsagePercent: number;
  /** 是否激活 */
  isActive: boolean;
  /** 最后登录时间 */
  lastLoginAt?: string;
  /** 创建时间 */
  createdAt: string;
}

/**
 * 用户列表响应
 */
export interface UserListResponse {
  /** 用户列表 */
  items: UserListItem[];
  /** 总数 */
  total: number;
  /** 当前页 */
  page: number;
  /** 每页数量 */
  pageSize: number;
  /** 总页数 */
  totalPages: number;
}

/**
 * 获取用户列表请求
 */
export interface GetUsersRequest {
  /** 页码 */
  page?: number;
  /** 每页数量 */
  pageSize?: number;
  /** 搜索关键词 */
  search?: string;
  /** 角色筛选 */
  role?: UserRole;
  /** 状态筛选 */
  isActive?: boolean;
}

/**
 * 创建用户请求
 */
export interface CreateUserRequest {
  /** 用户名 */
  username: string;
  /** 邮箱 */
  email: string;
  /** 密码 */
  password: string;
  /** 角色 */
  role?: UserRole;
  /** 存储配额（字节） */
  storageQuota?: number;
}

/**
 * 更新用户配额请求
 */
export interface UpdateQuotaRequest {
  /** 存储配额（字节） */
  storageQuota: number;
}

/**
 * 更新用户状态请求
 */
export interface UpdateUserStatusRequest {
  /** 是否激活 */
  isActive: boolean;
}

/**
 * 更新用户角色请求
 */
export interface UpdateUserRoleRequest {
  /** 角色 */
  role: UserRole;
}

/**
 * 重置密码请求
 */
export interface ResetPasswordRequest {
  /** 新密码 */
  newPassword: string;
}

/**
 * 存储配额检查结果
 */
export interface StorageQuotaCheckResult {
  /** 是否有配额 */
  hasQuota: boolean;
  /** 存储配额（字节） */
  storageQuota: number;
  /** 已使用存储（字节） */
  storageUsed: number;
  /** 可用空间（字节） */
  availableSpace: number;
  /** 使用百分比 */
  usagePercent: number;
}


// ============================================================================
// 用户管理中心重新设计 - 扩展类型定义
// Requirements: 5.1, 6.8
// ============================================================================

/**
 * 用户管理视图模式类型
 * 支持卡片视图和表格视图切换
 * 注意：与 file.ts 中的 ViewMode 不同，这里是用户管理专用
 */
export type UserViewMode = 'card' | 'table';

/**
 * 活动记录项
 * 用于展示用户的操作历史
 */
export interface ActivityLogItem {
  /** 记录 ID */
  id: string;
  /** 操作类型 */
  action: string;
  /** 实体类型 */
  entityType: string;
  /** 实体 ID */
  entityId?: string;
  /** 详细信息 */
  details?: string;
  /** IP 地址 */
  ipAddress?: string;
  /** 用户代理 */
  userAgent?: string;
  /** 创建时间 */
  createdAt: string;
}

/**
 * 登录历史项
 * 用于展示用户的登录记录
 */
export interface LoginHistoryItem {
  /** 记录 ID */
  id: string;
  /** 登录时间 */
  loginAt: string;
  /** IP 地址 */
  ipAddress: string;
  /** 用户代理 */
  userAgent: string;
  /** 是否成功 */
  success: boolean;
  /** 失败原因 */
  failureReason?: string;
}

/**
 * 扩展的用户列表项（包含活动信息）
 * 用于用户详情面板展示
 */
export interface UserListItemExtended extends UserListItem {
  /** 最近活动记录 */
  recentActivities?: ActivityLogItem[];
  /** 登录历史 */
  loginHistory?: LoginHistoryItem[];
}

/**
 * 用户统计数据
 * 用于页面头部统计卡片展示
 */
export interface UserStats {
  /** 用户总数 */
  totalUsers: number;
  /** 活跃用户数 */
  activeUsers: number;
  /** 管理员数量 */
  adminCount: number;
  /** 禁用用户数 */
  disabledCount: number;
  /** 锁定用户数 */
  lockedCount: number;
  /** 总已用存储（字节） */
  totalStorageUsed: number;
  /** 总存储配额（字节） */
  totalStorageQuota: number;
}

/**
 * 用户搜索建议项
 * 用于用户搜索框自动补全
 * 注意：与 search.ts 中的 SearchSuggestion 不同，这里是用户管理专用
 */
export interface UserSearchSuggestion {
  /** 建议类型 */
  type: 'user' | 'email' | 'recent';
  /** 建议值 */
  value: string;
  /** 显示标签 */
  label: string;
  /** 关联用户 ID */
  userId?: string;
}

/**
 * 筛选条件
 * 用于筛选标签展示
 */
export interface FilterCondition {
  /** 筛选类型 */
  type: 'role' | 'status' | 'search';
  /** 筛选值 */
  value: string;
  /** 显示标签 */
  label: string;
}

/**
 * 用户批量操作结果
 * 用于展示用户批量操作的执行结果
 * 注意：与 file.ts 中的 BatchOperationResult 不同，这里是用户管理专用
 */
export interface UserBatchOperationResult {
  /** 成功数量 */
  success: number;
  /** 失败数量 */
  failed: number;
  /** 错误详情 */
  errors: Array<{ userId: string; error: string }>;
}

/**
 * 用户管理错误类型
 * 用于统一错误处理
 */
export type UserManagementError =
  | { type: 'NETWORK_ERROR'; message: string }
  | { type: 'VALIDATION_ERROR'; field: string; message: string }
  | { type: 'PERMISSION_DENIED'; action: string }
  | { type: 'USER_NOT_FOUND'; userId: string }
  | { type: 'DUPLICATE_USERNAME'; username: string }
  | { type: 'DUPLICATE_EMAIL'; email: string }
  | { type: 'SELF_OPERATION_DENIED'; action: string }
  | { type: 'BATCH_PARTIAL_FAILURE'; results: UserBatchOperationResult };

// ============================================================================
// API 响应类型
// ============================================================================

/**
 * 用户活动记录响应
 */
export interface GetUserActivitiesResponse {
  /** 活动记录列表 */
  items: ActivityLogItem[];
  /** 总数 */
  total: number;
  /** 当前页 */
  page: number;
  /** 每页数量 */
  pageSize: number;
  /** 是否有更多 */
  hasMore: boolean;
}

/**
 * 用户统计响应
 */
export interface GetUserStatsResponse {
  /** 统计数据 */
  stats: UserStats;
}

/**
 * 批量操作请求
 */
export interface BatchOperationRequest {
  /** 用户 ID 列表 */
  userIds: string[];
  /** 操作类型 */
  operation: 'enable' | 'disable' | 'delete' | 'change-role';
  /** 新角色（仅 change-role 操作需要） */
  newRole?: UserRole;
}

/**
 * 批量操作响应
 */
export interface BatchOperationResponse {
  /** 成功数量 */
  success: number;
  /** 失败数量 */
  failed: number;
  /** 错误详情 */
  errors: Array<{
    userId: string;
    username: string;
    error: string;
  }>;
}
