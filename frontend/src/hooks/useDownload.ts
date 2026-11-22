// 下载中心相关 Hooks

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { get, post, put, del } from '@/lib/api';
import type {
  DownloadStats,
  DownloadTask,
  DownloadTasksResponse,
  DownloadStatus,
  CreateDownloadRequest,
  DownloadOperationResult,
} from '@/types/download';

// 查询键
const DOWNLOAD_KEYS = {
  stats: ['downloads', 'stats'] as const,
  tasks: ['downloads', 'tasks'] as const,
  task: (id: string) => ['downloads', 'task', id] as const,
};

// 获取下载统计
export function useDownloadStats() {
  return useQuery({
    queryKey: DOWNLOAD_KEYS.stats,
    queryFn: () => get<DownloadStats>('/downloads/stats'),
    refetchInterval: 1000,
  });
}

// 获取下载任务列表
export function useDownloadTasks(status?: DownloadStatus, page = 1, pageSize = 20) {
  return useQuery({
    queryKey: [...DOWNLOAD_KEYS.tasks, { status, page, pageSize }],
    queryFn: () =>
      get<DownloadTasksResponse>('/downloads', {
        ...(status ? { status } : {}),
        page,
        pageSize,
      }),
    refetchInterval: status === 'Downloading' || !status ? 1000 : 3000,
  });
}

// 获取下载任务详情
export function useDownloadTask(id: string) {
  return useQuery({
    queryKey: DOWNLOAD_KEYS.task(id),
    queryFn: () => get<DownloadTask>(`/downloads/${id}`),
    enabled: !!id,
    refetchInterval: 1000,
  });
}

// 创建下载任务
export function useCreateDownload() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: (request: CreateDownloadRequest) => post<DownloadOperationResult>('/downloads', request),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOWNLOAD_KEYS.tasks });
      queryClient.invalidateQueries({ queryKey: DOWNLOAD_KEYS.stats });
    },
  });
}

// 暂停下载
export function usePauseDownload() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: (id: string) => put<DownloadOperationResult>(`/downloads/${id}/pause`),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOWNLOAD_KEYS.tasks });
      queryClient.invalidateQueries({ queryKey: DOWNLOAD_KEYS.stats });
    },
  });
}

// 恢复下载
export function useResumeDownload() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: (id: string) => put<DownloadOperationResult>(`/downloads/${id}/resume`),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOWNLOAD_KEYS.tasks });
      queryClient.invalidateQueries({ queryKey: DOWNLOAD_KEYS.stats });
    },
  });
}

// 取消下载
export function useCancelDownload() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: (id: string) => put<DownloadOperationResult>(`/downloads/${id}/cancel`),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOWNLOAD_KEYS.tasks });
      queryClient.invalidateQueries({ queryKey: DOWNLOAD_KEYS.stats });
    },
  });
}

// 重试下载
export function useRetryDownload() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: (id: string) => put<DownloadOperationResult>(`/downloads/${id}/retry`),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOWNLOAD_KEYS.tasks });
      queryClient.invalidateQueries({ queryKey: DOWNLOAD_KEYS.stats });
    },
  });
}

// 删除下载
export function useDeleteDownload() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: ({ id, deleteFile = false }: { id: string; deleteFile?: boolean }) =>
      del<DownloadOperationResult>(`/downloads/${id}`, { deleteFile }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOWNLOAD_KEYS.tasks });
      queryClient.invalidateQueries({ queryKey: DOWNLOAD_KEYS.stats });
    },
  });
}
