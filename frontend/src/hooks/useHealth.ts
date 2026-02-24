'use client';

/**
 * 健康检查 Hook
 * 封装 /health 端点的 TanStack Query 调用
 * 支持 30 秒自动刷新和状态变更检测
 *
 * Validates: Requirements 5.1, 5.2, 5.3
 */

import { useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';
import { useRef, useEffect } from 'react';
import type { HealthCheckData, HealthStatus, StatusChange } from '@/types/health';

/**
 * 健康状态严重程度排序
 * 数值越大表示状态越差
 */
const STATUS_SEVERITY: Record<HealthStatus, number> = {
  Healthy: 0,
  Degraded: 1,
  Unhealthy: 2,
};

/**
 * 健康状态颜色映射
 * Healthy → 绿色, Degraded → 黄色, Unhealthy → 红色
 *
 * @param status - 健康状态值
 * @returns 对应的颜色名称
 */
export function getStatusColor(status: HealthStatus): string {
  switch (status) {
    case 'Healthy':
      return 'green';
    case 'Degraded':
      return 'yellow';
    case 'Unhealthy':
      return 'red';
    default:
      return 'gray';
  }
}

/**
 * 检测状态变更（恶化的组件）
 * 比较前后两个健康检查快照，返回状态恶化的组件列表
 *
 * 仅检测状态恶化（severity 增大）的变更：
 * - Healthy → Degraded
 * - Healthy → Unhealthy
 * - Degraded → Unhealthy
 *
 * 状态恢复（如 Unhealthy → Healthy）不视为需要通知的变更
 *
 * @param prev - 前一次健康检查数据
 * @param current - 当前健康检查数据
 * @returns 状态恶化的组件变更列表
 */
export function detectStatusChanges(
  prev: HealthCheckData | undefined,
  current: HealthCheckData | undefined,
): StatusChange[] {
  if (!prev || !current) return [];

  const changes: StatusChange[] = [];

  for (const [component, entry] of Object.entries(current.entries)) {
    const prevEntry = prev.entries[component];
    if (
      prevEntry &&
      STATUS_SEVERITY[entry.status] > STATUS_SEVERITY[prevEntry.status]
    ) {
      changes.push({
        component,
        previousStatus: prevEntry.status,
        currentStatus: entry.status,
      });
    }
  }

  return changes;
}


/** useHealth Hook 的配置选项 */
export interface UseHealthOptions {
  /** 自动刷新间隔（毫秒），默认 30000（30 秒） */
  interval?: number;
}

/**
 * 健康检查 Hook
 * 使用 TanStack Query 封装 /health 端点调用
 *
 * 特性：
 * - 30 秒自动刷新（可通过 options.interval 自定义）
 * - 15 秒 staleTime，减少不必要的重复请求
 * - 失败时指数退避重试（最多 2 次）
 * - 自动检测状态恶化并返回变更列表
 *
 * @param options - 可选配置
 * @returns 查询结果 + statusChanges + refetch
 */
export function useHealth(options?: UseHealthOptions) {
  const queryClient = useQueryClient();
  const prevDataRef = useRef<HealthCheckData | undefined>(undefined);

  const query = useQuery({
    queryKey: ['health'],
    queryFn: async (): Promise<HealthCheckData> => {
      // 健康检查端点在 /health（不在 /api/v1 下），直接返回数据，不使用 ApiResponse 包装
      // 使用 api 实例（带认证 cookie）+ 绝对 URL 绕过 baseURL
      const baseOrigin = process.env.NEXT_PUBLIC_API_URL?.replace(/\/api\/v1\/?$/, '') || 'http://localhost:5000';
      const response = await api.get<HealthCheckData>(`${baseOrigin}/health`);
      return response.data;
    },
    refetchInterval: options?.interval ?? 30000,
    staleTime: 15000,
    retry: 2,
    retryDelay: (attemptIndex) => Math.min(1000 * 2 ** attemptIndex, 5000),
  });

  // 检测状态变更
  const statusChanges = detectStatusChanges(prevDataRef.current, query.data);

  // 更新前一次数据引用（仅在数据变化时更新）
  useEffect(() => {
    if (query.data) {
      prevDataRef.current = query.data;
    }
  }, [query.data]);

  // 手动刷新函数
  const refetch = () => {
    queryClient.invalidateQueries({ queryKey: ['health'] });
  };

  return {
    ...query,
    statusChanges,
    refetch,
  };
}
