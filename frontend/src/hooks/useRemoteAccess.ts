'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';

/** frpc 配置（对应后端 RemoteAccessConfig） */
export interface RemoteAccessConfig {
  serverAddr: string;
  serverPort: number;
  token: string;
  localPort: number;
  remotePort: number;
  frpcPath: string;
}

/** 外网访问状态 */
export interface RemoteAccessStatus {
  configured: boolean;
  running: boolean;
  configPath: string;
  lastError: string | null;
  config: RemoteAccessConfig | null;
}

const REMOTE_ACCESS_KEYS = {
  status: ['remote-access', 'status'] as const,
};

/** 状态（10 秒轮询反映进程存活） */
export function useRemoteAccessStatus() {
  return useQuery({
    queryKey: REMOTE_ACCESS_KEYS.status,
    queryFn: async (): Promise<RemoteAccessStatus> => {
      const response = await api.get<{ data: RemoteAccessStatus }>('/remote-access/status');
      return response.data.data;
    },
    refetchInterval: 10_000,
  });
}

/** 保存配置 */
export function useSaveRemoteAccessConfig() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (config: RemoteAccessConfig) => {
      await api.put('/remote-access/config', config);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: REMOTE_ACCESS_KEYS.status });
    },
  });
}

/** 启动 frpc */
export function useStartRemoteAccess() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async () => {
      await api.post('/remote-access/start');
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: REMOTE_ACCESS_KEYS.status });
    },
  });
}

/** 停止 frpc */
export function useStopRemoteAccess() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async () => {
      await api.post('/remote-access/stop');
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: REMOTE_ACCESS_KEYS.status });
    },
  });
}
