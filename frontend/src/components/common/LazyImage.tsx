/**
 * 懒加载图片组件
 * 
 * 使用 Intersection Observer API 实现图片懒加载，
 * 只有当图片进入可视区域时才发起加载请求。
 * 
 * 功能特性：
 * - 使用 Intersection Observer 监听图片元素
 * - 设置 rootMargin 提前加载即将进入视口的图片
 * - 图片加载前显示占位符（骨架屏或模糊占位图）
 * - 图片加载完成后平滑过渡显示
 * - 图片加载失败时显示错误占位符
 * - 支持加载失败重试
 * 
 * @module LazyImage
 * @see 需求 10.2 - 图片懒加载，仅加载可视区域内的图片
 * @see 属性 13 - 图片懒加载
 */

'use client';

import { useState, useEffect, useRef, useCallback, forwardRef } from 'react';
import { useTranslations } from 'next-intl';
import { motion, AnimatePresence } from 'framer-motion';
import { Image as ImageIcon, RefreshCw, AlertCircle } from 'lucide-react';
import { cn } from '@/lib/utils';

// ============================================================================
// 类型定义
// ============================================================================

/**
 * 图片加载状态
 */
export type ImageLoadState = 'idle' | 'loading' | 'loaded' | 'error';

/**
 * 占位符类型
 */
export type PlaceholderType = 'skeleton' | 'blur' | 'icon' | 'custom';

/**
 * LazyImage 组件属性
 */
export interface LazyImageProps {
  /**
   * 图片 URL
   */
  src: string;
  
  /**
   * 图片替代文本
   */
  alt: string;
  
  /**
   * 占位图 URL（用于 blur 类型占位符）
   */
  placeholderSrc?: string;
  
  /**
   * 占位符类型
   * - skeleton: 骨架屏动画
   * - blur: 模糊占位图
   * - icon: 图标占位符
   * - custom: 自定义占位符
   * @default 'skeleton'
   */
  placeholderType?: PlaceholderType;
  
  /**
   * 自定义占位符内容
   */
  customPlaceholder?: React.ReactNode;
  
  /**
   * 根元素的边距，用于提前加载即将进入视口的图片
   * @default '100px'
   */
  rootMargin?: string;
  
  /**
   * 触发加载的阈值
   * @default 0
   */
  threshold?: number;
  
  /**
   * 是否禁用懒加载（立即加载）
   * @default false
   */
  disabled?: boolean;
  
  /**
   * 加载失败时的重试次数
   * @default 2
   */
  retryCount?: number;
  
  /**
   * 重试延迟（毫秒）
   * @default 1000
   */
  retryDelay?: number;
  
  /**
   * 过渡动画持续时间（毫秒）
   * @default 300
   */
  transitionDuration?: number;
  
  /**
   * 图片加载成功回调
   */
  onLoad?: () => void;
  
  /**
   * 图片加载失败回调
   */
  onError?: (error: Error) => void;
  
  /**
   * 图片点击回调
   */
  onClick?: () => void;
  
  /**
   * 图片样式类名
   */
  imageClassName?: string;
  
  /**
   * 容器样式类名
   */
  className?: string;
  
  /**
   * 图片宽度
   */
  width?: number | string;
  
  /**
   * 图片高度
   */
  height?: number | string;
  
  /**
   * 图片填充模式
   * @default 'cover'
   */
  objectFit?: 'cover' | 'contain' | 'fill' | 'none' | 'scale-down';
  
  /**
   * 是否显示加载失败时的重试按钮
   * @default true
   */
  showRetryButton?: boolean;
  
  /**
   * 错误状态下显示的自定义内容
   */
  errorContent?: React.ReactNode;
}

// ============================================================================
// 默认配置
// ============================================================================

const DEFAULT_ROOT_MARGIN = '100px';
const DEFAULT_THRESHOLD = 0;
const DEFAULT_RETRY_COUNT = 2;
const DEFAULT_RETRY_DELAY = 1000;
const DEFAULT_TRANSITION_DURATION = 300;

// ============================================================================
// 动画变体
// ============================================================================

const imageVariants = {
  hidden: { opacity: 0 },
  visible: { 
    opacity: 1,
    transition: { duration: 0.3, ease: 'easeOut' as const }
  },
};

const placeholderVariants = {
  hidden: { opacity: 0 },
  visible: { opacity: 1 },
  exit: { opacity: 0, transition: { duration: 0.2 } },
};

// ============================================================================
// 占位符组件
// ============================================================================

interface PlaceholderProps {
  type: PlaceholderType;
  placeholderSrc?: string;
  customPlaceholder?: React.ReactNode;
  className?: string;
}

/**
 * 占位符组件
 * 根据类型渲染不同的占位符
 */
function Placeholder({ type, placeholderSrc, customPlaceholder, className }: PlaceholderProps) {
  switch (type) {
    case 'skeleton':
      return (
        <motion.div
          variants={placeholderVariants}
          initial="visible"
          exit="exit"
          className={cn(
            'absolute inset-0 bg-muted animate-pulse',
            className
          )}
        />
      );
    
    case 'blur':
      return placeholderSrc ? (
        <motion.img
          variants={placeholderVariants}
          initial="visible"
          exit="exit"
          src={placeholderSrc}
          alt=""
          className={cn(
            'absolute inset-0 w-full h-full object-cover blur-lg scale-110',
            className
          )}
        />
      ) : (
        <motion.div
          variants={placeholderVariants}
          initial="visible"
          exit="exit"
          className={cn(
            'absolute inset-0 bg-muted animate-pulse',
            className
          )}
        />
      );
    
    case 'icon':
      return (
        <motion.div
          variants={placeholderVariants}
          initial="visible"
          exit="exit"
          className={cn(
            'absolute inset-0 flex items-center justify-center bg-muted',
            className
          )}
        >
          <ImageIcon className="w-8 h-8 text-muted-foreground/50 animate-pulse" />
        </motion.div>
      );
    
    case 'custom':
      return customPlaceholder ? (
        <motion.div
          variants={placeholderVariants}
          initial="visible"
          exit="exit"
          className="absolute inset-0"
        >
          {customPlaceholder}
        </motion.div>
      ) : null;
    
    default:
      return null;
  }
}

// ============================================================================
// 错误状态组件
// ============================================================================

interface ErrorStateProps {
  onRetry?: () => void;
  showRetryButton?: boolean;
  errorContent?: React.ReactNode;
  className?: string;
}

/**
 * 错误状态组件
 * 显示加载失败时的错误提示和重试按钮
 */
function ErrorState({ onRetry, showRetryButton = true, errorContent, className }: ErrorStateProps) {
  const t = useTranslations('common');

  if (errorContent) {
    return <div className="absolute inset-0">{errorContent}</div>;
  }

  return (
    <motion.div
      initial={{ opacity: 0 }}
      animate={{ opacity: 1 }}
      className={cn(
        'absolute inset-0 flex flex-col items-center justify-center bg-muted/80 gap-2',
        className
      )}
    >
      <AlertCircle className="w-6 h-6 text-muted-foreground/70" />
      <span className="text-xs text-muted-foreground">{t('status.failed')}</span>
      {showRetryButton && onRetry && (
        <button
          onClick={(e) => {
            e.stopPropagation();
            onRetry();
          }}
          className="flex items-center gap-1 px-2 py-1 text-xs rounded-md bg-background/80 hover:bg-background transition-colors"
        >
          <RefreshCw className="w-3 h-3" />
          {t('actions.retry')}
        </button>
      )}
    </motion.div>
  );
}

// ============================================================================
// 主组件
// ============================================================================

/**
 * 懒加载图片组件
 * 
 * 使用 Intersection Observer API 实现图片懒加载，
 * 只有当图片进入可视区域时才发起加载请求。
 * 
 * @example
 * ```tsx
 * // 基础用法
 * <LazyImage
 *   src="/photos/example.jpg"
 *   alt="示例图片"
 * />
 * 
 * // 使用模糊占位图
 * <LazyImage
 *   src="/photos/example.jpg"
 *   alt="示例图片"
 *   placeholderType="blur"
 *   placeholderSrc="/photos/example-thumb.jpg"
 * />
 * 
 * // 自定义占位符
 * <LazyImage
 *   src="/photos/example.jpg"
 *   alt="示例图片"
 *   placeholderType="custom"
 *   customPlaceholder={<MyCustomPlaceholder />}
 * />
 * ```
 * 
 * @see 需求 10.2 - 图片懒加载
 * @see 属性 13 - 图片懒加载
 */
export const LazyImage = forwardRef<HTMLDivElement, LazyImageProps>(
  function LazyImage(props, forwardedRef) {
    const {
      src,
      alt,
      placeholderSrc,
      placeholderType = 'skeleton',
      customPlaceholder,
      rootMargin = DEFAULT_ROOT_MARGIN,
      threshold = DEFAULT_THRESHOLD,
      disabled = false,
      retryCount = DEFAULT_RETRY_COUNT,
      retryDelay = DEFAULT_RETRY_DELAY,
      transitionDuration = DEFAULT_TRANSITION_DURATION,
      onLoad,
      onError,
      onClick,
      imageClassName,
      className,
      width,
      height,
      objectFit = 'cover',
      showRetryButton = true,
      errorContent,
    } = props;

    // 状态
    const [isInView, setIsInView] = useState(disabled);
    const [loadState, setLoadState] = useState<ImageLoadState>('idle');
    const [retryAttempts, setRetryAttempts] = useState(0);

    // Refs
    const containerRef = useRef<HTMLDivElement>(null);
    const observerRef = useRef<IntersectionObserver | null>(null);
    const imageRef = useRef<HTMLImageElement | null>(null);
    const retryTimeoutRef = useRef<NodeJS.Timeout | null>(null);

    // 合并 ref
    const setRefs = useCallback((node: HTMLDivElement | null) => {
      containerRef.current = node;
      if (typeof forwardedRef === 'function') {
        forwardedRef(node);
      } else if (forwardedRef) {
        forwardedRef.current = node;
      }
    }, [forwardedRef]);

    // 清理重试定时器
    const clearRetryTimeout = useCallback(() => {
      if (retryTimeoutRef.current) {
        clearTimeout(retryTimeoutRef.current);
        retryTimeoutRef.current = null;
      }
    }, []);

    // 加载图片
    const loadImage = useCallback(() => {
      if (!src || loadState === 'loading') return;

      setLoadState('loading');

      // 创建新的 Image 对象来预加载
      const img = new Image();
      imageRef.current = img;

      img.onload = () => {
        setLoadState('loaded');
        setRetryAttempts(0);
        onLoad?.();
      };

      img.onerror = () => {
        const error = new Error(`图片加载失败: ${src}`);

        // 检查是否还有重试次数
        if (retryAttempts < retryCount) {
          setRetryAttempts(prev => prev + 1);
          setLoadState('idle');

          // 延迟重试
          retryTimeoutRef.current = setTimeout(() => {
            loadImage();
          }, retryDelay);
        } else {
          setLoadState('error');
          onError?.(error);
        }
      };

      img.src = src;
    }, [src, loadState, retryAttempts, retryCount, retryDelay, onLoad, onError]);

    // 手动重试
    const handleRetry = useCallback(() => {
      clearRetryTimeout();
      setRetryAttempts(0);
      setLoadState('idle');

      // 下一个 tick 触发加载
      setTimeout(() => {
        if (isInView) {
          loadImage();
        }
      }, 0);
    }, [clearRetryTimeout, isInView, loadImage]);

    // 设置 Intersection Observer
    useEffect(() => {
      // 如果禁用懒加载，直接标记为在视口内
      if (disabled) {
        setIsInView(true);
        return;
      }

      const element = containerRef.current;
      if (!element) return;

      // 检查浏览器是否支持 Intersection Observer
      if (!('IntersectionObserver' in window)) {
        // 不支持时直接加载
        setIsInView(true);
        return;
      }

      // 创建 Observer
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
          rootMargin,
          threshold,
        }
      );

      // 开始观察
      observerRef.current.observe(element);

      // 清理
      return () => {
        observerRef.current?.disconnect();
        observerRef.current = null;
      };
    }, [disabled, rootMargin, threshold]);

    // 当进入视口时开始加载图片
    useEffect(() => {
      if (isInView && loadState === 'idle' && src) {
        loadImage();
      }
    }, [isInView, loadState, src, loadImage]);

    // 当 src 变化时重置状态
    useEffect(() => {
      setLoadState('idle');
      setRetryAttempts(0);
      clearRetryTimeout();

      // 如果已经在视口内，立即加载新图片
      if (isInView && src) {
        // 使用 setTimeout 确保状态已更新
        setTimeout(() => loadImage(), 0);
      }
    }, [src]); // eslint-disable-line react-hooks/exhaustive-deps

    // 组件卸载时清理
    useEffect(() => {
      return () => {
        clearRetryTimeout();
        if (imageRef.current) {
          imageRef.current.onload = null;
          imageRef.current.onerror = null;
          imageRef.current = null;
        }
      };
    }, [clearRetryTimeout]);

    // 计算样式
    const containerStyle: React.CSSProperties = {
      width: width ?? '100%',
      height: height ?? '100%',
    };

    const imageStyle: React.CSSProperties = {
      objectFit,
      transitionDuration: `${transitionDuration}ms`,
    };

    const isLoaded = loadState === 'loaded';
    const isError = loadState === 'error';
    const showPlaceholder = !isLoaded && !isError;

    return (
      <div
        ref={setRefs}
        className={cn(
          'relative overflow-hidden',
          className
        )}
        style={containerStyle}
        onClick={onClick}
        data-lazy-state={loadState}
        data-lazy-in-view={isInView}
      >
        {/* 占位符 */}
        <AnimatePresence>
          {showPlaceholder && (
            <Placeholder
              type={placeholderType}
              placeholderSrc={placeholderSrc}
              customPlaceholder={customPlaceholder}
            />
          )}
        </AnimatePresence>

        {/* 实际图片 */}
        {isInView && !isError && (
          <motion.img
            variants={imageVariants}
            initial="hidden"
            animate={isLoaded ? 'visible' : 'hidden'}
            src={src}
            alt={alt}
            className={cn(
              'w-full h-full transition-opacity',
              imageClassName
            )}
            style={imageStyle}
            loading="lazy"
          />
        )}

        {/* 错误状态 */}
        {isError && (
          <ErrorState
            onRetry={handleRetry}
            showRetryButton={showRetryButton}
            errorContent={errorContent}
          />
        )}
      </div>
    );
  }
);

LazyImage.displayName = 'LazyImage';

export default LazyImage;
