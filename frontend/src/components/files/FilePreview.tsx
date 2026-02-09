'use client';

import { useState, useCallback, useEffect, useRef } from 'react';
import { useTranslations } from 'next-intl';
import * as DialogPrimitive from '@radix-ui/react-dialog';
import { Button } from '@/components/ui/button';
import { Progress } from '@/components/ui/progress';
import {
  X,
  ChevronLeft,
  ChevronRight,
  Download,
  ZoomIn,
  ZoomOut,
  RotateCw,
  RotateCcw,
  Maximize2,
  Loader2,
  AlertCircle,
  RefreshCw,
  FileText,
  Play,
  Pause,
  Volume2,
  VolumeX,
} from 'lucide-react';
import { cn } from '@/lib/utils';
import { API_BASE_URL } from '@/lib/constants';
import { getAccessToken } from '@/lib/api';
import type { FileItem } from '@/types/file';

/**
 * 文件预览组件属性
 */
interface FilePreviewProps {
  /** 是否打开 */
  isOpen: boolean;
  /** 当前文件 */
  file: FileItem | null;
  /** 文件列表（用于切换） */
  files?: FileItem[];
  /** 关闭回调 */
  onClose: () => void;
  /** 下载回调 */
  onDownload?: (file: FileItem) => void;
  /** 切换文件回调 */
  onNavigate?: (file: FileItem) => void;
}

/**
 * 加载状态类型
 */
type LoadingState = 'idle' | 'loading' | 'loaded' | 'error';

/**
 * 文件预览组件
 * 使用 Radix Dialog 实现现代化弹窗
 * 支持图片、视频、PDF 预览
 * 功能：缩放、旋转、键盘导航、加载进度、错误处理
 */
export function FilePreview({
  isOpen,
  file,
  files = [],
  onClose,
  onDownload,
  onNavigate,
}: FilePreviewProps) {
  // 获取可预览的文件列表
  const previewableFiles = files.filter(f => isPreviewable(f));
  const currentIndex = file ? previewableFiles.findIndex(f => f.id === file.id) : -1;
  const hasPrev = currentIndex > 0;
  const hasNext = currentIndex < previewableFiles.length - 1;

  // 导航到上一个文件
  const handlePrev = useCallback(() => {
    if (hasPrev && onNavigate) {
      onNavigate(previewableFiles[currentIndex - 1]);
    }
  }, [hasPrev, currentIndex, previewableFiles, onNavigate]);

  // 导航到下一个文件
  const handleNext = useCallback(() => {
    if (hasNext && onNavigate) {
      onNavigate(previewableFiles[currentIndex + 1]);
    }
  }, [hasNext, currentIndex, previewableFiles, onNavigate]);

  // 键盘导航
  useEffect(() => {
    if (!isOpen) return;

    const handleKeyDown = (e: KeyboardEvent) => {
      // 忽略输入框中的按键
      if (e.target instanceof HTMLInputElement || e.target instanceof HTMLTextAreaElement) {
        return;
      }

      switch (e.key) {
        case 'ArrowLeft':
          e.preventDefault();
          handlePrev();
          break;
        case 'ArrowRight':
          e.preventDefault();
          handleNext();
          break;
      }
    };

    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [isOpen, handlePrev, handleNext]);

  const t = useTranslations('files.preview');

  if (!file) return null;

  const previewType = getPreviewType(file);

  return (
    <DialogPrimitive.Root open={isOpen} onOpenChange={(open) => !open && onClose()}>
      <DialogPrimitive.Portal>
        {/* 背景遮罩 - 点击关闭 */}
        <DialogPrimitive.Overlay 
          className="fixed inset-0 z-50 bg-black/90 backdrop-blur-sm data-[state=open]:animate-in data-[state=closed]:animate-out data-[state=closed]:fade-out-0 data-[state=open]:fade-in-0"
        />
        
        {/* 弹窗内容 */}
        <DialogPrimitive.Content
          className="fixed inset-4 z-50 flex flex-col rounded-2xl bg-zinc-900/95 shadow-2xl ring-1 ring-white/10 overflow-hidden data-[state=open]:animate-in data-[state=closed]:animate-out data-[state=closed]:fade-out-0 data-[state=open]:fade-in-0 data-[state=closed]:zoom-out-95 data-[state=open]:zoom-in-95"
          aria-describedby={undefined}
        >
          {/* 顶部标题栏 */}
          <div className="flex items-center justify-between px-5 py-4 border-b border-white/10 bg-zinc-900/80">
            <div className="flex items-center gap-4 min-w-0 flex-1">
              {/* 文件图标 */}
              <div className="flex-shrink-0 w-10 h-10 rounded-xl bg-gradient-to-br from-blue-500/20 to-purple-500/20 flex items-center justify-center">
                {previewType === 'image' && <span className="text-lg">🖼️</span>}
                {previewType === 'video' && <span className="text-lg">🎬</span>}
                {previewType === 'pdf' && <span className="text-lg">📄</span>}
                {previewType === 'text' && <span className="text-lg">📝</span>}
                {previewType === 'unsupported' && <span className="text-lg">📁</span>}
              </div>
              
              {/* 文件名和计数 */}
              <div className="min-w-0 flex-1">
                <DialogPrimitive.Title className="text-white font-medium truncate text-base">
                  {file.name}
                </DialogPrimitive.Title>
                {previewableFiles.length > 1 && (
                  <p className="text-zinc-400 text-sm mt-0.5">
                    {currentIndex + 1} / {previewableFiles.length}
                  </p>
                )}
              </div>
            </div>

            {/* 操作按钮组 */}
            <div className="flex items-center gap-2 flex-shrink-0 ml-4">
              {onDownload && (
                <Button
                  variant="ghost"
                  size="sm"
                  className="text-zinc-300 hover:text-white hover:bg-white/10 gap-2 h-9 px-3 rounded-lg"
                  onClick={() => onDownload(file)}
                >
                  <Download className="h-4 w-4" />
                  <span className="hidden sm:inline">{t('download')}</span>
                </Button>
              )}
              
              {/* 关闭按钮 - 独立设计，避免重影 */}
              <DialogPrimitive.Close asChild>
                <Button
                  variant="ghost"
                  size="icon"
                  className="h-9 w-9 rounded-lg text-zinc-400 hover:text-white hover:bg-white/10 transition-colors"
                >
                  <X className="h-5 w-5" />
                  <span className="sr-only">{t('close')}</span>
                </Button>
              </DialogPrimitive.Close>
            </div>
          </div>

          {/* 预览内容区域 */}
          <div className="flex-1 flex items-center justify-center overflow-hidden relative bg-zinc-950/50">
            {previewType === 'image' && (
              <ImagePreview file={file} onDownload={onDownload} />
            )}
            {previewType === 'video' && (
              <VideoPreview file={file} onDownload={onDownload} />
            )}
            {previewType === 'pdf' && (
              <PdfPreview file={file} onDownload={onDownload} />
            )}
            {previewType === 'text' && (
              <TextPreview file={file} onDownload={onDownload} />
            )}
            {previewType === 'unsupported' && (
              <UnsupportedPreview file={file} onDownload={onDownload} />
            )}

            {/* 左右导航按钮 - 悬浮在内容区域 */}
            {previewableFiles.length > 1 && (
              <>
                <button
                  className={cn(
                    'absolute left-4 top-1/2 -translate-y-1/2',
                    'h-12 w-12 rounded-full flex items-center justify-center',
                    'bg-black/60 hover:bg-black/80 text-white/80 hover:text-white',
                    'transition-all duration-200 shadow-xl backdrop-blur-sm',
                    'border border-white/10',
                    !hasPrev && 'opacity-30 pointer-events-none'
                  )}
                  onClick={handlePrev}
                  disabled={!hasPrev}
                  title={t('prevFile') + ' (←)'}
                >
                  <ChevronLeft className="h-6 w-6" />
                </button>
                <button
                  className={cn(
                    'absolute right-4 top-1/2 -translate-y-1/2',
                    'h-12 w-12 rounded-full flex items-center justify-center',
                    'bg-black/60 hover:bg-black/80 text-white/80 hover:text-white',
                    'transition-all duration-200 shadow-xl backdrop-blur-sm',
                    'border border-white/10',
                    !hasNext && 'opacity-30 pointer-events-none'
                  )}
                  onClick={handleNext}
                  disabled={!hasNext}
                  title={t('nextFile') + ' (→)'}
                >
                  <ChevronRight className="h-6 w-6" />
                </button>
              </>
            )}
          </div>

          {/* 底部快捷键提示 */}
          <div className="px-5 py-3 text-center bg-zinc-900/80 border-t border-white/10">
            <span className="text-zinc-500 text-xs">
              {t('shortcuts')}
            </span>
          </div>
        </DialogPrimitive.Content>
      </DialogPrimitive.Portal>
    </DialogPrimitive.Root>
  );
}


/**
 * 图片预览组件
 * 支持缩放、旋转、拖拽
 */
function ImagePreview({ 
  file, 
  onDownload 
}: { 
  file: FileItem; 
  onDownload?: (file: FileItem) => void;
}) {
  const t = useTranslations('files.preview');
  const [scale, setScale] = useState(1);
  const [rotation, setRotation] = useState(0);
  const [loadingState, setLoadingState] = useState<LoadingState>('loading');
  const [loadProgress, setLoadProgress] = useState(0);
  const [errorMessage, setErrorMessage] = useState<string>('');
  const [position, setPosition] = useState({ x: 0, y: 0 });
  const [isDragging, setIsDragging] = useState(false);
  const dragStart = useRef({ x: 0, y: 0 });
  const lastTouchDistance = useRef<number | null>(null);
  const imageRef = useRef<HTMLImageElement>(null);
  const containerRef = useRef<HTMLDivElement>(null);

  const imageUrl = getPreviewUrl(file);

  // 重置状态（当文件变化时）
  useEffect(() => {
    setScale(1);
    setRotation(0);
    setPosition({ x: 0, y: 0 });
    setLoadingState('loading');
    setLoadProgress(0);
    setErrorMessage('');
  }, [file.id]);

  // 模拟加载进度
  useEffect(() => {
    if (loadingState !== 'loading') return;

    const interval = setInterval(() => {
      setLoadProgress(prev => {
        if (prev >= 90) {
          clearInterval(interval);
          return prev;
        }
        return prev + Math.random() * 15;
      });
    }, 100);

    return () => clearInterval(interval);
  }, [loadingState]);

  // 缩放控制
  const handleZoomIn = useCallback(() => {
    setScale(prev => Math.min(prev + 0.25, 5));
  }, []);

  const handleZoomOut = useCallback(() => {
    setScale(prev => Math.max(prev - 0.25, 0.25));
  }, []);

  // 旋转控制
  const handleRotateRight = useCallback(() => {
    setRotation(prev => (prev + 90) % 360);
  }, []);

  const handleRotateLeft = useCallback(() => {
    setRotation(prev => (prev - 90 + 360) % 360);
  }, []);

  // 重置
  const handleReset = useCallback(() => {
    setScale(1);
    setRotation(0);
    setPosition({ x: 0, y: 0 });
  }, []);

  // 鼠标滚轮缩放
  const handleWheel = useCallback((e: React.WheelEvent) => {
    e.preventDefault();
    if (e.deltaY < 0) {
      handleZoomIn();
    } else {
      handleZoomOut();
    }
  }, [handleZoomIn, handleZoomOut]);

  // 拖拽开始
  const handleMouseDown = useCallback((e: React.MouseEvent) => {
    e.preventDefault();
    setIsDragging(true);
    dragStart.current = {
      x: e.clientX - position.x,
      y: e.clientY - position.y,
    };
  }, [position]);

  // 拖拽移动
  const handleMouseMove = useCallback((e: React.MouseEvent) => {
    if (!isDragging) return;
    setPosition({
      x: e.clientX - dragStart.current.x,
      y: e.clientY - dragStart.current.y,
    });
  }, [isDragging]);

  // 拖拽结束
  const handleMouseUp = useCallback(() => {
    setIsDragging(false);
  }, []);

  // 触摸开始
  const handleTouchStart = useCallback((e: React.TouchEvent) => {
    if (e.touches.length === 1) {
      setIsDragging(true);
      dragStart.current = {
        x: e.touches[0].clientX - position.x,
        y: e.touches[0].clientY - position.y,
      };
    } else if (e.touches.length === 2) {
      const distance = Math.hypot(
        e.touches[0].clientX - e.touches[1].clientX,
        e.touches[0].clientY - e.touches[1].clientY
      );
      lastTouchDistance.current = distance;
    }
  }, [position]);

  // 触摸移动
  const handleTouchMove = useCallback((e: React.TouchEvent) => {
    e.preventDefault();
    if (e.touches.length === 1 && isDragging) {
      setPosition({
        x: e.touches[0].clientX - dragStart.current.x,
        y: e.touches[0].clientY - dragStart.current.y,
      });
    } else if (e.touches.length === 2 && lastTouchDistance.current !== null) {
      const distance = Math.hypot(
        e.touches[0].clientX - e.touches[1].clientX,
        e.touches[0].clientY - e.touches[1].clientY
      );
      const delta = distance - lastTouchDistance.current;
      const scaleChange = delta * 0.01;
      setScale(prev => Math.max(0.25, Math.min(5, prev + scaleChange)));
      lastTouchDistance.current = distance;
    }
  }, [isDragging]);

  // 触摸结束
  const handleTouchEnd = useCallback(() => {
    setIsDragging(false);
    lastTouchDistance.current = null;
  }, []);

  // 图片加载成功
  const handleLoad = useCallback(() => {
    setLoadingState('loaded');
    setLoadProgress(100);
  }, []);

  // 图片加载失败
  const handleError = useCallback(() => {
    setLoadingState('error');
    setErrorMessage('imageLoadError');
  }, []);

  // 重试加载
  const handleRetry = useCallback(() => {
    setLoadingState('loading');
    setLoadProgress(0);
    setErrorMessage('');
    if (imageRef.current) {
      imageRef.current.src = `${imageUrl}?t=${Date.now()}`;
    }
  }, [imageUrl]);

  return (
    <div className="relative w-full h-full flex flex-col">
      {/* 加载进度指示器 */}
      {loadingState === 'loading' && (
        <div className="absolute inset-0 flex flex-col items-center justify-center z-20">
          <div className="bg-black/60 backdrop-blur-sm rounded-2xl p-8 flex flex-col items-center">
            <Loader2 className="h-10 w-10 text-white animate-spin mb-4" />
            <div className="w-40">
              <Progress value={loadProgress} className="h-1.5" />
            </div>
            <p className="text-white/70 text-sm mt-3">{t('loading', { percent: Math.round(loadProgress) })}</p>
          </div>
        </div>
      )}

      {/* 错误状态 */}
      {loadingState === 'error' && (
        <div className="absolute inset-0 flex flex-col items-center justify-center z-20">
          <div className="bg-zinc-800/90 backdrop-blur-sm rounded-2xl p-8 flex flex-col items-center max-w-sm mx-4">
            <div className="w-16 h-16 rounded-full bg-red-500/20 flex items-center justify-center mb-4">
              <AlertCircle className="h-8 w-8 text-red-400" />
            </div>
            <p className="text-white text-lg font-medium mb-2">{t('loadFailed')}</p>
            <p className="text-zinc-400 text-sm mb-6 text-center">{t(errorMessage as any)}</p>
            <div className="flex gap-3">
              <Button
                variant="outline"
                size="sm"
                className="text-white border-white/20 hover:bg-white/10"
                onClick={handleRetry}
              >
                <RefreshCw className="h-4 w-4 mr-2" />
                {t('retry')}
              </Button>
              {onDownload && (
                <Button size="sm" onClick={() => onDownload(file)}>
                  <Download className="h-4 w-4 mr-2" />
                  {t('download')}
                </Button>
              )}
            </div>
          </div>
        </div>
      )}

      {/* 图片容器 */}
      <div
        ref={containerRef}
        className={cn(
          'flex-1 flex items-center justify-center overflow-hidden select-none',
          'cursor-grab touch-none',
          isDragging && 'cursor-grabbing'
        )}
        onWheel={handleWheel}
        onDoubleClick={handleReset}
        onMouseDown={handleMouseDown}
        onMouseMove={handleMouseMove}
        onMouseUp={handleMouseUp}
        onMouseLeave={handleMouseUp}
        onTouchStart={handleTouchStart}
        onTouchMove={handleTouchMove}
        onTouchEnd={handleTouchEnd}
      >
        <img
          ref={imageRef}
          src={imageUrl}
          alt={file.name}
          className={cn(
            'max-w-full max-h-full object-contain select-none pointer-events-none',
            loadingState !== 'loaded' && 'opacity-0',
            !isDragging && 'transition-transform duration-200'
          )}
          style={{
            transform: `translate(${position.x}px, ${position.y}px) scale(${scale}) rotate(${rotation}deg)`,
          }}
          draggable={false}
          onLoad={handleLoad}
          onError={handleError}
        />
      </div>

      {/* 底部工具栏 - 浮动胶囊设计 */}
      {loadingState === 'loaded' && (
        <div className="absolute bottom-6 left-1/2 -translate-x-1/2 flex items-center gap-1 px-2 py-1.5 rounded-full bg-black/70 backdrop-blur-md shadow-xl border border-white/10">
          <Button
            variant="ghost"
            size="icon"
            className="h-8 w-8 text-zinc-300 hover:text-white hover:bg-white/10 rounded-full"
            onClick={handleZoomOut}
            title={t('zoomOut')}
          >
            <ZoomOut className="h-4 w-4" />
          </Button>
          <span className="text-zinc-300 text-xs min-w-[50px] text-center font-medium">
            {Math.round(scale * 100)}%
          </span>
          <Button
            variant="ghost"
            size="icon"
            className="h-8 w-8 text-zinc-300 hover:text-white hover:bg-white/10 rounded-full"
            onClick={handleZoomIn}
            title={t('zoomIn')}
          >
            <ZoomIn className="h-4 w-4" />
          </Button>
          <div className="w-px h-5 bg-white/20 mx-1" />
          <Button
            variant="ghost"
            size="icon"
            className="h-8 w-8 text-zinc-300 hover:text-white hover:bg-white/10 rounded-full"
            onClick={handleRotateLeft}
            title={t('rotateLeft')}
          >
            <RotateCcw className="h-4 w-4" />
          </Button>
          <Button
            variant="ghost"
            size="icon"
            className="h-8 w-8 text-zinc-300 hover:text-white hover:bg-white/10 rounded-full"
            onClick={handleRotateRight}
            title={t('rotateRight')}
          >
            <RotateCw className="h-4 w-4" />
          </Button>
          <div className="w-px h-5 bg-white/20 mx-1" />
          <Button
            variant="ghost"
            size="icon"
            className="h-8 w-8 text-zinc-300 hover:text-white hover:bg-white/10 rounded-full"
            onClick={handleReset}
            title={t('reset')}
          >
            <Maximize2 className="h-4 w-4" />
          </Button>
        </div>
      )}
    </div>
  );
}


/**
 * 视频预览组件
 * 支持播放控制、进度条、音量控制
 */
function VideoPreview({ 
  file, 
  onDownload 
}: { 
  file: FileItem; 
  onDownload?: (file: FileItem) => void;
}) {
  const t = useTranslations('files.preview');
  const videoRef = useRef<HTMLVideoElement>(null);
  const [isPlaying, setIsPlaying] = useState(false);
  const [isMuted, setIsMuted] = useState(false);
  const [volume, setVolume] = useState(1);
  const [currentTime, setCurrentTime] = useState(0);
  const [duration, setDuration] = useState(0);
  const [buffered, setBuffered] = useState(0);
  const [loadingState, setLoadingState] = useState<LoadingState>('loading');
  const [errorMessage, setErrorMessage] = useState<string>('');
  const [showControls, setShowControls] = useState(true);
  const controlsTimeoutRef = useRef<NodeJS.Timeout | null>(null);

  const videoUrl = getPreviewUrl(file);

  // 重置状态（当文件变化时）
  useEffect(() => {
    setIsPlaying(false);
    setCurrentTime(0);
    setDuration(0);
    setBuffered(0);
    setLoadingState('loading');
    setErrorMessage('');
  }, [file.id]);

  // 自动隐藏控制栏
  const resetControlsTimeout = useCallback(() => {
    if (controlsTimeoutRef.current) {
      clearTimeout(controlsTimeoutRef.current);
    }
    setShowControls(true);
    if (isPlaying) {
      controlsTimeoutRef.current = setTimeout(() => {
        setShowControls(false);
      }, 3000);
    }
  }, [isPlaying]);

  useEffect(() => {
    return () => {
      if (controlsTimeoutRef.current) {
        clearTimeout(controlsTimeoutRef.current);
      }
    };
  }, []);

  // 播放/暂停
  const togglePlay = useCallback(() => {
    const video = videoRef.current;
    if (!video) return;

    if (isPlaying) {
      video.pause();
    } else {
      video.play().catch(err => {
        console.error(t('videoPlayError'), err);
        setErrorMessage(t('videoPlayError'));
      });
    }
  }, [isPlaying]);

  // 静音切换
  const toggleMute = useCallback(() => {
    const video = videoRef.current;
    if (!video) return;

    video.muted = !isMuted;
    setIsMuted(!isMuted);
  }, [isMuted]);

  // 音量调节
  const handleVolumeChange = useCallback((e: React.ChangeEvent<HTMLInputElement>) => {
    const video = videoRef.current;
    if (!video) return;

    const newVolume = parseFloat(e.target.value);
    video.volume = newVolume;
    setVolume(newVolume);
    setIsMuted(newVolume === 0);
  }, []);

  // 进度条点击
  const handleProgressClick = useCallback((e: React.MouseEvent<HTMLDivElement>) => {
    const video = videoRef.current;
    if (!video || duration <= 0) return;

    const rect = e.currentTarget.getBoundingClientRect();
    const percent = (e.clientX - rect.left) / rect.width;
    video.currentTime = percent * duration;
  }, [duration]);

  // 时间更新
  const handleTimeUpdate = useCallback(() => {
    const video = videoRef.current;
    if (!video) return;
    setCurrentTime(video.currentTime);
  }, []);

  // 加载元数据
  const handleLoadedMetadata = useCallback(() => {
    const video = videoRef.current;
    if (!video) return;
    setDuration(video.duration);
    setLoadingState('loaded');
  }, []);

  // 缓冲进度
  const handleProgress = useCallback(() => {
    const video = videoRef.current;
    if (!video || !video.buffered.length) return;
    
    const bufferedEnd = video.buffered.end(video.buffered.length - 1);
    setBuffered(bufferedEnd);
  }, []);

  // 等待缓冲
  const handleWaiting = useCallback(() => {
    setLoadingState('loading');
  }, []);

  // 可以播放
  const handleCanPlay = useCallback(() => {
    setLoadingState('loaded');
  }, []);

  // 加载错误
  const handleError = useCallback(() => {
    setLoadingState('error');
    setErrorMessage(t('videoLoadError'));
  }, [t]);

  // 重试加载
  const handleRetry = useCallback(() => {
    const video = videoRef.current;
    if (!video) return;

    setLoadingState('loading');
    setErrorMessage('');
    video.load();
  }, []);

  // 快进/快退
  const handleSeek = useCallback((seconds: number) => {
    const video = videoRef.current;
    if (!video) return;
    video.currentTime = Math.max(0, Math.min(video.currentTime + seconds, duration));
  }, [duration]);

  // 键盘控制
  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.target instanceof HTMLInputElement) return;

      switch (e.key) {
        case ' ':
          e.preventDefault();
          togglePlay();
          break;
        case 'm':
        case 'M':
          e.preventDefault();
          toggleMute();
          break;
        case 'ArrowUp':
          e.preventDefault();
          if (videoRef.current) {
            videoRef.current.volume = Math.min(1, volume + 0.1);
            setVolume(videoRef.current.volume);
          }
          break;
        case 'ArrowDown':
          e.preventDefault();
          if (videoRef.current) {
            videoRef.current.volume = Math.max(0, volume - 0.1);
            setVolume(videoRef.current.volume);
          }
          break;
      }
    };

    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [togglePlay, toggleMute, volume]);

  return (
    <div 
      className="relative w-full h-full flex flex-col"
      onMouseMove={resetControlsTimeout}
      onMouseEnter={() => setShowControls(true)}
    >
      {/* 加载进度指示器 */}
      {loadingState === 'loading' && (
        <div className="absolute inset-0 flex flex-col items-center justify-center z-20 pointer-events-none">
          <div className="bg-black/60 backdrop-blur-sm rounded-2xl p-6 flex flex-col items-center">
            <Loader2 className="h-10 w-10 text-white animate-spin" />
            <p className="text-white/70 text-sm mt-3">{t('loading', { percent: '' })}</p>
          </div>
        </div>
      )}

      {/* 错误状态 */}
      {loadingState === 'error' && (
        <div className="absolute inset-0 flex flex-col items-center justify-center z-20">
          <div className="bg-zinc-800/90 backdrop-blur-sm rounded-2xl p-8 flex flex-col items-center max-w-sm mx-4">
            <div className="w-16 h-16 rounded-full bg-red-500/20 flex items-center justify-center mb-4">
              <AlertCircle className="h-8 w-8 text-red-400" />
            </div>
            <p className="text-white text-lg font-medium mb-2">{t('loadFailed')}</p>
            <p className="text-zinc-400 text-sm mb-6 text-center">{errorMessage}</p>
            <div className="flex gap-3">
              <Button
                variant="outline"
                size="sm"
                className="text-white border-white/20 hover:bg-white/10"
                onClick={handleRetry}
              >
                <RefreshCw className="h-4 w-4 mr-2" />
                {t('retry')}
              </Button>
              {onDownload && (
                <Button size="sm" onClick={() => onDownload(file)}>
                  <Download className="h-4 w-4 mr-2" />
                  {t('download')}
                </Button>
              )}
            </div>
          </div>
        </div>
      )}

      {/* 视频容器 */}
      <div className="flex-1 flex items-center justify-center" onClick={togglePlay}>
        <video
          ref={videoRef}
          src={videoUrl}
          className="max-w-full max-h-full rounded-lg"
          onTimeUpdate={handleTimeUpdate}
          onLoadedMetadata={handleLoadedMetadata}
          onProgress={handleProgress}
          onWaiting={handleWaiting}
          onCanPlay={handleCanPlay}
          onPlay={() => setIsPlaying(true)}
          onPause={() => setIsPlaying(false)}
          onError={handleError}
          playsInline
        />
      </div>

      {/* 播放按钮覆盖层 */}
      {loadingState === 'loaded' && !isPlaying && (
        <div 
          className="absolute inset-0 flex items-center justify-center cursor-pointer"
          onClick={togglePlay}
        >
          <div className="h-20 w-20 rounded-full bg-black/50 backdrop-blur-sm flex items-center justify-center hover:bg-black/70 transition-colors border border-white/20">
            <Play className="h-10 w-10 text-white ml-1" />
          </div>
        </div>
      )}

      {/* 底部控制栏 - 浮动设计 */}
      <div 
        className={cn(
          'absolute bottom-6 left-6 right-6 flex flex-col gap-3 px-4 py-3 rounded-2xl bg-black/70 backdrop-blur-md border border-white/10 transition-opacity duration-300',
          showControls ? 'opacity-100' : 'opacity-0 pointer-events-none'
        )}
      >
        {/* 进度条 */}
        <div
          className="h-1.5 bg-white/20 rounded-full cursor-pointer group relative"
          onClick={handleProgressClick}
        >
          {/* 缓冲进度 */}
          <div
            className="absolute h-full bg-white/30 rounded-full"
            style={{ width: `${duration > 0 ? (buffered / duration) * 100 : 0}%` }}
          />
          {/* 播放进度 */}
          <div
            className="absolute h-full bg-white rounded-full transition-all"
            style={{ width: `${duration > 0 ? (currentTime / duration) * 100 : 0}%` }}
          />
          {/* 拖动手柄 */}
          <div
            className="absolute top-1/2 -translate-y-1/2 h-3.5 w-3.5 bg-white rounded-full opacity-0 group-hover:opacity-100 transition-opacity shadow-lg"
            style={{ left: `calc(${duration > 0 ? (currentTime / duration) * 100 : 0}% - 7px)` }}
          />
        </div>

        {/* 控制按钮 */}
        <div className="flex items-center justify-between">
          <div className="flex items-center gap-1">
            <Button
              variant="ghost"
              size="icon"
              className="h-8 w-8 text-white hover:bg-white/10 rounded-full"
              onClick={(e) => { e.stopPropagation(); togglePlay(); }}
              title={isPlaying ? t('pause') : t('play')}
            >
              {isPlaying ? <Pause className="h-4 w-4" /> : <Play className="h-4 w-4" />}
            </Button>
            
            {/* 快退/快进 */}
            <Button
              variant="ghost"
              size="icon"
              className="h-8 w-8 text-white hover:bg-white/10 rounded-full"
              onClick={(e) => { e.stopPropagation(); handleSeek(-10); }}
              title={t('rewind')}
            >
              <span className="text-xs font-medium">-10</span>
            </Button>
            <Button
              variant="ghost"
              size="icon"
              className="h-8 w-8 text-white hover:bg-white/10 rounded-full"
              onClick={(e) => { e.stopPropagation(); handleSeek(10); }}
              title={t('forward')}
            >
              <span className="text-xs font-medium">+10</span>
            </Button>

            {/* 音量控制 */}
            <div className="flex items-center gap-1 group ml-2">
              <Button
                variant="ghost"
                size="icon"
                className="h-8 w-8 text-white hover:bg-white/10 rounded-full"
                onClick={(e) => { e.stopPropagation(); toggleMute(); }}
                title={isMuted ? t('unmute') : t('mute')}
              >
                {isMuted || volume === 0 ? <VolumeX className="h-4 w-4" /> : <Volume2 className="h-4 w-4" />}
              </Button>
              <input
                type="range"
                min="0"
                max="1"
                step="0.1"
                value={isMuted ? 0 : volume}
                onChange={handleVolumeChange}
                onClick={(e) => e.stopPropagation()}
                className="w-0 group-hover:w-20 transition-all duration-200 accent-white cursor-pointer"
              />
            </div>
          </div>

          <span className="text-white text-sm font-medium">
            {formatTime(currentTime)} / {formatTime(duration)}
          </span>
        </div>
      </div>
    </div>
  );
}


/**
 * PDF 预览组件
 * 使用 iframe 渲染 PDF
 */
function PdfPreview({ 
  file, 
  onDownload 
}: { 
  file: FileItem; 
  onDownload?: (file: FileItem) => void;
}) {
  const t = useTranslations('files.preview');
  const [loadingState, setLoadingState] = useState<LoadingState>('loading');
  const [loadProgress, setLoadProgress] = useState(0);
  const [errorMessage, setErrorMessage] = useState<string>('');
  const iframeRef = useRef<HTMLIFrameElement>(null);

  const pdfUrl = getPreviewUrl(file);

  // 重置状态（当文件变化时）
  useEffect(() => {
    setLoadingState('loading');
    setLoadProgress(0);
    setErrorMessage('');
  }, [file.id]);

  // 模拟加载进度
  useEffect(() => {
    if (loadingState !== 'loading') return;

    const interval = setInterval(() => {
      setLoadProgress(prev => {
        if (prev >= 90) {
          clearInterval(interval);
          return prev;
        }
        return prev + Math.random() * 10;
      });
    }, 150);

    return () => clearInterval(interval);
  }, [loadingState]);

  // iframe 加载完成
  const handleLoad = useCallback(() => {
    setLoadingState('loaded');
    setLoadProgress(100);
  }, []);

  // iframe 加载错误
  const handleError = useCallback(() => {
    setLoadingState('error');
    setErrorMessage(t('pdfLoadError'));
  }, [t]);

  // 重试加载
  const handleRetry = useCallback(() => {
    setLoadingState('loading');
    setLoadProgress(0);
    setErrorMessage('');
    if (iframeRef.current) {
      iframeRef.current.src = `${pdfUrl}?t=${Date.now()}`;
    }
  }, [pdfUrl]);

  return (
    <div className="relative w-full h-full flex flex-col">
      {/* 加载进度指示器 */}
      {loadingState === 'loading' && (
        <div className="absolute inset-0 flex flex-col items-center justify-center z-20 bg-black/50">
          <Loader2 className="h-12 w-12 text-white animate-spin mb-4" />
          <div className="w-48">
            <Progress value={loadProgress} className="h-2" />
          </div>
          <p className="text-white/70 text-sm mt-2">{t('pdfLoading', { percent: Math.round(loadProgress) })}</p>
        </div>
      )}

      {/* 错误状态 */}
      {loadingState === 'error' && (
        <div className="absolute inset-0 flex flex-col items-center justify-center z-20">
          <AlertCircle className="h-16 w-16 text-red-400 mb-4" />
          <p className="text-white text-lg font-medium mb-2">{t('loadFailed')}</p>
          <p className="text-white/70 text-sm mb-6 max-w-md text-center">{errorMessage}</p>
          <div className="flex gap-3">
            <Button
              variant="outline"
              className="text-white border-white/30 hover:bg-white/10"
              onClick={handleRetry}
            >
              <RefreshCw className="h-4 w-4 mr-2" />
              {t('retry')}
            </Button>
            {onDownload && (
              <Button
                variant="default"
                onClick={() => onDownload(file)}
              >
                <Download className="h-4 w-4 mr-2" />
                {t('downloadFile')}
              </Button>
            )}
          </div>
        </div>
      )}

      {/* PDF iframe */}
      <iframe
        ref={iframeRef}
        src={pdfUrl}
        className={cn(
          'w-full h-full border-0 bg-white',
          loadingState !== 'loaded' && 'opacity-0'
        )}
        title={file.name}
        onLoad={handleLoad}
        onError={handleError}
      />
    </div>
  );
}

/**
 * 文本预览组件
 * 支持 txt, md, json, xml 等文本文件
 */
function TextPreview({ 
  file, 
  onDownload 
}: { 
  file: FileItem; 
  onDownload?: (file: FileItem) => void;
}) {
  const t = useTranslations('files.preview');
  const [content, setContent] = useState<string>('');
  const [loadingState, setLoadingState] = useState<LoadingState>('loading');
  const [errorMessage, setErrorMessage] = useState<string>('');

  const textUrl = getPreviewUrl(file);

  // 加载文本内容
  useEffect(() => {
    setLoadingState('loading');
    setContent('');
    setErrorMessage('');

    fetch(textUrl)
      .then(response => {
        if (!response.ok) {
          throw new Error(`HTTP ${response.status}`);
        }
        return response.text();
      })
      .then(text => {
        setContent(text);
        setLoadingState('loaded');
      })
      .catch(err => {
        console.error(t('textLoadError'), err);
        setLoadingState('error');
        setErrorMessage(t('textLoadError'));
      });
  }, [file.id, textUrl, t]);

  // 重试加载
  const handleRetry = useCallback(() => {
    setLoadingState('loading');
    setContent('');
    setErrorMessage('');

    fetch(`${textUrl}?t=${Date.now()}`)
      .then(response => {
        if (!response.ok) {
          throw new Error(`HTTP ${response.status}`);
        }
        return response.text();
      })
      .then(text => {
        setContent(text);
        setLoadingState('loaded');
      })
      .catch(err => {
        console.error(t('textLoadError'), err);
        setLoadingState('error');
        setErrorMessage(t('textLoadError'));
      });
  }, [textUrl, t]);

  // 获取语言类型用于语法高亮提示
  const getLanguage = useCallback(() => {
    const ext = file.name.split('.').pop()?.toLowerCase() || '';
    const langMap: Record<string, string> = {
      'json': 'JSON',
      'xml': 'XML',
      'md': 'Markdown',
      'txt': t('textPlain'),
      'log': t('textLog'),
      'yml': 'YAML',
      'yaml': 'YAML',
      'ini': 'INI',
      'conf': t('textConfig'),
      'sh': 'Shell',
      'bat': 'Batch',
      'ps1': 'PowerShell',
    };
    return langMap[ext] || t('textGeneric');
  }, [file.name, t]);

  return (
    <div className="relative w-full h-full flex flex-col">
      {/* 加载进度指示器 */}
      {loadingState === 'loading' && (
        <div className="absolute inset-0 flex flex-col items-center justify-center z-20 bg-black/50">
          <Loader2 className="h-12 w-12 text-white animate-spin mb-4" />
          <p className="text-white/70 text-sm">{t('textLoading')}</p>
        </div>
      )}

      {/* 错误状态 */}
      {loadingState === 'error' && (
        <div className="absolute inset-0 flex flex-col items-center justify-center z-20">
          <AlertCircle className="h-16 w-16 text-red-400 mb-4" />
          <p className="text-white text-lg font-medium mb-2">{t('loadFailed')}</p>
          <p className="text-white/70 text-sm mb-6 max-w-md text-center">{errorMessage}</p>
          <div className="flex gap-3">
            <Button
              variant="outline"
              className="text-white border-white/30 hover:bg-white/10"
              onClick={handleRetry}
            >
              <RefreshCw className="h-4 w-4 mr-2" />
              {t('retry')}
            </Button>
            {onDownload && (
              <Button
                variant="default"
                onClick={() => onDownload(file)}
              >
                <Download className="h-4 w-4 mr-2" />
                {t('downloadFile')}
              </Button>
            )}
          </div>
        </div>
      )}

      {/* 文本内容 */}
      {loadingState === 'loaded' && (
        <div className="w-full h-full overflow-auto bg-gray-900 p-4">
          <div className="flex items-center gap-2 mb-4 text-gray-400 text-sm">
            <FileText className="h-4 w-4" />
            <span>{getLanguage()}</span>
            <span className="text-gray-600">|</span>
            <span>{t('textLines', { count: content.split('\n').length })}</span>
            <span className="text-gray-600">|</span>
            <span>{formatFileSize(new Blob([content]).size)}</span>
          </div>
          <pre className="text-gray-200 text-sm font-mono whitespace-pre-wrap break-words">
            {content}
          </pre>
        </div>
      )}
    </div>
  );
}

/**
 * 不支持预览的文件
 */
function UnsupportedPreview({ 
  file, 
  onDownload 
}: { 
  file: FileItem; 
  onDownload?: (file: FileItem) => void;
}) {
  const t = useTranslations('files.preview');

  return (
    <div className="flex flex-col items-center justify-center gap-4 text-white p-8">
      <div className="text-6xl">📄</div>
      <p className="text-lg font-medium">{file.name}</p>
      <p className="text-sm text-white/70 text-center max-w-md">
        {t('unsupportedTitle')}
      </p>
      {onDownload && (
        <Button
          variant="default"
          className="mt-4"
          onClick={() => onDownload(file)}
        >
          <Download className="h-4 w-4 mr-2" />
          {t('downloadFile')}
        </Button>
      )}
      <div className="mt-4 text-xs text-white/50">
        {t('fileSize', { size: formatFileSize(file.size) })}
      </div>
    </div>
  );
}


/**
 * 获取预览类型
 */
function getPreviewType(file: FileItem): 'image' | 'video' | 'pdf' | 'text' | 'unsupported' {
  const ext = file.name.split('.').pop()?.toLowerCase() || '';
  
  const imageExts = ['jpg', 'jpeg', 'png', 'gif', 'webp', 'svg', 'bmp', 'ico'];
  const videoExts = ['mp4', 'webm', 'ogg', 'mov'];
  const pdfExts = ['pdf'];
  const textExts = ['txt', 'md', 'json', 'xml', 'log', 'yml', 'yaml', 'ini', 'conf', 'sh', 'bat', 'ps1'];

  if (imageExts.includes(ext)) return 'image';
  if (videoExts.includes(ext)) return 'video';
  if (pdfExts.includes(ext)) return 'pdf';
  if (textExts.includes(ext)) return 'text';
  
  return 'unsupported';
}

/**
 * 判断文件是否可预览
 */
function isPreviewable(file: FileItem): boolean {
  if (file.type === 'folder') return false;
  return getPreviewType(file) !== 'unsupported';
}

/**
 * 获取预览 URL（带认证 token）
 */
function getPreviewUrl(file: FileItem): string {
  const token = getAccessToken();
  // 使用后端 API 获取文件预览流，通过 URL 参数传递 token
  return `${API_BASE_URL}/files/${file.id}/preview?token=${encodeURIComponent(token || '')}`;
}

/**
 * 获取缩略图 URL（带认证 token）
 */
function getThumbnailUrl(file: FileItem): string {
  const token = getAccessToken();
  return `${API_BASE_URL}/files/${file.id}/thumbnail?token=${encodeURIComponent(token || '')}`;
}

/**
 * 格式化时间
 */
function formatTime(seconds: number): string {
  if (!isFinite(seconds) || isNaN(seconds)) return '0:00';
  const mins = Math.floor(seconds / 60);
  const secs = Math.floor(seconds % 60);
  return `${mins}:${secs.toString().padStart(2, '0')}`;
}

/**
 * 格式化文件大小
 */
function formatFileSize(bytes: number): string {
  if (bytes === 0) return '0 B';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return parseFloat((bytes / Math.pow(k, i)).toFixed(2)) + ' ' + sizes[i];
}

export { isPreviewable, getPreviewType, getThumbnailUrl };
