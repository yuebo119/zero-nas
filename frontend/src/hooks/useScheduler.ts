/**
 * 计划任务管理 Hooks
 * 提供 Hangfire 定时任务的查询、触发、移除功能
 */

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { get, post } from '@/lib/api';
import type { RecurringJobInfo } from '@/types/scheduler';

const SCHEDULER_KEYS = {
  all: ['scheduler'] as const,
  jobs: () => [...SCHEDULER_KEYS.all, 'jobs'] as const,
};

/** 获取所有定时任务 */
export function useRecurringJobs() {
  return useQuery({
    queryKey: SCHEDULER_KEYS.jobs(),
    queryFn: () => get<RecurringJobInfo[]>('/scheduler/jobs'),
    refetchInterval: 10_000,
  });
}

/** 立即触发定时任务 */
export function useTriggerJob() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (jobId: string) => post<string>(`/scheduler/jobs/${jobId}/trigger`),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SCHEDULER_KEYS.jobs() });
    },
  });
}

/** 移除定时任务 */
export function useRemoveJob() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (jobId: string) => post<string>(`/scheduler/jobs/${jobId}/remove`),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SCHEDULER_KEYS.jobs() });
    },
  });
}
