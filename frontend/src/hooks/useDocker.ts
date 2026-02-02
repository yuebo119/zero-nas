// Docker 管理相关 Hooks

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';
import type {
  DockerStats,
  Container,
  DockerImage,
  ContainerLogs,
  DockerOperationResult,
  PullImageRequest,
  CreateContainerRequest,
} from '@/types/docker';

// 查询键
const DOCKER_KEYS = {
  status: ['docker', 'status'] as const,
  stats: ['docker', 'stats'] as const,
  containers: ['docker', 'containers'] as const,
  container: (id: string) => ['docker', 'container', id] as const,
  containerStats: (id: string) => ['docker', 'container', id, 'stats'] as const,
  containerLogs: (id: string) => ['docker', 'container', id, 'logs'] as const,
  images: ['docker', 'images'] as const,
};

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

// 获取容器详情
export function useContainer(id: string) {
  return useQuery({
    queryKey: DOCKER_KEYS.container(id),
    queryFn: async () => {
      const { data } = await api.get<Container>(`/docker/containers/${id}`);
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
