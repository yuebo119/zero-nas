'use client';

// 备份恢复 Hook

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';
import type {
  BackupPlan,
  BackupHistory,
  BackupVersion,
  BackupStats,
  RestoreProgress,
  CreateBackupPlanRequest,
  UpdateBackupPlanRequest,
  RestoreRequest,
} from '@/types/backup';

// 查询键
const BACKUP_KEYS = {
  plans: ['backup', 'plans'] as const,
  plan: (id: string) => ['backup', 'plans', id] as const,
  history: (planId?: string) => ['backup', 'history', planId] as const,
  versions: (planId: string) => ['backup', 'versions', planId] as const,
  stats: ['backup', 'stats'] as const,
  restoreProgress: (taskId: string) => ['backup', 'restore', taskId] as const,
};

// 获取备份计划列表
export function useBackupPlans() {
  return useQuery({
    queryKey: BACKUP_KEYS.plans,
    queryFn: async () => {
      const response = await api.get<{ data: BackupPlan[] }>('/backup/plans');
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
      
      const response = await api.get<{ data: BackupHistory[] }>(`/backup/history?${params}`);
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
