'use client';

import { useState, useEffect, useCallback, useRef } from 'react';
import { useTranslations } from 'next-intl';
import { toast } from 'sonner';
import { X, ChevronLeft, ChevronRight, ZoomIn, ZoomOut, RotateCw, Download, Info, Sparkles, Loader2, ScanText } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';
import { usePhotoAIInfo, useProcessPhoto, useRunOcr } from '@/hooks/useAI';
import type { Photo } from './PhotoGrid';

/**
 * 照片查看器属性
 */
interface PhotoViewerProps {
  photos: Photo[];
  initialIndex: number;
  isOpen: boolean;
  onClose: () => void;
}

/**
 * 照片查看器组件
 * 支持缩放、旋转、切换等功能
 */
export function PhotoViewer({ photos, initialIndex, isOpen, onClose }: PhotoViewerProps) {
  const t = useTranslations('media.viewer');
  const processPhoto = useProcessPhoto();
  const runOcr = useRunOcr();
  const [currentIndex, setCurrentIndex] = useState(initialIndex);
  const [scale, setScale] = useState(1);
  const [rotation, setRotation] = useState(0);
  const [showInfo, setShowInfo] = useState(false);
  const containerRef = useRef<HTMLDivElement>(null);

  const currentPhoto = photos[currentIndex];

  // 打开时把焦点移入查看器，关闭时还给打开前的元素（全屏覆盖层的键盘可达性）
  useEffect(() => {
    if (!isOpen) return;
    const previous = document.activeElement as HTMLElement | null;
    containerRef.current?.focus();
    return () => previous?.focus?.();
  }, [isOpen]);

  // OCR 文字按需加载：仅打开信息面板时才查，避免每张照片都发一次请求
  const { data: aiInfo, isLoading: ocrLoading } = usePhotoAIInfo(showInfo && currentPhoto ? currentPhoto.id : '');
  const ocrText = aiInfo?.ocrText ?? null;

  const handleRunOcr = useCallback(async () => {
    if (!currentPhoto) return;
    try {
      const result = await runOcr.mutateAsync(currentPhoto.id);
      if (result.length > 0) {
        toast.success(t('ocrDone', { count: result.length }));
      } else {
        toast.info(t('ocrNoText'));
      }
    } catch {
      toast.error(t('ocrFailed'));
    }
  }, [currentPhoto, runOcr, t]);

  // 重置状态
  useEffect(() => {
    if (isOpen) {
      setCurrentIndex(initialIndex);
      setScale(1);
      setRotation(0);
    }
  }, [isOpen, initialIndex]);

  const goToPrevious = useCallback(() => {
    setCurrentIndex((prev) => (prev > 0 ? prev - 1 : photos.length - 1));
    setScale(1);
    setRotation(0);
  }, [photos.length]);

  const goToNext = useCallback(() => {
    setCurrentIndex((prev) => (prev < photos.length - 1 ? prev + 1 : 0));
    setScale(1);
    setRotation(0);
  }, [photos.length]);

  // 键盘导航
  useEffect(() => {
    if (!isOpen) return;

    const handleKeyDown = (e: KeyboardEvent) => {
      switch (e.key) {
        case 'Escape':
          onClose();
          break;
        case 'ArrowLeft':
          goToPrevious();
          break;
        case 'ArrowRight':
          goToNext();
          break;
        case '+':
        case '=':
          zoomIn();
          break;
        case '-':
          zoomOut();
          break;
      }
    };

    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [isOpen, onClose, goToPrevious, goToNext]);

  const zoomIn = () => setScale((prev) => Math.min(prev + 0.25, 3));
  const zoomOut = () => setScale((prev) => Math.max(prev - 0.25, 0.5));
  const rotate = () => setRotation((prev) => (prev + 90) % 360);

  const handleDownload = () => {
    if (!currentPhoto.fullUrl) return;
    const link = document.createElement('a');
    link.href = currentPhoto.fullUrl;
    link.download = currentPhoto.name;
    link.click();
  };

  // 单张重新做 AI 分析：换脸漏检、标签缺失或模型更新后重跑
  const handleReprocess = async () => {
    if (!currentPhoto) return;
    try {
      await processPhoto.mutateAsync(currentPhoto.id);
      toast.success(t('reprocessQueued'));
    } catch {
      toast.error(t('reprocessFailed'));
    }
  };

  if (!isOpen || !currentPhoto) return null;

  return (
    <div
      ref={containerRef}
      tabIndex={-1}
      className="fixed inset-0 z-50 bg-black/95 flex flex-col outline-none"
      role="dialog"
      aria-modal="true"
      aria-label={t('viewerLabel')}
    >
      {/* 顶部工具栏 */}
      <div className="flex items-center justify-between p-4 text-white">
        <div className="flex items-center gap-4">
          <span className="text-sm opacity-75" aria-live="polite">
            {currentIndex + 1} / {photos.length}
          </span>
          <span className="font-medium truncate max-w-md">{currentPhoto.name}</span>
        </div>
        <div className="flex items-center gap-2">
          <Button variant="ghost" size="icon" onClick={zoomOut} aria-label={t('zoomOut')} className="text-white hover:bg-white/20">
            <ZoomOut className="h-5 w-5" />
          </Button>
          <span className="text-sm w-16 text-center">{Math.round(scale * 100)}%</span>
          <Button variant="ghost" size="icon" onClick={zoomIn} aria-label={t('zoomIn')} className="text-white hover:bg-white/20">
            <ZoomIn className="h-5 w-5" />
          </Button>
          <Button variant="ghost" size="icon" onClick={rotate} aria-label={t('rotate')} className="text-white hover:bg-white/20">
            <RotateCw className="h-5 w-5" />
          </Button>
          <Button
            variant="ghost"
            size="icon"
            onClick={handleReprocess}
            disabled={processPhoto.isPending}
            className="text-white hover:bg-white/20"
            aria-label={t('reprocess')}
            title={t('reprocess')}
          >
            {processPhoto.isPending ? (
              <Loader2 className="h-5 w-5 animate-spin" />
            ) : (
              <Sparkles className="h-5 w-5" />
            )}
          </Button>
          <Button variant="ghost" size="icon" onClick={handleDownload} aria-label={t('download')} className="text-white hover:bg-white/20">
            <Download className="h-5 w-5" />
          </Button>
          <Button
            variant="ghost"
            size="icon"
            onClick={() => setShowInfo(!showInfo)}
            aria-label={t('toggleInfo')}
            aria-pressed={showInfo}
            className="text-white hover:bg-white/20"
          >
            <Info className="h-5 w-5" />
          </Button>
          <Button variant="ghost" size="icon" onClick={onClose} aria-label={t('close')} className="text-white hover:bg-white/20">
            <X className="h-5 w-5" />
          </Button>
        </div>
      </div>

      {/* 图片区域 */}
      <div className="flex-1 relative flex items-center justify-center overflow-hidden">
        {/* 上一张按钮 */}
        {photos.length > 1 && (
          <Button
            variant="ghost"
            size="icon"
            onClick={goToPrevious}
            aria-label={t('previous')}
            className="absolute left-4 z-10 h-12 w-12 rounded-full bg-black/50 text-white hover:bg-black/70"
          >
            <ChevronLeft className="h-8 w-8" />
          </Button>
        )}

        {/* 图片 */}
        <img
          src={currentPhoto.fullUrl || currentPhoto.thumbnailUrl}
          alt={currentPhoto.name}
          className="max-h-full max-w-full object-contain transition-transform duration-200"
          style={{
            transform: `scale(${scale}) rotate(${rotation}deg)`,
          }}
          draggable={false}
        />

        {/* 下一张按钮 */}
        {photos.length > 1 && (
          <Button
            variant="ghost"
            size="icon"
            onClick={goToNext}
            aria-label={t('next')}
            className="absolute right-4 z-10 h-12 w-12 rounded-full bg-black/50 text-white hover:bg-black/70"
          >
            <ChevronRight className="h-8 w-8" />
          </Button>
        )}

        {/* 信息面板 */}
        {showInfo && (
          <div className="absolute right-0 top-0 bottom-0 w-80 bg-black/80 p-4 text-white overflow-y-auto">
            <h3 className="font-semibold mb-4">{t('photoInfo')}</h3>
            <dl className="space-y-3 text-sm">
              <div>
                <dt className="text-white/60">{t('fileName')}</dt>
                <dd className="mt-1">{currentPhoto.name}</dd>
              </div>
              <div>
                <dt className="text-white/60">{t('dimensions')}</dt>
                <dd className="mt-1">{currentPhoto.width} × {currentPhoto.height}</dd>
              </div>
              {currentPhoto.takenAt && (
                <div>
                  <dt className="text-white/60">{t('takenAt')}</dt>
                  <dd className="mt-1">{new Date(currentPhoto.takenAt).toLocaleString()}</dd>
                </div>
              )}
              {currentPhoto.location && (
                <div>
                  <dt className="text-white/60">{t('location')}</dt>
                  <dd className="mt-1">{currentPhoto.location}</dd>
                </div>
              )}
              {currentPhoto.tags && currentPhoto.tags.length > 0 && (
                <div>
                  <dt className="text-white/60">{t('tags')}</dt>
                  <dd className="mt-1 flex flex-wrap gap-1">
                    {currentPhoto.tags.map((tag) => (
                      <span key={tag} className="px-2 py-0.5 bg-white/20 rounded text-xs">
                        {tag}
                      </span>
                    ))}
                  </dd>
                </div>
              )}
              <div>
                <dt className="text-white/60">{t('ocrText')}</dt>
                <dd className="mt-1">
                  {ocrLoading ? (
                    <span className="text-white/50 text-xs">{t('ocrLoading')}</span>
                  ) : ocrText ? (
                    <p className="whitespace-pre-wrap break-words text-xs leading-relaxed">
                      {ocrText}
                    </p>
                  ) : (
                    <button
                      onClick={handleRunOcr}
                      disabled={runOcr.isPending}
                      className="flex items-center gap-1.5 rounded bg-white/15 px-2 py-1 text-xs hover:bg-white/25 disabled:opacity-50"
                    >
                      {runOcr.isPending ? (
                        <Loader2 className="h-3.5 w-3.5 animate-spin" />
                      ) : (
                        <ScanText className="h-3.5 w-3.5" />
                      )}
                      {runOcr.isPending ? t('ocrRunning') : t('ocrRun')}
                    </button>
                  )}
                </dd>
              </div>
            </dl>
          </div>
        )}
      </div>

      {/* 底部缩略图导航 */}
      {photos.length > 1 && (
        <div className="p-4 overflow-x-auto">
          <div className="flex gap-2 justify-center">
            {photos.map((photo, index) => (
              <button
                key={photo.id}
                onClick={() => {
                  setCurrentIndex(index);
                  setScale(1);
                  setRotation(0);
                }}
                aria-label={photo.name}
                aria-current={index === currentIndex ? 'true' : undefined}
                className={cn(
                  'h-16 w-16 rounded overflow-hidden flex-shrink-0 transition-all focus-visible:ring-2 focus-visible:ring-white focus-visible:outline-none',
                  index === currentIndex
                    ? 'ring-2 ring-white'
                    : 'opacity-50 hover:opacity-100'
                )}
              >
                <img
                  src={photo.thumbnailUrl}
                  alt={photo.name}
                  className="h-full w-full object-cover"
                />
              </button>
            ))}
          </div>
        </div>
      )}
    </div>
  );
}
