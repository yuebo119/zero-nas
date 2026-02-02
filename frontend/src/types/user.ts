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
