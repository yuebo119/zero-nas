'use client';

import { useState, useEffect, useCallback, useMemo } from 'react';
import { useTranslations } from 'next-intl';
import { toast } from 'sonner';
import { useRouter } from '@/i18n/navigation';
import { Input } from '@/components/ui/input';
import { cn } from '@/lib/utils';
import {
  useSearch,
  useSearchSuggestions,
  useSearchHistory,
  useClearSearchHistory,
  useDeleteHistoryItem,
} from '@/hooks/useSearch';
import { useFullTextSearch, useReindexFullText } from '@/hooks/useFullTextSearch';
import { useAuthStore } from '@/stores/authStore';
import type { SearchResultItem, SearchResultType } from '@/types/search';
import { Search, File, Folder, Image, Video, Music, Settings, Clock, X, Trash2, TrendingUp, Loader2, FileText, RefreshCw } from 'lucide-react';

/**
 * 全局搜索组件
 * 支持 Cmd+K / Ctrl+K 快捷键触发
 * 实现搜索结果分类展示、关键词高亮、搜索历史
 */

interface GlobalSearchProps {
  className?: string;
  isOpen?: boolean;
  onClose?: () => void;
}

// 类型图标映射
const typeIcons: Record<SearchResultType, React.ComponentType<{ className?: string }>> = {
  file: File,
  folder: Folder,
  image: Image,
  video: Video,
  audio: Music,
  setting: Settings,
  document: FileText,
};

/**
 * 格式化文件大小
 */
function formatFileSize(bytes?: number): string {
  if (!bytes) return '';
  const units = ['B', 'KB', 'MB', 'GB', 'TB'];
  let size = bytes;
  let unitIndex = 0;
  while (size >= 1024 && unitIndex < units.length - 1) {
    size /= 1024;
    unitIndex++;
  }
  return `${size.toFixed(1)} ${units[unitIndex]}`;
}

/**
 * 渲染高亮文本
 */
function HighlightText({ html }: { html?: string }) {
  if (!html) return null;
  
  // 安全地渲染包含 <mark> 标签的 HTML
  return (
    <span
      dangerouslySetInnerHTML={{ __html: html }}
      className="[&>mark]:bg-primary/20 [&>mark]:text-primary [&>mark]:rounded [&>mark]:px-0.5"
    />
  );
}

export function GlobalSearch({ className, isOpen: externalIsOpen, onClose: externalOnClose }: GlobalSearchProps) {
  const router = useRouter();
  const t = useTranslations('common.search');
  const tTypes = useTranslations('common.searchTypes');
  const [internalIsOpen, setInternalIsOpen] = useState(false);
  const [query, setQuery] = useState('');
  const [debouncedQuery, setDebouncedQuery] = useState('');
  const [selectedIndex, setSelectedIndex] = useState(0);

  // 使用外部控制或内部状态
  const isOpen = externalIsOpen !== undefined ? externalIsOpen : internalIsOpen;
  const setIsOpen = useCallback(
    (value: boolean) => {
      if (externalOnClose && !value) {
        externalOnClose();
      } else {
        setInternalIsOpen(value);
      }
    },
    [externalOnClose]
  );

  // 搜索查询
  const { data: searchResult, isLoading: isSearching } = useSearch(debouncedQuery, {
    enabled: debouncedQuery.trim().length > 0,
  });

  // 全文检索（文件名 + 文本内容；与上面的基础搜索结果合并展示）
  const { data: fullTextHits } = useFullTextSearch(debouncedQuery, debouncedQuery.trim().length > 0);

  // 搜索建议
  const { data: suggestionsData } = useSearchSuggestions(query, query.length > 0);

  // 搜索历史
  const { data: historyData } = useSearchHistory(5);

  // 清除历史
  const { mutate: clearHistory } = useClearSearchHistory();

  // 删除单条历史
  const { mutate: deleteHistoryItem } = useDeleteHistoryItem();

  // 全文索引重建（管理员）：索引落后于文件变动时手动重跑
  const { user } = useAuthStore();
  const reindex = useReindexFullText();
  const isAdmin = user?.role === 'admin';

  const handleReindex = useCallback(async () => {
    try {
      const result = await reindex.mutateAsync();
      toast.success(t('reindexDone', { count: result.indexedFiles }));
    } catch {
      toast.error(t('reindexFailed'));
    }
  }, [reindex, t]);

  // 防抖搜索
  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedQuery(query);
    }, 300);
    return () => clearTimeout(timer);
  }, [query]);

  // 监听快捷键
  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      // Cmd+K 或 Ctrl+K 打开搜索
      if ((e.metaKey || e.ctrlKey) && e.key === 'k') {
        e.preventDefault();
        if (externalOnClose) {
          // 外部控制模式，不处理打开
        } else {
          setInternalIsOpen(true);
        }
      }
      // Escape 关闭搜索
      if (e.key === 'Escape' && isOpen) {
        setIsOpen(false);
      }
    };

    document.addEventListener('keydown', handleKeyDown);
    return () => document.removeEventListener('keydown', handleKeyDown);
  }, [isOpen, externalOnClose, setIsOpen]);

  // 重置选中索引
  useEffect(() => {
    setSelectedIndex(0);
  }, [query, searchResult]);

  // 计算显示的结果列表
  const displayItems = useMemo(() => {
    if (!debouncedQuery.trim()) return [];

    const baseItems = searchResult?.items ?? [];

    // 全文检索命中（可搜到文档内容）；与基础结果按 id 去重
    const knownIds = new Set(baseItems.map((item) => item.id));
    const contentHits: SearchResultItem[] = (fullTextHits ?? [])
      .filter((hit) => !knownIds.has(hit.fileId))
      .map((hit) => ({
        id: hit.fileId,
        type: 'document' as const,
        title: hit.fileName,
        path: hit.fileName,
        score: hit.score,
        updatedAt: new Date().toISOString(),
      }));

    return [...baseItems, ...contentHits];
  }, [debouncedQuery, searchResult, fullTextHits]);

  // 按类型分组结果
  const groupedResults = useMemo(() => {
    const groups: Record<string, SearchResultItem[]> = {};
    displayItems.forEach((item) => {
      const type = item.type;
      if (!groups[type]) {
        groups[type] = [];
      }
      groups[type].push(item);
    });
    return groups;
  }, [displayItems]);

  // 选择结果
  const handleSelect = useCallback(
    (result: SearchResultItem) => {
      // 导航到结果
      if (result.type === 'setting') {
        router.push(result.path || '/settings');
      } else if (result.type === 'folder') {
        router.push(`/files?folderId=${result.id}`);
      } else {
        // 文件类型，导航到所在文件夹并选中文件
        const parentPath = result.path?.split('/').slice(0, -1).join('/') || '';
        router.push(`/files?path=${encodeURIComponent(parentPath)}&highlight=${result.id}`);
      }

      setIsOpen(false);
      setQuery('');
    },
    [router, setIsOpen]
  );

  // 键盘导航
  const handleKeyDown = useCallback(
    (e: React.KeyboardEvent) => {
      const totalItems = displayItems.length;

      if (e.key === 'ArrowDown') {
        e.preventDefault();
        setSelectedIndex((prev) => Math.min(prev + 1, totalItems - 1));
      } else if (e.key === 'ArrowUp') {
        e.preventDefault();
        setSelectedIndex((prev) => Math.max(prev, 0));
      } else if (e.key === 'Enter' && displayItems[selectedIndex]) {
        e.preventDefault();
        handleSelect(displayItems[selectedIndex]);
      }
    },
    [displayItems, selectedIndex, handleSelect]
  );


  // 选择建议
  const handleSelectSuggestion = useCallback((text: string) => {
    setQuery(text);
  }, []);

  // 选择历史
  const handleSelectHistory = useCallback((historyQuery: string) => {
    setQuery(historyQuery);
  }, []);

  // 关闭搜索
  const handleClose = useCallback(() => {
    setIsOpen(false);
    setQuery('');
  }, [setIsOpen]);

  if (!isOpen) return null;

  return (
    <div className="fixed inset-0 z-50 flex items-start justify-center pt-[15vh]">
      {/* 背景遮罩 */}
      <div
        className="absolute inset-0 bg-background/80 backdrop-blur-sm"
        onClick={handleClose}
      />

      {/* 搜索面板 */}
      <div
        className={cn(
          'relative w-full max-w-2xl rounded-xl border bg-card shadow-2xl',
          className
        )}
      >
        {/* 搜索输入 */}
        <div className="flex items-center border-b px-4">
          <Search className="h-5 w-5 text-muted-foreground shrink-0" />
          <Input
            type="text"
            placeholder={t('searchPlaceholder')}
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            onKeyDown={handleKeyDown}
            className="border-0 focus-visible:ring-0 text-base"
            autoFocus
          />
          {isSearching && (
            <Loader2 className="h-4 w-4 animate-spin text-muted-foreground mr-2" />
          )}
          <button
            onClick={handleClose}
            className="rounded p-1.5 hover:bg-accent transition-colors"
          >
            <X className="h-4 w-4" />
          </button>
        </div>

        {/* 搜索结果 */}
        <div className="max-h-[60vh] overflow-y-auto">
          {/* 有搜索关键词时显示结果 */}
          {debouncedQuery.trim() ? (
            isSearching ? (
              <div className="flex items-center justify-center py-12">
                <Loader2 className="h-6 w-6 animate-spin text-primary" />
                <span className="ml-2 text-muted-foreground">{t('searching')}</span>
              </div>
            ) : displayItems.length > 0 ? (
              <div className="p-2">
                {/* 搜索统计 */}
                <div className="px-3 py-2 text-xs text-muted-foreground">
                  {t('results', {
                    total: searchResult?.pagination.total || 0,
                    time: searchResult?.elapsedMs || 0,
                  })}
                </div>

                {/* 分组显示结果 */}
                {Object.entries(groupedResults).map(([type, items]) => (
                  <div key={type} className="mb-2">
                    <div className="px-3 py-1.5 text-xs font-medium text-muted-foreground uppercase tracking-wider">
                      {tTypes(type as SearchResultType)}
                    </div>
                    <div className="space-y-0.5">
                      {items.map((result) => {
                        const globalIndex = displayItems.indexOf(result);
                        const Icon = typeIcons[result.type] || File;
                        return (
                          <button
                            key={result.id}
                            onClick={() => handleSelect(result)}
                            className={cn(
                              'flex w-full items-center gap-3 rounded-lg px-3 py-2.5 text-left transition-colors',
                              globalIndex === selectedIndex
                                ? 'bg-accent'
                                : 'hover:bg-accent/50'
                            )}
                          >
                            {/* 缩略图或图标 */}
                            {result.thumbnailUrl ? (
                              <img
                                src={result.thumbnailUrl}
                                alt=""
                                className="h-10 w-10 rounded object-cover"
                              />
                            ) : (
                              <div className="flex h-10 w-10 items-center justify-center rounded bg-muted">
                                <Icon className="h-5 w-5 text-muted-foreground" />
                              </div>
                            )}
                            
                            {/* 内容 */}
                            <div className="flex-1 min-w-0">
                              <p className="truncate font-medium">
                                <HighlightText html={result.highlight} />
                              </p>
                              <div className="flex items-center gap-2 text-xs text-muted-foreground">
                                {result.path && (
                                  <span className="truncate max-w-[200px]">
                                    {result.path}
                                  </span>
                                )}
                                {result.size && result.size > 0 && (
                                  <span>{formatFileSize(result.size)}</span>
                                )}
                              </div>
                            </div>

                            {/* 类型标签 */}
                            <span className="text-xs text-muted-foreground px-2 py-0.5 rounded bg-muted">
                              {tTypes(result.type)}
                            </span>
                          </button>
                        );
                      })}
                    </div>
                  </div>
                ))}
              </div>
            ) : (
              <div className="py-12 text-center">
                <Search className="h-12 w-12 mx-auto text-muted-foreground/50 mb-3" />
                <p className="text-muted-foreground">
                  {t('noResults', { query: debouncedQuery })}
                </p>
                <p className="text-sm text-muted-foreground/70 mt-1">
                  {t('tryOtherKeywords')}
                </p>
              </div>
            )
          ) : (
            /* 无搜索关键词时显示建议和历史 */
            <div className="p-2">
              {/* 搜索建议 */}
              {suggestionsData?.suggestions && suggestionsData.suggestions.length > 0 && (
                <div className="mb-4">
                  <div className="px-3 py-2 text-xs font-medium text-muted-foreground flex items-center gap-1.5">
                    <TrendingUp className="h-3.5 w-3.5" />
                    {t('suggestions')}
                  </div>
                  <div className="space-y-0.5">
                    {suggestionsData.suggestions.slice(0, 5).map((suggestion, index) => (
                      <button
                        key={`${suggestion.type}-${index}`}
                        onClick={() => handleSelectSuggestion(suggestion.text)}
                        className="flex w-full items-center gap-3 rounded-lg px-3 py-2 text-left hover:bg-accent/50 transition-colors"
                      >
                        <Search className="h-4 w-4 text-muted-foreground" />
                        <span className="flex-1">{suggestion.text}</span>
                        <span className="text-xs text-muted-foreground">
                          {suggestion.type === 'recent' ? t('recent') : 
                           suggestion.type === 'popular' ? t('popular') : ''}
                        </span>
                      </button>
                    ))}
                  </div>
                </div>
              )}

              {/* 搜索历史 */}
              {historyData?.items && historyData.items.length > 0 && (
                <div>
                  <div className="px-3 py-2 text-xs font-medium text-muted-foreground flex items-center justify-between">
                    <span className="flex items-center gap-1.5">
                      <Clock className="h-3.5 w-3.5" />
                      {t('recentSearches')}
                    </span>
                    <button
                      onClick={() => clearHistory()}
                      className="text-xs text-muted-foreground hover:text-foreground transition-colors"
                    >
                      {t('clearAll')}
                    </button>
                  </div>
                  <div className="space-y-0.5">
                    {historyData.items.map((history) => (
                      <div
                        key={history.id}
                        className="flex items-center gap-3 rounded-lg px-3 py-2 hover:bg-accent/50 transition-colors group"
                      >
                        <button
                          onClick={() => handleSelectHistory(history.query)}
                          className="flex-1 flex items-center gap-3 text-left"
                        >
                          <Clock className="h-4 w-4 text-muted-foreground" />
                          <span>{history.query}</span>
                          <span className="text-xs text-muted-foreground">
                            {t('resultCount', { count: history.resultCount })}
                          </span>
                        </button>
                        <button
                          onClick={(e) => {
                            e.stopPropagation();
                            deleteHistoryItem(history.id);
                          }}
                          className="opacity-0 group-hover:opacity-100 p-1 hover:bg-accent rounded transition-all"
                        >
                          <Trash2 className="h-3.5 w-3.5 text-muted-foreground" />
                        </button>
                      </div>
                    ))}
                  </div>
                </div>
              )}

              {/* 空状态 */}
              {(!suggestionsData?.suggestions || suggestionsData.suggestions.length === 0) &&
               (!historyData?.items || historyData.items.length === 0) && (
                <div className="py-12 text-center text-muted-foreground">
                  <Search className="h-12 w-12 mx-auto text-muted-foreground/50 mb-3" />
                  <p>{t('startSearch')}</p>
                  <p className="text-sm text-muted-foreground/70 mt-1">
                    {t('supportSearch')}
                  </p>
                </div>
              )}
            </div>
          )}
        </div>

        {/* 快捷键提示 */}
        <div className="flex items-center justify-between border-t px-4 py-2.5 text-xs text-muted-foreground bg-muted/30">
          <div className="flex items-center gap-4">
            <span className="flex items-center gap-1">
              <kbd className="rounded bg-muted px-1.5 py-0.5 font-mono">↑↓</kbd>
              <span>{t('navigate')}</span>
            </span>
            <span className="flex items-center gap-1">
              <kbd className="rounded bg-muted px-1.5 py-0.5 font-mono">Enter</kbd>
              <span>{t('select')}</span>
            </span>
          </div>
          <div className="flex items-center gap-3">
            {isAdmin && (
              <button
                onClick={handleReindex}
                disabled={reindex.isPending}
                className="flex items-center gap-1 hover:text-foreground transition-colors disabled:opacity-50"
                title={t('reindexHint')}
              >
                {reindex.isPending ? (
                  <Loader2 className="h-3.5 w-3.5 animate-spin" />
                ) : (
                  <RefreshCw className="h-3.5 w-3.5" />
                )}
                {t('reindex')}
              </button>
            )}
            <span className="flex items-center gap-1">
              <kbd className="rounded bg-muted px-1.5 py-0.5 font-mono">Esc</kbd>
              <span>{t('closeSearch')}</span>
            </span>
          </div>
        </div>
      </div>
    </div>
  );
}
