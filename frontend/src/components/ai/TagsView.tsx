'use client';

import { useState } from 'react';
import { Tag, Image as ImageIcon, ChevronRight, Loader2 } from 'lucide-react';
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
    name: '场景',
    icon: '🏞️',
    tags: ['海边', '山景', '城市', '室内', '户外', '夜景', '日落', '日出'],
  },
  {
    name: '活动',
    icon: '🎉',
    tags: ['聚会', '旅行', '运动', '工作', '学习', '购物', '美食', '休闲'],
  },
  {
    name: '人物',
    icon: '👥',
    tags: ['自拍', '合影', '家庭', '朋友', '同事', '儿童', '宠物'],
  },
  {
    name: '物品',
    icon: '📦',
    tags: ['美食', '花卉', '建筑', '交通工具', '电子产品', '服装', '艺术品'],
  },
  {
    name: '季节',
    icon: '🌸',
    tags: ['春天', '夏天', '秋天', '冬天', '雪景', '花开'],
  },
  {
    name: '情绪',
    icon: '😊',
    tags: ['开心', '温馨', '浪漫', '壮观', '宁静', '热闹'],
  },
];

interface TagsViewProps {
  onTagClick: (tag: string) => Promise<SemanticSearchResult[]>;
  onResultClick?: (id: string) => void;
}

/**
 * 标签视图组件
 * 展示自动分类的标签，点击标签可搜索相关照片
 * Requirements: 9.6
 */
export function TagsView({ onTagClick, onResultClick }: TagsViewProps) {
  const [selectedTag, setSelectedTag] = useState<string | null>(null);
  const [results, setResults] = useState<SemanticSearchResult[]>([]);
  const [isLoading, setIsLoading] = useState(false);
  const [loadedImages, setLoadedImages] = useState<Set<string>>(new Set());

  const handleTagClick = async (tag: string) => {
    setSelectedTag(tag);
    setIsLoading(true);
    setResults([]);
    
    try {
      const searchResults = await onTagClick(tag);
      setResults(searchResults);
    } catch (error) {
      console.error('标签搜索失败:', error);
    } finally {
      setIsLoading(false);
    }
  };

  const handleImageLoad = (id: string) => {
    setLoadedImages((prev) => new Set(prev).add(id));
  };

  const clearSelection = () => {
    setSelectedTag(null);
    setResults([]);
  };

  return (
    <div className="space-y-6">
      {/* 标签分类 */}
      {!selectedTag && (
        <div className="space-y-6">
          {TAG_CATEGORIES.map((category) => (
            <div key={category.name}>
              <h3 className="text-sm font-medium mb-3 flex items-center gap-2">
                <span>{category.icon}</span>
                {category.name}
              </h3>
              <div className="flex flex-wrap gap-2">
                {category.tags.map((tag) => (
                  <button
                    key={tag}
                    onClick={() => handleTagClick(tag)}
                    className="px-3 py-1.5 rounded-full bg-muted text-sm hover:bg-primary/10 hover:text-primary transition-colors flex items-center gap-1"
                  >
                    <Tag className="h-3 w-3" />
                    {tag}
                  </button>
                ))}
              </div>
            </div>
          ))}
        </div>
      )}

      {/* 选中标签的结果 */}
      {selectedTag && (
        <div>
          {/* 面包屑导航 */}
          <div className="flex items-center gap-2 mb-4 text-sm">
            <button
              onClick={clearSelection}
              className="text-muted-foreground hover:text-foreground transition-colors"
            >
              标签分类
            </button>
            <ChevronRight className="h-4 w-4 text-muted-foreground" />
            <span className="font-medium flex items-center gap-1">
              <Tag className="h-3 w-3" />
              {selectedTag}
            </span>
          </div>

          {/* 加载状态 */}
          {isLoading && (
            <div className="flex items-center justify-center py-12">
              <Loader2 className="h-8 w-8 animate-spin text-primary" />
            </div>
          )}

          {/* 结果统计 */}
          {!isLoading && (
            <p className="text-sm text-muted-foreground mb-4">
              {results.length > 0 ? (
                <>
                  找到 <span className="font-medium text-foreground">{results.length}</span> 张相关照片
                </>
              ) : (
                '未找到相关照片'
              )}
            </p>
          )}

          {/* 结果网格 */}
          {!isLoading && results.length > 0 && (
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

          {/* 空状态 */}
          {!isLoading && results.length === 0 && (
            <div className="text-center py-12">
              <div className="w-16 h-16 rounded-full bg-muted flex items-center justify-center mx-auto mb-4">
                <ImageIcon className="w-8 h-8 text-muted-foreground" />
              </div>
              <h3 className="text-lg font-medium mb-2">未找到相关照片</h3>
              <p className="text-muted-foreground text-sm">
                尝试其他标签，或确保照片已经过 AI 处理
              </p>
            </div>
          )}
        </div>
      )}
    </div>
  );
}
