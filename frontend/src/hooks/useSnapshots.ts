'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';

/** 快照（对应后端 SnapshotDto） */
export interface Snapshot {
  id: string;
  name: string;
  sourcePath: string;
  snapshotPath: string;
  storageMode: string;
  fileCount: number;
  totalSize: number;
  retentionDays: number;
  expiresAt: string;
  isLocked: boolean;
  lockedUntil: string | null;
  status: string;
  errorMessage: string | null;
  createdAt: string;
}

export interface SnapshotFile {
  path: string;
  size: number;
  lastWriteUtc: string;
}

const SNAPSHOT_KEYS = {
  all: ['snapshots'] as const,
};

/** 快照列表（分页） */
export function useSnapshots(page = 1, pageSize = 20) {
  return useQuery({
    queryKey: [...SNAPSHOT_KEYS.all, page, pageSize] as const,
    queryFn: async () => {
      const response = await api.get<{
        data: { items: Snapshot[]; pagination: { page: number; pageSize: number; total: number; totalPages: number } };
      }>(`/snapshots?page=${page}&pageSize=${pageSize}`);
      return response.data.data;
    },
  });
}

/** 快照文件清单 */
export function useSnapshotFiles(id: string | null) {
  return useQuery({
    queryKey: [...SNAPSHOT_KEYS.all, id, 'files'] as const,
    queryFn: async (): Promise<SnapshotFile[]> => {
      const response = await api.get<{ data: SnapshotFile[] }>(`/snapshots/${id}/files`);
      return response.data.data ?? [];
    },
    enabled: !!id,
  });
}

/** 创建快照 */
export function useCreateSnapshot() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (request: {
      sourcePath: string;
      name?: string;
      retentionDays: number;
      lockDays?: number;
    }): Promise<Snapshot> => {
      const response = await api.post<{ data: Snapshot }>('/snapshots', request);
      return response.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SNAPSHOT_KEYS.all });
    },
  });
}

/** WORM 锁定（lockDays 为 null 表示永久） */
export function useLockSnapshot() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async ({ id, lockDays }: { id: string; lockDays: number | null }) => {
      await api.post(`/snapshots/${id}/lock`, null, { params: { lockDays } });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SNAPSHOT_KEYS.all });
    },
  });
}

/** 解锁 */
export function useUnlockSnapshot() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/snapshots/${id}/unlock`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SNAPSHOT_KEYS.all });
    },
  });
}

/** 从快照恢复（targetPath 为空则回源目录） */
export function useRestoreSnapshot() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async ({ id, targetPath }: { id: string; targetPath?: string }) => {
      const response = await api.post<{
        data: { restoredFiles: number; restoredSize: number; targetPath: string };
      }>(`/snapshots/${id}/restore`, { targetPath });
      return response.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SNAPSHOT_KEYS.all });
    },
  });
}

/** 删除快照（锁定中拒绝） */
export function useDeleteSnapshot() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/snapshots/${id}`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SNAPSHOT_KEYS.all });
    },
  });
}

/** 冷热分布报告 */
export interface TemperatureBucket {
  fileCount: number;
  totalSize: number;
}

export interface StorageTemperature {
  hot: TemperatureBucket;
  warm: TemperatureBucket;
  cold: TemperatureBucket;
  totalSize: number;
}

export function useStorageTemperature() {
  return useQuery({
    queryKey: ['storage', 'temperature'] as const,
    queryFn: async (): Promise<StorageTemperature> => {
      const response = await api.get<{ data: StorageTemperature }>('/storage/temperature');
      return response.data.data;
    },
  });
}
