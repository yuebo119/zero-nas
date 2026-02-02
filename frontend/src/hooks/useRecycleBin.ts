'use client';

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';
import type { FileItem, PaginationDto } from '@/types/file';

/**
 * 回收站响应接口
 */
interface RecycleBinResponse {
  items: FileItem[];
  pagination: PaginationDto;
}

/**
 * 回收站查询参数
 */
interface RecycleBinParams {
  page?: number;
  pageSize?: number;
}

// 查询键
const QUERY_KEYS = {
  recycled: (params: RecycleBinParams) => ['files', 'recycled', params] as const,
};

/**
 * 回收站管理 Hook
 * 提供回收站文件列表、恢复、永久删除、清空等功能
 */
export function useRecycleBin(params: RecycleBinParams = {}) {
  const queryClient = useQueryClient();

  // 获取回收站文件列表
  const recycledQuery = useQuery({
    queryKey: QUERY_KEYS.recycled(params),
    queryFn: async (): Promise<RecycleBinResponse> => {
      const queryParams: Record<string, number | undefined> = {};
      if (params.page) queryParams.page = params.page;
      if (params.pageSize) queryParams.pageSize = params.pageSize;

      const response = await api.get<{ data: RecycleBinResponse }>('/files/recycled', {
        params: queryParams,
      });
      return response.data.data;
    },
    staleTime: 30000, // 30 秒内数据视为新鲜
  });

  // 恢复文件
  const restoreMutation = useMutation({
    mutationFn: async (id: string): Promise<FileItem> => {
      const response = await api.post<{ data: FileItem }>(`/files/recycled/${id}/restore`);
      return response.data.data;
    },
    onSuccess: () => {
      // 刷新回收站和文件列表
      queryClient.invalidateQueries({ queryKey: ['files', 'recycled'] });
      queryClient.invalidateQueries({ queryKey: ['files'] });
    },
  });

  // 批量恢复文件
  const batchRestoreMutation = useMutation({
    mutationFn: async (ids: string[]): Promise<void> => {
      await Promise.all(
        ids.map((id) => api.post(`/files/recycled/${id}/restore`))
      );
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['files', 'recycled'] });
      queryClient.invalidateQueries({ queryKey: ['files'] });
    },
  });

  // 永久删除文件
  const permanentDeleteMutation = useMutation({
    mutationFn: async (id: string): Promise<void> => {
      await api.delete(`/files/${id}`, { params: { permanent: true } });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['files', 'recycled'] });
    },
  });

  // 批量永久删除
  const batchPermanentDeleteMutation = useMutation({
    mutationFn: async (ids: string[]): Promise<void> => {
      await Promise.all(
        ids.map((id) => api.delete(`/files/${id}`, { params: { permanent: true } }))
      );
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['files', 'recycled'] });
    },
  });

  // 清空回收站
  const emptyRecycleBinMutation = useMutation({
    mutationFn: async (): Promise<void> => {
      await api.delete('/files/recycled');
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['files', 'recycled'] });
    },
  });

  return {
    // 查询状态
    files: recycledQuery.data?.items ?? [],
    pagination: recycledQuery.data?.pagination,
    isLoading: recycledQuery.isLoading,
    isFetching: recycledQuery.isFetching,
    isError: recycledQuery.isError,
    error: recycledQuery.error,

    // 操作方法
    restore: restoreMutation.mutateAsync,
    batchRestore: batchRestoreMutation.mutateAsync,
    permanentDelete: permanentDeleteMutation.mutateAsync,
    batchPermanentDelete: batchPermanentDeleteMutation.mutateAsync,
    emptyRecycleBin: emptyRecycleBinMutation.mutateAsync,

    // 操作状态
    isRestoring: restoreMutation.isPending || batchRestoreMutation.isPending,
    isDeleting: permanentDeleteMutation.isPending || batchPermanentDeleteMutation.isPending,
    isEmptying: emptyRecycleBinMutation.isPending,

    // 刷新
    refetch: recycledQuery.refetch,
  };
}
