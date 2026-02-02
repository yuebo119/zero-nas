"use client";

/**
 * TanStack Query Provider
 * 配置 React Query 客户端和全局设置
 */

import { useState } from "react";
import {
  QueryClient,
  QueryClientProvider,
  QueryCache,
  MutationCache,
} from "@tanstack/react-query";
import { ReactQueryDevtools } from "@tanstack/react-query-devtools";
import { handleApiError } from "@/lib/errorHandler";

/**
 * QueryProvider 属性
 */
interface QueryProviderProps {
  children: React.ReactNode;
}

/**
 * 创建 QueryClient 实例
 * 配置全局默认选项和错误处理
 */
function makeQueryClient(): QueryClient {
  return new QueryClient({
    // 查询缓存配置
    queryCache: new QueryCache({
      // 全局查询错误处理
      onError: (error, query) => {
        // 只在有数据的情况下显示错误（避免首次加载失败时显示错误）
        if (query.state.data !== undefined) {
          handleApiError(error);
        }
      },
    }),
    // 变更缓存配置
    mutationCache: new MutationCache({
      // 全局变更错误处理
      onError: (error) => {
        handleApiError(error);
      },
    }),
    // 默认选项
    defaultOptions: {
      queries: {
        // 窗口聚焦时不自动重新获取
        refetchOnWindowFocus: false,
        // 重新连接时不自动重新获取
        refetchOnReconnect: true,
        // 组件挂载时不自动重新获取（如果有缓存数据）
        refetchOnMount: true,
        // 重试次数
        retry: (failureCount, error) => {
          // 认证错误不重试
          if (isAuthError(error)) {
            return false;
          }
          // 最多重试 2 次
          return failureCount < 2;
        },
        // 重试延迟
        retryDelay: (attemptIndex) => Math.min(1000 * 2 ** attemptIndex, 30000),
        // 数据过期时间（5 分钟）
        staleTime: 5 * 60 * 1000,
        // 缓存时间（30 分钟）
        gcTime: 30 * 60 * 1000,
      },
      mutations: {
        // 变更重试次数
        retry: (failureCount, error) => {
          // 认证错误不重试
          if (isAuthError(error)) {
            return false;
          }
          // 最多重试 1 次
          return failureCount < 1;
        },
      },
    },
  });
}

/**
 * 检查是否为认证错误
 */
function isAuthError(error: unknown): boolean {
  if (typeof error === "object" && error !== null) {
    // 检查 API 错误码
    if ("code" in error) {
      const code = (error as { code: string }).code;
      return code.startsWith("AUTH_");
    }
    // 检查 HTTP 状态码
    if ("response" in error) {
      const response = (error as { response?: { status?: number } }).response;
      return response?.status === 401 || response?.status === 403;
    }
  }
  return false;
}

/**
 * 浏览器端 QueryClient 单例
 */
let browserQueryClient: QueryClient | undefined = undefined;

/**
 * 获取 QueryClient 实例
 * 服务端每次创建新实例，客户端使用单例
 */
function getQueryClient(): QueryClient {
  if (typeof window === "undefined") {
    // 服务端：每次创建新实例
    return makeQueryClient();
  } else {
    // 客户端：使用单例
    if (!browserQueryClient) {
      browserQueryClient = makeQueryClient();
    }
    return browserQueryClient;
  }
}

/**
 * Query Provider 组件
 * 为应用提供 TanStack Query 上下文
 */
export function QueryProvider({ children }: QueryProviderProps) {
  // 使用 useState 确保客户端只创建一次 QueryClient
  const [queryClient] = useState(() => getQueryClient());

  return (
    <QueryClientProvider client={queryClient}>
      {children}
      {/* 开发环境显示 DevTools */}
      {process.env.NODE_ENV === "development" && (
        <ReactQueryDevtools
          initialIsOpen={false}
          buttonPosition="bottom-right"
        />
      )}
    </QueryClientProvider>
  );
}

/**
 * 导出 QueryClient 获取函数，供外部使用
 */
export { getQueryClient };

/**
 * 常用的 Query Key 工厂函数
 * 用于生成一致的缓存键
 */
export const queryKeys = {
  // 用户相关
  user: {
    all: ["user"] as const,
    me: () => [...queryKeys.user.all, "me"] as const,
    detail: (id: string) => [...queryKeys.user.all, id] as const,
    list: (filters?: Record<string, unknown>) =>
      [...queryKeys.user.all, "list", filters] as const,
  },

  // 文件相关
  files: {
    all: ["files"] as const,
    list: (folderId?: string | null, filters?: Record<string, unknown>) =>
      [...queryKeys.files.all, "list", folderId, filters] as const,
    detail: (id: string) => [...queryKeys.files.all, id] as const,
    search: (query: string) =>
      [...queryKeys.files.all, "search", query] as const,
    recycled: () => [...queryKeys.files.all, "recycled"] as const,
  },

  // 媒体相关
  media: {
    all: ["media"] as const,
    photos: (filters?: Record<string, unknown>) =>
      [...queryKeys.media.all, "photos", filters] as const,
    videos: (filters?: Record<string, unknown>) =>
      [...queryKeys.media.all, "videos", filters] as const,
    albums: () => [...queryKeys.media.all, "albums"] as const,
    albumDetail: (id: string) =>
      [...queryKeys.media.all, "albums", id] as const,
  },

  // 分享相关
  share: {
    all: ["share"] as const,
    list: () => [...queryKeys.share.all, "list"] as const,
    detail: (token: string) => [...queryKeys.share.all, token] as const,
  },

  // 系统相关
  system: {
    all: ["system"] as const,
    status: () => [...queryKeys.system.all, "status"] as const,
    stats: () => [...queryKeys.system.all, "stats"] as const,
    settings: () => [...queryKeys.system.all, "settings"] as const,
    activity: () => [...queryKeys.system.all, "activity"] as const,
  },

  // 搜索相关
  search: {
    all: ["search"] as const,
    results: (query: string) => [...queryKeys.search.all, query] as const,
    suggestions: (query: string) =>
      [...queryKeys.search.all, "suggestions", query] as const,
    history: () => [...queryKeys.search.all, "history"] as const,
  },

  // AI 相关
  ai: {
    all: ["ai"] as const,
    persons: () => [...queryKeys.ai.all, "persons"] as const,
    personPhotos: (personId: string) =>
      [...queryKeys.ai.all, "persons", personId, "photos"] as const,
  },
};
