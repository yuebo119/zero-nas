'use client';

import { useState, useCallback } from 'react';
import { Search, Sparkles, Image as ImageIcon, Loader2, X, Clock } from 'lucide-react';
import { Input } from '@/components/ui/input';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';
import { getAccessToken } from '@/lib/api';
import { API_BASE_URL } from '@/lib/constants';
import type { SemanticSearchResult } from '@/types/ai';

// 生成带认证 token 的缩略图 URL
function getAuthenticatedThumbnailUrl(thumbnailUrl: string): string {
  const token = getAccessToken();
  if (!token) return thumbnailUrl;
  
  const fullUrl = thumbnailUrl.startsWith('/') 
    ? `${API_BASE_URL}${thumbnailUrl.replace('/api/v1', '')}` 
    : thumbnailUrl;
  
  const separator = fullUrl.includes('?') ? '&' : '?';
  return `${fullUrl}${separator}token=${encodeURIComponent(token)}`;
}

interface SemanticSearchProps {
  onSearch: (query: string) => Promise<SemanticSearchResult[]>;
  onResultClick?: (id: string) => void;
}

/**
 * 语义搜索组件
 * 支持使用自然语言搜索照片，如"海边日落"、"生日蛋糕"等
 * Requirements: 9.6
 */
export function SemanticSearch({ onSearch, onResultClick }: SemanticSearchProps) {
  const [query, setQuery] = useState('');
  const [results, setResults] = useState<SemanticSearchResult[]>([]);
  const [isSearching, setIsSearching] = useState(false);
  const [hasSearched, setHasSearched] = useState(false);
  const [searchHistory, setSearchHistory] = useState<string[]>([]);
  const [loadedImages, setLoadedImages] = useState<Set<string>>(new Set());

  const handleSearch = useCallback(async (searchQuery: string) => {
    if (!searchQuery.trim()) return;

    setIsSearching(true);
    setHasSearched(true);
    
    try {
      const searchResults = await onSearch(searchQuery.trim());
      setResults(searchResults);
      
      // 添加到搜索历史
      setSearchHistory((prev) => {
        const newHistory = [searchQuery.trim(), ...prev.filter(h => h !== searchQuery.trim())];
        return newHistory.slice(0, 10); // 保留最近 10 条
      });
    } catch (error) {
      console.error('语义搜索失败:', error);
      setResults([]);
    } finally {
      setIsSearching(false);
    }
  }, [onSearch]);

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    handleSearch(query);
  };

  const handleImageLoad = (id: string) => {
    setLoadedImages((prev) => new Set(prev).add(id));
  };

  const clearSearch = () => {
    setQuery('');
    setResults([]);
    setHasSearched(false);
  };

  return (
    <div className="space-y-6">
      {/* 搜索框 */}
      <form onSubmit={handleSubmit} className="relative">
        <div className="relative">
          <Sparkles className="absolute left-4 top-1/2 -translate-y-1/2 h-5 w-5 text-primary" />
          <Input
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder="用自然语言描述你想找的照片，如：海边日落、生日蛋糕、家庭聚会..."
            className="pl-12 pr-24 h-14 text-lg rounded-xl border-2 focus:border-primary"
            autoFocus
          />
          <div className="absolute right-2 top-1/2 -translate-y-1/2 flex items-center gap-2">
            {query && (
              <Button
                type="button"
                variant="ghost"
                size="icon"
                onClick={clearSearch}
                className="h-8 w-8"
              >
                <X className="h-4 w-4" />
              </Button>
            )}
            <Button
              type="submit"
              disabled={!query.trim() || isSearching}
              className="h-10"
            >
              {isSearching ? (
                <Loader2 className="h-4 w-4 animate-spin" />
              ) : (
                <>
                  <Search className="h-4 w-4 mr-2" />
                  搜索
                </>
              )}
            </Button>
          </div>
        </div>
      </form>

      {/* 搜索历史 */}
      {!hasSearched && searchHistory.length > 0 && (
        <div className="space-y-2">
          <h3 className="text-sm font-medium text-muted-foreground flex items-center gap-2">
            <Clock className="h-4 w-4" />
            最近搜索
          </h3>
          <div className="flex flex-wrap gap-2">
            {searchHistory.map((historyItem, index) => (
              <button
                key={index}
                onClick={() => {
                  setQuery(historyItem);
                  handleSearch(historyItem);
                }}
                className="px-3 py-1.5 rounded-full bg-muted text-sm hover:bg-primary/10 hover:text-primary transition-colors"
              >
                {historyItem}
              </button>
            ))}
          </div>
        </div>
      )}

      {/* 搜索提示 */}
      {!hasSearched && (
        <div className="text-center py-12">
          <div className="w-20 h-20 rounded-full bg-primary/10 flex items-center justify-center mx-auto mb-4">
            <Sparkles className="w-10 h-10 text-primary" />
          </div>
          <h3 className="text-lg font-medium mb-2">AI 语义搜索</h3>
          <p className="text-muted-foreground max-w-md mx-auto text-sm">
            使用自然语言描述你想找的照片内容，AI 会理解你的意图并找到相关照片。
            例如：&quot;蓝天白云&quot;、&quot;美食&quot;、&quot;宠物狗&quot;、&quot;城市夜景&quot;
          </p>
        </div>
      )}

      {/* 搜索结果 */}
      {hasSearched && (
        <div>
          {/* 结果统计 */}
          <div className="flex items-center justify-between mb-4">
            <p className="text-sm text-muted-foreground">
              {isSearching ? (
                '正在搜索...'
              ) : results.length > 0 ? (
                <>
                  找到 <span className="font-medium text-foreground">{results.length}</span> 张相关照片
                </>
              ) : (
                '未找到相关照片'
              )}
            </p>
            {results.length > 0 && (
              <Button variant="ghost" size="sm" onClick={clearSearch}>
                清除结果
              </Button>
            )}
          </div>

          {/* 结果网格 */}
          {results.length > 0 ? (
            <div className="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 xl:grid-cols-6 gap-2">
              {results.map((result) => (
                <div
                  key={result.id}
                  className={cn(
                    'group relative aspect-square cursor-pointer overflow-hidden rounded-lg bg-muted',
                    'transition-all duration-200 hover:ring-2 hover:ring-primary'
                  )}
                  onClick={() => onResultClick?.(result.id)}
                >
                  {/* 加载占位符 */}
                  {!loadedImages.has(result.id) && (
                    <div className="absolute inset-0 flex items-center justify-center bg-muted animate-pulse">
                      <ImageIcon className="h-8 w-8 text-muted-foreground/50" />
                    </div>
                  )}

                  {/* 照片 */}
                  <img
                    src={getAuthenticatedThumbnailUrl(result.thumbnailUrl)}
                    alt={result.name}
                    className={cn(
                      'h-full w-full object-cover transition-transform duration-200',
                      'group-hover:scale-105',
                      !loadedImages.has(result.id) && 'opacity-0'
                    )}
                    onLoad={() => handleImageLoad(result.id)}
                    loading="lazy"
                  />

                  {/* 相似度分数 */}
                  <div className="absolute top-2 right-2 px-2 py-0.5 rounded-full bg-black/60 text-white text-xs">
                    {Math.round(result.score * 100)}%
                  </div>

                  {/* 悬停信息 */}
                  <div className="absolute inset-0 bg-gradient-to-t from-black/60 via-transparent to-transparent opacity-0 group-hover:opacity-100 transition-opacity">
                    <div className="absolute bottom-0 left-0 right-0 p-2 text-white">
                      <p className="text-xs truncate">{result.name}</p>
                      {result.takenAt && (
                        <p className="text-xs opacity-75">
                          {new Date(result.takenAt).toLocaleDateString()}
                        </p>
                      )}
                    </div>
                  </div>
                </div>
              ))}
            </div>
          ) : !isSearching ? (
            <div className="text-center py-12">
              <div className="w-16 h-16 rounded-full bg-muted flex items-center justify-center mx-auto mb-4">
                <ImageIcon className="w-8 h-8 text-muted-foreground" />
              </div>
              <h3 className="text-lg font-medium mb-2">未找到相关照片</h3>
              <p className="text-muted-foreground text-sm">
                尝试使用不同的描述词，或确保照片已经过 AI 处理
              </p>
            </div>
          ) : null}
        </div>
      )}
    </div>
  );
}
