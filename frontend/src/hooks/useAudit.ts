/**
 * 审计日志 Hook
 * 提供审计日志的查询、导出和管理功能
 */

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { api, get, post, put } from '@/lib/api';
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
 * 构建审计日志查询参数（过滤 undefined 值）
 */
function buildAuditParams(params: GetAuditLogsParams): Record<string, unknown> {
  const result: Record<string, unknown> = {};
  if (params.userId) result.userId = params.userId;
  if (params.action) result.action = params.action;
  if (params.entityType) result.entityType = params.entityType;
  if (params.startTime) result.startTime = params.startTime;
  if (params.endTime) result.endTime = params.endTime;
  if (params.search) result.search = params.search;
  if (params.page) result.page = params.page;
  if (params.pageSize) result.pageSize = params.pageSize;
  return result;
}

/**
 * 获取审计日志列表
 */
export function useAuditLogs(params: GetAuditLogsParams = {}) {
  return useQuery({
    queryKey: AUDIT_KEYS.logs(params),
    queryFn: () => get<AuditLogListResponse>('/audit/logs', buildAuditParams(params)),
  });
}

/**
 * 获取单条审计日志
 */
export function useAuditLog(id: string) {
  return useQuery({
    queryKey: AUDIT_KEYS.log(id),
    queryFn: () => get<AuditLog>(`/audit/logs/${id}`),
    enabled: !!id,
  });
}

/**
 * 获取审计日志统计
 */
export function useAuditStats() {
  return useQuery({
    queryKey: AUDIT_KEYS.stats(),
    queryFn: () => get<AuditLogStats>('/audit/stats'),
  });
}

/**
 * 获取操作类型列表
 */
export function useActionTypes() {
  return useQuery({
    queryKey: AUDIT_KEYS.actionTypes(),
    queryFn: () => get<ActionTypeInfo[]>('/audit/action-types'),
    staleTime: 1000 * 60 * 60,
  });
}

/**
 * 获取实体类型列表
 */
export function useEntityTypes() {
  return useQuery({
    queryKey: AUDIT_KEYS.entityTypes(),
    queryFn: () => get<string[]>('/audit/entity-types'),
    staleTime: 1000 * 60 * 60,
  });
}

/**
 * 获取清理设置
 */
export function useCleanupSettings() {
  return useQuery({
    queryKey: AUDIT_KEYS.cleanupSettings(),
    queryFn: () => get<AuditCleanupSettings>('/audit/cleanup/settings'),
  });
}

/**
 * 更新清理设置
 */
export function useUpdateCleanupSettings() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (request: UpdateCleanupSettingsRequest) =>
      put<AuditCleanupSettings>('/audit/cleanup/settings', request),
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
    mutationFn: (retentionDays?: number) => {
      const url = retentionDays
        ? `/audit/cleanup?retentionDays=${retentionDays}`
        : '/audit/cleanup';
      return post<CleanupResultResponse>(url);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: AUDIT_KEYS.all });
    },
  });
}

/**
 * 导出审计日志（blob 下载，保留原始 api 调用）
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

      const response = await api.get(url, { responseType: 'blob', timeout: 0 });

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
 *
 * 传入 t（useTranslations('audit')）时按当前语言输出；
 * 不传则保持中文，兼容既有调用方。
 */
export function formatResult(
  result: string,
  t?: (key: string) => string
): { label: string; variant: 'default' | 'destructive' | 'secondary' } {
  switch (result) {
    case 'success':
      return { label: t ? t('results.success') : '成功', variant: 'default' };
    case 'failure':
      return { label: t ? t('results.failure') : '失败', variant: 'destructive' };
    default:
      return { label: result, variant: 'secondary' };
  }
}

/**
 * 格式化实体类型
 *
 * 传入 t 时按当前语言输出；不传则保持中文兜底。
 */
export function formatEntityType(entityType: string, t?: (key: string) => string): string {
  const fallbackMap: Record<string, string> = {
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

  if (t && fallbackMap[entityType]) {
    const resolved = t(`entityTypes.${entityType}`);
    // next-intl 对缺失 key 返回 key 本身，此时回退中文
    if (resolved !== `entityTypes.${entityType}`) return resolved;
  }

  return fallbackMap[entityType] || entityType;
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

