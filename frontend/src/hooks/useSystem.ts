'use client';

import { useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';
import type { SystemStatus, SystemStats, ActivityItem } from '@/types/system';

/**
 * 后端 API 响应的系统状态格式
 * 字段名使用 camelCase，与前端类型略有不同
 */
interface ApiSystemStatusResponse {
  version: string;
  uptime: number;
  status: 'healthy' | 'warning' | 'error';
  components: {
    database: 'connected' | 'disconnected';
    storage: 'available' | 'unavailable';
    aiService: 'running' | 'stopped';
  };
  resources: {
    cpu: {
      usagePercent: number;
      coreCount: number;
      model: string;
    };
    memory: {
      total: number;
      used: number;
      available: number;
      usagePercent: number;
    };
    disk: {
      name: string;
      total: number;
      used: number;
      available: number;
      usagePercent: number;
      fileSystem: string;
    };
    network: {
      bytesSent: number;
      bytesReceived: number;
      uploadSpeed: number;
      downloadSpeed: number;
    };
  };
  osInfo: string;
}

/**
 * 将后端 API 响应转换为前端 SystemStatus 类型
 */
function transformSystemStatus(apiResponse: ApiSystemStatusResponse): SystemStatus {
  return {
    version: apiResponse.version,
    uptime: apiResponse.uptime,
    status: apiResponse.status,
    components: {
      database: apiResponse.components.database,
      storage: apiResponse.components.storage,
      aiService: apiResponse.components.aiService,
    },
    resources: {
      cpu: {
        usage: apiResponse.resources.cpu.usagePercent,
        cores: apiResponse.resources.cpu.coreCount,
      },
      memory: {
        used: apiResponse.resources.memory.used,
        total: apiResponse.resources.memory.total,
        usagePercent: apiResponse.resources.memory.usagePercent,
      },
      disk: {
        used: apiResponse.resources.disk.used,
        total: apiResponse.resources.disk.total,
        usagePercent: apiResponse.resources.disk.usagePercent,
      },
      network: {
        uploadSpeed: apiResponse.resources.network.uploadSpeed,
        downloadSpeed: apiResponse.resources.network.downloadSpeed,
      },
    },
  };
}

/**
 * 系统状态 Hook
 * 获取系统资源使用情况
 * 
 * 功能：
 * - 正确处理 API 响应数据结构
 * - 每 5 秒自动刷新
 * - 提供错误状态和重试功能
 */
export function useSystemStatus() {
  const queryClient = useQueryClient();

  const query = useQuery({
    queryKey: ['system', 'status'],
    queryFn: async (): Promise<SystemStatus> => {
      const response = await api.get<{ data: ApiSystemStatusResponse }>('/system/status');
      
      // 防御性检查：确保响应数据存在
      if (!response.data?.data) {
        throw new Error('API 响应数据为空');
      }
      
      // 转换 API 响应为前端类型
      return transformSystemStatus(response.data.data);
    },
    refetchInterval: 5000, // 每 5 秒自动刷新
    staleTime: 3000,
    retry: 2, // 失败时重试 2 次
    retryDelay: (attemptIndex) => Math.min(1000 * 2 ** attemptIndex, 5000),
  });

  // 手动重试函数
  const retry = () => {
    queryClient.invalidateQueries({ queryKey: ['system', 'status'] });
  };

  return {
    ...query,
    retry,
  };
}

/**
 * 系统统计 Hook
 * 获取系统统计信息
 */
export function useSystemStats() {
  return useQuery({
    queryKey: ['system', 'stats'],
    queryFn: async (): Promise<SystemStats> => {
      const response = await api.get<{ data: SystemStats }>('/system/stats');
      return response.data.data;
    },
    refetchInterval: 30000, // 每 30 秒刷新一次
    staleTime: 10000,
  });
}

/**
 * 最近活动 Hook
 * 获取最近的系统活动
 */
export function useRecentActivities(limit: number = 10) {
  return useQuery({
    queryKey: ['system', 'activities', limit],
    queryFn: async (): Promise<ActivityItem[]> => {
      const response = await api.get<{ data: ActivityItem[] }>('/system/activities', {
        params: { limit },
      });
      return response.data.data;
    },
    refetchInterval: 30000,
    staleTime: 10000,
  });
}

/**
 * 存储分布 Hook
 * 获取存储空间按类型分布
 */
export interface StorageDistribution {
  type: string;
  label: string;
  size: number;
  percent: number;
  color: string;
}

/**
 * 后端 API 响应的存储分布格式
 */
interface ApiStorageDistributionResponse {
  categories: Array<{
    type: string;
    label: string;
    size: number;
    percent: number;
  }>;
}

/**
 * 存储类型颜色映射
 */
const storageTypeColors: Record<string, string> = {
  images: 'bg-blue-500',
  videos: 'bg-purple-500',
  documents: 'bg-green-500',
  others: 'bg-orange-500',
};

/**
 * 获取存储类型对应的颜色
 */
function getStorageTypeColor(type: string): string {
  return storageTypeColors[type] || 'bg-gray-500';
}

export function useStorageDistribution() {
  const queryClient = useQueryClient();

  const query = useQuery({
    queryKey: ['system', 'storage-distribution'],
    queryFn: async (): Promise<StorageDistribution[]> => {
      const response = await api.get<{ data: ApiStorageDistributionResponse }>('/system/storage-distribution');
      
      // 防御性检查：确保响应数据存在
      if (!response.data?.data?.categories) {
        return [];
      }
      
      // 转换 API 响应，添加颜色
      return response.data.data.categories.map((category) => ({
        type: category.type,
        label: category.label,
        size: category.size,
        percent: category.percent,
        color: getStorageTypeColor(category.type),
      }));
    },
    refetchInterval: 60000, // 每分钟刷新一次
    staleTime: 30000,
    retry: 2,
  });

  // 手动重试函数
  const retry = () => {
    queryClient.invalidateQueries({ queryKey: ['system', 'storage-distribution'] });
  };

  return {
    ...query,
    retry,
  };
}

/**
 * 格式化字节大小
 * 统一走 lib/utils 的 formatStorageSize，避免各页单位/小数位不一致
 */
import { formatStorageSize } from '@/lib/utils';
export const formatBytes = formatStorageSize;

/**
 * 格式化运行时间
 *
 * @param seconds - 运行秒数
 * @param t - 可选翻译函数（dashboard 命名空间）；不传时保持中文，兼容既有调用方
 */
export function formatUptime(
  seconds: number,
  t?: (key: string, values?: Record<string, number>) => string
): string {
  const days = Math.floor(seconds / 86400);
  const hours = Math.floor((seconds % 86400) / 3600);
  const minutes = Math.floor((seconds % 3600) / 60);

  const parts: string[] = [];
  if (days > 0) parts.push(t ? t('uptime.days', { n: days }) : `${days} 天`);
  if (hours > 0) parts.push(t ? t('uptime.hours', { n: hours }) : `${hours} 小时`);
  if (minutes > 0) parts.push(t ? t('uptime.minutes', { n: minutes }) : `${minutes} 分钟`);

  if (parts.length > 0) return parts.join(' ');
  return t ? t('uptime.justStarted') : '刚刚启动';
}

/**
 * 格式化速度
 */
export function formatSpeed(bytesPerSecond: number): string {
  return formatBytes(bytesPerSecond) + '/s';
}

/**
 * 获取状态趋势
 */
export function getStatusTrend(percent: number): 'normal' | 'warning' | 'danger' {
  if (percent >= 90) return 'danger';
  if (percent >= 75) return 'warning';
  return 'normal';
}
