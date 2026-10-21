'use client';

import { useState, useCallback, useMemo } from 'react';
import { motion, AnimatePresence } from 'framer-motion';
import { 
  Search, Sparkles, Image as ImageIcon, Loader2, X, Clock, AlertCircle,
  TrendingUp, Tag, Lightbulb, RefreshCw
} from 'lucide-react';
import { useTranslations, useLocale } from 'next-intl';
import { formatDateByLocale, formatDateTimeByLocale } from '@/lib/i18n-utils';
import { Input } from '@/components/ui/input';
import { Button } from '@/components/ui/button';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Badge } from '@/components/ui/badge';
import { cn } from '@/lib/utils';
import {
  sortByScore,
  addToSearchHistory,
  formatScoreAsPercentage,
  isValidSearchQuery,
  getAuthenticatedThumbnailUrl,
} from '@/lib/ai-utils';
import type { SemanticSearchResult } from '@/types/ai';

/**
 * 语义搜索组件的属性接口
 * @see 设计文档 - SemanticSearchProps
 */
export interface SemanticSearchProps {
  /** 执行搜索的回调函数 */
  onSearch: (query: string) => Promise<SemanticSearchResult[]>;
  /** 点击搜索结果的回调函数 */
  onResultClick?: (id: string) => void;
  /** 热门标签列表（可选） */
  popularTags?: string[];
  /** 搜索建议列表（可选） */
  suggestions?: string[];
  /** 是否显示动画 */
  enableAnimation?: boolean;
  /** 变体 */
  variant?: 'default' | 'compact' | 'fullscreen';
}

/**
 * 语义搜索组件的内部状态接口
 * @see 设计文档 - SemanticSearchState
 */
interface SemanticSearchState {
  /** 当前搜索词 */
  query: string;
  /** 搜索结果列表 */
  results: SemanticSearchResult[];
  /** 是否正在搜索 */
  isSearching: boolean;
  /** 是否已执行过搜索 */
  hasSearched: boolean;
  /** 搜索历史记录 */
  searchHistory: string[];
  /** 已加载的图片 ID 集合 */
  loadedImages: Set<string>;
  /** 错误信息 */
  error: string | null;
  /** 是否显示建议 */
  showSuggestions: boolean;
}

/**
 * 默认热门标签
 */
const DEFAULT_POPULAR_TAGS = [
  '风景', '人物', '美食', '动物', '建筑', '夜景', '海边', '山川',
];

/**
 * 默认搜索建议
 */
const DEFAULT_SUGGESTIONS = [
  '蓝天白云', '日落黄昏', '城市夜景', '家庭聚会', '宠物狗', '美食甜点',
  '海边沙滩', '山间小路', '花园花朵', '雪景冬天',
];

/**
 * 动画变体
 */
const containerVariants = {
  hidden: { opacity: 0 },
  visible: {
    opacity: 1,
    transition: { staggerChildren: 0.05 },
  },
};

const itemVariants = {
  hidden: { opacity: 0, scale: 0.9 },
  visible: { 
    opacity: 1, 
    scale: 1,
    transition: { type: 'spring' as const, stiffness: 300, damping: 24 },
  },
};

/**
 * 语义搜索组件
 * 
 * 支持使用自然语言搜索照片，如"海边日落"、"生日蛋糕"等。
 * 
 * 功能特性：
 * - 自然语言搜索：用户可以用描述性语言搜索照片
 * - 搜索建议：提供常用搜索词建议
 * - 热门标签：显示热门搜索标签
 * - 搜索历史：记录最近的搜索词，支持快速重复搜索
 * - 结果排序：按相似度分数降序排列搜索结果
 * - 加载状态：显示搜索进度和图片加载状态
 * - 错误处理：友好的错误提示和重试机制
 * - 改进的空状态：提供更友好的空状态提示
 * 
 * @param props - 组件属性
 * @returns 语义搜索组件
 * 
 * @see 需求 5.1 - 用户输入搜索词时返回语义相关的照片列表
 * @see 需求 5.2 - 搜索结果按相似度分数降序排列并显示匹配度百分比
 * @see 需求 5.3 - 搜索结果排序
 * @see 需求 5.4 - 改进空状态提示
 * @see 需求 5.5 - 搜索历史管理
 */
export function SemanticSearch({ 
  onSearch, 
  onResultClick,
  popularTags = DEFAULT_POPULAR_TAGS,
  suggestions = DEFAULT_SUGGESTIONS,
  enableAnimation = true,
  variant = 'default',
}: SemanticSearchProps) {
  // 组件状态管理
  const [state, setState] = useState<SemanticSearchState>({
    query: '',
    results: [],
    isSearching: false,
    hasSearched: false,
    searchHistory: [],
    loadedImages: new Set(),
    error: null,
    showSuggestions: false,
  });

  const t = useTranslations('ai');
  const locale = useLocale();

  const { query, results, isSearching, hasSearched, searchHistory, loadedImages, error, showSuggestions } = state;

  /**
   * 更新状态的辅助函数
   * @param updates - 要更新的状态字段
   */
  const updateState = useCallback((updates: Partial<SemanticSearchState>) => {
    setState(prev => ({ ...prev, ...updates }));
  }, []);

  /**
   * 过滤后的搜索建议（基于当前输入）
   */
  const filteredSuggestions = useMemo(() => {
    if (!query.trim()) return suggestions.slice(0, 6);
    const lowerQuery = query.toLowerCase();
    return suggestions
      .filter(s => s.toLowerCase().includes(lowerQuery) && s.toLowerCase() !== lowerQuery)
      .slice(0, 5);
  }, [query, suggestions]);

  /**
   * 执行搜索操作
   * 
   * @param searchQuery - 搜索词
   * @see 需求 5.1 - 返回语义相关的照片列表
   * @see 需求 5.3 - 按相似度分数降序排列
   */
  const handleSearch = useCallback(async (searchQuery: string) => {
    if (!isValidSearchQuery(searchQuery)) {
      return;
    }

    const trimmedQuery = searchQuery.trim();

    updateState({
      query: trimmedQuery,
      isSearching: true,
      hasSearched: true,
      error: null,
      showSuggestions: false,
    });
    
    try {
      const searchResults = await onSearch(trimmedQuery);
      
      // 按分数降序排序
      const sortedResults = sortByScore(searchResults);
      
      // 更新搜索历史
      const newHistory = addToSearchHistory(searchHistory, trimmedQuery);
      
      updateState({
        results: sortedResults,
        searchHistory: newHistory,
        isSearching: false,
      });
    } catch (err) {
      console.error('语义搜索失败:', err);
      const errorMessage = err instanceof Error ? err.message : t('messages.searchFailed');
      updateState({
        results: [],
        isSearching: false,
        error: errorMessage,
      });
    }
  }, [onSearch, searchHistory, updateState, t]);

  /**
   * 处理表单提交
   */
  const handleSubmit = useCallback((e: React.FormEvent) => {
    e.preventDefault();
    handleSearch(query);
  }, [handleSearch, query]);

  /**
   * 处理搜索历史项点击
   * @see 需求 5.5 - 点击搜索历史项时自动执行该搜索
   */
  const handleHistoryClick = useCallback((historyItem: string) => {
    updateState({ query: historyItem });
    handleSearch(historyItem);
  }, [handleSearch, updateState]);

  /**
   * 处理标签点击
   */
  const handleTagClick = useCallback((tag: string) => {
    updateState({ query: tag });
    handleSearch(tag);
  }, [handleSearch, updateState]);

  /**
   * 处理建议点击
   */
  const handleSuggestionClick = useCallback((suggestion: string) => {
    updateState({ query: suggestion, showSuggestions: false });
    handleSearch(suggestion);
  }, [handleSearch, updateState]);

  /**
   * 处理图片加载完成
   */
  const handleImageLoad = useCallback((id: string) => {
    setState(prev => ({
      ...prev,
      loadedImages: new Set(prev.loadedImages).add(id),
    }));
  }, []);

  /**
   * 清除搜索状态
   */
  const clearSearch = useCallback(() => {
    updateState({
      query: '',
      results: [],
      hasSearched: false,
      error: null,
      loadedImages: new Set(),
      showSuggestions: false,
    });
  }, [updateState]);

  /**
   * 重试搜索
   */
  const retrySearch = useCallback(() => {
    if (isValidSearchQuery(query)) {
      handleSearch(query);
    }
  }, [handleSearch, query]);

  /**
   * 清除搜索历史
   */
  const clearHistory = useCallback(() => {
    updateState({ searchHistory: [] });
  }, [updateState]);

  // 紧凑模式
  if (variant === 'compact') {
    return (
      <form onSubmit={handleSubmit} className="relative">
        <div className="relative">
          <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
          <Input
            value={query}
            onChange={(e) => updateState({ query: e.target.value })}
            placeholder={t('search.placeholderCompact')}
            className="pl-9 pr-16 h-10"
            disabled={isSearching}
          />
          <Button
            type="submit"
            size="sm"
            disabled={!isValidSearchQuery(query) || isSearching}
            className="absolute right-1 top-1/2 -translate-y-1/2 h-8"
          >
            {isSearching ? <Loader2 className="h-4 w-4 animate-spin" /> : t('search.searchBtn')}
          </Button>
        </div>
      </form>
    );
  }

  return (
    <div className="space-y-6">
      {/* 搜索框 */}
      <form onSubmit={handleSubmit} className="relative">
        <div className="relative">
          <Sparkles className="absolute left-4 top-1/2 -translate-y-1/2 h-5 w-5 text-primary" />
          <Input
            value={query}
            onChange={(e) => updateState({ query: e.target.value, showSuggestions: true })}
            onFocus={() => updateState({ showSuggestions: true })}
            onBlur={() => setTimeout(() => updateState({ showSuggestions: false }), 200)}
            placeholder={t('search.placeholder')}
            className="pl-12 pr-24 h-14 text-lg rounded-xl border-2 focus:border-primary"
            autoFocus
            disabled={isSearching}
            aria-label={t('search.searchLabel')}
          />
          <div className="absolute right-2 top-1/2 -translate-y-1/2 flex items-center gap-2">
            {query && (
              <Button
                type="button"
                variant="ghost"
                size="icon"
                onClick={clearSearch}
                className="h-8 w-8"
                disabled={isSearching}
                aria-label={t('search.clearSearch')}
              >
                <X className="h-4 w-4" />
              </Button>
            )}
            <Button
              type="submit"
              disabled={!isValidSearchQuery(query) || isSearching}
              className="h-10"
              aria-label={isSearching ? t('search.searching') : t('search.searchBtn')}
            >
              {isSearching ? (
                <Loader2 className="h-4 w-4 animate-spin" />
              ) : (
                <>
                  <Search className="h-4 w-4 mr-2" />
                  {t('search.searchBtn')}
                </>
              )}
            </Button>
          </div>
        </div>

        {/* 搜索建议下拉 */}
        <AnimatePresence>
          {showSuggestions && filteredSuggestions.length > 0 && !hasSearched && (
            <motion.div
              initial={{ opacity: 0, y: -10 }}
              animate={{ opacity: 1, y: 0 }}
              exit={{ opacity: 0, y: -10 }}
              className="absolute z-10 w-full mt-2 p-2 bg-popover border rounded-lg shadow-lg"
            >
              <div className="flex items-center gap-2 px-2 py-1 text-xs text-muted-foreground mb-1">
                <Lightbulb className="h-3 w-3" />
                {t('search.suggestions')}
              </div>
              {filteredSuggestions.map((suggestion, index) => (
                <button
                  key={`${suggestion}-${index}`}
                  type="button"
                  onClick={() => handleSuggestionClick(suggestion)}
                  className="w-full text-left px-3 py-2 text-sm rounded-md hover:bg-muted transition-colors"
                >
                  {suggestion}
                </button>
              ))}
            </motion.div>
          )}
        </AnimatePresence>
      </form>

      {/* 错误提示 */}
      <AnimatePresence>
        {error && (
          <motion.div
            initial={{ opacity: 0, height: 0 }}
            animate={{ opacity: 1, height: 'auto' }}
            exit={{ opacity: 0, height: 0 }}
          >
            <Alert variant="destructive">
              <AlertCircle className="h-4 w-4" />
              <AlertDescription className="flex items-center justify-between">
                <span>{error}</span>
                <Button
                  variant="outline"
                  size="sm"
                  onClick={retrySearch}
                  className="ml-4"
                >
                  <RefreshCw className="h-3 w-3 mr-1" />
                  {t('actions.retry')}
                </Button>
              </AlertDescription>
            </Alert>
          </motion.div>
        )}
      </AnimatePresence>

      {/* 初始状态：热门标签和搜索历史 */}
      {!hasSearched && !error && (
        <motion.div
          initial={enableAnimation ? { opacity: 0, y: 20 } : undefined}
          animate={enableAnimation ? { opacity: 1, y: 0 } : undefined}
          className="space-y-6"
        >
          {/* 热门标签 */}
          <div className="space-y-3">
            <h3 className="text-sm font-medium text-muted-foreground flex items-center gap-2">
              <TrendingUp className="h-4 w-4" />
              {t('search.popularTags')}
            </h3>
            <div className="flex flex-wrap gap-2">
              {popularTags.map((tag, index) => (
                <motion.button
                  key={`${tag}-${index}`}
                  onClick={() => handleTagClick(tag)}
                  className="inline-flex items-center gap-1 px-3 py-1.5 rounded-full bg-primary/10 text-primary text-sm hover:bg-primary/20 transition-colors"
                  whileHover={enableAnimation ? { scale: 1.05 } : undefined}
                  whileTap={enableAnimation ? { scale: 0.95 } : undefined}
                >
                  <Tag className="h-3 w-3" />
                  {tag}
                </motion.button>
              ))}
            </div>
          </div>

          {/* 搜索历史 */}
          {searchHistory.length > 0 && (
            <div className="space-y-3">
              <div className="flex items-center justify-between">
                <h3 className="text-sm font-medium text-muted-foreground flex items-center gap-2">
                  <Clock className="h-4 w-4" />
                  {t('search.recentSearch')}
                </h3>
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={clearHistory}
                  className="h-6 text-xs"
                >
                  {t('search.clearHistory')}
                </Button>
              </div>
              <div className="flex flex-wrap gap-2">
                {searchHistory.map((historyItem, index) => (
                  <button
                    key={`${historyItem}-${index}`}
                    onClick={() => handleHistoryClick(historyItem)}
                    className="px-3 py-1.5 rounded-full bg-muted text-sm hover:bg-primary/10 hover:text-primary transition-colors"
                    aria-label={t('search.searchPrefix', { term: historyItem })}
                  >
                    {historyItem}
                  </button>
                ))}
              </div>
            </div>
          )}

          {/* 搜索提示 */}
          <div className="text-center py-8">
            <motion.div 
              className="w-20 h-20 rounded-full bg-gradient-to-br from-primary/20 to-primary/5 flex items-center justify-center mx-auto mb-4"
              animate={enableAnimation ? { 
                scale: [1, 1.05, 1],
                rotate: [0, 5, -5, 0],
              } : undefined}
              transition={{ duration: 4, repeat: Infinity, ease: 'easeInOut' }}
            >
              <Sparkles className="w-10 h-10 text-primary" />
            </motion.div>
            <h3 className="text-lg font-medium mb-2">{t('search.aiSemanticSearch')}</h3>
            <p className="text-muted-foreground max-w-md mx-auto text-sm leading-relaxed">
              {t('search.aiSearchDesc')}
            </p>
            <div className="flex flex-wrap justify-center gap-2 mt-4 text-xs text-muted-foreground">
              <span className="px-2 py-1 rounded bg-muted">蓝天白云</span>
              <span className="px-2 py-1 rounded bg-muted">美食</span>
              <span className="px-2 py-1 rounded bg-muted">宠物狗</span>
              <span className="px-2 py-1 rounded bg-muted">城市夜景</span>
            </div>
          </div>
        </motion.div>
      )}

      {/* 搜索结果 */}
      {hasSearched && (
        <div>
          {/* 结果统计 */}
          <div className="flex items-center justify-between mb-4">
            <p className="text-sm text-muted-foreground">
              {isSearching ? (
                <span className="flex items-center gap-2">
                  <Loader2 className="h-4 w-4 animate-spin" />
                  {t('search.searchingText')}
                </span>
              ) : results.length > 0 ? (
                <>
                  {t('search.foundPhotos', { count: results.length })}
                  <Badge variant="secondary" className="ml-2 text-xs">
                    {t('search.sortByScore')}
                  </Badge>
                </>
              ) : (
                t('search.noResults')
              )}
            </p>
            {results.length > 0 && !isSearching && (
              <Button variant="ghost" size="sm" onClick={clearSearch}>
                <X className="h-4 w-4 mr-1" />
                {t('search.clearResults')}
              </Button>
            )}
          </div>

          {/* 结果网格 */}
          {results.length > 0 ? (
            <motion.div 
              className="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 xl:grid-cols-6 gap-2"
              variants={enableAnimation ? containerVariants : undefined}
              initial={enableAnimation ? 'hidden' : undefined}
              animate={enableAnimation ? 'visible' : undefined}
            >
              {results.map((result) => (
                <motion.div
                  key={result.id}
                  variants={enableAnimation ? itemVariants : undefined}
                  className={cn(
                    'group relative aspect-square cursor-pointer overflow-hidden rounded-lg bg-muted',
                    'transition-all duration-200 hover:ring-2 hover:ring-primary hover:shadow-lg'
                  )}
                  onClick={() => onResultClick?.(result.id)}
                  role="button"
                  tabIndex={0}
                  onKeyDown={(e) => {
                    if (e.key === 'Enter' || e.key === ' ') {
                      e.preventDefault();
                      onResultClick?.(result.id);
                    }
                  }}
                  aria-label={t('search.viewPhoto', { name: result.name, score: formatScoreAsPercentage(result.score) })}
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
                  <div className="absolute top-2 right-2 px-2 py-0.5 rounded-full bg-black/60 text-white text-xs font-medium">
                    {formatScoreAsPercentage(result.score)}
                  </div>

                  {/* 悬停信息 */}
                  <div className="absolute inset-0 bg-gradient-to-t from-black/70 via-black/20 to-transparent opacity-0 group-hover:opacity-100 transition-opacity">
                    <div className="absolute bottom-0 left-0 right-0 p-3 text-white">
                      <p className="text-sm font-medium truncate">{result.name}</p>
                      {result.takenAt && (
                        <p className="text-xs opacity-75 mt-0.5">
                          {formatDateByLocale(result.takenAt, locale)}
                        </p>
                      )}
                    </div>
                  </div>
                </motion.div>
              ))}
            </motion.div>
          ) : !isSearching && !error ? (
            /* 无结果提示 - 改进的空状态 */
            <motion.div 
              className="text-center py-12"
              initial={enableAnimation ? { opacity: 0, y: 20 } : undefined}
              animate={enableAnimation ? { opacity: 1, y: 0 } : undefined}
            >
              <div className="w-20 h-20 rounded-full bg-muted flex items-center justify-center mx-auto mb-4">
                <ImageIcon className="w-10 h-10 text-muted-foreground" />
              </div>
              <h3 className="text-lg font-medium mb-2">{t('search.noResultsTitle')}</h3>
              <p className="text-muted-foreground text-sm max-w-md mx-auto mb-6">
                {t('search.noResultsDesc', { query })}
              </p>
              
              {/* 建议操作 */}
              <div className="space-y-4">
                <p className="text-xs text-muted-foreground">{t('search.trySuggestions')}</p>
                <div className="flex flex-wrap justify-center gap-2">
                  {suggestions.slice(0, 4).map((suggestion, index) => (
                    <Button
                      key={`${suggestion}-${index}`}
                      variant="outline"
                      size="sm"
                      onClick={() => handleSuggestionClick(suggestion)}
                    >
                      {suggestion}
                    </Button>
                  ))}
                </div>
                <Button variant="ghost" size="sm" onClick={clearSearch}>
                  <RefreshCw className="h-4 w-4 mr-1" />
                  {t('search.reSearch')}
                </Button>
              </div>
            </motion.div>
          ) : null}
        </div>
      )}
    </div>
  );
}
