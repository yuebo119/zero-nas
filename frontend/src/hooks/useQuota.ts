'use client';

/**
 * 配额管理 Hook
 * 提供配额查询、检查、更新等功能
 * 
 * Requirements: 6.1, 6.2, 6.3
 */

import { useCallback, useMemo, useEffect, useRef } from 'react';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import {
  useQuotaStore,
  QUOTA_WARNING_THRESHOLD,
  QUOTA_CRITICAL_THRESHOLD,
} from '@/stores/quotaStore';
import { api, ApiResponse } from '@/lib/api';
import { UserQuota, QuotaCheckResult } from '@/types/user';
import {
  StorageUsageTrend,
  SystemQuotaStats,
  UpdateUserQuotaExtendedRequest,
  PreCheckUploadRequest,
  BatchPreCheckUploadRequest,
  BatchPreCheckUploadResult,
} from '@/types/permission';

// ============================================================================
// API 函数
// ============================================================================

/**
 * 获取当前用户配额
 */
async function fetchMyQuota(): Promise<UserQuota> {
  const response = await api.get<ApiResponse<UserQuota>>('/quota/me');
  if (response.data.success && response.data.data) {
    return response.data.data;
  }
  throw response.data.error || new Error('获取配额信息失败');
}

/**
 * 预检查上传配额
 */
async function preCheckUpload(request: PreCheckUploadRequest): Promise<QuotaCheckResult> {
  const response = await api.get<ApiResponse<QuotaCheckResult>>('/quota/check', {
    params: { fileSize: request.fileSize, fileName: request.fileName },
  });
  if (response.data.success && response.data.data) {
    return response.data.data;
  }
  throw response.data.error || new Error('配额检查失败');
}

/**
 * 批量预检查上传配额
 */
async function batchPreCheckUpload(
  request: BatchPreCheckUploadRequest
): Promise<BatchPreCheckUploadResult> {
  const response = await api.post<ApiResponse<BatchPreCheckUploadResult>>(
    '/quota/check/batch',
    request
  );
  if (response.data.success && response.data.data) {
    return response.data.data;
  }
  throw response.data.error || new Error('批量配额检查失败');
}

/**
 * 获取存储使用趋势
 */
async function fetchStorageTrend(days: number = 30): Promise<StorageUsageTrend[]> {
  const response = await api.get<ApiResponse<StorageUsageTrend[]>>('/quota/trend', {
    params: { days },
  });
  if (response.data.success && response.data.data) {
    return response.data.data;
  }
  throw response.data.error || new Error('获取存储趋势失败');
}

/**
 * 获取指定用户的存储使用趋势（管理员）
 */
async function fetchUserStorageTrend(userId: string, days: number = 30): Promise<StorageUsageTrend[]> {
  const response = await api.get<ApiResponse<StorageUsageTrend[]>>(`/quota/users/${userId}/trend`, {
    params: { days },
  });
  if (response.data.success && response.data.data) {
    return response.data.data;
  }
  throw response.data.error || new Error('获取用户存储趋势失败');
}

/**
 * 获取系统配额统计（管理员）
 */
async function fetchSystemQuotaStats(): Promise<SystemQuotaStats> {
  const response = await api.get<ApiResponse<SystemQuotaStats>>('/quota/stats');
  if (response.data.success && response.data.data) {
    return response.data.data;
  }
  throw response.data.error || new Error('获取系统配额统计失败');
}

/** 配额预警中的单个用户 */
export interface QuotaWarningUser {
  userId: string;
  storageLimit: number;
  storageUsed: number;
  usagePercent: number;
  /** warning 表示接近上限，critical 表示已达上限 */
  level: string;
}

/** 配额预警响应 */
export interface QuotaWarnings {
  warningThreshold: number;
  criticalThreshold: number;
  nearLimitUsers: QuotaWarningUser[];
  atLimitUsers: QuotaWarningUser[];
}

/**
 * 获取配额预警列表（管理员）
 */
async function fetchQuotaWarnings(): Promise<QuotaWarnings> {
  const response = await api.get<ApiResponse<QuotaWarnings>>('/quota/warnings');
  if (response.data.success && response.data.data) {
    return response.data.data;
  }
  throw response.data.error || new Error('获取配额预警失败');
}

/**
 * 更新用户配额（管理员）
 */
async function updateUserQuota(
  userId: string,
  request: UpdateUserQuotaExtendedRequest
): Promise<UserQuota> {
  const response = await api.put<ApiResponse<UserQuota>>(
    `/users/${userId}/quota`,
    request
  );
  if (response.data.success && response.data.data) {
    return response.data.data;
  }
  throw response.data.error || new Error('更新配额失败');
}

/**
 * 重新计算用户存储使用量
 */
async function recalculateStorage(userId: string): Promise<UserQuota> {
  const response = await api.post<ApiResponse<UserQuota>>(
    `/users/${userId}/quota/recalculate`
  );
  if (response.data.success && response.data.data) {
    return response.data.data;
  }
  throw response.data.error || new Error('重新计算存储失败');
}

// ============================================================================
// Query Keys
// ============================================================================

export const quotaKeys = {
  all: ['quota'] as const,
  me: () => [...quotaKeys.all, 'me'] as const,
  trend: (days: number) => [...quotaKeys.all, 'trend', days] as const,
  userTrend: (userId: string, days: number) => [...quotaKeys.all, 'trend', 'user', userId, days] as const,
  stats: () => [...quotaKeys.all, 'stats'] as const,
  warnings: () => [...quotaKeys.all, 'warnings'] as const,
  user: (userId: string) => [...quotaKeys.all, 'user', userId] as const,
};

// ============================================================================
// Hooks
// ============================================================================

/**
 * 配额管理 Hook
 * 提供配额查询、检查等功能
 */
export function useQuota() {
  const queryClient = useQueryClient();
  const store = useQuotaStore();

  // 获取当前用户配额
  const {
    data: quota,
    isLoading,
    error,
    refetch,
  } = useQuery({
    queryKey: quotaKeys.me(),
    queryFn: fetchMyQuota,
    staleTime: 2 * 60 * 1000, // 2 分钟
    gcTime: 10 * 60 * 1000, // 10 分钟
    retry: 1,
  });

  // 同步配额信息到 store（使用 useEffect 避免无限循环）
  const prevQuotaRef = useRef<UserQuota | undefined>(undefined);
  useEffect(() => {
    if (quota && quota !== prevQuotaRef.current) {
      prevQuotaRef.current = quota;
      store.setQuota(quota);
    }
  }, [quota, store]);

  // 配额信息
  const storageLimit = useMemo(() => quota?.storageLimit ?? 0, [quota]);
  const storageUsed = useMemo(() => quota?.storageUsed ?? 0, [quota]);
  const storageAvailable = useMemo(() => quota?.storageAvailable ?? 0, [quota]);
  const usagePercent = useMemo(() => quota?.usagePercent ?? 0, [quota]);
  const singleFileLimit = useMemo(() => quota?.singleFileLimit ?? 0, [quota]);
  const isUnlimited = useMemo(() => quota?.unlimitedStorage ?? false, [quota]);

  // 配额状态
  const isNearLimit = useMemo(
    () => !isUnlimited && usagePercent >= QUOTA_WARNING_THRESHOLD,
    [isUnlimited, usagePercent]
  );
  const isAtLimit = useMemo(
    () => !isUnlimited && usagePercent >= QUOTA_CRITICAL_THRESHOLD,
    [isUnlimited, usagePercent]
  );

  // 检查是否可以上传
  const canUpload = useCallback(
    (fileSize: number): QuotaCheckResult => {
      return store.canUpload(fileSize);
    },
    [store]
  );

  // 刷新配额
  const refresh = useCallback(async () => {
    await refetch();
  }, [refetch]);

  // 消费存储（上传后调用）
  const consumeStorage = useCallback(
    (bytes: number) => {
      store.consumeStorage(bytes);
      // 延迟刷新服务端数据
      setTimeout(() => {
        queryClient.invalidateQueries({ queryKey: quotaKeys.me() });
      }, 1000);
    },
    [store, queryClient]
  );

  // 释放存储（删除后调用）
  const releaseStorage = useCallback(
    (bytes: number) => {
      store.releaseStorage(bytes);
      // 延迟刷新服务端数据
      setTimeout(() => {
        queryClient.invalidateQueries({ queryKey: quotaKeys.me() });
      }, 1000);
    },
    [store, queryClient]
  );

  return {
    // 配额数据
    quota,
    isLoading,
    error: error?.message || store.error,

    // 配额信息
    storageLimit,
    storageUsed,
    storageAvailable,
    usagePercent,
    singleFileLimit,
    isUnlimited,

    // 配额状态
    isNearLimit,
    isAtLimit,

    // 检查方法
    canUpload,

    // 操作方法
    refresh,
    consumeStorage,
    releaseStorage,
  };
}

/**
 * 上传预检查 Hook
 */
export function usePreCheckUpload() {
  return useMutation({
    mutationFn: preCheckUpload,
  });
}

/**
 * 批量上传预检查 Hook
 */
export function useBatchPreCheckUpload() {
  return useMutation({
    mutationFn: batchPreCheckUpload,
  });
}

/**
 * 存储使用趋势 Hook
 * 传 userId 时查该用户的趋势（管理员查看他人），否则查当前用户
 */
export function useStorageTrend(days: number = 30, userId?: string) {
  return useQuery({
    queryKey: userId ? quotaKeys.userTrend(userId, days) : quotaKeys.trend(days),
    queryFn: () => (userId ? fetchUserStorageTrend(userId, days) : fetchStorageTrend(days)),
    staleTime: 10 * 60 * 1000, // 10 分钟
    gcTime: 30 * 60 * 1000, // 30 分钟
  });
}

/**
 * 系统配额统计 Hook（管理员）
 */
export function useSystemQuotaStats() {
  return useQuery({
    queryKey: quotaKeys.stats(),
    queryFn: fetchSystemQuotaStats,
    staleTime: 5 * 60 * 1000, // 5 分钟
    gcTime: 15 * 60 * 1000, // 15 分钟
  });
}

/**
 * 配额预警列表 Hook（管理员）
 * 返回接近上限与已达上限的用户，供用户管理页顶部告警使用
 */
export function useQuotaWarnings() {
  return useQuery({
    queryKey: quotaKeys.warnings(),
    queryFn: fetchQuotaWarnings,
    staleTime: 60 * 1000, // 1 分钟
  });
}

/**
 * 更新用户配额 Hook（管理员）
 */
export function useUpdateUserQuota() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: ({
      userId,
      request,
    }: {
      userId: string;
      request: UpdateUserQuotaExtendedRequest;
    }) => updateUserQuota(userId, request),
    onSuccess: (data, variables) => {
      // 更新用户配额缓存
      queryClient.setQueryData(quotaKeys.user(variables.userId), data);
      // 刷新系统统计
      queryClient.invalidateQueries({ queryKey: quotaKeys.stats() });
    },
  });
}

/**
 * 重新计算存储使用量 Hook
 */
export function useRecalculateUserStorage() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: recalculateStorage,
    onSuccess: (data, userId) => {
      // 更新用户配额缓存
      queryClient.setQueryData(quotaKeys.user(userId), data);
      // 如果是当前用户，也更新 me 缓存
      queryClient.invalidateQueries({ queryKey: quotaKeys.me() });
    },
  });
}

// ============================================================================
// 工具函数
// ============================================================================

/**
 * 格式化存储大小
 */
export function formatStorageSize(bytes: number): string {
  if (bytes < 0) return '无限';
  if (bytes === 0) return '0 B';

  const units = ['B', 'KB', 'MB', 'GB', 'TB', 'PB'];
  const k = 1024;
  const i = Math.floor(Math.log(bytes) / Math.log(k));

  return `${parseFloat((bytes / Math.pow(k, i)).toFixed(2))} ${units[i]}`;
}

/**
 * 解析存储大小字符串为字节数
 */
export function parseStorageSize(sizeStr: string): number {
  const match = sizeStr.match(/^([\d.]+)\s*(B|KB|MB|GB|TB|PB)?$/i);
  if (!match) return 0;

  const value = parseFloat(match[1]);
  const unit = (match[2] || 'B').toUpperCase();

  const units: Record<string, number> = {
    B: 1,
    KB: 1024,
    MB: 1024 * 1024,
    GB: 1024 * 1024 * 1024,
    TB: 1024 * 1024 * 1024 * 1024,
    PB: 1024 * 1024 * 1024 * 1024 * 1024,
  };

  return Math.round(value * (units[unit] || 1));
}

/**
 * 获取配额状态颜色
 */
export function getQuotaStatusColor(usagePercent: number, isUnlimited: boolean): string {
  if (isUnlimited) return 'text-green-500';
  if (usagePercent >= QUOTA_CRITICAL_THRESHOLD) return 'text-red-500';
  if (usagePercent >= QUOTA_WARNING_THRESHOLD) return 'text-yellow-500';
  return 'text-green-500';
}

/**
 * 获取配额状态背景颜色
 */
export function getQuotaStatusBgColor(usagePercent: number, isUnlimited: boolean): string {
  if (isUnlimited) return 'bg-green-500';
  if (usagePercent >= QUOTA_CRITICAL_THRESHOLD) return 'bg-red-500';
  if (usagePercent >= QUOTA_WARNING_THRESHOLD) return 'bg-yellow-500';
  return 'bg-green-500';
}

/**
 * 获取配额状态标签
 */
export function getQuotaStatusLabel(usagePercent: number, isUnlimited: boolean): string {
  if (isUnlimited) return '无限存储';
  if (usagePercent >= QUOTA_CRITICAL_THRESHOLD) return '存储空间紧张';
  if (usagePercent >= QUOTA_WARNING_THRESHOLD) return '存储空间不足';
  return '存储空间充足';
}
