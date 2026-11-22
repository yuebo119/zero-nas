// 备份恢复类型定义

import type { Pagination } from './file';

export type BackupType = 'Full' | 'Incremental';
export type BackupStatus = 'Pending' | 'Running' | 'Completed' | 'Failed' | 'Cancelled';
export type RestoreStatus = 'Pending' | 'Running' | 'Completed' | 'Failed' | 'Cancelled';
export type ScheduleFrequency = 'Hourly' | 'Daily' | 'Weekly' | 'Monthly';

export interface BackupSchedule {
  frequency: ScheduleFrequency;
  hour: number;
  minute: number;
  dayOfWeek?: number; // 0-6, Sunday = 0
  dayOfMonth?: number; // 1-31
}

export interface BackupPlan {
  id: string;
  name: string;
  sourcePath: string;
  destinationPath: string;
  type: BackupType;
  schedule: BackupSchedule;
  isEnabled: boolean;
  retentionDays: number;
  maxVersions: number;
  lastRunTime: string | null;
  nextRunTime: string | null;
  lastStatus: BackupStatus;
  createdAt: string;
}

export interface CreateBackupPlanRequest {
  name: string;
  sourcePath: string;
  destinationPath: string;
  type: BackupType;
  schedule: BackupSchedule;
  retentionDays: number;
  maxVersions: number;
}

export interface UpdateBackupPlanRequest {
  name?: string;
  sourcePath?: string;
  destinationPath?: string;
  type?: BackupType;
  schedule?: BackupSchedule;
  isEnabled?: boolean;
  retentionDays?: number;
  maxVersions?: number;
}

export interface BackupHistory {
  id: string;
  planId: string;
  planName: string;
  type: BackupType;
  status: BackupStatus;
  startTime: string;
  endTime: string | null;
  totalSize: number;
  fileCount: number;
  errorMessage: string | null;
  backupPath: string;
  // 新增字段 - 需求 4.2
  speed: number;                   // 平均速度（字节/秒）
  peakSpeed: number;               // 峰值速度（字节/秒）
  warningCount: number;            // 警告数量
  errorCount: number;              // 错误数量
}

export interface BackupVersion {
  id: string;
  planId: string;
  versionNumber: number;
  createdAt: string;
  size: number;
  fileCount: number;
  path: string;
  isIncremental: boolean;
  // 新增字段 - 需求 5.2
  parentVersionId: string | null;  // 父版本ID（增量备份）
  changesSummary: {
    addedFiles: number;
    modifiedFiles: number;
    deletedFiles: number;
  };
}

export interface RestoreRequest {
  backupId: string;
  targetPath?: string;
  overwriteExisting: boolean;
  selectedFiles?: string[];
}

export interface RestoreProgress {
  taskId: string;
  status: RestoreStatus;
  totalFiles: number;
  processedFiles: number;
  totalSize: number;
  processedSize: number;
  progress: number;
  currentFile: string | null;
  errorMessage: string | null;
}

export interface BackupStats {
  totalPlans: number;
  activePlans: number;
  totalBackups: number;
  totalBackupSize: number;
  successfulBackups: number;
  failedBackups: number;
  lastBackupTime: string | null;
  nextScheduledBackup: string | null;
  // 新增字段 - 需求 1.3
  successRate: number;           // 成功率百分比
  storageUsed: number;           // 已使用存储空间
  storageAvailable: number;      // 可用存储空间
}


// ============================================
// 备份恢复增强功能类型定义
// ============================================

/**
 * 备份进度信息
 * 用于实时显示备份任务的执行进度
 * 需求: 3.2
 */
export interface BackupProgress {
  taskId: string;
  planId: string;
  status: BackupStatus;
  totalFiles: number;
  processedFiles: number;
  totalSize: number;
  processedSize: number;
  progress: number;              // 0-100 百分比
  currentFile: string | null;
  speed: number;                 // 字节/秒
  estimatedTimeRemaining: number; // 秒
  startTime: string;
  errors: string[];
}

/**
 * 执行日志条目
 * 记录备份/恢复操作的详细步骤和事件
 * 需求: 4.2
 */
export interface ExecutionLogEntry {
  id: string;
  taskId: string;
  timestamp: string;
  level: 'info' | 'warning' | 'error';
  message: string;
  details: string | null;
}

/**
 * 执行日志级别类型
 */
export type ExecutionLogLevel = 'info' | 'warning' | 'error';

/**
 * 健康检查项
 * 单个健康检查的结果
 * 需求: 7.1
 */
export interface HealthCheck {
  name: string;
  status: 'pass' | 'warning' | 'fail';
  message: string;
  suggestion?: string;
}

/**
 * 健康检查状态类型
 */
export type HealthCheckStatus = 'pass' | 'warning' | 'fail';

/**
 * 整体健康状态
 * 表示备份系统的整体运行状况
 * 需求: 7.1
 */
export interface HealthStatus {
  overall: 'healthy' | 'warning' | 'error';
  checks: HealthCheck[];
  lastCheckTime: string;
}

/**
 * 整体健康状态类型
 */
export type OverallHealthStatus = 'healthy' | 'warning' | 'error';

/**
 * 备份文件树节点
 * 用于显示备份内容的文件树结构
 * 需求: 5.2
 */
export interface BackupFileTree {
  name: string;
  path: string;
  type: 'file' | 'directory';
  size: number;
  children?: BackupFileTree[];
}

/**
 * 文件树节点类型
 */
export type FileTreeNodeType = 'file' | 'directory';

/**
 * 版本比较结果
 * 用于比较两个备份版本之间的差异
 * 需求: 5.2
 */
export interface VersionComparison {
  addedFiles: string[];
  removedFiles: string[];
  modifiedFiles: string[];
  addedSize: number;
  removedSize: number;
}

/**
 * 正在执行的任务
 * 用于显示当前正在运行的备份/恢复任务
 * 需求: 7.1
 */
export interface RunningTask {
  taskId: string;
  type: 'backup' | 'restore';
  planName: string;
  progress: number;              // 0-100 百分比
  startTime: string;
}

/**
 * 任务类型
 */
export type TaskType = 'backup' | 'restore';

/**
 * 计划详情数据
 * 用于详情面板显示
 */
export interface PlanDetailData {
  plan: BackupPlan;
  recentHistory: BackupHistory[];  // 最近5次执行
  versions: BackupVersion[];       // 所有版本
  nextRunTime: string | null;
}

/**
 * 恢复选项
 * 用于增强版恢复对话框
 */
export interface RestoreOptions {
  backupId: string;
  versionId?: string;
  targetPath?: string;
  selectedPaths: string[];
  conflictResolution: 'overwrite' | 'skip' | 'rename';
}

/**
 * 冲突解决策略类型
 */
export type ConflictResolution = 'overwrite' | 'skip' | 'rename';

/**
 * 健康检查摘要
 */
export interface HealthSummary {
  passCount: number;
  warningCount: number;
  failCount: number;
  totalCount: number;
}

/**
 * 备份历史分页响应（后端 GET /backup/history 返回 PagedResult）
 */
export interface BackupHistoryResponse {
  items: BackupHistory[];
  pagination: Pagination;
}

/**
 * 备份计划分页响应（后端 GET /backup/plans 返回 PagedResult）
 */
export interface BackupPlansResponse {
  items: BackupPlan[];
  pagination: Pagination;
}

/**
 * 执行日志分页响应（后端 GET /backup/tasks/{taskId}/logs 返回 PagedResult）
 */
export interface ExecutionLogsResponse {
  items: ExecutionLogEntry[];
  pagination: Pagination;
}
