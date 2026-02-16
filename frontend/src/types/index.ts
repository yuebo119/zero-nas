/**
 * 类型定义统一导出
 */

// 文件相关类型
export * from "./file";

// 用户相关类型
export * from "./user";

// 系统相关类型（排除 HealthStatus，避免与 health.ts 冲突）
export {
  type HealthStatus as SystemHealthStatus,
  type ConnectionStatus,
  type ServiceStatus,
  type CpuInfo,
  type MemoryInfo,
  type DiskInfo,
  type NetworkInfo,
  type SystemResources,
  type SystemComponents,
  type SystemStatus,
  type SystemStats,
  type ActivityItem,
  type SystemSettings,
  type Notification,
} from "./system";

// 搜索相关类型
export * from "./search";

// 通知相关类型
export * from "./notification";

// AI 相关类型
export * from "./ai";

// 存储分析相关类型
export * from "./storage";

// 设置相关类型
export * from "./settings";

// 审计日志相关类型
export * from "./audit";

// 权限相关类型
export * from "./permission";

// Docker Compose 相关类型
export * from "./compose";

// 健康检查相关类型
export * from "./health";

/**
 * API 响应基础结构
 */
export interface ApiResponse<T> {
  /** 是否成功 */
  success: boolean;
  /** 响应数据 */
  data?: T;
  /** 响应消息 */
  message?: string;
  /** 错误信息 */
  error?: ApiError;
  /** 时间戳 */
  timestamp: string;
}

/**
 * API 错误信息
 */
export interface ApiError {
  /** 错误码 */
  code: string;
  /** 错误消息 */
  message: string;
  /** 错误详情 */
  details?: unknown;
}

/**
 * 分页响应
 */
export interface PagedResponse<T> {
  /** 数据列表 */
  items: T[];
  /** 分页信息 */
  pagination: {
    page: number;
    pageSize: number;
    total: number;
    totalPages: number;
  };
}
