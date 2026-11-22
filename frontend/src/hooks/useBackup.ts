'use client';

// 备份恢复 Hook

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';
import type {
  BackupPlan,
  BackupHistory,
  BackupHistoryResponse,
  BackupPlansResponse,
  BackupVersion,
  BackupStats,
  RestoreProgress,
  CreateBackupPlanRequest,
  UpdateBackupPlanRequest,
  RestoreRequest,
  ExecutionLogEntry,
  ExecutionLogsResponse,
  BackupFileTree,
  VersionComparison,
} from '@/types/backup';

// 查询键
const BACKUP_KEYS = {
  plans: ['backup', 'plans'] as const,
  plan: (id: string) => ['backup', 'plans', id] as const,
  history: (planId?: string) => ['backup', 'history', planId] as const,
  versions: (planId: string) => ['backup', 'versions', planId] as const,
  stats: ['backup', 'stats'] as const,
  restoreProgress: (taskId: string) => ['backup', 'restore', taskId] as const,
  executionLogs: (taskId: string, level?: string) => ['backup', 'logs', taskId, level] as const,
};

// 获取备份计划列表
export function useBackupPlans(page = 1, pageSize = 20) {
  return useQuery({
    queryKey: [...BACKUP_KEYS.plans, page, pageSize],
    queryFn: async () => {
      const response = await api.get<{ data: BackupPlansResponse }>('/backup/plans', {
        params: { page, pageSize },
      });
      return response.data.data;
    },
  });
}

// 获取单个备份计划
export function useBackupPlan(id: string) {
  return useQuery({
    queryKey: BACKUP_KEYS.plan(id),
    queryFn: async () => {
      const response = await api.get<{ data: BackupPlan }>(`/backup/plans/${id}`);
      return response.data.data;
    },
    enabled: !!id,
  });
}

// 创建备份计划
export function useCreateBackupPlan() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (request: CreateBackupPlanRequest) => {
      const response = await api.post<{ data: BackupPlan }>('/backup/plans', request);
      return response.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.plans });
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.stats });
    },
  });
}

// 更新备份计划
export function useUpdateBackupPlan() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async ({ id, request }: { id: string; request: UpdateBackupPlanRequest }) => {
      const response = await api.put<{ data: BackupPlan }>(`/backup/plans/${id}`, request);
      return response.data.data;
    },
    onSuccess: (_, { id }) => {
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.plans });
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.plan(id) });
    },
  });
}

// 删除备份计划
export function useDeleteBackupPlan() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/backup/plans/${id}`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.plans });
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.stats });
    },
  });
}

// 切换备份计划状态
export function useToggleBackupPlan() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async ({ id, enabled }: { id: string; enabled: boolean }) => {
      const response = await api.post<{ data: BackupPlan }>(`/backup/plans/${id}/toggle?enabled=${enabled}`);
      return response.data.data;
    },
    onSuccess: (_, { id }) => {
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.plans });
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.plan(id) });
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.stats });
    },
  });
}

// 立即执行备份
export function useRunBackup() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (planId: string) => {
      const response = await api.post<{ data: BackupHistory }>(`/backup/plans/${planId}/run`);
      return response.data.data;
    },
    onSuccess: (_, planId) => {
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.plans });
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.plan(planId) });
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.history() });
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.stats });
    },
  });
}

// 获取备份历史
export function useBackupHistory(planId?: string, page = 1, pageSize = 20) {
  return useQuery({
    queryKey: [...BACKUP_KEYS.history(planId), page, pageSize],
    queryFn: async () => {
      const params = new URLSearchParams();
      if (planId) params.append('planId', planId);
      params.append('page', page.toString());
      params.append('pageSize', pageSize.toString());

      const response = await api.get<{ data: BackupHistoryResponse }>(`/backup/history?${params}`);
      return response.data.data;
    },
  });
}

// 删除备份历史
export function useDeleteBackupHistory() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async ({ id, deleteFiles = false }: { id: string; deleteFiles?: boolean }) => {
      await api.delete(`/backup/history/${id}?deleteFiles=${deleteFiles}`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.history() });
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.stats });
    },
  });
}

// 获取备份版本
export function useBackupVersions(planId: string) {
  return useQuery({
    queryKey: BACKUP_KEYS.versions(planId),
    queryFn: async () => {
      const response = await api.get<{ data: BackupVersion[] }>(`/backup/plans/${planId}/versions`);
      return response.data.data;
    },
    enabled: !!planId,
  });
}

// ============================================
// 版本管理相关 Hooks
// 需求: 5.1, 5.3, 5.4, 5.5
// ============================================

/**
 * 获取版本文件树
 * 
 * @param versionId - 版本 ID
 * @returns 文件树数据
 * 
 * 需求: 5.1
 */
export function useVersionFiles(versionId: string) {
  return useQuery({
    queryKey: [...BACKUP_KEYS.versions(''), 'files', versionId],
    queryFn: async () => {
      const response = await api.get<{ data: BackupFileTree }>(`/backup/versions/${versionId}/files`);
      return response.data.data;
    },
    enabled: !!versionId,
  });
}

/**
 * 删除备份版本
 * 
 * @returns mutation 对象
 * 
 * 需求: 5.4
 */
export function useDeleteVersion() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (versionId: string) => {
      await api.delete(`/backup/versions/${versionId}`);
    },
    onSuccess: () => {
      // 使所有版本相关的查询失效
      queryClient.invalidateQueries({ queryKey: ['backup', 'versions'] });
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.history() });
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.stats });
    },
  });
}

/**
 * 比较两个版本
 * 
 * @returns mutation 对象
 * 
 * 需求: 5.5
 */
export function useCompareVersions() {
  return useMutation({
    mutationFn: async ({ versionId1, versionId2 }: { versionId1: string; versionId2: string }) => {
      const response = await api.get<{ data: VersionComparison }>(
        `/backup/versions/compare?v1=${versionId1}&v2=${versionId2}`
      );
      return response.data.data;
    },
  });
}

// 恢复备份
export function useRestoreBackup() {
  return useMutation({
    mutationFn: async (request: RestoreRequest) => {
      const response = await api.post<{ data: RestoreProgress }>('/backup/restore', request);
      return response.data.data;
    },
  });
}

// 获取恢复进度
export function useRestoreProgress(taskId: string, enabled = true) {
  return useQuery({
    queryKey: BACKUP_KEYS.restoreProgress(taskId),
    queryFn: async () => {
      const response = await api.get<{ data: RestoreProgress }>(`/backup/restore/${taskId}/progress`);
      return response.data.data;
    },
    enabled: enabled && !!taskId,
    refetchInterval: (query) => {
      if (query.state.data?.status === 'Running') return 1000;
      return false;
    },
  });
}

// 取消恢复
export function useCancelRestore() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (taskId: string) => {
      await api.post(`/backup/restore/${taskId}/cancel`);
    },
    onSuccess: (_, taskId) => {
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.restoreProgress(taskId) });
    },
  });
}

// 获取备份统计
export function useBackupStats() {
  return useQuery({
    queryKey: BACKUP_KEYS.stats,
    queryFn: async () => {
      const response = await api.get<{ data: BackupStats }>('/backup/stats');
      return response.data.data;
    },
  });
}

// ============================================
// 执行日志相关 Hooks
// 需求: 4.1, 4.5
// ============================================

/**
 * 执行日志统计 DTO
 */
interface ExecutionLogStats {
  infoCount: number;
  warningCount: number;
  errorCount: number;
  totalCount: number;
}

/**
 * 获取执行日志
 * 
 * @param taskId - 任务 ID
 * @param level - 日志级别筛选（可选：info/warning/error）
 * @param options - 查询选项
 * @returns 执行日志列表
 * 
 * 需求: 4.1
 */
export function useExecutionLogs(
  taskId: string,
  level?: string,
  options?: {
    enabled?: boolean;
    refetchInterval?: number | false;
    page?: number;
    pageSize?: number;
  }
) {
  const page = options?.page ?? 1;
  const pageSize = options?.pageSize ?? 20;
  return useQuery({
    queryKey: [...BACKUP_KEYS.executionLogs(taskId, level), page, pageSize],
    queryFn: async () => {
      const params = new URLSearchParams();
      if (level) params.append('level', level);
      params.append('page', page.toString());
      params.append('pageSize', pageSize.toString());

      const url = `/backup/tasks/${taskId}/logs?${params}`;
      const response = await api.get<{ data: ExecutionLogsResponse }>(url);
      return response.data.data;
    },
    enabled: options?.enabled !== false && !!taskId,
    refetchInterval: options?.refetchInterval,
  });
}

/**
 * 获取执行日志统计
 * 
 * @param taskId - 任务 ID
 * @returns 日志统计信息
 * 
 * 需求: 4.1
 */
export function useExecutionLogStats(taskId: string) {
  return useQuery({
    queryKey: [...BACKUP_KEYS.executionLogs(taskId), 'stats'],
    queryFn: async () => {
      const response = await api.get<{ data: ExecutionLogStats }>(
        `/backup/tasks/${taskId}/logs/stats`
      );
      return response.data.data;
    },
    enabled: !!taskId,
  });
}

/**
 * 导出执行日志
 * 
 * 将执行日志导出为 UTF-8 编码的文本文件。
 * 
 * @returns mutation 对象
 * 
 * 需求: 4.5
 */
export function useExportExecutionLogs() {
  return useMutation({
    mutationFn: async (taskId: string) => {
      const response = await api.get(`/backup/tasks/${taskId}/logs/export`, {
        responseType: 'blob',
        timeout: 0,
      });
      
      // 从响应头获取文件名，或使用默认文件名
      const contentDisposition = response.headers['content-disposition'];
      let fileName = `execution-log-${taskId}.txt`;
      
      if (contentDisposition) {
        const fileNameMatch = contentDisposition.match(/filename[^;=\n]*=((['"]).*?\2|[^;\n]*)/);
        if (fileNameMatch && fileNameMatch[1]) {
          fileName = fileNameMatch[1].replace(/['"]/g, '');
        }
      }
      
      // 创建下载链接
      const blob = new Blob([response.data], { type: 'text/plain; charset=utf-8' });
      const url = window.URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = url;
      link.download = fileName;
      document.body.appendChild(link);
      link.click();
      document.body.removeChild(link);
      window.URL.revokeObjectURL(url);
      
      return { success: true, fileName };
    },
  });
}


// ============================================
// 健康检查相关 Hooks
// 需求: 7.1, 7.6
// ============================================

import type { HealthStatus, RunningTask, BackupProgress } from '@/types/backup';

/**
 * 健康检查查询键
 */
const HEALTH_KEYS = {
  status: ['backup', 'health'] as const,
  runningTasks: ['backup', 'tasks', 'running'] as const,
  taskProgress: (taskId: string) => ['backup', 'tasks', taskId, 'progress'] as const,
};

/**
 * 获取备份系统健康状态
 * 
 * @returns 健康状态数据
 * 
 * 需求: 7.1
 */
export function useHealthStatus() {
  return useQuery({
    queryKey: HEALTH_KEYS.status,
    queryFn: async () => {
      const response = await api.get<{ data: HealthStatus }>('/backup/health');
      return response.data.data;
    },
    // 每 5 分钟自动刷新
    refetchInterval: 5 * 60 * 1000,
    // 窗口聚焦时刷新
    refetchOnWindowFocus: true,
  });
}

/**
 * 执行健康检查
 * 
 * @returns mutation 对象
 * 
 * 需求: 7.6
 */
export function useRunHealthCheck() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async () => {
      const response = await api.post<{ data: HealthStatus }>('/backup/health/check');
      return response.data.data;
    },
    onSuccess: (data) => {
      // 更新缓存的健康状态
      queryClient.setQueryData(HEALTH_KEYS.status, data);
    },
  });
}

// ============================================
// 运行中任务相关 Hooks
// 需求: 8.3, 8.4
// ============================================

/**
 * 获取运行中的备份任务
 * 
 * @returns 运行中任务列表
 * 
 * 需求: 8.3
 */
export function useRunningTasks() {
  return useQuery({
    queryKey: HEALTH_KEYS.runningTasks,
    queryFn: async () => {
      const response = await api.get<{ data: RunningTask[] }>('/backup/tasks/running');
      return response.data.data;
    },
    // 每 5 秒自动刷新
    refetchInterval: 5000,
  });
}

/**
 * 获取备份任务进度
 * 
 * @param taskId - 任务 ID
 * @param enabled - 是否启用查询
 * @returns 任务进度数据
 * 
 * 需求: 3.1
 */
export function useBackupTaskProgress(taskId: string, enabled = true) {
  return useQuery({
    queryKey: HEALTH_KEYS.taskProgress(taskId),
    queryFn: async () => {
      const response = await api.get<{ data: BackupProgress }>(`/backup/tasks/${taskId}/progress`);
      return response.data.data;
    },
    enabled: enabled && !!taskId,
    // 运行中时每秒刷新
    refetchInterval: (query) => {
      if (query.state.data?.status === 'Running') return 1000;
      return false;
    },
  });
}

/**
 * 取消备份任务
 * 
 * @returns mutation 对象
 * 
 * 需求: 8.1
 */
export function useCancelBackupTask() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (taskId: string) => {
      await api.post(`/backup/tasks/${taskId}/cancel`);
    },
    onSuccess: (_, taskId) => {
      // 使相关查询失效
      queryClient.invalidateQueries({ queryKey: HEALTH_KEYS.runningTasks });
      queryClient.invalidateQueries({ queryKey: HEALTH_KEYS.taskProgress(taskId) });
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.history() });
      queryClient.invalidateQueries({ queryKey: BACKUP_KEYS.stats });
    },
  });
}
