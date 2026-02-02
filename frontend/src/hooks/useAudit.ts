/**
 * 审计日志 Hook
 * 提供审计日志的查询、导出和管理功能
 */

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';
import type {
  AuditLog,
  AuditLogListResponse,
  AuditLogStats,
  ActionTypeInfo,
  AuditCleanupSettings,
  GetAuditLogsParams,
  ExportAuditLogsParams,
  UpdateCleanupSettingsRequest,
  CleanupResultResponse,
} from '@/types/audit';

// 查询键
const AUDIT_KEYS = {
  all: ['audit'] as const,
  logs: (params: GetAuditLogsParams) => [...AUDIT_KEYS.all, 'logs', params] as const,
  log: (id: string) => [...AUDIT_KEYS.all, 'log', id] as const,
  stats: () => [...AUDIT_KEYS.all, 'stats'] as const,
  actionTypes: () => [...AUDIT_KEYS.all, 'actionTypes'] as const,
  entityTypes: () => [...AUDIT_KEYS.all, 'entityTypes'] as const,
  cleanupSettings: () => [...AUDIT_KEYS.all, 'cleanupSettings'] as const,
};

/**
 * 获取审计日志列表
 */
export function useAuditLogs(params: GetAuditLogsParams = {}) {
  return useQuery({
    queryKey: AUDIT_KEYS.logs(params),
    queryFn: async () => {
      const searchParams = new URLSearchParams();
      
      if (params.userId) searchParams.set('userId', params.userId);
      if (params.action) searchParams.set('action', params.action);
      if (params.entityType) searchParams.set('entityType', params.entityType);
      if (params.startTime) searchParams.set('startTime', params.startTime);
      if (params.endTime) searchParams.set('endTime', params.endTime);
      if (params.search) searchParams.set('search', params.search);
      if (params.page) searchParams.set('page', params.page.toString());
      if (params.pageSize) searchParams.set('pageSize', params.pageSize.toString());

      const queryString = searchParams.toString();
      const url = `/audit/logs${queryString ? `?${queryString}` : ''}`;
      
      const response = await api.get<{ data: AuditLogListResponse }>(url);
      return response.data.data;
    },
  });
}

/**
 * 获取单条审计日志
 */
export function useAuditLog(id: string) {
  return useQuery({
    queryKey: AUDIT_KEYS.log(id),
    queryFn: async () => {
      const response = await api.get<{ data: AuditLog }>(`/audit/logs/${id}`);
      return response.data.data;
    },
    enabled: !!id,
  });
}

/**
 * 获取审计日志统计
 */
export function useAuditStats() {
  return useQuery({
    queryKey: AUDIT_KEYS.stats(),
    queryFn: async () => {
      const response = await api.get<{ data: AuditLogStats }>('/audit/stats');
      return response.data.data;
    },
  });
}

/**
 * 获取操作类型列表
 */
export function useActionTypes() {
  return useQuery({
    queryKey: AUDIT_KEYS.actionTypes(),
    queryFn: async () => {
      const response = await api.get<{ data: ActionTypeInfo[] }>('/audit/action-types');
      return response.data.data;
    },
    staleTime: 1000 * 60 * 60, // 1 小时缓存
  });
}

/**
 * 获取实体类型列表
 */
export function useEntityTypes() {
  return useQuery({
    queryKey: AUDIT_KEYS.entityTypes(),
    queryFn: async () => {
      const response = await api.get<{ data: string[] }>('/audit/entity-types');
      return response.data.data;
    },
    staleTime: 1000 * 60 * 60, // 1 小时缓存
  });
}

/**
 * 获取清理设置
 */
export function useCleanupSettings() {
  return useQuery({
    queryKey: AUDIT_KEYS.cleanupSettings(),
    queryFn: async () => {
      const response = await api.get<{ data: AuditCleanupSettings }>('/audit/cleanup/settings');
      return response.data.data;
    },
  });
}

/**
 * 更新清理设置
 */
export function useUpdateCleanupSettings() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (request: UpdateCleanupSettingsRequest) => {
      const response = await api.put<{ data: AuditCleanupSettings }>(
        '/audit/cleanup/settings',
        request
      );
      return response.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: AUDIT_KEYS.cleanupSettings() });
    },
  });
}

/**
 * 执行日志清理
 */
export function useExecuteCleanup() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (retentionDays?: number) => {
      const url = retentionDays 
        ? `/audit/cleanup?retentionDays=${retentionDays}`
        : '/audit/cleanup';
      const response = await api.post<{ data: CleanupResultResponse }>(url);
      return response.data.data;
    },
    onSuccess: () => {
      // 清理后刷新日志列表和统计
      queryClient.invalidateQueries({ queryKey: AUDIT_KEYS.all });
    },
  });
}

/**
 * 导出审计日志
 */
export function useExportAuditLogs() {
  return useMutation({
    mutationFn: async (params: ExportAuditLogsParams) => {
      const searchParams = new URLSearchParams();
      
      if (params.userId) searchParams.set('userId', params.userId);
      if (params.action) searchParams.set('action', params.action);
      if (params.entityType) searchParams.set('entityType', params.entityType);
      if (params.startTime) searchParams.set('startTime', params.startTime);
      if (params.endTime) searchParams.set('endTime', params.endTime);

      const queryString = searchParams.toString();
      const url = `/audit/logs/export${queryString ? `?${queryString}` : ''}`;
      
      const response = await api.get(url, {
        responseType: 'blob',
      });

      // 创建下载链接
      const blob = new Blob([response.data], { type: 'text/csv;charset=utf-8' });
      const downloadUrl = window.URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = downloadUrl;
      link.download = `audit_logs_${new Date().toISOString().slice(0, 10)}.csv`;
      document.body.appendChild(link);
      link.click();
      document.body.removeChild(link);
      window.URL.revokeObjectURL(downloadUrl);

      return true;
    },
  });
}

/**
 * 格式化操作结果
 */
export function formatResult(result: string): { label: string; variant: 'default' | 'destructive' | 'secondary' } {
  switch (result) {
    case 'success':
      return { label: '成功', variant: 'default' };
    case 'failure':
      return { label: '失败', variant: 'destructive' };
    default:
      return { label: result, variant: 'secondary' };
  }
}

/**
 * 格式化实体类型
 */
export function formatEntityType(entityType: string): string {
  const typeMap: Record<string, string> = {
    User: '用户',
    File: '文件',
    ShareLink: '分享链接',
    Setting: '设置',
    System: '系统',
    AuditLog: '审计日志',
    Media: '媒体',
    AI: 'AI',
    Storage: '存储',
  };
  return typeMap[entityType] || entityType;
}

/**
 * 获取操作类型的图标颜色
 */
export function getActionColor(action: string): string {
  if (action.includes('LOGIN') || action.includes('LOGOUT') || action.includes('REGISTER')) {
    return 'text-blue-500';
  }
  if (action.includes('DELETE') || action.includes('FAILED')) {
    return 'text-red-500';
  }
  if (action.includes('CREATE') || action.includes('UPLOAD')) {
    return 'text-green-500';
  }
  if (action.includes('UPDATE') || action.includes('RENAME') || action.includes('MOVE')) {
    return 'text-yellow-500';
  }
  if (action.includes('DOWNLOAD') || action.includes('ACCESS')) {
    return 'text-purple-500';
  }
  return 'text-gray-500';
}

