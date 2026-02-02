// 备份恢复类型定义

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
}
