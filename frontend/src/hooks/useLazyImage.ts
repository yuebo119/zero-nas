/**
 * 图片懒加载 Hook
 * 
 * 使用 Intersection Observer API 实现图片懒加载，
 * 只有当图片进入可视区域时才发起加载请求。
 * 
 * 功能特性：
 * - 使用 Intersection Observer 监听图片元素
 * - 设置 rootMargin 提前加载即将进入视口的图片
 * - 支持加载状态跟踪（loading/loaded/error）
 * - 支持加载失败重试
 * 
 * @module useLazyImage
 * @see 需求 10.2 - 图片懒加载，仅加载可视区域内的图片
 * @see 属性 13 - 图片懒加载
 */

import { useState, useEffect, useRef, useCallback } from 'react';

// ============================================================================
// 类型定义
// ============================================================================

/**
 * 图片加载状态
 */
export type ImageLoadState = 'idle' | 'loading' | 'loaded' | 'error';

/**
 * useLazyImage Hook 配置选项
 */
export interface UseLazyImageOptions {
  /**
   * 图片 URL
   */
  src: string;
  
  /**
   * 占位图 URL（可选）
   * 在图片加载前显示的低分辨率占位图
   */
  placeholderSrc?: string;
  
  /**
   * 根元素的边距
   * 用于提前加载即将进入视口的图片
   * @default '100px'
   */
  rootMargin?: string;
  
  /**
   * 触发加载的阈值
   * 0 表示元素刚进入视口就触发，1 表示完全进入视口才触发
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
   * 图片加载成功回调
   */
  onLoad?: () => void;
  
  /**
   * 图片加载失败回调
   */
  onError?: (error: Error) => void;
}

/**
 * useLazyImage Hook 返回值
 */
export interface UseLazyImageResult {
  /**
   * 需要绑定到图片容器的 ref
   */
  ref: React.RefObject<HTMLElement>;
  
  /**
   * 当前应该显示的图片 URL
   * - 未进入视口时：返回 placeholderSrc 或空字符串
   * - 进入视口后：返回实际的 src
   */
  currentSrc: string;
  
  /**
   * 图片加载状态
   */
  loadState: ImageLoadState;
  
  /**
   * 图片是否已进入视口
   */
  isInView: boolean;
  
  /**
   * 图片是否已加载完成
   */
  isLoaded: boolean;
  
  /**
   * 图片是否加载失败
   */
  isError: boolean;
  
  /**
   * 手动触发重试加载
   */
  retry: () => void;
}

// ============================================================================
// 默认配置
// ============================================================================

const DEFAULT_ROOT_MARGIN = '100px';
const DEFAULT_THRESHOLD = 0;
const DEFAULT_RETRY_COUNT = 2;
const DEFAULT_RETRY_DELAY = 1000;

// ============================================================================
// Hook 实现
// ============================================================================

/**
 * 图片懒加载 Hook
 * 
 * 使用 Intersection Observer API 实现图片懒加载，
 * 只有当图片进入可视区域时才发起加载请求。
 * 
 * @param options - 配置选项
 * @returns 懒加载状态和控制方法
 * 
 * @example
 * ```tsx
 * function LazyImage({ src, alt }) {
 *   const { ref, currentSrc, isLoaded, isError, retry } = useLazyImage({
 *     src,
 *     rootMargin: '200px',
 *   });
 * 
 *   return (
 *     <div ref={ref}>
 *       {isError ? (
 *         <button onClick={retry}>重试</button>
 *       ) : (
 *         <img
 *           src={currentSrc}
 *           alt={alt}
 *           style={{ opacity: isLoaded ? 1 : 0 }}
 *         />
 *       )}
 *     </div>
 *   );
 * }
 * ```
 * 
 * @see 需求 10.2 - 图片懒加载
 * @see 属性 13 - 图片懒加载
 */
export function useLazyImage(options: UseLazyImageOptions): UseLazyImageResult {
  const {
    src,
    placeholderSrc = '',
    rootMargin = DEFAULT_ROOT_MARGIN,
    threshold = DEFAULT_THRESHOLD,
    disabled = false,
    retryCount = DEFAULT_RETRY_COUNT,
    retryDelay = DEFAULT_RETRY_DELAY,
    onLoad,
    onError,
  } = options;

  // 状态
  const [isInView, setIsInView] = useState(disabled);
  const [loadState, setLoadState] = useState<ImageLoadState>('idle');
  const [retryAttempts, setRetryAttempts] = useState(0);
  
  // Refs
  const ref = useRef<HTMLElement>(null);
  const observerRef = useRef<IntersectionObserver | null>(null);
  const imageRef = useRef<HTMLImageElement | null>(null);
  const retryTimeoutRef = useRef<NodeJS.Timeout | null>(null);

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
      const error = new Error(`Failed to load image: ${src}`);
      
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
  const retry = useCallback(() => {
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

    const element = ref.current;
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
      loadImage();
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

  // 计算当前应该显示的 src
  const currentSrc = isInView ? src : placeholderSrc;

  return {
    ref: ref as React.RefObject<HTMLElement>,
    currentSrc,
    loadState,
    isInView,
    isLoaded: loadState === 'loaded',
    isError: loadState === 'error',
    retry,
  };
}

// ============================================================================
// 辅助 Hook：批量懒加载
// ============================================================================

/**
 * 批量图片懒加载配置
 */
export interface UseLazyImagesOptions {
  /**
   * 图片 URL 数组
   */
  srcs: string[];
  
  /**
   * 根元素的边距
   * @default '100px'
   */
  rootMargin?: string;
  
  /**
   * 触发加载的阈值
   * @default 0
   */
  threshold?: number;
}

/**
 * 批量图片懒加载状态
 */
export interface LazyImageState {
  src: string;
  loadState: ImageLoadState;
  isInView: boolean;
}

/**
 * 批量图片懒加载 Hook
 * 
 * 用于管理多个图片的懒加载状态，适用于图片列表场景。
 * 
 * @param options - 配置选项
 * @returns 图片状态数组和容器 ref
 * 
 * @example
 * ```tsx
 * function ImageGrid({ images }) {
 *   const { containerRef, imageStates } = useLazyImages({
 *     srcs: images.map(img => img.url),
 *   });
 * 
 *   return (
 *     <div ref={containerRef}>
 *       {images.map((img, index) => (
 *         <img
 *           key={img.id}
 *           src={imageStates[index].isInView ? img.url : ''}
 *           style={{ opacity: imageStates[index].loadState === 'loaded' ? 1 : 0 }}
 *         />
 *       ))}
 *     </div>
 *   );
 * }
 * ```
 */
export function useLazyImages(options: UseLazyImagesOptions): {
  containerRef: React.RefObject<HTMLElement>;
  imageStates: LazyImageState[];
} {
  const {
    srcs,
    rootMargin = DEFAULT_ROOT_MARGIN,
    threshold = DEFAULT_THRESHOLD,
  } = options;

  const containerRef = useRef<HTMLElement>(null);
  const [imageStates, setImageStates] = useState<LazyImageState[]>(() =>
    srcs.map(src => ({
      src,
      loadState: 'idle' as ImageLoadState,
      isInView: false,
    }))
  );

  // 当 srcs 变化时更新状态
  useEffect(() => {
    setImageStates(srcs.map(src => ({
      src,
      loadState: 'idle' as ImageLoadState,
      isInView: false,
    })));
  }, [srcs]);

  // 设置 Intersection Observer
  useEffect(() => {
    const container = containerRef.current;
    if (!container || !('IntersectionObserver' in window)) {
      // 不支持时直接标记所有图片为在视口内
      setImageStates(prev => prev.map(state => ({ ...state, isInView: true })));
      return;
    }

    const observer = new IntersectionObserver(
      (entries) => {
        entries.forEach((entry) => {
          if (entry.isIntersecting) {
            const index = parseInt(entry.target.getAttribute('data-lazy-index') || '-1', 10);
            if (index >= 0) {
              setImageStates(prev => {
                const newStates = [...prev];
                if (newStates[index]) {
                  newStates[index] = { ...newStates[index], isInView: true };
                }
                return newStates;
              });
              observer.unobserve(entry.target);
            }
          }
        });
      },
      { rootMargin, threshold }
    );

    // 观察所有带有 data-lazy-index 属性的子元素
    const elements = container.querySelectorAll('[data-lazy-index]');
    elements.forEach(el => observer.observe(el));

    return () => {
      observer.disconnect();
    };
  }, [srcs.length, rootMargin, threshold]);

  return {
    containerRef: containerRef as React.RefObject<HTMLElement>,
    imageStates,
  };
}

export default useLazyImage;
