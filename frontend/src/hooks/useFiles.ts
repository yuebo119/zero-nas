'use client';

import { useCallback } from 'react';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';
import { parseContentDispositionFileName } from '@/lib/content-disposition';
import { useFileStore } from '@/stores/fileStore';
import type { FileItem, FileListResponse, SyncRequest, SyncStartResponse, SyncStatusResponse, BatchOperationResult } from '@/types/file';

/**
 * 文件管理相关的自定义 Hook
 * 提供文件列表、上传、下载、删除等功能
 */

export interface GetFilesParams {
  folderId?: string | null;
  search?: string;
  type?: string;
  sortBy?: 'name' | 'size' | 'createdAt' | 'updatedAt';
  sortOrder?: 'asc' | 'desc';
  page?: number;
  pageSize?: number;
}

interface CreateFolderParams {
  name: string;
  parentId?: string | null;
}

interface RenameParams {
  id: string;
  newName: string;
}

interface MoveParams {
  itemIds: string[];
  targetFolderId: string | null;
}

interface CopyParams {
  itemIds: string[];
  targetFolderId: string | null;
}

interface BatchDeleteParams {
  ids: string[];
  permanent?: boolean;
}

interface BatchMoveParams {
  fileIds: string[];
  targetFolderId: string | null;
}

interface BatchCopyParams {
  fileIds: string[];
  targetFolderId: string | null;
}

// 查询键
const QUERY_KEYS = {
  files: (params: GetFilesParams) => ['files', params] as const,
  file: (id: string) => ['file', id] as const,
};

/**
 * 文件管理 Hook
 * @param params - 获取文件列表的参数
 */
export function useFiles(params: GetFilesParams = {}) {
  const queryClient = useQueryClient();
  const {
    setCurrentFolder,
    setFiles,
    setBreadcrumbs,
    clearSelection,
    selectFile,
    setLoading,
  } = useFileStore();

  // 获取文件列表
  const filesQuery = useQuery({
    queryKey: QUERY_KEYS.files(params),
    queryFn: async ({ signal }): Promise<FileListResponse> => {
      setLoading(true);
      try {
        // 构建查询参数
        const queryParams: Record<string, string | number | undefined> = {};
        if (params.folderId) queryParams.folderId = params.folderId;
        if (params.search) queryParams.search = params.search;
        if (params.type) queryParams.type = params.type;
        if (params.sortBy) queryParams.sortBy = params.sortBy;
        if (params.sortOrder) queryParams.sortOrder = params.sortOrder;
        if (params.page) queryParams.page = params.page;
        if (params.pageSize) queryParams.pageSize = params.pageSize;

        const response = await api.get<{ data: FileListResponse }>('/files', {
          params: queryParams,
          signal, // 传播 AbortSignal，切换文件夹时自动取消旧请求
        });
        const data = response.data.data;

        // 更新 store 状态
        setFiles(data.items);
        setBreadcrumbs(data.breadcrumbs);

        return data;
      } finally {
        setLoading(false);
      }
    },
    staleTime: 30000, // 30 秒内数据视为新鲜
  });

  // 创建文件夹
  const createFolderMutation = useMutation({
    mutationFn: async (data: CreateFolderParams): Promise<FileItem> => {
      const response = await api.post<{ data: FileItem }>('/files/folder', {
        name: data.name,
        parentId: data.parentId || null,
      });
      return response.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['files'] });
    },
  });

  // 重命名文件/文件夹
  const renameMutation = useMutation({
    mutationFn: async ({ id, newName }: RenameParams): Promise<FileItem> => {
      const response = await api.put<{ data: FileItem }>(`/files/${id}/rename`, {
        newName,
      });
      return response.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['files'] });
    },
  });

  // 移动文件/文件夹
  const moveMutation = useMutation({
    mutationFn: async ({ itemIds, targetFolderId }: MoveParams): Promise<void> => {
      await api.post('/files/move', {
        itemIds,
        targetFolderId: targetFolderId || null,
      });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['files'] });
      clearSelection();
    },
  });

  // 复制文件/文件夹
  const copyMutation = useMutation({
    mutationFn: async ({ itemIds, targetFolderId }: CopyParams): Promise<void> => {
      await api.post('/files/copy', {
        itemIds,
        targetFolderId: targetFolderId || null,
      });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['files'] });
    },
  });

  // 删除文件/文件夹（移动到回收站）
  const deleteMutation = useMutation({
    mutationFn: async (id: string): Promise<void> => {
      await api.delete(`/files/${id}`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['files'] });
      clearSelection();
    },
  });

  // 永久删除文件/文件夹
  const permanentDeleteMutation = useMutation({
    mutationFn: async (id: string): Promise<void> => {
      await api.delete(`/files/${id}`, { params: { permanent: true } });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['files'] });
      clearSelection();
    },
  });

  // 批量删除文件/文件夹
  const batchDeleteMutation = useMutation({
    mutationFn: async ({ ids, permanent = false }: BatchDeleteParams): Promise<BatchOperationResult> => {
      // 使用批量删除 API
      const response = await api.post<{ data: BatchOperationResult }>('/files/batch-delete', {
        fileIds: ids,
        permanent,
      });
      return response.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['files'] });
      clearSelection();
    },
  });

  // 批量移动文件/文件夹
  const batchMoveMutation = useMutation({
    mutationFn: async ({ fileIds, targetFolderId }: BatchMoveParams): Promise<BatchOperationResult> => {
      const response = await api.post<{ data: BatchOperationResult }>('/files/batch-move', {
        fileIds,
        targetFolderId: targetFolderId || null,
      });
      return response.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['files'] });
      clearSelection();
    },
  });

  // 批量复制文件/文件夹
  const batchCopyMutation = useMutation({
    mutationFn: async ({ fileIds, targetFolderId }: BatchCopyParams): Promise<BatchOperationResult> => {
      const response = await api.post<{ data: BatchOperationResult }>('/files/batch-copy', {
        fileIds,
        targetFolderId: targetFolderId || null,
      });
      return response.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['files'] });
    },
  });

  // 批量下载文件（ZIP 打包）
  const batchDownload = useCallback(async (fileIds: string[], zipFileName?: string) => {
    try {
      const response = await api.post('/files/batch-download', { fileIds }, {
        responseType: 'blob',
        timeout: 0,
      });

      // 文件名优先取后端 Content-Disposition：单文件下载时后端直接返回原文件，
      // 用原名与扩展名；多文件时是「首个项目名 等N项.zip」。
      // 只有响应头缺失时才回退到调用方传的名字或时间戳占位。
      const serverName = parseContentDispositionFileName(
        response.headers?.['content-disposition']
      );

      const url = window.URL.createObjectURL(new Blob([response.data]));
      const link = document.createElement('a');
      link.href = url;
      link.setAttribute('download', serverName || zipFileName || `files-${Date.now()}.zip`);
      document.body.appendChild(link);
      link.click();
      link.remove();
      window.URL.revokeObjectURL(url);
    } catch (error) {
      console.error('批量下载失败:', error);
      throw error;
    }
  }, []);

  // 导航到文件夹
  const navigateToFolder = useCallback(
    (folderId: string | null) => {
      setCurrentFolder(folderId);
      clearSelection();
    },
    [setCurrentFolder, clearSelection]
  );

  // 选择文件
  const selectItem = useCallback(
    (id: string, isMultiSelect = false) => {
      selectFile(id, isMultiSelect);
    },
    [selectFile]
  );

  // 下载文件
  const downloadFile = useCallback(async (id: string, fileName: string) => {
    try {
      const response = await api.get(`/files/${id}/download`, {
        responseType: 'blob',
        timeout: 0,
      });

      // 优先用后端 Content-Disposition 里的原名（RFC 5987 编码），
      // 调用方传的 fileName 只在响应头缺失时兜底，避免前端拼错扩展名。
      const serverName = parseContentDispositionFileName(
        response.headers?.['content-disposition']
      );

      // 创建下载链接
      const url = window.URL.createObjectURL(new Blob([response.data]));
      const link = document.createElement('a');
      link.href = url;
      link.setAttribute('download', serverName || fileName);
      document.body.appendChild(link);
      link.click();
      link.remove();
      window.URL.revokeObjectURL(url);
    } catch (error) {
      console.error('下载文件失败:', error);
      throw error;
    }
  }, []);

  // 启动文件同步
  const startSync = useCallback(async (request?: SyncRequest): Promise<SyncStartResponse> => {
    const response = await api.post<{ data: SyncStartResponse }>('/files/sync', request || {});
    return response.data.data;
  }, []);

  // 获取同步状态
  const getSyncStatus = useCallback(async (taskId: string): Promise<SyncStatusResponse> => {
    const response = await api.get<{ data: SyncStatusResponse }>(`/files/sync/status/${taskId}`);
    return response.data.data;
  }, []);

  return {
    // 查询状态
    files: filesQuery.data?.items ?? [],
    breadcrumbs: filesQuery.data?.breadcrumbs ?? [],
    pagination: filesQuery.data?.pagination,
    isLoading: filesQuery.isLoading,
    isFetching: filesQuery.isFetching,
    isError: filesQuery.isError,
    error: filesQuery.error,

    // 操作方法
    createFolder: createFolderMutation.mutateAsync,
    rename: renameMutation.mutateAsync,
    move: moveMutation.mutateAsync,
    copy: copyMutation.mutateAsync,
    deleteFile: deleteMutation.mutateAsync,
    permanentDelete: permanentDeleteMutation.mutateAsync,
    batchDelete: batchDeleteMutation.mutateAsync,
    batchMove: batchMoveMutation.mutateAsync,
    batchCopy: batchCopyMutation.mutateAsync,
    batchDownload,
    downloadFile,
    navigateToFolder,
    selectItem,
    clearSelection,
    startSync,
    getSyncStatus,

    // 操作状态
    isCreatingFolder: createFolderMutation.isPending,
    isRenaming: renameMutation.isPending,
    isMoving: moveMutation.isPending,
    isCopying: copyMutation.isPending,
    isDeleting: deleteMutation.isPending || batchDeleteMutation.isPending,
    isBatchMoving: batchMoveMutation.isPending,
    isBatchCopying: batchCopyMutation.isPending,

    // 刷新
    refetch: filesQuery.refetch,
  };
}
