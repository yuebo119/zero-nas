// Docker Compose 项目管理相关 Hooks
// 使用 TanStack Query 实现项目 CRUD、部署/停止/重启、服务管理、验证、环境变量、版本历史
// Requirements: 1.1-8.5

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';
import type {
  ComposeProject,
  ComposeProjectsResponse,
  ComposeProjectDetail,
  ComposeService,
  ComposeServiceLogs,
  ComposeEnvVar,
  ComposeValidationResult,
  ComposeVersion,
  CreateComposeProjectRequest,
  UpdateComposeProjectRequest,
  ScaleServiceRequest,
} from '@/types/compose';
import type { DockerOperationResult } from '@/types/docker';

// ============================================
// 查询键常量
// ============================================

/** Compose 相关查询键，用于缓存管理和失效控制 */
export const COMPOSE_KEYS = {
  /** 所有 Compose 相关查询的根键 */
  all: ['compose'] as const,
  /** 项目列表查询键 */
  projects: () => [...COMPOSE_KEYS.all, 'projects'] as const,
  /** 带搜索参数的项目列表查询键 */
  projectList: (search?: string) => [...COMPOSE_KEYS.projects(), { search }] as const,
  /** 单个项目详情查询键 */
  project: (id: string) => [...COMPOSE_KEYS.all, 'project', id] as const,
  /** 项目服务列表查询键 */
  services: (projectId: string) => [...COMPOSE_KEYS.all, 'services', projectId] as const,
  /** 服务日志查询键 */
  serviceLogs: (projectId: string, serviceName: string, tail?: number) =>
    [...COMPOSE_KEYS.all, 'serviceLogs', projectId, serviceName, { tail }] as const,
  /** 项目环境变量查询键 */
  environment: (projectId: string) => [...COMPOSE_KEYS.all, 'environment', projectId] as const,
  /** 项目版本历史查询键 */
  versions: (projectId: string) => [...COMPOSE_KEYS.all, 'versions', projectId] as const,
} as const;

/** Compose API 基础路径 */
const COMPOSE_API = '/docker/compose';

// ============================================
// 项目 CRUD Hooks
// ============================================

/**
 * 获取 Compose 项目列表
 * 支持按项目名称进行模糊搜索过滤
 *
 * @param search - 可选的搜索关键词，按项目名称模糊匹配
 * @returns TanStack Query 查询结果，包含项目列表数据
 *
 * Requirements: 1.1, 10.1, 10.2, 10.3
 */
export function useComposeProjects(search?: string, page = 1, pageSize = 20) {
  return useQuery({
    queryKey: [...COMPOSE_KEYS.projectList(search), page, pageSize],
    queryFn: async () => {
      const params: Record<string, string | number> = {};
      if (search) {
        params.search = search;
      }
      params.page = page;
      params.pageSize = pageSize;
      // 后端返回 ApiResponse 包装，需解包到 data.data
      const { data } = await api.get<{ data: ComposeProjectsResponse }>(
        `${COMPOSE_API}/projects`,
        { params },
      );
      return data.data;
    },
    staleTime: 30 * 1000, // 30 秒内数据视为新鲜
  });
}

/**
 * 获取单个 Compose 项目详情（含服务状态）
 *
 * @param id - 项目唯一标识
 * @returns TanStack Query 查询结果，包含项目详情和服务列表
 *
 * Requirements: 1.1, 4.1
 */
export function useComposeProject(id: string) {
  return useQuery({
    queryKey: COMPOSE_KEYS.project(id),
    queryFn: async () => {
      const { data } = await api.get<{ data: ComposeProjectDetail }>(
        `${COMPOSE_API}/projects/${id}`,
      );
      return data.data;
    },
    enabled: !!id, // 仅在 id 有效时启用查询
  });
}

/**
 * 创建 Compose 项目
 * 成功后自动刷新项目列表缓存
 *
 * @returns TanStack Query mutation，调用 mutate/mutateAsync 传入创建请求
 *
 * Requirements: 1.1, 1.5, 1.6
 */
export function useCreateComposeProject() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (request: CreateComposeProjectRequest) => {
      const { data } = await api.post<{ data: ComposeProject }>(
        `${COMPOSE_API}/projects`,
        request,
      );
      return data.data;
    },
    onSuccess: () => {
      // 刷新项目列表
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.projects() });
    },
  });
}

/**
 * 更新 Compose 项目（名称、描述、Compose 文件内容）
 * 成功后自动刷新项目列表和项目详情缓存
 *
 * @returns TanStack Query mutation，调用时传入 { id, request }
 *
 * Requirements: 1.2
 */
export function useUpdateComposeProject() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async ({
      id,
      request,
    }: {
      id: string;
      request: UpdateComposeProjectRequest;
    }) => {
      const { data } = await api.put<{ data: ComposeProject }>(
        `${COMPOSE_API}/projects/${id}`,
        request,
      );
      return data.data;
    },
    onSuccess: (_data, variables) => {
      // 刷新项目列表和该项目详情
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.projects() });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.project(variables.id) });
    },
  });
}

/**
 * 删除 Compose 项目
 * 运行中的项目无法删除（后端返回 409 冲突）
 * 成功后自动刷新项目列表缓存并移除该项目的所有相关缓存
 *
 * @returns TanStack Query mutation，调用时传入项目 ID
 *
 * Requirements: 1.3, 1.4
 */
export function useDeleteComposeProject() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (id: string) => {
      const { data } = await api.delete<{ data: DockerOperationResult }>(
        `${COMPOSE_API}/projects/${id}`,
      );
      return data.data;
    },
    onSuccess: (_data, id) => {
      // 刷新项目列表
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.projects() });
      // 移除已删除项目的所有相关缓存
      queryClient.removeQueries({ queryKey: COMPOSE_KEYS.project(id) });
      queryClient.removeQueries({ queryKey: COMPOSE_KEYS.services(id) });
      queryClient.removeQueries({ queryKey: COMPOSE_KEYS.environment(id) });
      queryClient.removeQueries({ queryKey: COMPOSE_KEYS.versions(id) });
    },
  });
}

// ============================================
// 生命周期管理 Hooks（部署/停止/重启）
// ============================================

/**
 * 部署 Compose 项目（等效于 docker compose up -d）
 * 成功后自动刷新项目列表、项目详情和服务列表缓存
 *
 * @returns TanStack Query mutation，调用时传入项目 ID
 *
 * Requirements: 3.1, 3.4, 3.5, 3.6, 8.1
 */
export function useDeployComposeProject() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (id: string) => {
      const { data } = await api.post<{ data: DockerOperationResult }>(
        `${COMPOSE_API}/projects/${id}/deploy`,
      );
      return data.data;
    },
    onSuccess: (_data, id) => {
      // 部署后刷新项目列表、详情、服务状态和版本历史
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.projects() });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.project(id) });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.services(id) });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.versions(id) });
    },
  });
}

/**
 * 停止 Compose 项目（等效于 docker compose down）
 * 成功后自动刷新项目列表、项目详情和服务列表缓存
 *
 * @returns TanStack Query mutation，调用时传入项目 ID
 *
 * Requirements: 3.2
 */
export function useStopComposeProject() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (id: string) => {
      const { data } = await api.post<{ data: DockerOperationResult }>(
        `${COMPOSE_API}/projects/${id}/stop`,
      );
      return data.data;
    },
    onSuccess: (_data, id) => {
      // 停止后刷新项目列表、详情和服务状态
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.projects() });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.project(id) });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.services(id) });
    },
  });
}

/**
 * 重启 Compose 项目（依次执行停止和启动）
 * 成功后自动刷新项目列表、项目详情和服务列表缓存
 *
 * @returns TanStack Query mutation，调用时传入项目 ID
 *
 * Requirements: 3.3
 */
export function useRestartComposeProject() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (id: string) => {
      const { data } = await api.post<{ data: DockerOperationResult }>(
        `${COMPOSE_API}/projects/${id}/restart`,
      );
      return data.data;
    },
    onSuccess: (_data, id) => {
      // 重启后刷新项目列表、详情和服务状态
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.projects() });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.project(id) });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.services(id) });
    },
  });
}

// ============================================
// 服务管理 Hooks
// ============================================

/**
 * 获取 Compose 项目的服务列表及状态
 *
 * @param projectId - 项目唯一标识
 * @returns TanStack Query 查询结果，包含服务状态列表
 *
 * Requirements: 4.1, 4.5
 */
export function useComposeServices(projectId: string) {
  return useQuery({
    queryKey: COMPOSE_KEYS.services(projectId),
    queryFn: async () => {
      const { data } = await api.get<{ data: ComposeService[] }>(
        `${COMPOSE_API}/projects/${projectId}/services`,
      );
      return data.data;
    },
    enabled: !!projectId, // 仅在 projectId 有效时启用查询
    refetchInterval: 10 * 1000, // 每 10 秒自动刷新服务状态
  });
}

/**
 * 获取 Compose 服务的日志内容
 *
 * @param projectId - 项目唯一标识
 * @param serviceName - 服务名称
 * @param tail - 返回的日志行数，默认 100
 * @returns TanStack Query 查询结果，包含服务日志
 *
 * Requirements: 4.2
 */
export function useComposeServiceLogs(
  projectId: string,
  serviceName: string,
  tail: number = 100,
) {
  return useQuery({
    queryKey: COMPOSE_KEYS.serviceLogs(projectId, serviceName, tail),
    queryFn: async () => {
      const { data } = await api.get<{ data: ComposeServiceLogs }>(
        `${COMPOSE_API}/projects/${projectId}/services/${serviceName}/logs`,
        { params: { tail } },
      );
      return data.data;
    },
    enabled: !!projectId && !!serviceName, // 仅在参数有效时启用查询
  });
}

/**
 * 扩缩容 Compose 服务（调整副本数量，有效范围 0-10）
 * 成功后自动刷新项目详情和服务列表缓存
 *
 * @returns TanStack Query mutation，调用时传入 { projectId, serviceName, replicas }
 *
 * Requirements: 7.1, 7.2, 7.3
 */
export function useScaleComposeService() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async ({
      projectId,
      serviceName,
      replicas,
    }: {
      projectId: string;
      serviceName: string;
      replicas: number;
    }) => {
      const request: ScaleServiceRequest = { replicas };
      const { data } = await api.post<{ data: DockerOperationResult }>(
        `${COMPOSE_API}/projects/${projectId}/services/${serviceName}/scale`,
        request,
      );
      return data.data;
    },
    onSuccess: (_data, variables) => {
      // 扩缩容后刷新项目详情和服务列表
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.project(variables.projectId) });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.services(variables.projectId) });
    },
  });
}

// ============================================
// 验证 Hook
// ============================================

/**
 * 验证 Compose 文件内容（YAML 语法和 Docker Compose 规范）
 * 验证通过时返回服务预览列表
 *
 * @returns TanStack Query mutation，调用时传入项目 ID
 *
 * Requirements: 1.6, 2.1, 2.2, 2.3, 2.4
 */
export function useValidateComposeFile() {
  return useMutation({
    mutationFn: async (projectId: string) => {
      const { data } = await api.post<{ data: ComposeValidationResult }>(
        `${COMPOSE_API}/projects/${projectId}/validate`,
      );
      return data.data;
    },
  });
}

// ============================================
// 环境变量管理 Hooks
// ============================================

/**
 * 获取 Compose 项目的环境变量列表
 *
 * @param projectId - 项目唯一标识
 * @returns TanStack Query 查询结果，包含环境变量列表
 *
 * Requirements: 5.1
 */
export function useComposeEnvironment(projectId: string) {
  return useQuery({
    queryKey: COMPOSE_KEYS.environment(projectId),
    queryFn: async () => {
      const { data } = await api.get<{ data: ComposeEnvVar[] }>(
        `${COMPOSE_API}/projects/${projectId}/env`,
      );
      return data.data;
    },
    enabled: !!projectId, // 仅在 projectId 有效时启用查询
  });
}

/**
 * 更新 Compose 项目的环境变量
 * 成功后自动刷新环境变量缓存
 *
 * @returns TanStack Query mutation，调用时传入 { projectId, variables }
 *
 * Requirements: 5.1, 5.3
 */
export function useUpdateComposeEnvironment() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async ({
      projectId,
      variables,
    }: {
      projectId: string;
      variables: ComposeEnvVar[];
    }) => {
      await api.put(
        `${COMPOSE_API}/projects/${projectId}/env`,
        variables,
      );
    },
    onSuccess: (_data, variables) => {
      // 刷新环境变量缓存
      queryClient.invalidateQueries({
        queryKey: COMPOSE_KEYS.environment(variables.projectId),
      });
    },
  });
}

/**
 * 导入 .env 文件内容到 Compose 项目
 * 成功后自动刷新环境变量缓存
 *
 * @returns TanStack Query mutation，调用时传入 { projectId, envFileContent }
 *
 * Requirements: 5.4
 */
export function useImportComposeEnvironment() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async ({
      projectId,
      envFileContent,
    }: {
      projectId: string;
      envFileContent: string;
    }) => {
      await api.post(
        `${COMPOSE_API}/projects/${projectId}/env/import`,
        { content: envFileContent },
      );
    },
    onSuccess: (_data, variables) => {
      // 刷新环境变量缓存
      queryClient.invalidateQueries({
        queryKey: COMPOSE_KEYS.environment(variables.projectId),
      });
    },
  });
}

/**
 * 导出 Compose 项目的环境变量为 .env 格式字符串
 *
 * @param projectId - 项目唯一标识
 * @returns TanStack Query 查询结果，包含 .env 格式的字符串内容
 *
 * Requirements: 5.5
 */
export function useExportComposeEnvironment(projectId: string) {
  return useQuery({
    queryKey: [...COMPOSE_KEYS.environment(projectId), 'export'] as const,
    queryFn: async () => {
      const { data } = await api.get<string>(
        `${COMPOSE_API}/projects/${projectId}/env/export`,
      );
      return data;
    },
    enabled: !!projectId, // 仅在 projectId 有效时启用查询
    // 导出操作通常是按需触发，不自动刷新
    staleTime: 0,
  });
}

// ============================================
// 版本历史管理 Hooks
// ============================================

/**
 * 获取 Compose 项目的版本历史列表
 *
 * @param projectId - 项目唯一标识
 * @returns TanStack Query 查询结果，包含版本历史列表
 *
 * Requirements: 8.2
 */
export function useComposeVersions(projectId: string) {
  return useQuery({
    queryKey: COMPOSE_KEYS.versions(projectId),
    queryFn: async () => {
      const { data } = await api.get<{ data: ComposeVersion[] }>(
        `${COMPOSE_API}/projects/${projectId}/versions`,
      );
      return data.data;
    },
    enabled: !!projectId, // 仅在 projectId 有效时启用查询
  });
}

/**
 * 回滚 Compose 项目到指定历史版本
 * 成功后自动刷新项目详情、版本历史和服务列表缓存
 *
 * @returns TanStack Query mutation，调用时传入 { projectId, versionId }
 *
 * Requirements: 8.3, 8.5
 */
export function useRollbackComposeVersion() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async ({
      projectId,
      versionId,
    }: {
      projectId: string;
      versionId: string;
    }) => {
      const { data } = await api.post<{ data: DockerOperationResult }>(
        `${COMPOSE_API}/projects/${projectId}/versions/${versionId}/rollback`,
      );
      return data.data;
    },
    onSuccess: (_data, variables) => {
      // 回滚后刷新项目详情、版本历史、服务列表和环境变量
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.project(variables.projectId) });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.projects() });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.versions(variables.projectId) });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.services(variables.projectId) });
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.environment(variables.projectId) });
    },
  });
}
