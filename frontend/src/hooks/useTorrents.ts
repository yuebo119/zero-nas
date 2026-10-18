'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';

/** BT 任务（对应后端 TorrentTaskDto） */
export interface TorrentTask {
  taskId: string;
  name: string;
  state: string;
  progress: number;
  downloadSpeed: number;
  uploadSpeed: number;
  totalSize: number;
  downloadedSize: number;
  savePath: string;
}

const TORRENT_KEYS = {
  all: ['torrents'] as const,
};

/** 任务列表（5 秒轮询，有下载中的任务时才轮询） */
export function useTorrentTasks() {
  return useQuery({
    queryKey: TORRENT_KEYS.all,
    queryFn: async (): Promise<TorrentTask[]> => {
      const response = await api.get<{ data: TorrentTask[] }>('/torrents');
      return response.data.data ?? [];
    },
    refetchInterval: (query) => {
      const tasks = query.state.data as TorrentTask[] | undefined;
      const hasActive = tasks?.some(
        (task) => !task.state.toLowerCase().includes('stopped') && task.progress < 1
      );
      return hasActive ? 5000 : false;
    },
  });
}

/** 添加磁力链接 */
export function useAddMagnet() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (magnetLink: string): Promise<{ taskId: string }> => {
      const response = await api.post<{ data: { taskId: string } }>('/torrents/magnet', { magnetLink });
      return response.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: TORRENT_KEYS.all });
    },
  });
}

/** 添加种子文件（file 为服务端可访问路径） */
export function useAddTorrentFile() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (file: string): Promise<{ taskId: string }> => {
      const response = await api.post<{ data: { taskId: string } }>('/torrents/file', { file });
      return response.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: TORRENT_KEYS.all });
    },
  });
}

/** 暂停 */
export function usePauseTorrent() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (taskId: string) => {
      await api.post(`/torrents/${taskId}/pause`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: TORRENT_KEYS.all });
    },
  });
}

/** 恢复 */
export function useResumeTorrent() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (taskId: string) => {
      await api.post(`/torrents/${taskId}/resume`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: TORRENT_KEYS.all });
    },
  });
}

/** 移除（deleteData 同时删除已下载文件） */
export function useRemoveTorrent() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async ({ taskId, deleteData }: { taskId: string; deleteData: boolean }) => {
      await api.delete(`/torrents/${taskId}`, { params: { deleteData } });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: TORRENT_KEYS.all });
    },
  });
}
