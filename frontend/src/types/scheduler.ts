/**
 * 计划任务类型定义
 */

/** 定时任务响应 */
export interface RecurringJobInfo {
  id: string;
  displayName: string;
  description: string;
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
}

/** 任务分类 */
export type JobCategory = 'all' | 'system' | 'ai' | 'storage' | 'security';
