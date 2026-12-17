'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { get, post } from '@/lib/api';
import type { FfmpegInstallProgress, FfmpegInstallTarget, FfmpegStatus } from '@/types/ffmpeg';

const QUERY_KEY = ['ffmpeg', 'status'] as const;
const ACTIVE_STATES = new Set(['downloading', 'extracting', 'verifying']);

/** ffmpeg 状态；下载/解压/校验期间每 800ms 自动轮询进度 */
export function useFfmpegStatus() {
  return useQuery({
    queryKey: QUERY_KEY,
    queryFn: () => get<FfmpegStatus>('/system/ffmpeg/status'),
    staleTime: 10_000,
    refetchInterval: (query) => {
      const state = query.state.data?.progress?.state;
      return state && ACTIVE_STATES.has(state) ? 800 : false;
    },
  });
}

/** 启动 ffmpeg 官方最新版下载安装（管理员） */
export function useStartFfmpegDownload() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (target: FfmpegInstallTarget) =>
      post<FfmpegInstallProgress>('/system/ffmpeg/download', { target }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: QUERY_KEY });
    },
  });
}

/** 取消进行中的 ffmpeg 下载安装（管理员） */
export function useCancelFfmpegDownload() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => post<FfmpegInstallProgress>('/system/ffmpeg/cancel', {}),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: QUERY_KEY });
    },
  });
}
