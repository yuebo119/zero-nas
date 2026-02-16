/**
 * 健康检查相关类型定义
 * 对应后端 ASP.NET Core 健康检查框架的响应格式
 */

/** 健康状态枚举 */
export type HealthStatus = 'Healthy' | 'Degraded' | 'Unhealthy';

/**
 * 健康检查聚合数据
 * 对应后端 UIResponseWriter.WriteHealthCheckUIResponse 输出格式
 */
export interface HealthCheckData {
  /** 整体健康状态 */
  status: HealthStatus;
  /** 所有检查的总耗时（TimeSpan 格式，如 "00:00:00.1234567"） */
  totalDuration: string;
  /** 各组件的健康检查条目，key 为组件名称 */
  entries: Record<string, HealthCheckEntry>;
}

/**
 * 单个组件健康检查条目
 * 对应后端 HealthCheckEntry 的 JSON 序列化格式
 */
export interface HealthCheckEntry {
  /** 组件健康状态 */
  status: HealthStatus;
  /** 描述信息，可能为 null */
  description: string | null;
  /** 检查耗时（TimeSpan 格式） */
  duration: string;
  /** 附加数据（如磁盘空间的 availableMB、totalMB 等） */
  data: Record<string, unknown>;
  /** 标签（ready/live/startup） */
  tags: string[];
}

/**
 * 状态变更信息
 * 用于检测组件健康状态恶化
 */
export interface StatusChange {
  /** 组件名称 */
  component: string;
  /** 变更前的状态 */
  previousStatus: HealthStatus;
  /** 变更后的状态 */
  currentStatus: HealthStatus;
}
