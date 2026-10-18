// Docker Compose 模板库相关 Hooks
// 使用 TanStack Query 实现模板列表查询、单个模板详情查询和模板部署
// Requirements: 6.1-6.5

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';
import type {
  ComposeTemplate,
  ComposeTemplatesResponse,
  ComposeProject,
  DeployFromTemplateRequest,
} from '@/types/compose';
import { COMPOSE_KEYS } from '@/hooks/useCompose';

// ============================================
// 查询键常量
// ============================================

/** 模板相关查询键，用于缓存管理和失效控制 */
export const TEMPLATE_KEYS = {
  /** 所有模板相关查询的根键 */
  all: ['compose', 'templates'] as const,
  /** 模板列表查询键 */
  list: (category?: string) => [...TEMPLATE_KEYS.all, 'list', { category }] as const,
  /** 单个模板详情查询键 */
  detail: (id: string) => [...TEMPLATE_KEYS.all, 'detail', id] as const,
} as const;

/** Compose 模板 API 基础路径 */
const TEMPLATE_API = '/docker/compose/templates';

// ============================================
// 模板查询 Hooks
// ============================================

/**
 * 获取 Compose 模板列表
 * 支持按分类筛选（数据库、Web 服务器、开发工具、应用平台）
 *
 * @param category - 可选的分类筛选参数
 * @returns TanStack Query 查询结果，包含模板列表数据
 *
 * Requirements: 6.1, 6.2, 6.5
 */
export function useComposeTemplates(category?: string, page = 1, pageSize = 20) {
  return useQuery({
    queryKey: [...TEMPLATE_KEYS.list(category), page, pageSize],
    queryFn: async () => {
      const params: Record<string, string | number> = {};
      if (category) {
        params.category = category;
      }
      params.page = page;
      params.pageSize = pageSize;
      // 后端返回 ApiResponse 包装，需解包到 data.data
      const { data } = await api.get<{ data: ComposeTemplatesResponse }>(
        TEMPLATE_API,
        { params },
      );
      return data.data;
    },
    staleTime: 5 * 60 * 1000, // 模板数据变化不频繁，5 分钟内视为新鲜
  });
}

/**
 * 获取单个 Compose 模板详情
 *
 * @param id - 模板唯一标识
 * @returns TanStack Query 查询结果，包含模板详情（含参数定义和 Compose 文件内容）
 *
 * Requirements: 6.2, 6.3, 6.4
 */
export function useComposeTemplate(id: string) {
  return useQuery({
    queryKey: TEMPLATE_KEYS.detail(id),
    queryFn: async () => {
      const { data } = await api.get<{ data: ComposeTemplate }>(
        `${TEMPLATE_API}/${id}`,
      );
      return data.data;
    },
    enabled: !!id, // 仅在 id 有效时启用查询
    staleTime: 5 * 60 * 1000, // 模板数据变化不频繁，5 分钟内视为新鲜
  });
}

// ============================================
// 模板部署 Hook
// ============================================

/**
 * 从模板部署 Compose 项目
 * 根据模板生成预填充的 Compose 文件和环境变量配置，并创建新项目
 * 成功后自动刷新项目列表缓存
 *
 * @returns TanStack Query mutation，调用时传入 { templateId, request }
 *
 * Requirements: 6.3, 6.4
 */
export function useDeployFromTemplate() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async ({
      templateId,
      request,
    }: {
      templateId: string;
      request: DeployFromTemplateRequest;
    }) => {
      const { data } = await api.post<{ data: ComposeProject }>(
        `${TEMPLATE_API}/${templateId}/deploy`,
        request,
      );
      return data.data;
    },
    onSuccess: () => {
      // 部署成功后刷新项目列表缓存，使新创建的项目立即可见
      queryClient.invalidateQueries({ queryKey: COMPOSE_KEYS.projects() });
    },
  });
}
