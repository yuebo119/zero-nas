'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { get, post, put } from '@/lib/api';
import { API_BASE_URL } from '@/lib/constants';
import { useLocaleStore } from '@/stores/localeStore';
import type {
  AiAssistantConfig,
  AiAssistantStatus,
  AiAssistantTestResponse,
  AskAiRequest,
  AskAiSource,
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

/** 流式问答回调（按 SSE 事件顺序触发） */
export interface StreamAiCallbacks {
  onSources?: (sources: AskAiSource[], usedLlm: boolean, model: string | null) => void;
  onDelta?: (content: string) => void;
  onDone?: (usedLlm: boolean, model: string | null) => void;
}

function getCsrfToken(): string | null {
  if (typeof document === 'undefined') return null;
  const match = document.cookie.match(/(?:^|;\s*)nexus_csrf_token=([^;]*)/);
  return match ? decodeURIComponent(match[1]) : null;
}

function getCurrentLocale(): string {
  try {
    return useLocaleStore.getState().locale;
  } catch {
    return 'zh-CN';
  }
}

/**
 * 流式知识库问答（SSE）：POST /ai/assistant/ask/stream。
 * 依次处理 sources / delta / done / error 事件；支持 AbortSignal 取消。
 */
export async function streamAiAnswer(
  request: AskAiRequest,
  callbacks: StreamAiCallbacks,
  signal?: AbortSignal
): Promise<void> {
  const headers: Record<string, string> = {
    'Content-Type': 'application/json',
    Accept: 'text/event-stream',
    'Accept-Language': getCurrentLocale(),
  };
  const csrfToken = getCsrfToken();
  if (csrfToken) headers['X-CSRF-Token'] = csrfToken;

  const response = await fetch(`${API_BASE_URL}/ai/assistant/ask/stream`, {
    method: 'POST',
    credentials: 'include',
    headers,
    body: JSON.stringify(request),
    signal,
  });

  if (!response.ok) {
    let message = `请求失败 (${response.status})`;
    try {
      const data = (await response.json()) as { error?: { message?: string } };
      if (data?.error?.message) message = data.error.message;
    } catch {
      // 非 JSON 错误响应，保留状态码提示
    }
    throw new Error(message);
  }
  if (!response.body) {
    throw new Error('当前浏览器不支持流式响应');
  }

  const reader = response.body.getReader();
  const decoder = new TextDecoder();
  let buffer = '';
  let finished = false;

  const dispatch = (rawEvent: string) => {
    const normalized = rawEvent.replace(/\r/g, '');
    let eventName = 'message';
    const dataLines: string[] = [];
    for (const line of normalized.split('\n')) {
      if (line.startsWith('event:')) {
        eventName = line.slice(6).trim();
      } else if (line.startsWith('data:')) {
        dataLines.push(line.slice(5).trim());
      }
    }
    if (dataLines.length === 0) return;

    let payload: Record<string, unknown>;
    try {
      payload = JSON.parse(dataLines.join('\n')) as Record<string, unknown>;
    } catch {
      return;
    }

    if (eventName === 'sources') {
      const sources = Array.isArray(payload.sources) ? (payload.sources as AskAiSource[]) : [];
      callbacks.onSources?.(sources, Boolean(payload.usedLlm), (payload.model as string | null) ?? null);
    } else if (eventName === 'delta') {
      const content = typeof payload.content === 'string' ? payload.content : '';
      if (content) callbacks.onDelta?.(content);
    } else if (eventName === 'done') {
      finished = true;
      callbacks.onDone?.(Boolean(payload.usedLlm), (payload.model as string | null) ?? null);
    } else if (eventName === 'error') {
      finished = true;
      throw new Error(typeof payload.message === 'string' ? payload.message : '模型服务调用失败');
    }
  };

  try {
    while (!finished) {
      const { value, done } = await reader.read();
      if (done) break;
      buffer += decoder.decode(value, { stream: true });
      let boundary = buffer.indexOf('\n\n');
      while (boundary >= 0) {
        const rawEvent = buffer.slice(0, boundary);
        buffer = buffer.slice(boundary + 2);
        dispatch(rawEvent);
        if (finished) break;
        boundary = buffer.indexOf('\n\n');
      }
    }
    if (!finished && buffer.trim()) {
      dispatch(buffer);
    }
  } finally {
    try {
      reader.releaseLock();
    } catch {
      // 已释放则忽略
    }
  }
}
