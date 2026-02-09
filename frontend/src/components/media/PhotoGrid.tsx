'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import { Image as ImageIcon, Calendar } from 'lucide-react';
// Play 和 MapPin 已移除，未使用
import { cn } from '@/lib/utils';

/**
 * 照片类型
 */
export interface Photo {
  id: string;
  name: string;
  thumbnailUrl: string;
  fullUrl?: string;
  width: number;
  height: number;
  takenAt?: string;
  location?: string;
  tags?: string[];
}

/**
 * 照片网格组件属性
 */
interface PhotoGridProps {
  photos: Photo[];
  onPhotoClick?: (photo: Photo, index: number) => void;
  selectedIds?: string[];
  onSelectionChange?: (ids: string[]) => void;
  className?: string;
}

/**
 * 照片网格组件
 * 以瀑布流/网格布局展示照片
 */
export function PhotoGrid({
  photos,
  onPhotoClick,
  selectedIds = [],
  onSelectionChange,
  className,
}: PhotoGridProps) {
  const t = useTranslations('media.photoGrid');
  const [loadedImages, setLoadedImages] = useState<Set<string>>(new Set());

  const handleImageLoad = (id: string) => {
    setLoadedImages((prev) => new Set(prev).add(id));
  };

  const handlePhotoClick = (photo: Photo, index: number, e: React.MouseEvent) => {
    if (e.ctrlKey || e.metaKey) {
      // 多选模式
      const newSelection = selectedIds.includes(photo.id)
        ? selectedIds.filter((id) => id !== photo.id)
        : [...selectedIds, photo.id];
      onSelectionChange?.(newSelection);
    } else {
      // 单击查看
      onPhotoClick?.(photo, index);
    }
  };

  if (photos.length === 0) {
    return (
      <div className="flex flex-col items-center justify-center py-16 text-muted-foreground">
        <ImageIcon className="h-16 w-16 mb-4 opacity-50" />
        <p className="text-lg">{t('noPhotos')}</p>
        <p className="text-sm">{t('uploadHint')}</p>
      </div>
    );
  }

  return (
    <div
      className={cn(
        'grid gap-2',
        'grid-cols-2 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 xl:grid-cols-6',
        className
      )}
    >
      {photos.map((photo, index) => (
        <div
          key={photo.id}
          className={cn(
            'group relative aspect-square cursor-pointer overflow-hidden rounded-lg bg-muted',
            'transition-all duration-200 hover:ring-2 hover:ring-primary',
            selectedIds.includes(photo.id) && 'ring-2 ring-primary'
          )}
          onClick={(e) => handlePhotoClick(photo, index, e)}
        >
          {/* 加载占位符 */}
          {!loadedImages.has(photo.id) && (
            <div className="absolute inset-0 flex items-center justify-center bg-muted animate-pulse">
              <ImageIcon className="h-8 w-8 text-muted-foreground/50" />
            </div>
          )}

          {/* 照片 */}
          <img
            src={photo.thumbnailUrl}
            alt={photo.name}
            className={cn(
              'h-full w-full object-cover transition-transform duration-200',
              'group-hover:scale-105',
              !loadedImages.has(photo.id) && 'opacity-0'
            )}
            onLoad={() => handleImageLoad(photo.id)}
            loading="lazy"
          />

          {/* 悬停信息 */}
          <div className="absolute inset-0 bg-gradient-to-t from-black/60 via-transparent to-transparent opacity-0 group-hover:opacity-100 transition-opacity">
            <div className="absolute bottom-0 left-0 right-0 p-2 text-white">
              <p className="text-xs truncate">{photo.name}</p>
              {photo.takenAt && (
                <p className="text-xs opacity-75 flex items-center gap-1">
                  <Calendar className="h-3 w-3" />
                  {new Date(photo.takenAt).toLocaleDateString()}
                </p>
              )}
            </div>
          </div>

          {/* 选中标记 */}
          {selectedIds.includes(photo.id) && (
            <div className="absolute top-2 right-2 h-5 w-5 rounded-full bg-primary flex items-center justify-center">
              <svg className="h-3 w-3 text-primary-foreground" fill="none" viewBox="0 0 24 24" stroke="currentColor">
                <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={3} d="M5 13l4 4L19 7" />
              </svg>
            </div>
          )}
        </div>
      ))}
    </div>
  );
}
