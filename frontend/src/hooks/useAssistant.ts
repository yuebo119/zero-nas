'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { get, post, put } from '@/lib/api';
import type {
  AiAssistantConfig,
  AiAssistantStatus,
  AiAssistantTestResponse,
  AskAiRequest,
  AskAiResponse,
  UpdateAiAssistantConfigRequest,
} from '@/types/assistant';

const QUERY_KEYS = {
  status: ['assistant', 'status'] as const,
  config: ['assistant', 'config'] as const,
};

/** AI 助手状态（是否就绪、模型名、索引文档数） */
export function useAiAssistantStatus() {
  return useQuery({
    queryKey: QUERY_KEYS.status,
    queryFn: () => get<AiAssistantStatus>('/ai/assistant/status'),
    staleTime: 30 * 1000,
  });
}

/** AI 助手配置（仅管理员；非管理员接口会 403，调用方应只对管理员启用） */
export function useAiAssistantConfig(enabled = true) {
  return useQuery({
    queryKey: QUERY_KEYS.config,
    queryFn: () => get<AiAssistantConfig>('/ai/assistant/config'),
    enabled,
    staleTime: 60 * 1000,
    retry: false,
  });
}

/** 保存 AI 助手配置 */
export function useUpdateAiAssistantConfig() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: UpdateAiAssistantConfigRequest) =>
      put<AiAssistantConfig>('/ai/assistant/config', request),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: QUERY_KEYS.status });
      queryClient.invalidateQueries({ queryKey: QUERY_KEYS.config });
    },
  });
}

/** 测试已保存配置与模型服务的连通性 */
export function useTestAiAssistant() {
  return useMutation({
    mutationFn: () => post<AiAssistantTestResponse>('/ai/assistant/test', {}),
  });
}

/** 知识库问答 */
export function useAskAi() {
  return useMutation({
    mutationFn: (request: AskAiRequest) => post<AskAiResponse>('/ai/assistant/ask', request),
  });
}
