'use client';

/**
 * 权限管理 Hook
 * 提供权限检查、角色验证等功能
 * 
 * Requirements: 8.2
 */

import { useCallback, useMemo, useEffect, useRef } from 'react';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { usePermissionStore } from '@/stores/permissionStore';
import { api, ApiResponse } from '@/lib/api';
import {
  UserRole,
  FeaturePermission,
  ResourcePermission,
  UserPermissionInfo,
} from '@/types/user';
import {
  FolderPermission,
  RoleDefinition,
  PermissionCheckResult,
  SetFolderPermissionRequest,
  BatchSetFolderPermissionsRequest,
} from '@/types/permission';

// ============================================================================
// API 函数
// ============================================================================

/**
 * 获取当前用户权限信息
 */
async function fetchMyPermissions(): Promise<UserPermissionInfo> {
  const response = await api.get<ApiResponse<UserPermissionInfo>>('/permissions/me');
  if (response.data.success && response.data.data) {
    return response.data.data;
  }
  throw response.data.error || new Error('获取权限信息失败');
}

/**
 * 获取所有角色定义
 */
async function fetchRoles(): Promise<RoleDefinition[]> {
  const response = await api.get<ApiResponse<RoleDefinition[]>>('/permissions/roles');
  if (response.data.success && response.data.data) {
    return response.data.data;
  }
  throw response.data.error || new Error('获取角色定义失败');
}

/**
 * 获取指定角色的默认权限与配额配置
 */
async function fetchRoleDefaults(role: string): Promise<RoleDefinition> {
  const response = await api.get<ApiResponse<RoleDefinition>>(`/permissions/roles/${role}`);
  if (response.data.success && response.data.data) {
    return response.data.data;
  }
  throw response.data.error || new Error('获取角色配置失败');
}

/**
 * 检查功能权限
 */
async function checkFeaturePermission(permission: string): Promise<PermissionCheckResult> {
  const response = await api.get<ApiResponse<PermissionCheckResult>>(
    '/permissions/check/feature',
    { params: { permission } }
  );
  if (response.data.success && response.data.data) {
    return response.data.data;
  }
  throw response.data.error || new Error('权限检查失败');
}

/**
 * 检查资源权限（文件夹/文件级别）
 */
async function _checkResourcePermission(
  resourceId: string,
  permission: string
): Promise<PermissionCheckResult> {
  const response = await api.get<ApiResponse<PermissionCheckResult>>(
    '/permissions/check/resource',
    { params: { resourceId, permission } }
  );
  if (response.data.success && response.data.data) {
    return response.data.data;
  }
  throw response.data.error || new Error('权限检查失败');
}

/**
 * 把后端返回的权限值归一成数值枚举
 * 后端用 JsonStringEnumConverter 序列化（"ReadWrite"），也可能给数字或自定义位掩码
 */
function toPermissionValue(raw: unknown): ResourcePermission {
  if (typeof raw === 'number' && Number.isFinite(raw)) return raw as ResourcePermission;
  if (typeof raw === 'string') {
    const byName = (ResourcePermission as unknown as Record<string, unknown>)[raw];
    if (typeof byName === 'number') return byName as ResourcePermission;
    const asNumber = Number(raw);
    if (Number.isFinite(asNumber)) return asNumber as ResourcePermission;
  }
  return ResourcePermission.None;
}

/**
 * 获取文件夹的权限设置列表
 */
async function fetchFolderPermissions(folderId: string): Promise<FolderPermission[]> {
  const response = await api.get<ApiResponse<FolderPermission[]>>(
    `/permissions/folders/${folderId}`
  );
  if (response.data.success && response.data.data) {
    return response.data.data.map((item) => ({
      ...item,
      permission: toPermissionValue(item.permission),
    }));
  }
  throw response.data.error || new Error('获取文件夹权限失败');
}

/**
 * 为单个用户设置文件夹权限
 * 注意：该端点只返回 success + message，不返回实体，因此不能要求 data 非空
 */
async function setFolderPermission(
  folderId: string,
  request: SetFolderPermissionRequest
): Promise<void> {
  const response = await api.post<ApiResponse<FolderPermission>>(
    `/permissions/folders/${folderId}`,
    request
  );
  if (!response.data.success) {
    throw response.data.error || new Error('设置文件夹权限失败');
  }
}

/**
 * 移除用户对文件夹的访问权限
 */
async function removeFolderPermission(folderId: string, userId: string): Promise<void> {
  const response = await api.delete<ApiResponse<null>>(
    `/permissions/folders/${folderId}/${userId}`
  );
  if (!response.data.success) {
    throw response.data.error || new Error('移除文件夹权限失败');
  }
}

/**
 * 批量为多个用户设置同一文件夹的访问权限
 * 与单用户设置相同，端点只返回 success + message
 */
async function batchSetFolderPermissions(
  request: BatchSetFolderPermissionsRequest
): Promise<void> {
  const response = await api.post<ApiResponse<null>>(
    '/permissions/folders/batch',
    request
  );
  if (!response.data.success) {
    throw response.data.error || new Error('批量设置文件夹权限失败');
  }
}

// ============================================================================
// Query Keys
// ============================================================================

export const permissionKeys = {
  all: ['permissions'] as const,
  me: () => [...permissionKeys.all, 'me'] as const,
  roles: () => [...permissionKeys.all, 'roles'] as const,
  role: (role: string) => [...permissionKeys.roles(), role] as const,
  folder: (folderId: string) => [...permissionKeys.all, 'folder', folderId] as const,
  check: (permission: string) => [...permissionKeys.all, 'check', permission] as const,
};

// ============================================================================
// Hooks
// ============================================================================

/**
 * 权限管理 Hook
 * 提供权限检查、角色验证等功能
 */
export function usePermissions() {
  const queryClient = useQueryClient();
  const store = usePermissionStore();

  // 获取当前用户权限
  const {
    data: permissionInfo,
    isLoading,
    error,
    refetch,
  } = useQuery({
    queryKey: permissionKeys.me(),
    queryFn: fetchMyPermissions,
    staleTime: 5 * 60 * 1000, // 5 分钟
    gcTime: 30 * 60 * 1000, // 30 分钟
    retry: 1,
  });

  // 同步权限信息到 store（使用 useEffect 避免无限循环）
  const prevPermissionInfoRef = useRef<UserPermissionInfo | undefined>(undefined);
  useEffect(() => {
    if (permissionInfo && permissionInfo !== prevPermissionInfoRef.current) {
      prevPermissionInfoRef.current = permissionInfo;
      store.setPermissions(permissionInfo);
    }
  }, [permissionInfo, store]);

  // 权限检查方法
  const can = useCallback(
    (permission: FeaturePermission): boolean => {
      return store.hasFeaturePermission(permission);
    },
    [store]
  );

  const canAny = useCallback(
    (permissions: FeaturePermission[]): boolean => {
      return store.hasAnyPermission(permissions);
    },
    [store]
  );

  const canAll = useCallback(
    (permissions: FeaturePermission[]): boolean => {
      return store.hasAllPermissions(permissions);
    },
    [store]
  );

  // 角色检查
  const isAdmin = useMemo(() => store.role === 'admin', [store.role]);
  const isPower = useMemo(() => store.role === 'power', [store.role]);
  const isUser = useMemo(() => store.role === 'user', [store.role]);
  const isGuest = useMemo(() => store.role === 'guest', [store.role]);

  // 角色层级检查
  const hasRoleAtLeast = useCallback(
    (minRole: UserRole): boolean => {
      return store.hasRoleAtLeast(minRole);
    },
    [store]
  );

  // 刷新权限
  const refreshPermissions = useCallback(async () => {
    await refetch();
  }, [refetch]);

  // 清除权限缓存
  const invalidatePermissions = useCallback(() => {
    queryClient.invalidateQueries({ queryKey: permissionKeys.all });
    store.clearPermissions();
  }, [queryClient, store]);

  return {
    // 权限数据
    permissions: store.featurePermissions,
    permissionList: store.featurePermissionList,
    role: store.role,
    isLoading,
    error: error?.message || store.error,

    // 权限检查方法
    can,
    canAny,
    canAll,

    // 角色检查
    isAdmin,
    isPower,
    isUser,
    isGuest,
    hasRoleAtLeast,

    // 操作方法
    refreshPermissions,
    invalidatePermissions,
  };
}

/**
 * 获取所有角色定义 Hook
 */
export function useRoles() {
  return useQuery({
    queryKey: permissionKeys.roles(),
    queryFn: fetchRoles,
    staleTime: 30 * 60 * 1000, // 30 分钟
    gcTime: 60 * 60 * 1000, // 1 小时
  });
}

/**
 * 获取指定角色默认配置 Hook
 */
export function useRoleDefaults(role: string | null) {
  return useQuery({
    queryKey: permissionKeys.role(role ?? ''),
    queryFn: () => fetchRoleDefaults(role as string),
    enabled: !!role,
    staleTime: 30 * 60 * 1000, // 30 分钟
  });
}

/**
 * 文件夹权限列表 Hook
 */
export function useFolderPermissions(folderId: string | null) {
  return useQuery({
    queryKey: permissionKeys.folder(folderId ?? ''),
    queryFn: () => fetchFolderPermissions(folderId as string),
    enabled: !!folderId,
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
    onSuccess: (_, { folderId }) => {
      queryClient.invalidateQueries({ queryKey: permissionKeys.folder(folderId) });
    },
  });
}

/**
 * 批量设置文件夹权限 Hook
 * 一次调用为多个用户授予同一文件夹的同一权限档位
 */
export function useBatchSetFolderPermissions() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (request: BatchSetFolderPermissionsRequest) =>
      batchSetFolderPermissions(request),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: permissionKeys.all });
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
    onSuccess: (_, { folderId }) => {
      queryClient.invalidateQueries({ queryKey: permissionKeys.folder(folderId) });
    },
  });
}

/**
 * 权限检查 Hook（服务端验证）
 */
export function useCheckPermission(permission: string) {
  return useQuery({
    queryKey: permissionKeys.check(permission),
    queryFn: () => checkFeaturePermission(permission),
    staleTime: 60 * 1000, // 1 分钟
    enabled: !!permission,
  });
}

// ============================================================================
// 便捷权限检查 Hooks
// ============================================================================

/**
 * 文件管理权限检查
 */
export function useFilePermissions() {
  const { can } = usePermissions();

  return useMemo(
    () => ({
      canRead: can(FeaturePermission.FileRead),
      canWrite: can(FeaturePermission.FileWrite),
      canDelete: can(FeaturePermission.FileDelete),
      canShare: can(FeaturePermission.FileShare),
    }),
    [can]
  );
}

/**
 * 用户管理权限检查
 */
export function useUserManagementPermissions() {
  const { can } = usePermissions();

  return useMemo(
    () => ({
      canView: can(FeaturePermission.UserView),
      canCreate: can(FeaturePermission.UserCreate),
      canEdit: can(FeaturePermission.UserEdit),
      canDelete: can(FeaturePermission.UserDelete),
    }),
    [can]
  );
}

/**
 * 系统设置权限检查
 */
export function useSettingsPermissions() {
  const { can } = usePermissions();

  return useMemo(
    () => ({
      canView: can(FeaturePermission.SettingsView),
      canEdit: can(FeaturePermission.SettingsEdit),
    }),
    [can]
  );
}

/**
 * 备份恢复权限检查
 */
export function useBackupPermissions() {
  const { can } = usePermissions();

  return useMemo(
    () => ({
      canView: can(FeaturePermission.BackupView),
      canCreate: can(FeaturePermission.BackupCreate),
      canRestore: can(FeaturePermission.BackupRestore),
    }),
    [can]
  );
}

/**
 * 审计日志权限检查
 */
export function useAuditPermissions() {
  const { can } = usePermissions();

  return useMemo(
    () => ({
      canView: can(FeaturePermission.AuditView),
      canExport: can(FeaturePermission.AuditExport),
    }),
    [can]
  );
}

/**
 * Docker 管理权限检查
 */
export function useDockerPermissions() {
  const { can } = usePermissions();

  return useMemo(
    () => ({
      canView: can(FeaturePermission.DockerView),
      canManage: can(FeaturePermission.DockerManage),
    }),
    [can]
  );
}

/**
 * AI 相册权限检查
 */
export function useAIAlbumPermissions() {
  const { can } = usePermissions();

  return useMemo(
    () => ({
      canView: can(FeaturePermission.AIAlbumView),
      canManage: can(FeaturePermission.AIAlbumManage),
    }),
    [can]
  );
}

/**
 * 下载中心权限检查
 */
export function useDownloadPermissions() {
  const { can } = usePermissions();

  return useMemo(
    () => ({
      canView: can(FeaturePermission.DownloadView),
      canCreate: can(FeaturePermission.DownloadCreate),
      canManage: can(FeaturePermission.DownloadManage),
    }),
    [can]
  );
}

/**
 * 分享管理权限检查
 */
export function useSharePermissions() {
  const { can } = usePermissions();

  return useMemo(
    () => ({
      canCreate: can(FeaturePermission.ShareCreate),
      canManage: can(FeaturePermission.ShareManage),
    }),
    [can]
  );
}
