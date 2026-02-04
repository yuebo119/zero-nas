// 下载中心相关 Hooks

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';
import type {
  DownloadStats,
  DownloadTask,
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
    queryFn: async (): Promise<DownloadStats> => {
      const response = await api.get<DownloadStats>('/downloads/stats');
      // 后端直接返回数据，不是 ApiResponse 包装
      return response.data;
    },
    refetchInterval: 1000, // 每秒刷新，实时显示下载速度
  });
}

// 获取下载任务列表
export function useDownloadTasks(status?: DownloadStatus) {
  return useQuery({
    queryKey: [...DOWNLOAD_KEYS.tasks, { status }],
    queryFn: async (): Promise<DownloadTask[]> => {
      const response = await api.get<DownloadTask[]>('/downloads', {
        params: status ? { status } : undefined,
      });
      // 后端直接返回数据，不是 ApiResponse 包装
      return response.data;
    },
    // 下载中的任务每秒刷新，其他状态每 3 秒刷新
    refetchInterval: status === 'Downloading' || !status ? 1000 : 3000,
  });
}

// 获取下载任务详情
export function useDownloadTask(id: string) {
  return useQuery({
    queryKey: DOWNLOAD_KEYS.task(id),
    queryFn: async (): Promise<DownloadTask> => {
      const response = await api.get<DownloadTask>(`/downloads/${id}`);
      return response.data;
    },
    enabled: !!id,
    refetchInterval: 1 * 1000, // 每秒刷新
  });
}

// 创建下载任务
export function useCreateDownload() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (request: CreateDownloadRequest): Promise<DownloadOperationResult> => {
      const response = await api.post<DownloadOperationResult>('/downloads', request);
      return response.data;
    },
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
    mutationFn: async (id: string): Promise<DownloadOperationResult> => {
      const response = await api.put<DownloadOperationResult>(`/downloads/${id}/pause`);
      return response.data;
    },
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
    mutationFn: async (id: string): Promise<DownloadOperationResult> => {
      const response = await api.put<DownloadOperationResult>(`/downloads/${id}/resume`);
      return response.data;
    },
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
    mutationFn: async (id: string): Promise<DownloadOperationResult> => {
      const response = await api.put<DownloadOperationResult>(`/downloads/${id}/cancel`);
      return response.data;
    },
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
    mutationFn: async (id: string): Promise<DownloadOperationResult> => {
      const response = await api.put<DownloadOperationResult>(`/downloads/${id}/retry`);
      return response.data;
    },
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
    mutationFn: async ({ id, deleteFile = false }: { id: string; deleteFile?: boolean }): Promise<DownloadOperationResult> => {
      const response = await api.delete<DownloadOperationResult>(`/downloads/${id}`, {
        params: { deleteFile },
      });
      return response.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOWNLOAD_KEYS.tasks });
      queryClient.invalidateQueries({ queryKey: DOWNLOAD_KEYS.stats });
    },
  });
}
