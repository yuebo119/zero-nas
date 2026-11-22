'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';

/** 全文检索命中（对应后端 FullTextSearchHit） */
export interface FullTextSearchHit {
  fileId: string;
  fileName: string;
  score: number;
}

/**
 * 全文检索（文件名 + 文本内容，Lucene.NET 后端）
 * 与现有的文件名/标签搜索互补：这里能搜到文档内容
 */
export function useFullTextSearch(query: string, enabled = true) {
  return useQuery({
    queryKey: ['fulltext', query] as const,
    queryFn: async (): Promise<FullTextSearchHit[]> => {
      const response = await api.get<{ data: FullTextSearchHit[] }>(
        `/search/fulltext?q=${encodeURIComponent(query)}&limit=20`
      );
      return response.data.data ?? [];
    },
    enabled: enabled && query.trim().length > 0,
    staleTime: 30_000,
  });
}

/** 重建全文索引（管理员；文件量大时耗时较久） */
export function useReindexFullText() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (): Promise<{ indexedFiles: number }> => {
      const response = await api.post<{ data: { indexedFiles: number } }>(
        '/search/fulltext/reindex'
      );
      return response.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['fulltext'] });
    },
  });
}
