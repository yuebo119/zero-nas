'use client';

/**
 * 文件夹权限管理 Hook
 * 提供文件夹权限的 CRUD 操作
 * 
 * Requirements: 3.3, 3.7
 */

import { useCallback } from 'react';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { api, ApiResponse } from '@/lib/api';
import { ResourcePermission } from '@/types/user';
import {
  FolderPermission,
  SetFolderPermissionRequest,
  BatchSetFolderPermissionsRequest,
  FolderPermissionRequest,
} from '@/types/permission';

// ============================================================================
// API 函数
// ============================================================================

/**
 * 获取文件夹权限列表
 */
async function fetchFolderPermissions(folderId: string): Promise<FolderPermission[]> {
  const response = await api.get<ApiResponse<FolderPermission[]>>(
    `/permissions/folders/${folderId}`
  );
  if (response.data.success && response.data.data) {
    return response.data.data;
  }
  throw response.data.error || new Error('获取文件夹权限失败');
}

/**
 * 设置文件夹权限
 */
async function setFolderPermission(
  folderId: string,
  request: SetFolderPermissionRequest
): Promise<FolderPermission> {
  const response = await api.post<ApiResponse<FolderPermission>>(
    `/permissions/folders/${folderId}`,
    request
  );
  if (response.data.success && response.data.data) {
    return response.data.data;
  }
  throw response.data.error || new Error('设置文件夹权限失败');
}

/**
 * 移除文件夹权限
 */
async function removeFolderPermission(
  folderId: string,
  userId: string
): Promise<void> {
  const response = await api.delete<ApiResponse<void>>(
    `/permissions/folders/${folderId}/${userId}`
  );
  if (!response.data.success) {
    throw response.data.error || new Error('移除文件夹权限失败');
  }
}

/**
 * 批量设置文件夹权限
 */
async function batchSetFolderPermissions(
  request: BatchSetFolderPermissionsRequest
): Promise<FolderPermission[]> {
  const response = await api.post<ApiResponse<FolderPermission[]>>(
    '/permissions/folders/batch',
    request
  );
  if (response.data.success && response.data.data) {
    return response.data.data;
  }
  throw response.data.error || new Error('批量设置权限失败');
}

/**
 * 检查用户对文件夹的权限
 */
async function checkFolderPermission(
  folderId: string,
  permission: ResourcePermission
): Promise<boolean> {
  const response = await api.get<ApiResponse<{ hasPermission: boolean }>>(
    `/permissions/folders/${folderId}/check`,
    { params: { permission } }
  );
  if (response.data.success && response.data.data) {
    return response.data.data.hasPermission;
  }
  throw response.data.error || new Error('权限检查失败');
}

// ============================================================================
// Query Keys
// ============================================================================

export const folderPermissionKeys = {
  all: ['folderPermissions'] as const,
  folder: (folderId: string) => [...folderPermissionKeys.all, folderId] as const,
  check: (folderId: string, permission: ResourcePermission) =>
    [...folderPermissionKeys.all, 'check', folderId, permission] as const,
};

// ============================================================================
// Hooks
// ============================================================================

/**
 * 获取文件夹权限列表 Hook
 */
export function useFolderPermissions(folderId: string | null) {
  return useQuery({
    queryKey: folderPermissionKeys.folder(folderId || ''),
    queryFn: () => fetchFolderPermissions(folderId!),
    enabled: !!folderId,
    staleTime: 2 * 60 * 1000, // 2 分钟
    gcTime: 10 * 60 * 1000, // 10 分钟
  });
}

/**
 * 设置文件夹权限 Hook
 */
export function useSetFolderPermission() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({
      folderId,
      request,
    }: {
      folderId: string;
      request: SetFolderPermissionRequest;
    }) => setFolderPermission(folderId, request),
    onSuccess: (data, variables) => {
      // 更新文件夹权限缓存
      queryClient.setQueryData<FolderPermission[]>(
        folderPermissionKeys.folder(variables.folderId),
        (old) => {
          if (!old) return [data];
          // 更新或添加权限
          const index = old.findIndex((p) => p.userId === data.userId);
          if (index >= 0) {
            const newList = [...old];
            newList[index] = data;
            return newList;
          }
          return [...old, data];
        }
      );
    },
  });
}

/**
 * 移除文件夹权限 Hook
 */
export function useRemoveFolderPermission() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({ folderId, userId }: { folderId: string; userId: string }) =>
      removeFolderPermission(folderId, userId),
    onSuccess: (_, variables) => {
      // 从缓存中移除权限
      queryClient.setQueryData<FolderPermission[]>(
        folderPermissionKeys.folder(variables.folderId),
        (old) => {
          if (!old) return [];
          return old.filter((p) => p.userId !== variables.userId);
        }
      );
    },
  });
}

/**
 * 批量设置文件夹权限 Hook
 */
export function useBatchSetFolderPermissions() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: batchSetFolderPermissions,
    onSuccess: (data, variables) => {
      // 按文件夹分组更新缓存
      const byFolder = new Map<string, FolderPermission[]>();
      data.forEach((perm) => {
        const list = byFolder.get(perm.folderId) || [];
        list.push(perm);
        byFolder.set(perm.folderId, list);
      });

      // 更新每个文件夹的缓存
      byFolder.forEach((permissions, folderId) => {
        queryClient.setQueryData<FolderPermission[]>(
          folderPermissionKeys.folder(folderId),
          (old) => {
            if (!old) return permissions;
            // 合并权限
            const merged = [...old];
            permissions.forEach((newPerm) => {
              const index = merged.findIndex((p) => p.userId === newPerm.userId);
              if (index >= 0) {
                merged[index] = newPerm;
              } else {
                merged.push(newPerm);
              }
            });
            return merged;
          }
        );
      });
    },
  });
}

/**
 * 检查文件夹权限 Hook
 */
export function useCheckFolderPermission(
  folderId: string | null,
  permission: ResourcePermission
) {
  return useQuery({
    queryKey: folderPermissionKeys.check(folderId || '', permission),
    queryFn: () => checkFolderPermission(folderId!, permission),
    enabled: !!folderId,
    staleTime: 60 * 1000, // 1 分钟
  });
}

// ============================================================================
// 便捷 Hooks
// ============================================================================

/**
 * 文件夹权限管理 Hook（组合）
 * 提供完整的文件夹权限管理功能
 */
export function useFolderPermissionManager(folderId: string | null) {
  const queryClient = useQueryClient();

  // 获取权限列表
  const {
    data: permissions,
    isLoading,
    error,
    refetch,
  } = useFolderPermissions(folderId);

  // 设置权限
  const setPermission = useSetFolderPermission();

  // 移除权限
  const removePermission = useRemoveFolderPermission();

  // 批量设置权限
  const batchSetPermissions = useBatchSetFolderPermissions();

  // 添加或更新权限
  const grantPermission = useCallback(
    async (userId: string, permission: ResourcePermission) => {
      if (!folderId) return;
      await setPermission.mutateAsync({
        folderId,
        request: { userId, permission },
      });
    },
    [folderId, setPermission]
  );

  // 撤销权限
  const revokePermission = useCallback(
    async (userId: string) => {
      if (!folderId) return;
      await removePermission.mutateAsync({ folderId, userId });
    },
    [folderId, removePermission]
  );

  // 刷新权限列表
  const refresh = useCallback(async () => {
    await refetch();
  }, [refetch]);

  // 检查用户是否有权限
  const hasPermission = useCallback(
    (userId: string, permission: ResourcePermission): boolean => {
      if (!permissions) return false;
      const userPerm = permissions.find((p) => p.userId === userId);
      if (!userPerm) return false;
      return (userPerm.permission & permission) === permission;
    },
    [permissions]
  );

  // 获取用户权限
  const getUserPermission = useCallback(
    (userId: string): ResourcePermission | null => {
      if (!permissions) return null;
      const userPerm = permissions.find((p) => p.userId === userId);
      return userPerm?.permission ?? null;
    },
    [permissions]
  );

  return {
    // 数据
    permissions: permissions || [],
    isLoading,
    error: error?.message,

    // 操作
    grantPermission,
    revokePermission,
    refresh,

    // 检查
    hasPermission,
    getUserPermission,

    // 状态
    isGranting: setPermission.isPending,
    isRevoking: removePermission.isPending,
    isBatchSetting: batchSetPermissions.isPending,
  };
}

// ============================================================================
// 工具函数
// ============================================================================

/**
 * 获取权限显示名称
 */
export function getPermissionDisplayName(permission: ResourcePermission): string {
  const names: string[] = [];

  if (permission & ResourcePermission.Read) names.push('读取');
  if (permission & ResourcePermission.Write) names.push('写入');
  if (permission & ResourcePermission.Delete) names.push('删除');
  if (permission & ResourcePermission.Share) names.push('分享');
  if (permission & ResourcePermission.Admin) names.push('管理');

  return names.join('、') || '无权限';
}

/**
 * 获取预定义权限级别
 */
export function getPermissionLevel(permission: ResourcePermission): string {
  if (permission === ResourcePermission.Owner) return '所有者';
  if (permission === ResourcePermission.Full) return '完全控制';
  if (permission === ResourcePermission.ReadWrite) return '读写';
  if (permission === ResourcePermission.ReadOnly) return '只读';
  if (permission === ResourcePermission.None) return '无权限';
  return '自定义';
}

/**
 * 权限级别选项
 */
export const permissionLevelOptions = [
  { value: ResourcePermission.ReadOnly, label: '只读', description: '只能查看文件' },
  { value: ResourcePermission.ReadWrite, label: '读写', description: '可以查看和编辑文件' },
  { value: ResourcePermission.Full, label: '完全控制', description: '可以查看、编辑、删除和分享文件' },
  { value: ResourcePermission.Owner, label: '所有者', description: '拥有所有权限，包括管理权限' },
];
