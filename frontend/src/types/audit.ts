/**
 * 审计日志类型定义
 */

/**
 * 审计日志响应
 */
export interface AuditLog {
  /** 日志 ID */
  id: string;
  /** 操作用户 ID */
  userId: string;
  /** 操作用户名 */
  username?: string;
  /** 操作类型 */
  action: string;
  /** 操作类型显示名称 */
  actionDisplayName: string;
  /** 操作对象类型 */
  entityType: string;
  /** 操作对象 ID */
  entityId?: string;
  /** 操作详情 */
  details?: Record<string, unknown>;
  /** 客户端 IP 地址 */
  ipAddress?: string;
  /** 客户端 User-Agent */
  userAgent?: string;
  /** 操作结果：success, failure */
  result: 'success' | 'failure';
  /** 创建时间 */
  createdAt: string;
}

/**
 * 审计日志查询参数
 */
export interface GetAuditLogsParams {
  /** 用户 ID 筛选 */
  userId?: string;
  /** 操作类型筛选 */
  action?: string;
  /** 实体类型筛选 */
  entityType?: string;
  /** 开始时间 */
  startTime?: string;
  /** 结束时间 */
  endTime?: string;
  /** 搜索关键词 */
  search?: string;
  /** 页码 */
  page?: number;
  /** 每页数量 */
  pageSize?: number;
}

/**
 * 审计日志列表响应
 */
export interface AuditLogListResponse {
  /** 日志列表 */
  items: AuditLog[];
  /** 分页信息 */
  pagination: {
    page: number;
    pageSize: number;
    total: number;
    totalPages: number;
  };
  /** 统计信息 */
  stats?: AuditLogStats;
}

/**
 * 审计日志统计信息
 */
export interface AuditLogStats {
  /** 总日志数 */
  totalCount: number;
  /** 今日日志数 */
  todayCount: number;
  /** 本周日志数 */
  weekCount: number;
  /** 按操作类型统计 */
  byAction: Record<string, number>;
  /** 按实体类型统计 */
  byEntityType: Record<string, number>;
}

/**
 * 操作类型信息
 */
export interface ActionTypeInfo {
  /** 操作类型代码 */
  code: string;
  /** 显示名称 */
  displayName: string;
  /** 分类 */
  category: string;
}

/**
 * 审计日志清理设置
 */
export interface AuditCleanupSettings {
  /** 是否启用自动清理 */
  enabled: boolean;
  /** 保留天数 */
  retentionDays: number;
  /** 上次清理时间 */
  lastCleanupTime?: string;
  /** 上次清理数量 */
  lastCleanupCount?: number;
}

/**
 * 更新清理设置请求
 */
export interface UpdateCleanupSettingsRequest {
  /** 是否启用自动清理 */
  enabled?: boolean;
  /** 保留天数 */
  retentionDays?: number;
}

/**
 * 清理结果响应
 */
export interface CleanupResultResponse {
  /** 删除的日志数量 */
  deletedCount: number;
  /** 清理时间 */
  cleanupTime: string;
}

/**
 * 导出审计日志参数
 */
export interface ExportAuditLogsParams {
  /** 用户 ID 筛选 */
  userId?: string;
  /** 操作类型筛选 */
  action?: string;
  /** 实体类型筛选 */
  entityType?: string;
  /** 开始时间 */
  startTime?: string;
  /** 结束时间 */
  endTime?: string;
}

