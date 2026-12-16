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
import { getRetryDelay, shouldRetry } from "@/lib/retryPolicy";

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
          refetchOnReconnect: false,
          // 组件挂载时不自动重新获取（如果有缓存数据）
          refetchOnMount: false,
          // 重试策略：认证/限流错误不重试，其余最多 1 次（见 lib/retryPolicy）
          retry: shouldRetry,
          // 重试延迟：full jitter + 网络错误秒级退避（见 lib/retryPolicy）
          retryDelay: getRetryDelay,
        // 数据过期时间（10 分钟）- 增加缓存时间减少请求
        staleTime: 10 * 60 * 1000,
        // 缓存时间（60 分钟）
        gcTime: 60 * 60 * 1000,
        // 网络模式 - 优先使用缓存
        networkMode: 'offlineFirst',
      },
      mutations: {
        // 变更重试次数
        retry: false,
        // 网络模式
        networkMode: 'online',
      },
    },
  });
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
 * 清空浏览器端查询缓存（登出/换号时调用）。
 * Query key 不含 userId，不清理会把上一用户的文件/通知/用户列表留在缓存里。
 * 用模块函数而不是 useQueryClient，避免非组件代码与未挂 Provider 的测试被 hook 限制。
 */
export function clearAppQueryCache(): void {
  browserQueryClient?.clear();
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