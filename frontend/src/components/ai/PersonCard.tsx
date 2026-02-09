/**
 * 增强的人物卡片组件
 * 支持多种显示模式和丰富的交互效果
 * 集成图片懒加载，仅加载可视区域内的图片
 * 
 * Requirements: 4.1, 4.2, 4.3, 4.4, 10.2
 * @see 属性 13 - 图片懒加载
 */

'use client';

import { useState, useMemo, useRef, useEffect, useCallback } from 'react';
import { motion } from 'framer-motion';
import { User, Edit2, Image as ImageIcon, MoreHorizontal, Trash2, Merge } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { useTranslations } from 'next-intl';
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogFooter,
  DialogDescription,
} from '@/components/ui/dialog';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu';
import { cn } from '@/lib/utils';
import { getAccessToken } from '@/lib/api';
import { API_BASE_URL } from '@/lib/constants';
import type { Person } from '@/types/ai';

// ============================================================================
// 懒加载图片状态类型
// ============================================================================

type LazyImageState = 'idle' | 'loading' | 'loaded' | 'error';

/**
 * 照片类型（用于最近照片预览）
 */
export interface Photo {
  id: string;
  thumbnailUrl: string;
  name?: string;
}

/**
 * 卡片变体类型
 */
export type PersonCardVariant = 'default' | 'compact' | 'detailed';

/**
 * 人物卡片属性
 */
export interface PersonCardProps {
  /** 人物数据 */
  person: Person;
  /** 最近照片预览（最多 4 张） */
  recentPhotos?: Photo[];
  /** 是否选中 */
  selected?: boolean;
  /** 选择回调 */
  onSelect?: (id: string) => void;
  /** 名称变更回调 */
  onNameChange?: (id: string, name: string) => void;
  /** 点击回调 */
  onClick?: (id: string) => void;
  /** 删除回调 */
  onDelete?: (id: string) => void;
  /** 合并回调 */
  onMerge?: (id: string) => void;
  /** 卡片变体 */
  variant?: PersonCardVariant;
  /** 是否显示操作菜单 */
  showActions?: boolean;
  /** 自定义类名 */
  className?: string;
}

// 生成带认证 token 的缩略图 URL
function getAuthenticatedThumbnailUrl(thumbnailUrl: string): string {
  const token = getAccessToken();
  if (!token) return thumbnailUrl;
  
  // 判断是否为完整 URL
  const isAbsoluteUrl = thumbnailUrl.startsWith('http://') || thumbnailUrl.startsWith('https://');
  
  let fullUrl: string;
  if (isAbsoluteUrl) {
    fullUrl = thumbnailUrl;
  } else {
    // 确保路径以 / 开头
    const normalizedPath = thumbnailUrl.startsWith('/') ? thumbnailUrl : `/${thumbnailUrl}`;
    
    // 如果路径已经包含 /api/v1，则只使用基础域名
    // API_BASE_URL 格式为 http://localhost:5000/api/v1
    if (normalizedPath.startsWith('/api/v1')) {
      // 从 API_BASE_URL 中提取基础域名（去掉 /api/v1 部分）
      const baseOrigin = API_BASE_URL.replace(/\/api\/v1$/, '');
      fullUrl = `${baseOrigin}${normalizedPath}`;
    } else {
      // 路径不包含 /api/v1，直接拼接
      fullUrl = `${API_BASE_URL}${normalizedPath}`;
    }
  }
  
  const separator = fullUrl.includes('?') ? '&' : '?';
  return `${fullUrl}${separator}token=${encodeURIComponent(token)}`;
}

// ============================================================================
// 懒加载图片 Hook（内联实现，避免循环依赖）
// ============================================================================

/**
 * 使用 Intersection Observer 实现图片懒加载
 * 只有当图片进入可视区域时才发起加载请求
 * 
 * @see 需求 10.2 - 图片懒加载
 * @see 属性 13 - 图片懒加载
 */
function useLazyImageInternal(
  src: string | undefined,
  options: {
    rootMargin?: string;
    threshold?: number;
    disabled?: boolean;
  } = {}
) {
  const {
    rootMargin = '100px',
    threshold = 0,
    disabled = false,
  } = options;

  const [isInView, setIsInView] = useState(disabled);
  const [loadState, setLoadState] = useState<LazyImageState>('idle');
  const containerRef = useRef<HTMLDivElement>(null);
  const observerRef = useRef<IntersectionObserver | null>(null);

  // 设置 Intersection Observer
  useEffect(() => {
    if (disabled) {
      setIsInView(true);
      return;
    }

    const element = containerRef.current;
    if (!element) return;

    if (!('IntersectionObserver' in window)) {
      setIsInView(true);
      return;
    }

    observerRef.current = new IntersectionObserver(
      (entries) => {
        entries.forEach((entry) => {
          if (entry.isIntersecting) {
            setIsInView(true);
            observerRef.current?.unobserve(entry.target);
          }
        });
      },
      { rootMargin, threshold }
    );

    observerRef.current.observe(element);

    return () => {
      observerRef.current?.disconnect();
      observerRef.current = null;
    };
  }, [disabled, rootMargin, threshold]);

  // 处理图片加载
  const handleLoad = useCallback(() => {
    setLoadState('loaded');
  }, []);

  const handleError = useCallback(() => {
    setLoadState('error');
  }, []);

  // 当进入视口且有 src 时，开始加载
  useEffect(() => {
    if (isInView && src && loadState === 'idle') {
      setLoadState('loading');
    }
  }, [isInView, src, loadState]);

  // 当 src 变化时重置状态
  useEffect(() => {
    setLoadState('idle');
  }, [src]);

  return {
    containerRef,
    isInView,
    loadState,
    isLoaded: loadState === 'loaded',
    isError: loadState === 'error',
    shouldLoad: isInView && !!src,
    handleLoad,
    handleError,
  };
}

/**
 * 增强的人物卡片组件
 */
export function PersonCard({
  person,
  recentPhotos = [],
  selected,
  onSelect,
  onNameChange,
  onClick,
  onDelete,
  onMerge,
  variant = 'default',
  showActions = true,
  className,
}: PersonCardProps) {
  const [isEditing, setIsEditing] = useState(false);
  const [newName, setNewName] = useState(person.name || '');
  const [hoveredPhotoIndex, setHoveredPhotoIndex] = useState<number | null>(null);
  const t = useTranslations('ai');

  // 使用懒加载 Hook 处理封面图片
  // @see 需求 10.2 - 图片懒加载
  const {
    containerRef,
    isInView,
    isLoaded: coverLoaded,
    isError: coverError,
    shouldLoad: shouldLoadCover,
    handleLoad: handleCoverLoad,
    handleError: handleCoverError,
  } = useLazyImageInternal(person.coverPhotoUrl ?? undefined, {
    rootMargin: '200px', // 提前 200px 开始加载
  });

  // 限制最近照片数量为 4 张
  const displayPhotos = useMemo(() => recentPhotos.slice(0, 4), [recentPhotos]);

  const handleSaveName = () => {
    if (onNameChange && newName.trim()) {
      onNameChange(person.id, newName.trim());
    }
    setIsEditing(false);
  };

  const handleCardClick = (e: React.MouseEvent) => {
    // 如果点击的是按钮或选择框，不触发卡片点击
    if ((e.target as HTMLElement).closest('button') || 
        (e.target as HTMLElement).closest('[data-select]') ||
        (e.target as HTMLElement).closest('[data-dropdown]')) {
      return;
    }
    onClick?.(person.id);
  };

  // 渲染选择复选框
  const renderCheckbox = () => {
    if (!onSelect) return null;
    
    return (
      <div
        data-select
        className="absolute top-2 left-2 z-10"
        onClick={(e) => {
          e.stopPropagation();
          onSelect(person.id);
        }}
      >
        <motion.div
          whileHover={{ scale: 1.1 }}
          whileTap={{ scale: 0.95 }}
          className={cn(
            'w-6 h-6 rounded-full border-2 flex items-center justify-center transition-all cursor-pointer',
            selected
              ? 'bg-primary border-primary'
              : 'bg-background/80 border-muted-foreground/50 hover:border-primary'
          )}
        >
          {selected && (
            <svg
              className="w-3.5 h-3.5 text-primary-foreground"
              fill="none"
              viewBox="0 0 24 24"
              stroke="currentColor"
            >
              <path
                strokeLinecap="round"
                strokeLinejoin="round"
                strokeWidth={3}
                d="M5 13l4 4L19 7"
              />
            </svg>
          )}
        </motion.div>
      </div>
    );
  };

  // 渲染操作菜单
  const renderActionsMenu = () => {
    if (!showActions || (!onDelete && !onMerge)) return null;

    return (
      <div data-dropdown className="absolute top-2 right-2 z-10 opacity-0 group-hover:opacity-100 transition-opacity">
        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <Button
              variant="secondary"
              size="icon"
              className="h-7 w-7 bg-background/80 backdrop-blur-sm"
              onClick={(e) => e.stopPropagation()}
            >
              <MoreHorizontal className="h-4 w-4" />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end">
            {onMerge && (
              <DropdownMenuItem onClick={() => onMerge(person.id)}>
                <Merge className="h-4 w-4 mr-2" />
                {t('personCard.mergePerson')}
              </DropdownMenuItem>
            )}
            {onDelete && (
              <DropdownMenuItem 
                onClick={() => onDelete(person.id)}
                className="text-destructive focus:text-destructive"
              >
                <Trash2 className="h-4 w-4 mr-2" />
                {t('personCard.deletePerson')}
              </DropdownMenuItem>
            )}
          </DropdownMenuContent>
        </DropdownMenu>
      </div>
    );
  };

  // 渲染最近照片预览（仅在 detailed 变体中显示）
  const renderRecentPhotos = () => {
    if (variant !== 'detailed' || displayPhotos.length === 0) return null;

    return (
      <div className="grid grid-cols-4 gap-1 mt-2">
        {displayPhotos.map((photo, index) => (
          <motion.div
            key={photo.id}
            className="aspect-square rounded overflow-hidden bg-muted relative"
            onHoverStart={() => setHoveredPhotoIndex(index)}
            onHoverEnd={() => setHoveredPhotoIndex(null)}
            whileHover={{ scale: 1.05, zIndex: 10 }}
          >
            <img
              src={getAuthenticatedThumbnailUrl(photo.thumbnailUrl)}
              alt={photo.name || t('personCard.photo', { index: index + 1 })}
              className="w-full h-full object-cover"
              loading="lazy"
            />
            {hoveredPhotoIndex === index && (
              <motion.div
                initial={{ opacity: 0 }}
                animate={{ opacity: 1 }}
                className="absolute inset-0 bg-black/40 flex items-center justify-center"
              >
                <ImageIcon className="h-4 w-4 text-white" />
              </motion.div>
            )}
          </motion.div>
        ))}
        {/* 填充空位 */}
        {Array.from({ length: 4 - displayPhotos.length }).map((_, index) => (
          <div
            key={`empty-${index}`}
            className="aspect-square rounded bg-muted/50"
          />
        ))}
      </div>
    );
  };

  // 根据变体渲染不同的卡片样式
  const renderCard = () => {
    const baseClasses = cn(
      'group relative rounded-xl overflow-hidden bg-card border transition-all cursor-pointer',
      'hover:shadow-lg hover:border-primary/50',
      selected && 'ring-2 ring-primary border-primary',
      className
    );

    switch (variant) {
      case 'compact':
        return (
          <motion.div
            ref={containerRef}
            className={cn(baseClasses, 'flex items-center gap-3 p-2')}
            onClick={handleCardClick}
            whileHover={{ scale: 1.02 }}
            whileTap={{ scale: 0.98 }}
          >
            {/* 头像 - 使用懒加载 */}
            <div className="w-12 h-12 rounded-full overflow-hidden bg-muted shrink-0 relative">
              {/* 骨架屏占位符 */}
              {!coverLoaded && !coverError && (
                <div className="absolute inset-0 bg-muted animate-pulse" />
              )}
              
              {/* 实际图片 - 仅在进入视口后加载 */}
              {shouldLoadCover && !coverError ? (
                <img
                  src={getAuthenticatedThumbnailUrl(person.coverPhotoUrl!)}
                  alt={person.name || t('personCard.unnamed')}
                  className={cn(
                    'w-full h-full object-cover transition-opacity duration-300',
                    coverLoaded ? 'opacity-100' : 'opacity-0'
                  )}
                  onLoad={handleCoverLoad}
                  onError={handleCoverError}
                />
              ) : coverError || !person.coverPhotoUrl ? (
                <div className="w-full h-full flex items-center justify-center bg-gradient-to-br from-muted to-muted/50">
                  <User className="w-6 h-6 text-muted-foreground/50" />
                </div>
              ) : null}
              {renderCheckbox()}
            </div>

            {/* 信息 */}
            <div className="flex-1 min-w-0">
              <h3 className="font-medium truncate">
                {person.name || (
                  <span className="text-muted-foreground italic">{t('personCard.unnamed')}</span>
                )}
              </h3>
              <p className="text-xs text-muted-foreground">
                {t('personCard.photoCount', { count: person.photoCount })}
              </p>
            </div>

            {/* 编辑按钮 */}
            <Button
              variant="ghost"
              size="icon"
              className="h-8 w-8 opacity-0 group-hover:opacity-100 transition-opacity shrink-0"
              onClick={(e) => {
                e.stopPropagation();
                setNewName(person.name || '');
                setIsEditing(true);
              }}
            >
              <Edit2 className="h-4 w-4" />
            </Button>
          </motion.div>
        );

      case 'detailed':
        return (
          <motion.div
            ref={containerRef}
            className={baseClasses}
            onClick={handleCardClick}
            whileHover={{ y: -4 }}
            transition={{ type: 'spring', stiffness: 300, damping: 20 }}
          >
            {renderCheckbox()}
            {renderActionsMenu()}

            {/* 封面图片 - 使用懒加载 */}
            <div className="aspect-square relative bg-muted overflow-hidden">
              {/* 骨架屏占位符 */}
              {!coverLoaded && !coverError && (
                <div className="absolute inset-0 bg-muted animate-pulse flex items-center justify-center">
                  <ImageIcon className="w-8 h-8 text-muted-foreground/30" />
                </div>
              )}
              
              {/* 实际图片 - 仅在进入视口后加载 */}
              {shouldLoadCover && !coverError ? (
                <motion.img
                  src={getAuthenticatedThumbnailUrl(person.coverPhotoUrl!)}
                  alt={person.name || t('personCard.unnamed')}
                  className={cn(
                    'w-full h-full object-cover transition-opacity duration-300',
                    coverLoaded ? 'opacity-100' : 'opacity-0'
                  )}
                  onLoad={handleCoverLoad}
                  onError={handleCoverError}
                  whileHover={{ scale: 1.1 }}
                  transition={{ duration: 0.3 }}
                />
              ) : coverError || !person.coverPhotoUrl ? (
                <div className="w-full h-full flex items-center justify-center bg-gradient-to-br from-muted to-muted/50">
                  <User className="w-16 h-16 text-muted-foreground/50" />
                </div>
              ) : null}
              
              {/* 照片数量标签 */}
              <motion.div 
                className="absolute bottom-2 right-2 px-2 py-1 rounded-full bg-black/60 text-white text-xs flex items-center gap-1"
                whileHover={{ scale: 1.1 }}
              >
                <ImageIcon className="w-3 h-3" />
                {person.photoCount}
              </motion.div>
            </div>

            {/* 信息区域 */}
            <div className="p-3">
              <div className="flex items-center justify-between gap-2">
                <h3 className="font-medium truncate flex-1">
                  {person.name || (
                    <span className="text-muted-foreground italic">{t('personCard.unnamed')}</span>
                  )}
                </h3>
                <Button
                  variant="ghost"
                  size="icon"
                  className="h-7 w-7 opacity-0 group-hover:opacity-100 transition-opacity flex-shrink-0"
                  onClick={(e) => {
                    e.stopPropagation();
                    setNewName(person.name || '');
                    setIsEditing(true);
                  }}
                >
                  <Edit2 className="h-4 w-4" />
                </Button>
              </div>
              <p className="text-xs text-muted-foreground mt-1">
                {t('personCard.photoCount', { count: person.photoCount })}
              </p>

              {/* 最近照片预览 */}
              {renderRecentPhotos()}
            </div>
          </motion.div>
        );

      default: // 'default' variant
        return (
          <motion.div
            ref={containerRef}
            className={baseClasses}
            onClick={handleCardClick}
            whileHover={{ y: -2, scale: 1.02 }}
            whileTap={{ scale: 0.98 }}
            transition={{ type: 'spring', stiffness: 400, damping: 25 }}
          >
            {renderCheckbox()}
            {renderActionsMenu()}

            {/* 封面图片 - 使用懒加载 */}
            <div className="aspect-square relative bg-muted overflow-hidden">
              {/* 骨架屏占位符 */}
              {!coverLoaded && !coverError && (
                <div className="absolute inset-0 bg-muted animate-pulse flex items-center justify-center">
                  <ImageIcon className="w-8 h-8 text-muted-foreground/30" />
                </div>
              )}
              
              {/* 实际图片 - 仅在进入视口后加载 */}
              {shouldLoadCover && !coverError ? (
                <motion.img
                  src={getAuthenticatedThumbnailUrl(person.coverPhotoUrl!)}
                  alt={person.name || t('personCard.unnamed')}
                  className={cn(
                    'w-full h-full object-cover transition-opacity duration-300',
                    coverLoaded ? 'opacity-100' : 'opacity-0'
                  )}
                  onLoad={handleCoverLoad}
                  onError={handleCoverError}
                  whileHover={{ scale: 1.05 }}
                  transition={{ duration: 0.2 }}
                />
              ) : coverError || !person.coverPhotoUrl ? (
                <div className="w-full h-full flex items-center justify-center bg-gradient-to-br from-muted to-muted/50">
                  <User className="w-16 h-16 text-muted-foreground/50" />
                </div>
              ) : null}
              
              {/* 照片数量标签 */}
              <div className="absolute bottom-2 right-2 px-2 py-1 rounded-full bg-black/60 text-white text-xs flex items-center gap-1">
                <ImageIcon className="w-3 h-3" />
                {person.photoCount}
              </div>
            </div>

            {/* 信息区域 */}
            <div className="p-3">
              <div className="flex items-center justify-between gap-2">
                <h3 className="font-medium truncate flex-1">
                  {person.name || (
                    <span className="text-muted-foreground italic">{t('personCard.unnamed')}</span>
                  )}
                </h3>
                <Button
                  variant="ghost"
                  size="icon"
                  className="h-7 w-7 opacity-0 group-hover:opacity-100 transition-opacity flex-shrink-0"
                  onClick={(e) => {
                    e.stopPropagation();
                    setNewName(person.name || '');
                    setIsEditing(true);
                  }}
                >
                  <Edit2 className="h-4 w-4" />
                </Button>
              </div>
              <p className="text-xs text-muted-foreground mt-1">
                {t('personCard.photoCount', { count: person.photoCount })}
              </p>
            </div>
          </motion.div>
        );
    }
  };

  return (
    <>
      {renderCard()}

      {/* 编辑名称对话框 */}
      <Dialog open={isEditing} onOpenChange={setIsEditing}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{t('personCard.nameDialogTitle')}</DialogTitle>
            <DialogDescription>
              {t('personCard.nameDialogDesc')}
            </DialogDescription>
          </DialogHeader>
          <div className="py-4">
            <Input
              value={newName}
              onChange={(e) => setNewName(e.target.value)}
              placeholder={t('personCard.namePlaceholder')}
              autoFocus
              onKeyDown={(e) => {
                if (e.key === 'Enter' && newName.trim()) {
                  handleSaveName();
                }
              }}
            />
          </div>
          <DialogFooter>
            <Button variant="outline" onClick={() => setIsEditing(false)}>
              {t('actions.cancel')}
            </Button>
            <Button onClick={handleSaveName} disabled={!newName.trim()}>
              {t('actions.save')}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
