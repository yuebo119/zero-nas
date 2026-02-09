'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import { Play, Clock, Film } from 'lucide-react';
import { cn } from '@/lib/utils';

/**
 * 视频类型
 */
interface Video {
  id: string;
  name: string;
  thumbnailUrl: string;
  streamUrl: string;
  width: number;
  height: number;
  duration: number;
  createdAt: string;
}

/**
 * 视频网格组件属性
 */
interface VideoGridProps {
  videos: Video[];
  onVideoClick?: (video: Video, index: number) => void;
  className?: string;
}

/**
 * 格式化时长
 */
function formatDuration(seconds: number): string {
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.floor((seconds % 3600) / 60);
  const secs = seconds % 60;

  if (hours > 0) {
    return `${hours}:${minutes.toString().padStart(2, '0')}:${secs.toString().padStart(2, '0')}`;
  }
  return `${minutes}:${secs.toString().padStart(2, '0')}`;
}

/**
 * 视频网格组件
 */
export function VideoGrid({ videos, onVideoClick, className }: VideoGridProps) {
  const t = useTranslations('media.videoGrid');
  const [loadedThumbnails, setLoadedThumbnails] = useState<Set<string>>(new Set());

  const handleThumbnailLoad = (id: string) => {
    setLoadedThumbnails((prev) => new Set(prev).add(id));
  };

  if (videos.length === 0) {
    return (
      <div className="flex flex-col items-center justify-center py-16 text-muted-foreground">
        <Film className="h-16 w-16 mb-4 opacity-50" />
        <p className="text-lg">{t('noVideos')}</p>
        <p className="text-sm">{t('uploadHint')}</p>
      </div>
    );
  }

  return (
    <div
      className={cn(
        'grid gap-4',
        'grid-cols-1 sm:grid-cols-2 md:grid-cols-3 lg:grid-cols-4',
        className
      )}
    >
      {videos.map((video, index) => (
        <div
          key={video.id}
          className={cn(
            'group relative cursor-pointer overflow-hidden rounded-lg bg-muted',
            'transition-all duration-200 hover:ring-2 hover:ring-primary'
          )}
          onClick={() => onVideoClick?.(video, index)}
        >
          {/* 缩略图容器 */}
          <div className="relative aspect-video">
            {/* 加载占位符 */}
            {!loadedThumbnails.has(video.id) && (
              <div className="absolute inset-0 flex items-center justify-center bg-muted animate-pulse">
                <Film className="h-8 w-8 text-muted-foreground/50" />
              </div>
            )}

            {/* 缩略图 */}
            <img
              src={video.thumbnailUrl}
              alt={video.name}
              className={cn(
                'h-full w-full object-cover',
                !loadedThumbnails.has(video.id) && 'opacity-0'
              )}
              onLoad={() => handleThumbnailLoad(video.id)}
              loading="lazy"
            />

            {/* 播放按钮 */}
            <div className="absolute inset-0 flex items-center justify-center bg-black/30 opacity-0 group-hover:opacity-100 transition-opacity">
              <div className="h-14 w-14 rounded-full bg-white/90 flex items-center justify-center">
                <Play className="h-7 w-7 text-black ml-1" fill="currentColor" />
              </div>
            </div>

            {/* 时长标签 */}
            <div className="absolute bottom-2 right-2 px-2 py-0.5 rounded bg-black/70 text-white text-xs flex items-center gap-1">
              <Clock className="h-3 w-3" />
              {formatDuration(video.duration)}
            </div>
          </div>

          {/* 视频信息 */}
          <div className="p-3">
            <p className="font-medium truncate">{video.name}</p>
            <p className="text-xs text-muted-foreground mt-1">
              {new Date(video.createdAt).toLocaleDateString()}
            </p>
          </div>
        </div>
      ))}
    </div>
  );
}
