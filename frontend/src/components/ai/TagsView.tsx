'use client';

import { useState, useCallback, useMemo } from 'react';
import { Tag, Image as ImageIcon, ChevronRight, Loader2, AlertCircle } from 'lucide-react';
import { useTranslations } from 'next-intl';
import { cn } from '@/lib/utils';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { getAuthenticatedThumbnailUrl, sortByScore } from '@/lib/ai-utils';
import type { SemanticSearchResult } from '@/types/ai';

/**
 * 标签分类
 */
interface TagCategory {
  name: string;
  icon: string;
  tags: string[];
}

/**
 * 预定义的标签分类
 */
const TAG_CATEGORIES: TagCategory[] = [
  {
    name: 'scene',
    icon: '🏞️',
    tags: ['海边', '山景', '城市', '室内', '户外', '夜景', '日落', '日出'],
  },
  {
    name: 'activity',
    icon: '🎉',
    tags: ['聚会', '旅行', '运动', '工作', '学习', '购物', '美食', '休闲'],
  },
  {
    name: 'people',
    icon: '👥',
    tags: ['自拍', '合影', '家庭', '朋友', '同事', '儿童', '宠物'],
  },
  {
    name: 'objects',
    icon: '📦',
    tags: ['美食', '花卉', '建筑', '交通工具', '电子产品', '服装', '艺术品'],
  },
  {
    name: 'season',
    icon: '🌸',
    tags: ['春天', '夏天', '秋天', '冬天', '雪景', '花开'],
  },
  {
    name: 'mood',
    icon: '😊',
    tags: ['开心', '温馨', '浪漫', '壮观', '宁静', '热闹'],
  },
];

interface TagsViewProps {
  /** 点击标签时的搜索回调 */
  onTagClick: (tag: string) => Promise<SemanticSearchResult[]>;
  /** 点击搜索结果的回调 */
  onResultClick?: (id: string) => void;
}

/**
 * 标签视图组件内部状态
 */
interface TagsViewState {
  /** 当前选中的标签 */
  selectedTag: string | null;
  /** 搜索结果 */
  results: SemanticSearchResult[];
  /** 是否正在加载 */
  isLoading: boolean;
  /** 已加载的图片 ID 集合 */
  loadedImages: Set<string>;
  /** 错误信息 */
  error: string | null;
}

/**
 * 标签视图组件
 * 
 * 展示自动分类的标签，点击标签可搜索相关照片。
 * 
 * 功能特性：
 * - 标签分类显示：按场景、活动、人物等分类展示标签
 * - 标签搜索：点击标签执行语义搜索
 * - 面包屑导航：支持返回标签分类列表
 * - 结果排序：按相似度分数降序排列
 * - 错误处理：友好的错误提示和重试机制
 * 
 * @param props - 组件属性
 * @returns 标签视图组件
 * 
 * @see 需求 3.1 - 显示自动分类的标签列表
 * @see 需求 3.2 - 点击标签显示该标签下的所有照片
 * @see 需求 3.3 - 支持面包屑导航返回标签列表
 * @see 需求 3.4 - 标签为空时显示友好提示
 */
export function TagsView({ onTagClick, onResultClick }: TagsViewProps) {
  const t = useTranslations('ai');
  // 组件状态管理
  const [state, setState] = useState<TagsViewState>({
    selectedTag: null,
    results: [],
    isLoading: false,
    loadedImages: new Set(),
    error: null,
  });

  const { selectedTag, results, isLoading, loadedImages, error } = state;

  /**
   * 更新状态的辅助函数
   */
  const updateState = useCallback((updates: Partial<TagsViewState>) => {
    setState(prev => ({ ...prev, ...updates }));
  }, []);

  /**
   * 处理标签点击
   * @param tag - 点击的标签
   * @see 需求 3.2 - 点击标签显示该标签下的所有照片
   */
  const handleTagClick = useCallback(async (tag: string) => {
    updateState({
      selectedTag: tag,
      isLoading: true,
      results: [],
      error: null,
      loadedImages: new Set(),
    });
    
    try {
      const searchResults = await onTagClick(tag);
      // 使用工具函数对结果按分数排序
      const sortedResults = sortByScore(searchResults);
      updateState({
        results: sortedResults,
        isLoading: false,
      });
    } catch (err) {
      console.error('标签搜索失败:', err);
      const errorMessage = err instanceof Error ? err.message : t('messages.searchFailed');
      updateState({
        isLoading: false,
        error: errorMessage,
      });
    }
  }, [onTagClick, updateState, t]);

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
   * 清除选择，返回标签分类列表
   * @see 需求 3.3 - 支持面包屑导航返回标签列表
   */
  const clearSelection = useCallback(() => {
    updateState({
      selectedTag: null,
      results: [],
      error: null,
      loadedImages: new Set(),
    });
  }, [updateState]);

  /**
   * 重试搜索
   */
  const retrySearch = useCallback(() => {
    if (selectedTag) {
      handleTagClick(selectedTag);
    }
  }, [selectedTag, handleTagClick]);

  /**
   * 处理结果点击
   */
  const handleResultClick = useCallback((id: string) => {
    onResultClick?.(id);
  }, [onResultClick]);

  /**
   * 处理键盘事件
   */
  const handleResultKeyDown = useCallback((e: React.KeyboardEvent, id: string) => {
    if (e.key === 'Enter' || e.key === ' ') {
      e.preventDefault();
      handleResultClick(id);
    }
  }, [handleResultClick]);

  // 使用 useMemo 缓存标签分类渲染
  const tagCategoriesContent = useMemo(() => (
    <div className="space-y-6">
      {TAG_CATEGORIES.map((category) => (
        <div key={category.name}>
          <h3 className="text-sm font-medium mb-3 flex items-center gap-2">
            <span>{category.icon}</span>
            {t(`tags.${category.name}`)}
          </h3>
          <div className="flex flex-wrap gap-2">
            {category.tags.map((tag) => (
              <button
                key={tag}
                onClick={() => handleTagClick(tag)}
                className="px-3 py-1.5 rounded-full bg-muted text-sm hover:bg-primary/10 hover:text-primary transition-colors flex items-center gap-1"
                aria-label={t('tags.searchTag', { tag })}
              >
                <Tag className="h-3 w-3" />
                {tag}
              </button>
            ))}
          </div>
        </div>
      ))}
    </div>
  ), [handleTagClick, t]);

  return (
    <div className="space-y-6">
      {/* 标签分类 - 需求 3.1: 显示自动分类的标签列表 */}
      {!selectedTag && tagCategoriesContent}

      {/* 选中标签的结果 */}
      {selectedTag && (
        <div>
          {/* 面包屑导航 - 需求 3.3: 支持面包屑导航返回标签列表 */}
          <nav className="flex items-center gap-2 mb-4 text-sm" aria-label={t('tags.breadcrumb')}>
            <button
              onClick={clearSelection}
              className="text-muted-foreground hover:text-foreground transition-colors"
              aria-label={t('tags.backToTags')}
            >
              {t('tags.tagCategory')}
            </button>
            <ChevronRight className="h-4 w-4 text-muted-foreground" aria-hidden="true" />
            <span className="font-medium flex items-center gap-1" aria-current="page">
              <Tag className="h-3 w-3" />
              {selectedTag}
            </span>
          </nav>

          {/* 错误提示 */}
          {error && (
            <Alert variant="destructive" className="mb-4">
              <AlertCircle className="h-4 w-4" />
              <AlertDescription className="flex items-center justify-between">
                <span>{error}</span>
                <Button
                  variant="outline"
                  size="sm"
                  onClick={retrySearch}
                  className="ml-4"
                >
                  {t('actions.retry')}
                </Button>
              </AlertDescription>
            </Alert>
          )}

          {/* 加载状态 */}
          {isLoading && (
            <div className="flex items-center justify-center py-12" role="status" aria-label={t('tags.loading')}>
              <Loader2 className="h-8 w-8 animate-spin text-primary" />
              <span className="sr-only">{t('tags.loading')}</span>
            </div>
          )}

          {/* 结果统计 */}
          {!isLoading && !error && (
            <p className="text-sm text-muted-foreground mb-4">
              {results.length > 0 ? (
                t('tags.foundPhotos', { count: results.length })
              ) : (
                t('tags.noResults')
              )}
            </p>
          )}

          {/* 结果网格 - 需求 3.2: 点击标签显示该标签下的所有照片 */}
          {!isLoading && !error && results.length > 0 && (
            <div 
              className="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 xl:grid-cols-6 gap-2"
              role="list"
              aria-label={t('tags.searchResults')}
            >
              {results.map((result) => (
                <div
                  key={result.id}
                  className={cn(
                    'group relative aspect-square cursor-pointer overflow-hidden rounded-lg bg-muted',
                    'transition-all duration-200 hover:ring-2 hover:ring-primary'
                  )}
                  onClick={() => handleResultClick(result.id)}
                  role="listitem"
                  tabIndex={0}
                  onKeyDown={(e) => handleResultKeyDown(e, result.id)}
                  aria-label={t('tags.viewPhoto', { name: result.name })}
                >
                  {/* 加载占位符 */}
                  {!loadedImages.has(result.id) && (
                    <div className="absolute inset-0 flex items-center justify-center bg-muted animate-pulse">
                      <ImageIcon className="h-8 w-8 text-muted-foreground/50" />
                    </div>
                  )}

                  {/* 照片 - 使用工具函数生成认证 URL */}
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

                  {/* 悬停信息 */}
                  <div className="absolute inset-0 bg-gradient-to-t from-black/60 via-transparent to-transparent opacity-0 group-hover:opacity-100 transition-opacity">
                    <div className="absolute bottom-0 left-0 right-0 p-2 text-white">
                      <p className="text-xs truncate">{result.name}</p>
                    </div>
                  </div>
                </div>
              ))}
            </div>
          )}

          {/* 空状态 - 需求 3.4: 标签为空时显示友好提示 */}
          {!isLoading && !error && results.length === 0 && (
            <div className="text-center py-12">
              <div className="w-16 h-16 rounded-full bg-muted flex items-center justify-center mx-auto mb-4">
                <ImageIcon className="w-8 h-8 text-muted-foreground" />
              </div>
              <h3 className="text-lg font-medium mb-2">{t('tags.noResultsTitle')}</h3>
              <p className="text-muted-foreground text-sm max-w-md mx-auto">
                {t('tags.noResultsDesc')}
                <br />
                {t('tags.noResultsHint')}
              </p>
            </div>
          )}
        </div>
      )}
    </div>
  );
}
