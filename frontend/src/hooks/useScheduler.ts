/**
 * 计划任务管理 Hooks
 * 提供 Hangfire 定时任务的查询、触发、移除、暂停/恢复、修改 cron、执行历史功能
 */

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { get, post, put } from '@/lib/api';
import type { RecurringJobInfo, JobExecution } from '@/types/scheduler';

const SCHEDULER_KEYS = {
  all: ['scheduler'] as const,
  jobs: () => [...SCHEDULER_KEYS.all, 'jobs'] as const,
  history: (jobId: string) => [...SCHEDULER_KEYS.all, 'history', jobId] as const,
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

/** 暂停定时任务（重启后仍保持暂停） */
export function usePauseJob() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (jobId: string) => post<string>(`/scheduler/jobs/${jobId}/pause`),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SCHEDULER_KEYS.jobs() });
    },
  });
}

/** 恢复被暂停的定时任务 */
export function useResumeJob() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (jobId: string) => post<string>(`/scheduler/jobs/${jobId}/resume`),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SCHEDULER_KEYS.jobs() });
    },
  });
}

/** 修改定时任务的 cron */
export function useUpdateJobCron() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ jobId, cron }: { jobId: string; cron: string }) =>
      put<string>(`/scheduler/jobs/${jobId}/cron`, { cron }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SCHEDULER_KEYS.jobs() });
    },
  });
}

/** 获取任务执行历史 */
export function useJobHistory(jobId: string | null) {
  return useQuery({
    queryKey: SCHEDULER_KEYS.history(jobId ?? ''),
    queryFn: () => get<JobExecution[]>(`/scheduler/jobs/${jobId}/history`, { limit: 10 }),
    enabled: !!jobId,
  });
}
