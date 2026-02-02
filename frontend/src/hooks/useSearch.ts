/**
 * 搜索相关 Hooks
 * 提供全局搜索、搜索建议、搜索历史等功能
 */

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { get, api, ApiResponse } from '@/lib/api';
import type {
  SearchResponse,
  SearchSuggestionsResponse,
  SearchHistoryResponse,
  SearchRequest,
  SearchResultType,
} from '@/types/search';

/**
 * 搜索查询键
 */
export const searchKeys = {
  all: ['search'] as const,
  search: (query: string, type?: SearchResultType) => 
    [...searchKeys.all, 'results', query, type] as const,
  suggestions: (query: string) => 
    [...searchKeys.all, 'suggestions', query] as const,
  history: () => [...searchKeys.all, 'history'] as const,
};

/**
 * 执行搜索
 */
async function searchFiles(params: SearchRequest): Promise<SearchResponse> {
  return get<SearchResponse>('/search', {
    q: params.q,
    type: params.type,
    page: params.page || 1,
    pageSize: params.pageSize || 20,
    includeDeleted: params.includeDeleted || false,
  });
}

/**
 * 获取搜索建议
 */
async function getSuggestions(query: string, limit = 10): Promise<SearchSuggestionsResponse> {
  return get<SearchSuggestionsResponse>('/search/suggestions', {
    q: query,
    limit,
  });
}

/**
 * 获取搜索历史
 */
async function getSearchHistory(limit = 10): Promise<SearchHistoryResponse> {
  return get<SearchHistoryResponse>('/search/history', { limit });
}

/**
 * 清除搜索历史
 */
async function clearSearchHistory(): Promise<void> {
  const response = await api.delete<ApiResponse<null>>('/search/history');
  if (!response.data.success) {
    throw response.data.error || new Error('清除搜索历史失败');
  }
}

/**
 * 删除单条搜索历史
 */
async function deleteHistoryItem(id: string): Promise<void> {
  const response = await api.delete<ApiResponse<null>>(`/search/history/${id}`);
  if (!response.data.success) {
    throw response.data.error || new Error('删除搜索历史失败');
  }
}

/**
 * 搜索 Hook
 */
export function useSearch(
  query: string,
  options?: {
    type?: SearchResultType;
    page?: number;
    pageSize?: number;
    enabled?: boolean;
  }
) {
  const { type, page = 1, pageSize = 20, enabled = true } = options || {};

  return useQuery({
    queryKey: searchKeys.search(query, type),
    queryFn: () => searchFiles({ q: query, type, page, pageSize }),
    enabled: enabled && query.trim().length > 0,
    staleTime: 30 * 1000, // 30 秒内不重新请求
    gcTime: 5 * 60 * 1000, // 5 分钟后清除缓存
  });
}

/**
 * 搜索建议 Hook
 */
export function useSearchSuggestions(query: string, enabled = true) {
  return useQuery({
    queryKey: searchKeys.suggestions(query),
    queryFn: () => getSuggestions(query),
    enabled,
    staleTime: 60 * 1000, // 1 分钟内不重新请求
    gcTime: 5 * 60 * 1000, // 5 分钟后清除缓存
  });
}

/**
 * 搜索历史 Hook
 */
export function useSearchHistory(limit = 10) {
  return useQuery({
    queryKey: searchKeys.history(),
    queryFn: () => getSearchHistory(limit),
    staleTime: 30 * 1000, // 30 秒内不重新请求
  });
}

/**
 * 清除搜索历史 Hook
 */
export function useClearSearchHistory() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: clearSearchHistory,
    onSuccess: () => {
      // 清除历史缓存
      queryClient.invalidateQueries({ queryKey: searchKeys.history() });
    },
  });
}

/**
 * 删除单条搜索历史 Hook
 */
export function useDeleteHistoryItem() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: deleteHistoryItem,
    onSuccess: () => {
      // 刷新历史列表
      queryClient.invalidateQueries({ queryKey: searchKeys.history() });
    },
  });
}
