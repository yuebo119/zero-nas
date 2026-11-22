/**
 * 计划任务类型定义
 */

/** 定时任务响应 */
export interface RecurringJobInfo {
  id: string;
  displayName: string;
  /** 任务名的翻译 key；前端优先用它按当前语言解析，缺失时回退 displayName */
  displayNameKey?: string | null;
  description: string;
  /** 任务描述的翻译 key，语义同 displayNameKey */
  descriptionKey?: string | null;
  category: string;
  cron: string;
  cronDescription: string;
  queue: string | null;
  nextExecution: string | null;
  lastExecution: string | null;
  lastJobState: string | null;
  createdAt: string | null;
  error: string | null;
  removed: boolean;
  timeZoneId: string | null;
  /** 是否已被管理员暂停（重启后仍保持） */
  isPaused: boolean;
}

/** 任务执行记录 */
export interface JobExecution {
  /** Hangfire 作业 ID */
  jobId: string;
  /** 状态（Succeeded / Failed） */
  state: string;
  /** 开始时间（ISO，成功态由完成时间减耗时推导） */
  startedAt: string | null;
  /** 耗时（毫秒） */
  durationMs: number | null;
  /** 失败原因（截断） */
  error: string | null;
}

/** 任务分类 */
export type JobCategory = 'all' | 'system' | 'ai' | 'storage' | 'security';
