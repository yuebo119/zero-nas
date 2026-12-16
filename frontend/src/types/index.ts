/**
 * 类型定义统一导出（仅保留经 @/types 入口消费的类型）
 */

// 存储分析相关类型
export * from "./storage";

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
  error?: { code: string; message: string; details?: unknown };
  /** 时间戳 */
  timestamp: string;
}
