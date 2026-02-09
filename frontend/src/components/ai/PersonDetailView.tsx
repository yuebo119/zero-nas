/**
 * 人物详情视图组件
 * 
 * 显示单个人物的详细信息和所有关联照片
 * 支持照片按时间倒序排列、批量选择、全屏查看等功能
 * 集成图片懒加载，仅加载可视区域内的图片
 * 
 * Requirements: 7.1, 7.2, 7.3, 7.4, 10.2
 * @see 属性 13 - 图片懒加载
 */

'use client';

import { useState, useCallback, useMemo, useEffect, useRef } from 'react';
import { motion, AnimatePresence } from 'framer-motion';
import {
  ChevronLeft,
  Edit2,
  User,
  Image as ImageIcon,
  Calendar,
  CheckSquare,
  Square,
  X,
  Trash2,
  Move,
  MoreHorizontal,
} from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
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
import { getAuthenticatedThumbnailUrl } from '@/lib/ai-utils';
import type { Person, Photo } from '@/types/ai';

// ============================================================================
// 懒加载图片状态类型
// ============================================================================

type LazyImageState = 'idle' | 'loading' | 'loaded' | 'error';

// ============================================================================
// 类型定义
// ============================================================================

/**
 * 照片查看器项目类型
 */
export interface PhotoViewerItem {
  id: string;
  name: string;
  thumbnailUrl: string;
  fullUrl: string;
  width: number;
  height: number;
  takenAt?: string;
  tags: string[];
}

/**
 * 人物详情视图属性
 */
export interface PersonDetailViewProps {
  /** 人物数据 */
  person: Person;
  /** 人物的照片列表 */
  photos: Photo[];
  /** 是否正在加载 */
  isLoading?: boolean;
  /** 返回按钮点击回调 */
  onBack?: () => void;
  /** 人物名称变更回调 */
  onNameChange?: (id: string, name: string) => void;
  /** 照片点击回调（打开查看器） */
  onPhotoClick?: (photoId: string, photos: PhotoViewerItem[]) => void;
  /** 删除照片回调 */
  onDeletePhotos?: (photoIds: string[]) => void;
  /** 移动照片到其他人物回调 */
  onMovePhotos?: (photoIds: string[], targetPersonId: string) => void;
  /** 自定义类名 */
  className?: string;
}

// ============================================================================
// 辅助函数
// ============================================================================

/**
 * 按时间倒序排列照片
 * 
 * @param photos - 照片数组
 * @returns 按时间倒序排列的照片数组
 * 
 * @see 需求 7.1 - 照片按时间倒序排列
 */
export function sortPhotosByDateDesc(photos: Photo[]): Photo[] {
  return [...photos].sort((a, b) => {
    // 如果没有拍摄时间，放到最后
    if (!a.takenAt && !b.takenAt) return 0;
    if (!a.takenAt) return 1;
    if (!b.takenAt) return -1;
    
    // 按时间倒序排列
    return new Date(b.takenAt).getTime() - new Date(a.takenAt).getTime();
  });
}

/**
 * 将照片数据转换为查看器格式
 * 
 * @param photos - 原始照片数组
 * @returns 转换后的照片查看器项目数组
 */
function convertToViewerPhotos(photos: Photo[]): PhotoViewerItem[] {
  return photos.map(p => ({
    id: p.id,
    name: p.name,
    thumbnailUrl: getAuthenticatedThumbnailUrl(p.thumbnailUrl),
    fullUrl: getAuthenticatedThumbnailUrl(p.thumbnailUrl.replace('/thumbnail', '/download')),
    width: p.width || 800,
    height: p.height || 600,
    takenAt: p.takenAt || undefined,
    tags: [],
  }));
}

/**
 * 格式化日期显示
 * 
 * @param dateString - ISO 日期字符串
 * @returns 格式化后的日期字符串
 */
function formatDate(dateString: string | null, t?: ReturnType<typeof useTranslations>): string {
  if (!dateString) return t ? t('personDetail.unknownDate') : '未知日期';
  try {
    return new Date(dateString).toLocaleDateString('zh-CN', {
      year: 'numeric',
      month: 'long',
      day: 'numeric',
    });
  } catch {
    return t ? t('personDetail.unknownDate') : '未知日期';
  }
}

// ============================================================================
// 动画变体
// ============================================================================

const containerVariants = {
  hidden: { opacity: 0 },
  visible: {
    opacity: 1,
    transition: {
      staggerChildren: 0.03,
      delayChildren: 0.1,
    },
  },
};

const itemVariants = {
  hidden: { opacity: 0, scale: 0.95 },
  visible: {
    opacity: 1,
    scale: 1,
    transition: {
      type: 'spring' as const,
      stiffness: 300,
      damping: 24,
    },
  },
};

// ============================================================================
// 主组件
// ============================================================================

/**
 * 人物详情视图组件
 * 
 * 功能特性：
 * - 顶部人物信息卡片（封面、名称、照片数量、编辑按钮）
 * - 照片网格按时间倒序排列
 * - 支持批量选择照片
 * - 点击照片打开全屏查看器
 * - 批量操作工具栏（删除、移动）
 * 
 * @see 需求 7.1 - 显示人物所有照片，按时间倒序排列
 * @see 需求 7.2 - 顶部显示人物信息卡片
 * @see 需求 7.3 - 点击照片打开全屏查看器
 * @see 需求 7.4 - 支持批量选择照片
 */
export function PersonDetailView({
  person,
  photos,
  isLoading = false,
  onBack,
  onNameChange,
  onPhotoClick,
  onDeletePhotos,
  onMovePhotos,
  className,
}: PersonDetailViewProps) {
  // ============================================================================
  // 状态管理
  // ============================================================================
  
  // 编辑名称状态
  const [isEditing, setIsEditing] = useState(false);
  const [newName, setNewName] = useState(person.name || '');
  
  // 批量选择状态
  const [selectedPhotoIds, setSelectedPhotoIds] = useState<Set<string>>(new Set());
  const [isSelectMode, setIsSelectMode] = useState(false);
  
  // 封面图片加载状态
  const [coverImageError, setCoverImageError] = useState(false);

  const t = useTranslations('ai');

  // ============================================================================
  // 计算属性
  // ============================================================================
  
  /**
   * 按时间倒序排列的照片列表
   * @see 需求 7.1 - 照片按时间倒序排列
   */
  const sortedPhotos = useMemo(() => {
    return sortPhotosByDateDesc(photos);
  }, [photos]);

  /**
   * 选中的照片数量
   */
  const selectedCount = selectedPhotoIds.size;

  /**
   * 是否全选
   */
  const isAllSelected = selectedCount === photos.length && photos.length > 0;

  // ============================================================================
  // 事件处理函数
  // ============================================================================

  /**
   * 保存人物名称
   */
  const handleSaveName = useCallback(() => {
    if (onNameChange && newName.trim()) {
      onNameChange(person.id, newName.trim());
    }
    setIsEditing(false);
  }, [onNameChange, person.id, newName]);

  /**
   * 打开编辑名称对话框
   */
  const handleOpenEdit = useCallback(() => {
    setNewName(person.name || '');
    setIsEditing(true);
  }, [person.name]);

  /**
   * 处理照片点击
   * @see 需求 7.3 - 点击照片打开全屏查看器
   */
  const handlePhotoClick = useCallback((photoId: string) => {
    if (isSelectMode) {
      // 选择模式下，切换选中状态
      setSelectedPhotoIds(prev => {
        const newSet = new Set(prev);
        if (newSet.has(photoId)) {
          newSet.delete(photoId);
        } else {
          newSet.add(photoId);
        }
        return newSet;
      });
    } else {
      // 非选择模式下，打开照片查看器
      const viewerPhotos = convertToViewerPhotos(sortedPhotos);
      onPhotoClick?.(photoId, viewerPhotos);
    }
  }, [isSelectMode, sortedPhotos, onPhotoClick]);

  /**
   * 切换选择模式
   */
  const toggleSelectMode = useCallback(() => {
    setIsSelectMode(prev => !prev);
    if (isSelectMode) {
      // 退出选择模式时清空选择
      setSelectedPhotoIds(new Set());
    }
  }, [isSelectMode]);

  /**
   * 全选/取消全选
   * @see 需求 7.4 - 支持批量选择照片
   */
  const handleSelectAll = useCallback(() => {
    if (isAllSelected) {
      setSelectedPhotoIds(new Set());
    } else {
      setSelectedPhotoIds(new Set(photos.map(p => p.id)));
    }
  }, [isAllSelected, photos]);

  /**
   * 清空选择
   */
  const handleClearSelection = useCallback(() => {
    setSelectedPhotoIds(new Set());
    setIsSelectMode(false);
  }, []);

  /**
   * 删除选中的照片
   */
  const handleDeleteSelected = useCallback(() => {
    if (selectedCount > 0 && onDeletePhotos) {
      onDeletePhotos(Array.from(selectedPhotoIds));
      handleClearSelection();
    }
  }, [selectedCount, selectedPhotoIds, onDeletePhotos, handleClearSelection]);

  // 当 person 变化时重置编辑状态
  useEffect(() => {
    setNewName(person.name || '');
    setCoverImageError(false);
  }, [person]);

  // ============================================================================
  // 渲染函数
  // ============================================================================

  /**
   * 渲染人物信息卡片
   * @see 需求 7.2 - 顶部显示人物信息卡片
   */
  const renderPersonInfoCard = () => (
    <motion.div
      initial={{ opacity: 0, y: -20 }}
      animate={{ opacity: 1, y: 0 }}
      className="bg-card border rounded-xl p-4 sm:p-6 mb-6"
    >
      <div className="flex items-start gap-4 sm:gap-6">
        {/* 返回按钮 */}
        {onBack && (
          <Button
            variant="ghost"
            size="icon"
            onClick={onBack}
            className="shrink-0 -ml-2"
          >
            <ChevronLeft className="h-5 w-5" />
          </Button>
        )}

        {/* 人物封面照片 */}
        <div className="w-20 h-20 sm:w-24 sm:h-24 rounded-full overflow-hidden bg-muted shrink-0 ring-4 ring-background shadow-lg">
          {person.coverPhotoUrl && !coverImageError ? (
            <img
              src={getAuthenticatedThumbnailUrl(person.coverPhotoUrl)}
              alt={person.name || t('personCard.unnamed')}
              className="w-full h-full object-cover"
              onError={() => setCoverImageError(true)}
            />
          ) : (
            <div className="w-full h-full flex items-center justify-center bg-gradient-to-br from-primary/20 to-primary/5">
              <User className="w-10 h-10 sm:w-12 sm:h-12 text-primary/50" />
            </div>
          )}
        </div>

        {/* 人物信息 */}
        <div className="flex-1 min-w-0">
          <div className="flex items-center gap-2 mb-2">
            <h1 className="text-xl sm:text-2xl font-bold truncate">
              {person.name || (
                <span className="text-muted-foreground italic">{t('personCard.unnamed')}</span>
              )}
            </h1>
            <Button
              variant="ghost"
              size="icon"
              onClick={handleOpenEdit}
              className="shrink-0 h-8 w-8"
            >
              <Edit2 className="h-4 w-4" />
            </Button>
          </div>
          
          <div className="flex flex-wrap items-center gap-4 text-sm text-muted-foreground">
            <div className="flex items-center gap-1.5">
              <ImageIcon className="h-4 w-4" />
              <span>{person.photoCount} {t('personCard.photoCount', { count: person.photoCount }).replace(`${person.photoCount} `, '')}</span>
            </div>
            {sortedPhotos.length > 0 && sortedPhotos[0].takenAt && (
              <div className="flex items-center gap-1.5">
                <Calendar className="h-4 w-4" />
                <span>{t('personDetail.recentDate', { date: formatDate(sortedPhotos[0].takenAt, t) })}</span>
              </div>
            )}
          </div>
        </div>

        {/* 操作菜单 */}
        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <Button variant="ghost" size="icon" className="shrink-0">
              <MoreHorizontal className="h-5 w-5" />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end">
            <DropdownMenuItem onClick={toggleSelectMode}>
              <CheckSquare className="h-4 w-4 mr-2" />
              {isSelectMode ? t('actions.exitSelect') : t('actions.selectPhotos')}
            </DropdownMenuItem>
            <DropdownMenuItem onClick={handleOpenEdit}>
              <Edit2 className="h-4 w-4 mr-2" />
              {t('actions.editName')}
            </DropdownMenuItem>
          </DropdownMenuContent>
        </DropdownMenu>
      </div>
    </motion.div>
  );

  /**
   * 渲染批量操作工具栏
   * @see 需求 7.4 - 支持批量选择照片
   */
  const renderBatchToolbar = () => (
    <AnimatePresence>
      {isSelectMode && (
        <motion.div
          initial={{ opacity: 0, y: -20 }}
          animate={{ opacity: 1, y: 0 }}
          exit={{ opacity: 0, y: -20 }}
          className="sticky top-0 z-20 bg-background/95 backdrop-blur supports-[backdrop-filter]:bg-background/60 border rounded-lg py-3 px-4 mb-4 flex items-center justify-between shadow-sm"
        >
          <div className="flex items-center gap-4">
            <div className="flex items-center gap-2">
              <CheckSquare className="w-4 h-4 text-primary" />
              <span className="text-sm font-medium">
                {t('personDetail.selectedCount', { count: selectedCount })}
              </span>
            </div>
            <Button
              variant="ghost"
              size="sm"
              onClick={handleSelectAll}
              className="hidden sm:inline-flex"
            >
              {isAllSelected ? (
                <>
                  <Square className="w-4 h-4 mr-1" />
                  {t('actions.deselectAll')}
                </>
              ) : (
                <>
                  <CheckSquare className="w-4 h-4 mr-1" />
                  {t('actions.selectAll')} ({photos.length})
                </>
              )}
            </Button>
          </div>
          
          <div className="flex items-center gap-2">
            <Button
              variant="ghost"
              size="sm"
              onClick={handleClearSelection}
            >
              <X className="w-4 h-4 mr-1" />
              <span className="hidden sm:inline">{t('actions.cancel')}</span>
            </Button>
            
            {onMovePhotos && (
              <Button
                variant="outline"
                size="sm"
                disabled={selectedCount === 0}
                title={t('personDetail.moveToOther')}
              >
                <Move className="w-4 h-4 sm:mr-2" />
                <span className="hidden sm:inline">{t('actions.move')}</span>
              </Button>
            )}
            
            {onDeletePhotos && (
              <Button
                variant="destructive"
                size="sm"
                onClick={handleDeleteSelected}
                disabled={selectedCount === 0}
              >
                <Trash2 className="w-4 h-4 sm:mr-2" />
                <span className="hidden sm:inline">{t('actions.delete')}</span>
                {selectedCount > 0 && <span className="ml-1">({selectedCount})</span>}
              </Button>
            )}
          </div>
        </motion.div>
      )}
    </AnimatePresence>
  );

  /**
   * 渲染照片网格
   * @see 需求 7.1 - 照片按时间倒序排列
   */
  const renderPhotoGrid = () => {
    if (isLoading) {
      return (
        <div className="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 xl:grid-cols-6 gap-2 sm:gap-3">
          {Array.from({ length: 12 }).map((_, i) => (
            <motion.div
              key={i}
              initial={{ opacity: 0 }}
              animate={{ opacity: 1 }}
              transition={{ delay: i * 0.05 }}
              className="aspect-square rounded-lg bg-muted animate-pulse"
            />
          ))}
        </div>
      );
    }

    if (sortedPhotos.length === 0) {
      return (
        <motion.div
          initial={{ opacity: 0, y: 20 }}
          animate={{ opacity: 1, y: 0 }}
          className="flex flex-col items-center justify-center py-16 text-center"
        >
          <div className="w-20 h-20 rounded-full bg-muted/50 flex items-center justify-center mb-4">
            <ImageIcon className="w-10 h-10 text-muted-foreground/50" />
          </div>
          <h3 className="text-lg font-medium mb-2">{t('personDetail.noPhotos')}</h3>
          <p className="text-sm text-muted-foreground">
            {t('personDetail.noPhotosDesc')}
          </p>
        </motion.div>
      );
    }

    return (
      <motion.div
        variants={containerVariants}
        initial="hidden"
        animate="visible"
        className="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 xl:grid-cols-6 gap-2 sm:gap-3"
      >
        {sortedPhotos.map((photo) => (
          <PhotoGridItem
            key={photo.id}
            photo={photo}
            isSelected={selectedPhotoIds.has(photo.id)}
            isSelectMode={isSelectMode}
            onClick={() => handlePhotoClick(photo.id)}
          />
        ))}
      </motion.div>
    );
  };

  // ============================================================================
  // 主渲染
  // ============================================================================

  return (
    <div className={cn('flex flex-col', className)}>
      {/* 人物信息卡片 */}
      {renderPersonInfoCard()}

      {/* 批量操作工具栏 */}
      {renderBatchToolbar()}

      {/* 照片网格 */}
      {renderPhotoGrid()}

      {/* 编辑名称对话框 */}
      <Dialog open={isEditing} onOpenChange={setIsEditing}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{t('personDetail.editNameTitle')}</DialogTitle>
            <DialogDescription>
              {t('personDetail.editNameDesc')}
            </DialogDescription>
          </DialogHeader>
          <div className="py-4">
            <Input
              value={newName}
              onChange={(e) => setNewName(e.target.value)}
              placeholder={t('personDetail.namePlaceholder')}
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
    </div>
  );
}

// ============================================================================
// 子组件：照片网格项
// ============================================================================

interface PhotoGridItemProps {
  photo: Photo;
  isSelected: boolean;
  isSelectMode: boolean;
  onClick: () => void;
}

/**
 * 照片网格项组件
 * 使用 Intersection Observer 实现懒加载
 * 
 * @see 需求 10.2 - 图片懒加载
 * @see 属性 13 - 图片懒加载
 */
function PhotoGridItem({
  photo,
  isSelected,
  isSelectMode,
  onClick,
}: PhotoGridItemProps) {
  const [loadState, setLoadState] = useState<LazyImageState>('idle');
  const [isInView, setIsInView] = useState(false);
  const containerRef = useRef<HTMLDivElement>(null);
  const observerRef = useRef<IntersectionObserver | null>(null);

  // 设置 Intersection Observer 实现懒加载
  useEffect(() => {
    const element = containerRef.current;
    if (!element) return;

    // 检查浏览器是否支持 Intersection Observer
    if (!('IntersectionObserver' in window)) {
      setIsInView(true);
      return;
    }

    observerRef.current = new IntersectionObserver(
      (entries) => {
        entries.forEach((entry) => {
          if (entry.isIntersecting) {
            setIsInView(true);
            // 进入视口后停止观察
            observerRef.current?.unobserve(entry.target);
          }
        });
      },
      {
        rootMargin: '100px', // 提前 100px 开始加载
        threshold: 0,
      }
    );

    observerRef.current.observe(element);

    return () => {
      observerRef.current?.disconnect();
      observerRef.current = null;
    };
  }, []);

  // 当进入视口时开始加载
  useEffect(() => {
    if (isInView && loadState === 'idle') {
      setLoadState('loading');
    }
  }, [isInView, loadState]);

  // 处理图片加载完成
  const handleLoad = useCallback(() => {
    setLoadState('loaded');
  }, []);

  // 处理图片加载失败
  const handleError = useCallback(() => {
    setLoadState('error');
  }, []);

  const imageLoaded = loadState === 'loaded';
  const imageError = loadState === 'error';
  const shouldLoadImage = isInView && !imageError;

  return (
    <motion.div
      ref={containerRef}
      variants={itemVariants}
      className={cn(
        'group relative aspect-square cursor-pointer overflow-hidden rounded-lg bg-muted',
        'transition-all duration-200',
        'hover:ring-2 hover:ring-primary/50',
        isSelected && 'ring-2 ring-primary'
      )}
      onClick={onClick}
      whileHover={{ scale: 1.02 }}
      whileTap={{ scale: 0.98 }}
      data-lazy-state={loadState}
      data-lazy-in-view={isInView}
    >
      {/* 加载占位符 - 骨架屏 */}
      {!imageLoaded && !imageError && (
        <div className="absolute inset-0 flex items-center justify-center bg-muted animate-pulse">
          <ImageIcon className="h-8 w-8 text-muted-foreground/50" />
        </div>
      )}

      {/* 照片 - 仅在进入视口后加载 */}
      {shouldLoadImage && (
        <img
          src={getAuthenticatedThumbnailUrl(photo.thumbnailUrl)}
          alt={photo.name}
          className={cn(
            'h-full w-full object-cover transition-all duration-300',
            'group-hover:scale-105',
            imageLoaded ? 'opacity-100' : 'opacity-0'
          )}
          onLoad={handleLoad}
          onError={handleError}
        />
      )}

      {/* 加载失败占位符 */}
      {imageError && (
        <div className="absolute inset-0 flex items-center justify-center bg-muted">
          <ImageIcon className="h-8 w-8 text-muted-foreground/30" />
        </div>
      )}

      {/* 悬停信息 */}
      <div className="absolute inset-0 bg-gradient-to-t from-black/60 via-transparent to-transparent opacity-0 group-hover:opacity-100 transition-opacity">
        <div className="absolute bottom-0 left-0 right-0 p-2 text-white">
          <p className="text-xs truncate">{photo.name}</p>
          {photo.takenAt && (
            <p className="text-xs opacity-75 flex items-center gap-1">
              <Calendar className="h-3 w-3" />
              {formatDate(photo.takenAt)}
            </p>
          )}
        </div>
      </div>

      {/* 选择模式下的选中标记 */}
      {isSelectMode && (
        <div
          className={cn(
            'absolute top-2 left-2 w-6 h-6 rounded-full border-2 flex items-center justify-center transition-all',
            isSelected
              ? 'bg-primary border-primary'
              : 'bg-background/80 border-muted-foreground/50'
          )}
        >
          {isSelected && (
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
        </div>
      )}

      {/* 非选择模式下的选中标记 */}
      {!isSelectMode && isSelected && (
        <div className="absolute top-2 right-2 h-5 w-5 rounded-full bg-primary flex items-center justify-center">
          <svg
            className="h-3 w-3 text-primary-foreground"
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
        </div>
      )}
    </motion.div>
  );
}
