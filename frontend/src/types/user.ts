/**
 * 用户相关类型定义
 */

/**
 * 用户角色
 */
export type UserRole = "admin" | "user";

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
 */
export interface ChangePasswordRequest {
  /** 当前密码 */
  currentPassword: string;
  /** 新密码 */
  newPassword: string;
  /** 确认新密码 */
  confirmPassword: string;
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
