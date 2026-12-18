'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { get, post } from '@/lib/api';
import type {
  UpdateDownloadProgress,
  UpdateStatus,
  UpdateUpgradeScript,
} from '@/types/update';

const QUERY_KEY = ['system', 'update', 'status'] as const;
const ACTIVE_DOWNLOAD_STATES = new Set(['downloading', 'verifying']);

/**
 * 更新状态；下载/校验期间每 800ms 自动轮询进度，
 * 发现新版本时每 5 分钟刷新，其余每 15 分钟刷新一次。
 */
export function useUpdateStatus(enabled = true) {
  return useQuery({
    queryKey: QUERY_KEY,
    queryFn: () => get<UpdateStatus>('/system/update/status'),
    enabled,
    staleTime: 30_000,
    refetchInterval: (query) => {
      const data = query.state.data;
      if (data?.download && ACTIVE_DOWNLOAD_STATES.has(data.download.state)) {
        return 800;
      }
      return data?.updateAvailable ? 5 * 60_000 : 15 * 60_000;
    },
  });
}

/** 立即向 GitHub 检查最新发布版本（管理员） */
export function useCheckUpdate() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => post<UpdateStatus>('/system/update/check', {}),
    onSuccess: (data) => {
      queryClient.setQueryData(QUERY_KEY, data);
    },
  });
}

/** 下载当前最新版本的升级包（管理员） */
export function useStartUpdateDownload() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => post<UpdateDownloadProgress>('/system/update/download', {}),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: QUERY_KEY });
    },
  });
}

/** 取消进行中的升级包下载（管理员） */
export function useCancelUpdateDownload() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => post<UpdateDownloadProgress>('/system/update/download/cancel', {}),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: QUERY_KEY });
    },
  });
}

/** 获取当前部署环境对应的升级脚本（管理员） */
export function useUpgradeScript() {
  return useMutation({
    mutationFn: () => get<UpdateUpgradeScript>('/system/update/upgrade-script'),
  });
}
