/**
 * 存储分析 Hook
 * 提供存储状态、大文件、重复文件、临时文件查询和清理功能
 */

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';
import type {
  ApiResponse,
  StorageStatusResponse,
  LargeFilesResponse,
  DuplicatesResponse,
  TempFilesResponse,
  CleanupRequest,
  CleanupResponse,
} from '@/types';

// 查询键
const STORAGE_KEYS = {
  status: ['storage', 'status'] as const,
  largeFiles: (minSize?: number, limit?: number) => 
    ['storage', 'large-files', { minSize, limit }] as const,
  duplicates: ['storage', 'duplicates'] as const,
  tempFiles: ['storage', 'temp-files'] as const,
};

/**
 * 获取存储状态
 */
export function useStorageStatus() {
  return useQuery({
    queryKey: STORAGE_KEYS.status,
    queryFn: async () => {
      const response = await api.get<ApiResponse<StorageStatusResponse>>(
        '/storage/status'
      );
      return response.data.data!;
    },
    // 每 30 秒自动刷新
    refetchInterval: 30000,
  });
}

/**
 * 获取大文件列表
 */
export function useLargeFiles(minSize?: number, limit?: number) {
  return useQuery({
    queryKey: STORAGE_KEYS.largeFiles(minSize, limit),
    queryFn: async () => {
      const params = new URLSearchParams();
      if (minSize !== undefined) {
        params.append('minSize', minSize.toString());
      }
      if (limit !== undefined) {
        params.append('limit', limit.toString());
      }
      
      const response = await api.get<ApiResponse<LargeFilesResponse>>(
        `/storage/large-files?${params.toString()}`
      );
      return response.data.data!;
    },
  });
}

/**
 * 获取重复文件
 */
export function useDuplicateFiles() {
  return useQuery({
    queryKey: STORAGE_KEYS.duplicates,
    queryFn: async () => {
      const response = await api.get<ApiResponse<DuplicatesResponse>>(
        '/storage/duplicates'
      );
      return response.data.data!;
    },
    // 重复文件检测可能耗时较长，不自动刷新
    staleTime: 5 * 60 * 1000, // 5 分钟
  });
}

/**
 * 获取临时文件
 */
export function useTempFiles() {
  return useQuery({
    queryKey: STORAGE_KEYS.tempFiles,
    queryFn: async () => {
      const response = await api.get<ApiResponse<TempFilesResponse>>(
        '/storage/temp-files'
      );
      return response.data.data!;
    },
  });
}

/**
 * 执行清理操作
 */
export function useCleanup() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (request: CleanupRequest) => {
      const response = await api.post<ApiResponse<CleanupResponse>>(
        '/storage/cleanup',
        request
      );
      return response.data.data!;
    },
    onSuccess: () => {
      // 清理成功后刷新相关数据
      queryClient.invalidateQueries({ queryKey: STORAGE_KEYS.status });
      queryClient.invalidateQueries({ queryKey: ['storage', 'large-files'] });
      queryClient.invalidateQueries({ queryKey: STORAGE_KEYS.duplicates });
      queryClient.invalidateQueries({ queryKey: STORAGE_KEYS.tempFiles });
    },
  });
}

/**
 * 格式化字节数为可读字符串
 * 统一走 lib/utils 的 formatStorageSize，避免各页单位/小数位不一致
 */
import { formatStorageSize } from '@/lib/utils';
export const formatBytes = formatStorageSize;

/**
 * 格式化速度为可读字符串
 */
export function formatSpeed(bytesPerSecond: number): string {
  return `${formatStorageSize(bytesPerSecond)}/s`;
}

/**
 * 获取健康状态颜色
 */
export function getHealthStatusColor(status: string): string {
  switch (status) {
    case 'Healthy':
      return 'text-green-500';
    case 'Warning':
      return 'text-yellow-500';
    case 'Critical':
      return 'text-red-500';
    default:
      return 'text-gray-500';
  }
}

/**
 * 获取健康状态背景颜色
 */
export function getHealthStatusBgColor(status: string): string {
  switch (status) {
    case 'Healthy':
      return 'bg-green-500/10';
    case 'Warning':
      return 'bg-yellow-500/10';
    case 'Critical':
      return 'bg-red-500/10';
    default:
      return 'bg-gray-500/10';
  }
}

/**
 * 获取健康状态名称
 *
 * 传入 t（useTranslations('storage')）时按当前语言输出；
 * 不传则保持中文，兼容既有调用方。
 */
export function getHealthStatusLabel(status: string, t?: (key: string) => string): string {
  switch (status) {
    case 'Healthy':
      return t ? t('healthStatus.Healthy') : '健康';
    case 'Warning':
      return t ? t('healthStatus.Warning') : '警告';
    case 'Critical':
      return t ? t('healthStatus.Critical') : '危险';
    default:
      return t ? t('healthStatus.Unknown') : '未知';
  }
}
