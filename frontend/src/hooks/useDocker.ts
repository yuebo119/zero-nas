// Docker 管理相关 Hooks

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { api, post } from '@/lib/api';
import type {
  DockerStats,
  Container,
  ContainerDetail,
  DockerImage,
  ContainerLogs,
  DockerOperationResult,
  PullImageRequest,
  CreateContainerRequest,
  DockerNetwork,
  NetworkDetail,
  CreateNetworkRequest,
  CreateNetworkResult,
  DockerVolume,
  VolumeDetail,
  CreateVolumeRequest,
  CreateVolumeResult,
  ImageSearchResult,
  BatchContainerOperationRequest,
  BatchContainerOperationResult,
  ContainerRuntimeInfo,
  RuntimeInstallProgress,
} from '@/types/docker';

// 查询键
const DOCKER_KEYS = {
  status: ['docker', 'status'] as const,
  serviceInfo: ['docker', 'service', 'info'] as const,
  stats: ['docker', 'stats'] as const,
  containers: ['docker', 'containers'] as const,
  container: (id: string) => ['docker', 'container', id] as const,
  containerDetail: (id: string) => ['docker', 'container', id, 'detail'] as const,
  containerStats: (id: string) => ['docker', 'container', id, 'stats'] as const,
  containerLogs: (id: string) => ['docker', 'container', id, 'logs'] as const,
  images: ['docker', 'images'] as const,
  imageSearch: (term: string) => ['docker', 'images', 'search', term] as const,
  networks: ['docker', 'networks'] as const,
  network: (id: string) => ['docker', 'network', id] as const,
  volumes: ['docker', 'volumes'] as const,
  volume: (name: string) => ['docker', 'volume', name] as const,
};

/** 容器实时资源使用（对应后端 ContainerResourceUsageDto） */
export interface ContainerStats {
  cpuPercent: number;
  memoryUsage: number;
  memoryLimit: number;
  memoryPercent: number;
  networkRx: number;
  networkTx: number;
}

/**
 * 单个容器实时统计（3 秒轮询，仅运行时有效）
 */
export function useContainerStats(containerId: string | null, enabled = true) {
  return useQuery({
    queryKey: DOCKER_KEYS.containerStats(containerId ?? 'none'),
    queryFn: async (): Promise<ContainerStats> => {
      const { data } = await api.get<ContainerStats>(`/docker/containers/${containerId}/stats`);
      return data;
    },
    enabled: enabled && !!containerId,
    refetchInterval: 3000,
    retry: false,
  });
}

// 检查 Docker 状态
export function useDockerStatus() {
  return useQuery({
    queryKey: DOCKER_KEYS.status,
    queryFn: async () => {
      const { data } = await api.get<{ available: boolean; message: string }>('/docker/status');
      return data;
    },
    staleTime: 30 * 1000, // 30 秒
  });
}

// Docker 服务详细信息（含跨平台容器运行时探测结果与安装进度）
export interface DockerServiceInfo {
  available: boolean;
  platform: string;
  version: string | null;
  status: 'running' | 'stopped';
  runtime?: ContainerRuntimeInfo;
  installProgress?: RuntimeInstallProgress;
}

const ACTIVE_RUNTIME_INSTALL_STATES = new Set(['downloading', 'installing', 'configuring']);

export function useDockerServiceInfo() {
  return useQuery({
    queryKey: DOCKER_KEYS.serviceInfo,
    queryFn: async () => {
      const { data } = await api.get<{ data: DockerServiceInfo }>('/docker/service/info');
      return data.data;
    },
    staleTime: 15 * 1000,
    refetchInterval: (query) => {
      const info = query.state.data;
      // 安装进行中每秒刷新进度；Docker 未运行时每 5 秒轮询；运行中时不轮询
      if (info?.installProgress && ACTIVE_RUNTIME_INSTALL_STATES.has(info.installProgress.state)) {
        return 1000;
      }
      return info?.available ? false : 5000;
    },
  });
}

// 从权威源下载安装容器运行时（Docker Desktop / Docker Engine / WSL+wslc）
export function useStartRuntimeInstall() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (runtime: string) =>
      post<RuntimeInstallProgress>('/docker/runtime/install', { runtime }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.serviceInfo });
    },
  });
}

// 取消进行中的容器运行时安装
export function useCancelRuntimeInstall() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: () => post<RuntimeInstallProgress>('/docker/runtime/install/cancel'),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.serviceInfo });
    },
  });
}

// 启动 Docker 服务
export function useStartDockerService() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async () => {
      const { data } = await api.post<{ data: { started: boolean }; success: boolean; message: string }>('/docker/service/start');
      return data;
    },
    onSuccess: () => {
      // 启动后刷新服务状态
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.status });
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.serviceInfo });
    },
  });
}

// 获取 Docker 统计
export function useDockerStats() {
  return useQuery({
    queryKey: DOCKER_KEYS.stats,
    queryFn: async () => {
      const { data } = await api.get<DockerStats>('/docker/stats');
      return data;
    },
    refetchInterval: 10 * 1000, // 每 10 秒刷新
  });
}

// 获取容器列表
export function useContainers(all: boolean = true) {
  return useQuery({
    queryKey: [...DOCKER_KEYS.containers, { all }],
    queryFn: async () => {
      const { data } = await api.get<Container[]>('/docker/containers', {
        params: { all },
      });
      return data;
    },
    refetchInterval: 5 * 1000, // 每 5 秒刷新
  });
}

// 获取容器完整详情（包含配置、网络、挂载等信息）
export function useContainerDetail(id: string) {
  return useQuery({
    queryKey: DOCKER_KEYS.containerDetail(id),
    queryFn: async () => {
      const { data } = await api.get<ContainerDetail>(`/docker/containers/${id}/detail`);
      return data;
    },
    enabled: !!id,
  });
}

// 获取容器日志
export function useContainerLogs(id: string, tail: number = 100) {
  return useQuery({
    queryKey: [...DOCKER_KEYS.containerLogs(id), { tail }],
    queryFn: async () => {
      const { data } = await api.get<ContainerLogs>(`/docker/containers/${id}/logs`, {
        params: { tail },
      });
      return data;
    },
    enabled: !!id,
  });
}

// 获取镜像列表
export function useImages() {
  return useQuery({
    queryKey: DOCKER_KEYS.images,
    queryFn: async () => {
      const { data } = await api.get<DockerImage[]>('/docker/images');
      return data;
    },
  });
}

// 启动容器
export function useStartContainer() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (id: string) => {
      const { data } = await api.post<DockerOperationResult>(`/docker/containers/${id}/start`);
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.containers });
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.stats });
    },
  });
}

// 停止容器
export function useStopContainer() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (id: string) => {
      const { data } = await api.post<DockerOperationResult>(`/docker/containers/${id}/stop`);
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.containers });
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.stats });
    },
  });
}

// 重启容器
export function useRestartContainer() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (id: string) => {
      const { data } = await api.post<DockerOperationResult>(`/docker/containers/${id}/restart`);
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.containers });
    },
  });
}

// 删除容器
export function useRemoveContainer() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async ({ id, force = false }: { id: string; force?: boolean }) => {
      const { data } = await api.delete<DockerOperationResult>(`/docker/containers/${id}`, {
        params: { force },
      });
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.containers });
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.stats });
    },
  });
}

// 创建容器
export function useCreateContainer() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (request: CreateContainerRequest) => {
      const { data } = await api.post<DockerOperationResult>('/docker/containers', request);
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.containers });
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.stats });
    },
  });
}

// 拉取镜像
export function usePullImage() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (request: PullImageRequest) => {
      const { data } = await api.post<DockerOperationResult>('/docker/images/pull', request);
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.images });
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.stats });
    },
  });
}

// 删除镜像
export function useRemoveImage() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async ({ id, force = false }: { id: string; force?: boolean }) => {
      const { data } = await api.delete<DockerOperationResult>(`/docker/images/${id}`, {
        params: { force },
      });
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.images });
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.stats });
    },
  });
}

// 清理未使用镜像
export function usePruneImages() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async () => {
      const { data } = await api.post<DockerOperationResult>('/docker/images/prune');
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.images });
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.stats });
    },
  });
}


// ============================================
// 网络管理 Hooks
// ============================================

// 获取网络列表
export function useNetworks() {
  return useQuery({
    queryKey: DOCKER_KEYS.networks,
    queryFn: async () => {
      const { data } = await api.get<DockerNetwork[]>('/docker/networks');
      return data;
    },
  });
}

// 获取网络详情
export function useNetworkDetail(id: string) {
  return useQuery({
    queryKey: DOCKER_KEYS.network(id),
    queryFn: async () => {
      const { data } = await api.get<NetworkDetail>(`/docker/networks/${id}`);
      return data;
    },
    enabled: !!id,
  });
}

// 创建网络
export function useCreateNetwork() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (request: CreateNetworkRequest) => {
      const { data } = await api.post<CreateNetworkResult>('/docker/networks', request);
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.networks });
    },
  });
}

// 删除网络
export function useRemoveNetwork() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (id: string) => {
      const { data } = await api.delete<DockerOperationResult>(`/docker/networks/${id}`);
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.networks });
    },
  });
}

// ============================================
// 卷管理 Hooks
// ============================================

// 获取卷列表
export function useVolumes() {
  return useQuery({
    queryKey: DOCKER_KEYS.volumes,
    queryFn: async () => {
      const { data } = await api.get<DockerVolume[]>('/docker/volumes');
      return data;
    },
  });
}

// 获取卷详情
export function useVolumeDetail(name: string) {
  return useQuery({
    queryKey: DOCKER_KEYS.volume(name),
    queryFn: async () => {
      const { data } = await api.get<VolumeDetail>(`/docker/volumes/${name}`);
      return data;
    },
    enabled: !!name,
  });
}

// 创建卷
export function useCreateVolume() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (request: CreateVolumeRequest) => {
      const { data } = await api.post<CreateVolumeResult>('/docker/volumes', request);
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.volumes });
    },
  });
}

// 删除卷
export function useRemoveVolume() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async ({ name, force = false }: { name: string; force?: boolean }) => {
      const { data } = await api.delete<DockerOperationResult>(`/docker/volumes/${name}`, {
        params: { force },
      });
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.volumes });
    },
  });
}

// ============================================
// 镜像搜索 Hook
// ============================================

// 搜索镜像
export function useSearchImages(term: string, limit: number = 25) {
  return useQuery({
    queryKey: [...DOCKER_KEYS.imageSearch(term), { limit }],
    queryFn: async () => {
      const { data } = await api.get<ImageSearchResult[]>('/docker/images/search', {
        params: { term, limit },
      });
      return data;
    },
    enabled: term.length >= 2, // 至少输入 2 个字符才搜索
    staleTime: 60 * 1000, // 搜索结果缓存 1 分钟
  });
}

// ============================================
// 批量操作 Hook
// ============================================

// 批量操作容器
export function useBatchContainerOperation() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (request: BatchContainerOperationRequest) => {
      const { data } = await api.post<BatchContainerOperationResult>('/docker/containers/batch', request);
      return data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.containers });
      queryClient.invalidateQueries({ queryKey: DOCKER_KEYS.stats });
    },
  });
}
