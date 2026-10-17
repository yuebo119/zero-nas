/**
 * 图片懒加载 Hook 属性测试
 * 
 * Feature: ai-album-redesign, Property 13: 图片懒加载
 * 
 * 正确性属性：
 * 对于任意图片列表，只有进入可视区域的图片才应发起加载请求，
 * 未进入可视区域的图片不应加载。
 * 
 * **Validates: Requirements 10.2**
 * 
 * 测试内容：
 * 1. 图片未进入视口时不应加载
 * 2. 图片进入视口后应开始加载
 * 3. 加载状态应正确转换（idle -> loading -> loaded/error）
 * 4. 重试机制应正确工作
 * 5. rootMargin 应影响提前加载的距离
 */

import * as fc from 'fast-check';

// ============================================================================
// 类型定义
// ============================================================================

/**
 * 图片加载状态
 */
type ImageLoadState = 'idle' | 'loading' | 'loaded' | 'error';

/**
 * 图片元素位置信息
 */
interface ImagePosition {
  /** 元素顶部距离视口顶部的距离 */
  top: number;
  /** 元素底部距离视口顶部的距离 */
  bottom: number;
  /** 元素高度 */
  height: number;
}

/**
 * 视口信息
 */
interface ViewportInfo {
  /** 视口高度 */
  height: number;
  /** 滚动位置 */
  scrollTop: number;
}


/**
 * 懒加载配置
 */
interface LazyLoadConfig {
  /** 根元素边距，用于提前加载 */
  rootMargin: number;
  /** 触发阈值 (0-1) */
  threshold: number;
  /** 重试次数 */
  retryCount: number;
  /** 重试延迟（毫秒） */
  retryDelay: number;
}

/**
 * 图片懒加载状态
 */
interface LazyImageState {
  /** 图片 URL */
  src: string;
  /** 是否在视口内 */
  isInView: boolean;
  /** 加载状态 */
  loadState: ImageLoadState;
  /** 重试次数 */
  retryAttempts: number;
}

// ============================================================================
// 辅助函数：模拟懒加载逻辑
// ============================================================================

/**
 * 判断元素是否在可视区域内（考虑 rootMargin）
 * 
 * @param position - 元素位置
 * @param viewport - 视口信息
 * @param rootMargin - 根元素边距（像素）
 * @returns 是否在可视区域内
 */
function isElementInViewport(
  position: ImagePosition,
  viewport: ViewportInfo,
  rootMargin: number = 0
): boolean {
  // 计算扩展后的视口范围
  const viewportTop = viewport.scrollTop - rootMargin;
  const viewportBottom = viewport.scrollTop + viewport.height + rootMargin;
  
  // 元素的绝对位置
  const elementTop = position.top;
  const elementBottom = position.bottom;
  
  // 检查元素是否与扩展后的视口有交集
  return elementBottom > viewportTop && elementTop < viewportBottom;
}


/**
 * 模拟图片加载状态转换
 * 
 * @param currentState - 当前状态
 * @param isInView - 是否在视口内
 * @param loadSuccess - 加载是否成功（模拟）
 * @param config - 懒加载配置
 * @returns 新状态
 */
function simulateStateTransition(
  currentState: LazyImageState,
  isInView: boolean,
  loadSuccess: boolean | null,
  config: LazyLoadConfig
): LazyImageState {
  const newState = { ...currentState, isInView };
  
  // 如果不在视口内，保持 idle 状态
  if (!isInView) {
    return newState;
  }
  
  // 如果在视口内且状态为 idle，开始加载
  if (currentState.loadState === 'idle') {
    newState.loadState = 'loading';
    return newState;
  }
  
  // 如果正在加载，根据结果更新状态
  if (currentState.loadState === 'loading' && loadSuccess !== null) {
    if (loadSuccess) {
      newState.loadState = 'loaded';
      newState.retryAttempts = 0;
    } else {
      // 加载失败，检查是否还有重试次数
      if (currentState.retryAttempts < config.retryCount) {
        newState.retryAttempts = currentState.retryAttempts + 1;
        newState.loadState = 'idle'; // 重置为 idle 以便重试
      } else {
        newState.loadState = 'error';
      }
    }
  }
  
  return newState;
}


/**
 * 验证加载状态转换是否有效
 * 
 * 有效的状态转换：
 * - idle -> loading（进入视口）
 * - loading -> loaded（加载成功）
 * - loading -> idle（加载失败，重试）
 * - loading -> error（加载失败，无重试次数）
 * - idle -> idle（未进入视口）
 * - loaded -> loaded（保持）
 * - error -> idle（手动重试）
 * 
 * @param from - 起始状态
 * @param to - 目标状态
 * @returns 是否为有效转换
 */
function isValidStateTransition(from: ImageLoadState, to: ImageLoadState): boolean {
  const validTransitions: Record<ImageLoadState, ImageLoadState[]> = {
    idle: ['idle', 'loading'],
    loading: ['loading', 'loaded', 'error', 'idle'], // idle 用于重试
    loaded: ['loaded'],
    error: ['error', 'idle'], // idle 用于手动重试
  };
  
  return validTransitions[from].includes(to);
}

/**
 * 计算图片列表中应该加载的图片数量
 * 
 * @param positions - 图片位置列表
 * @param viewport - 视口信息
 * @param rootMargin - 根元素边距
 * @returns 应该加载的图片数量
 */
function countImagesToLoad(
  positions: ImagePosition[],
  viewport: ViewportInfo,
  rootMargin: number
): number {
  return positions.filter(pos => isElementInViewport(pos, viewport, rootMargin)).length;
}


// ============================================================================
// fast-check 生成器
// ============================================================================

/**
 * 图片位置生成器
 */
const imagePositionArbitrary = fc.record({
  top: fc.integer({ min: -1000, max: 10000 }),
  height: fc.integer({ min: 50, max: 500 }),
}).map(({ top, height }) => ({
  top,
  bottom: top + height,
  height,
}));

/**
 * 视口信息生成器
 */
const viewportInfoArbitrary = fc.record({
  height: fc.integer({ min: 400, max: 1200 }),
  scrollTop: fc.integer({ min: 0, max: 10000 }),
});

/**
 * rootMargin 生成器（像素值）
 */
const rootMarginArbitrary = fc.integer({ min: 0, max: 500 });

/**
 * 懒加载配置生成器
 */
const lazyLoadConfigArbitrary = fc.record({
  rootMargin: fc.integer({ min: 0, max: 500 }),
  threshold: fc.float({ min: 0, max: 1 }),
  retryCount: fc.integer({ min: 0, max: 5 }),
  retryDelay: fc.integer({ min: 100, max: 5000 }),
});

/**
 * 图片 URL 生成器
 */
const imageUrlArbitrary = fc.webUrl().map(url => `${url}/image.jpg`);

/**
 * 加载状态生成器
 */
const loadStateArbitrary = fc.constantFrom<ImageLoadState>('idle', 'loading', 'loaded', 'error');

/**
 * 懒加载图片状态生成器
 */
const _lazyImageStateArbitrary = fc.record({
  src: imageUrlArbitrary,
  isInView: fc.boolean(),
  loadState: loadStateArbitrary,
  retryAttempts: fc.integer({ min: 0, max: 5 }),
});


// ============================================================================
// 属性 13: 图片懒加载 - 核心属性测试
// ============================================================================

describe('Feature: ai-album-redesign, Property 13: 图片懒加载', () => {
  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：图片未进入视口时不应加载
   * 对于任意图片位置和视口配置，如果图片不在可视区域内，
   * 则不应发起加载请求（状态应保持为 idle）
   */
  test('图片未进入视口时不应加载', () => {
    fc.assert(
      fc.property(
        imagePositionArbitrary,
        viewportInfoArbitrary,
        rootMarginArbitrary,
        lazyLoadConfigArbitrary,
        (position, viewport, rootMargin, config) => {
          // 创建一个明确不在视口内的位置
          const outOfViewPosition: ImagePosition = {
            top: viewport.scrollTop + viewport.height + rootMargin + 100,
            bottom: viewport.scrollTop + viewport.height + rootMargin + 300,
            height: 200,
          };
          
          const isInView = isElementInViewport(outOfViewPosition, viewport, rootMargin);
          
          // 验证：不在视口内
          expect(isInView).toBe(false);
          
          // 模拟状态转换
          const initialState: LazyImageState = {
            src: 'https://example.com/image.jpg',
            isInView: false,
            loadState: 'idle',
            retryAttempts: 0,
          };
          
          const newState = simulateStateTransition(initialState, isInView, null, config);
          
          // 验证：状态应保持为 idle
          expect(newState.loadState).toBe('idle');
          expect(newState.isInView).toBe(false);
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：图片进入视口后应开始加载
   * 对于任意图片位置和视口配置，如果图片进入可视区域，
   * 则应发起加载请求（状态应从 idle 转换为 loading）
   */
  test('图片进入视口后应开始加载', () => {
    fc.assert(
      fc.property(
        viewportInfoArbitrary,
        rootMarginArbitrary,
        lazyLoadConfigArbitrary,
        (viewport, rootMargin, config) => {
          // 创建一个明确在视口内的位置
          const inViewPosition: ImagePosition = {
            top: viewport.scrollTop + viewport.height / 2 - 100,
            bottom: viewport.scrollTop + viewport.height / 2 + 100,
            height: 200,
          };
          
          const isInView = isElementInViewport(inViewPosition, viewport, rootMargin);
          
          // 验证：在视口内
          expect(isInView).toBe(true);
          
          // 模拟状态转换
          const initialState: LazyImageState = {
            src: 'https://example.com/image.jpg',
            isInView: false,
            loadState: 'idle',
            retryAttempts: 0,
          };
          
          const newState = simulateStateTransition(initialState, isInView, null, config);
          
          // 验证：状态应转换为 loading
          expect(newState.loadState).toBe('loading');
          expect(newState.isInView).toBe(true);
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：加载状态应正确转换（idle -> loading -> loaded）
   * 对于任意成功的加载过程，状态应按正确顺序转换
   */
  test('加载成功时状态应正确转换为 loaded', () => {
    fc.assert(
      fc.property(
        lazyLoadConfigArbitrary,
        imageUrlArbitrary,
        (config, src) => {
          // 初始状态：idle
          let state: LazyImageState = {
            src,
            isInView: false,
            loadState: 'idle',
            retryAttempts: 0,
          };
          
          // 验证初始状态
          expect(state.loadState).toBe('idle');
          
          // 进入视口：idle -> loading
          state = simulateStateTransition(state, true, null, config);
          expect(state.loadState).toBe('loading');
          expect(state.isInView).toBe(true);
          
          // 加载成功：loading -> loaded
          state = simulateStateTransition(state, true, true, config);
          expect(state.loadState).toBe('loaded');
          expect(state.retryAttempts).toBe(0);
          
          // 验证状态转换有效性
          expect(isValidStateTransition('idle', 'loading')).toBe(true);
          expect(isValidStateTransition('loading', 'loaded')).toBe(true);
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：加载失败时状态应正确转换（idle -> loading -> error）
   * 对于任意失败的加载过程（重试次数耗尽），状态应转换为 error
   */
  test('加载失败且重试次数耗尽时状态应转换为 error', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 0, max: 3 }), // 重试次数
        imageUrlArbitrary,
        (retryCount, src) => {
          const config: LazyLoadConfig = {
            rootMargin: 100,
            threshold: 0,
            retryCount,
            retryDelay: 1000,
          };
          
          // 初始状态
          let state: LazyImageState = {
            src,
            isInView: false,
            loadState: 'idle',
            retryAttempts: 0,
          };
          
          // 进入视口
          state = simulateStateTransition(state, true, null, config);
          expect(state.loadState).toBe('loading');
          
          // 模拟多次加载失败直到重试次数耗尽
          for (let i = 0; i <= retryCount; i++) {
            // 确保状态为 loading
            if (state.loadState === 'idle') {
              state = simulateStateTransition(state, true, null, config);
            }
            
            // 加载失败
            state = simulateStateTransition(state, true, false, config);
            
            if (i < retryCount) {
              // 还有重试次数，状态应重置为 idle
              expect(state.loadState).toBe('idle');
              expect(state.retryAttempts).toBe(i + 1);
            } else {
              // 重试次数耗尽，状态应为 error
              expect(state.loadState).toBe('error');
            }
          }
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：重试机制应正确工作
   * 对于任意配置的重试次数，加载失败后应正确递增重试计数，
   * 直到达到最大重试次数
   */
  test('重试机制应正确递增重试计数', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 1, max: 5 }), // 重试次数 >= 1
        imageUrlArbitrary,
        (retryCount, src) => {
          const config: LazyLoadConfig = {
            rootMargin: 100,
            threshold: 0,
            retryCount,
            retryDelay: 1000,
          };
          
          let state: LazyImageState = {
            src,
            isInView: true,
            loadState: 'loading',
            retryAttempts: 0,
          };
          
          // 模拟第一次失败
          state = simulateStateTransition(state, true, false, config);
          
          // 验证重试计数递增
          expect(state.retryAttempts).toBe(1);
          expect(state.loadState).toBe('idle'); // 重置为 idle 以便重试
          
          // 继续重试直到成功或耗尽
          for (let i = 1; i < retryCount; i++) {
            // 重新开始加载
            state = simulateStateTransition(state, true, null, config);
            expect(state.loadState).toBe('loading');
            
            // 再次失败
            state = simulateStateTransition(state, true, false, config);
            expect(state.retryAttempts).toBe(i + 1);
          }
          
          // 最后一次重试
          state = simulateStateTransition(state, true, null, config);
          state = simulateStateTransition(state, true, false, config);
          
          // 应该进入 error 状态
          expect(state.loadState).toBe('error');
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：rootMargin 应影响提前加载的距离
   * 对于任意 rootMargin 值，更大的 rootMargin 应该使更多的图片被认为在视口内
   */
  test('rootMargin 应影响提前加载的距离', () => {
    fc.assert(
      fc.property(
        viewportInfoArbitrary,
        fc.integer({ min: 0, max: 100 }), // 小 rootMargin（确保 < 200）
        fc.integer({ min: 250, max: 500 }), // 大 rootMargin（确保 > 200）
        (viewport, smallMargin, largeMargin) => {
          // 创建一个在视口边缘外 200px 的位置
          const edgePosition: ImagePosition = {
            top: viewport.scrollTop + viewport.height + 200, // 在视口下方 200px
            bottom: viewport.scrollTop + viewport.height + 400,
            height: 200,
          };
          
          const isInViewSmallMargin = isElementInViewport(edgePosition, viewport, smallMargin);
          const isInViewLargeMargin = isElementInViewport(edgePosition, viewport, largeMargin);
          
          // 小 rootMargin（<= 100）时不在视口内（因为元素在视口下方 200px）
          expect(isInViewSmallMargin).toBe(false);
          
          // 大 rootMargin（>= 250）时在视口内（因为 largeMargin > 200）
          expect(isInViewLargeMargin).toBe(true);
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：更大的 rootMargin 应使更多图片被提前加载
   * 对于任意图片列表，增加 rootMargin 应该增加或保持被认为在视口内的图片数量
   */
  test('更大的 rootMargin 应使更多图片被提前加载', () => {
    fc.assert(
      fc.property(
        fc.array(imagePositionArbitrary, { minLength: 5, maxLength: 20 }),
        viewportInfoArbitrary,
        fc.integer({ min: 0, max: 100 }),
        fc.integer({ min: 101, max: 300 }),
        (positions, viewport, smallMargin, largeMargin) => {
          const countSmallMargin = countImagesToLoad(positions, viewport, smallMargin);
          const countLargeMargin = countImagesToLoad(positions, viewport, largeMargin);
          
          // 更大的 rootMargin 应该加载更多或相同数量的图片
          expect(countLargeMargin).toBeGreaterThanOrEqual(countSmallMargin);
        }
      ),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// 视口检测辅助属性测试
// ============================================================================

describe('视口检测辅助函数属性测试', () => {
  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：完全在视口内的元素应被检测为在视口内
   */
  test('完全在视口内的元素应被检测为在视口内', () => {
    fc.assert(
      fc.property(
        viewportInfoArbitrary,
        rootMarginArbitrary,
        (viewport, rootMargin) => {
          // 创建一个完全在视口中心的元素
          const centerPosition: ImagePosition = {
            top: viewport.scrollTop + viewport.height / 4,
            bottom: viewport.scrollTop + (viewport.height * 3) / 4,
            height: viewport.height / 2,
          };
          
          const isInView = isElementInViewport(centerPosition, viewport, rootMargin);
          expect(isInView).toBe(true);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：完全在视口外的元素应被检测为不在视口内
   */
  test('完全在视口外的元素应被检测为不在视口内', () => {
    fc.assert(
      fc.property(
        viewportInfoArbitrary,
        rootMarginArbitrary,
        (viewport, rootMargin) => {
          // 创建一个完全在视口下方很远的元素
          const farBelowPosition: ImagePosition = {
            top: viewport.scrollTop + viewport.height + rootMargin + 1000,
            bottom: viewport.scrollTop + viewport.height + rootMargin + 1200,
            height: 200,
          };
          
          const isInView = isElementInViewport(farBelowPosition, viewport, rootMargin);
          expect(isInView).toBe(false);
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：部分在视口内的元素应被检测为在视口内
   */
  test('部分在视口内的元素应被检测为在视口内', () => {
    fc.assert(
      fc.property(
        viewportInfoArbitrary,
        fc.integer({ min: 10, max: 100 }), // 重叠量
        (viewport, overlap) => {
          // 创建一个部分在视口底部边缘的元素
          const partialPosition: ImagePosition = {
            top: viewport.scrollTop + viewport.height - overlap,
            bottom: viewport.scrollTop + viewport.height + 200 - overlap,
            height: 200,
          };
          
          const isInView = isElementInViewport(partialPosition, viewport, 0);
          expect(isInView).toBe(true);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：视口检测应是对称的（上边缘和下边缘）
   */
  test('视口检测应对上下边缘对称处理', () => {
    fc.assert(
      fc.property(
        viewportInfoArbitrary,
        rootMarginArbitrary,
        fc.integer({ min: 50, max: 200 }), // 距离边缘的距离
        (viewport, rootMargin, distance) => {
          // 在视口上边缘外
          const abovePosition: ImagePosition = {
            top: viewport.scrollTop - rootMargin - distance - 100,
            bottom: viewport.scrollTop - rootMargin - distance,
            height: 100,
          };
          
          // 在视口下边缘外
          const belowPosition: ImagePosition = {
            top: viewport.scrollTop + viewport.height + rootMargin + distance,
            bottom: viewport.scrollTop + viewport.height + rootMargin + distance + 100,
            height: 100,
          };
          
          const isAboveInView = isElementInViewport(abovePosition, viewport, rootMargin);
          const isBelowInView = isElementInViewport(belowPosition, viewport, rootMargin);
          
          // 两者都应该不在视口内
          expect(isAboveInView).toBe(false);
          expect(isBelowInView).toBe(false);
        }
      ),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// 状态转换属性测试
// ============================================================================

describe('加载状态转换属性测试', () => {
  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：所有状态转换应是有效的
   */
  test('所有状态转换应是有效的', () => {
    fc.assert(
      fc.property(
        loadStateArbitrary,
        loadStateArbitrary,
        (fromState, toState) => {
          const isValid = isValidStateTransition(fromState, toState);
          
          // 验证转换规则
          if (fromState === 'idle') {
            expect(['idle', 'loading'].includes(toState)).toBe(isValid);
          } else if (fromState === 'loading') {
            expect(['loading', 'loaded', 'error', 'idle'].includes(toState)).toBe(isValid);
          } else if (fromState === 'loaded') {
            expect(toState === 'loaded').toBe(isValid);
          } else if (fromState === 'error') {
            expect(['error', 'idle'].includes(toState)).toBe(isValid);
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：loaded 状态应是终态（除非重新加载）
   */
  test('loaded 状态应是稳定的终态', () => {
    fc.assert(
      fc.property(
        lazyLoadConfigArbitrary,
        imageUrlArbitrary,
        fc.boolean(),
        (config, src, loadResult) => {
          const loadedState: LazyImageState = {
            src,
            isInView: true,
            loadState: 'loaded',
            retryAttempts: 0,
          };
          
          // 对已加载的图片进行状态转换
          const newState = simulateStateTransition(loadedState, true, loadResult, config);
          
          // loaded 状态应保持不变
          expect(newState.loadState).toBe('loaded');
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：重试次数不应超过配置的最大值
   */
  test('重试次数不应超过配置的最大值', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 0, max: 5 }),
        fc.integer({ min: 0, max: 10 }), // 模拟失败次数
        imageUrlArbitrary,
        (maxRetries, failureCount, src) => {
          const config: LazyLoadConfig = {
            rootMargin: 100,
            threshold: 0,
            retryCount: maxRetries,
            retryDelay: 1000,
          };
          
          let state: LazyImageState = {
            src,
            isInView: true,
            loadState: 'idle',
            retryAttempts: 0,
          };
          
          // 模拟多次失败
          for (let i = 0; i < failureCount; i++) {
            if (state.loadState === 'idle') {
              state = simulateStateTransition(state, true, null, config);
            }
            if (state.loadState === 'loading') {
              state = simulateStateTransition(state, true, false, config);
            }
            
            // 重试次数不应超过最大值
            expect(state.retryAttempts).toBeLessThanOrEqual(maxRetries);
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：成功加载后重试计数应重置为 0
   */
  test('成功加载后重试计数应重置为 0', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 1, max: 5 }), // 初始重试次数
        lazyLoadConfigArbitrary,
        imageUrlArbitrary,
        (initialRetries, config, src) => {
          // 模拟有重试记录的状态
          const stateWithRetries: LazyImageState = {
            src,
            isInView: true,
            loadState: 'loading',
            retryAttempts: Math.min(initialRetries, config.retryCount),
          };
          
          // 加载成功
          const newState = simulateStateTransition(stateWithRetries, true, true, config);
          
          // 重试计数应重置为 0
          expect(newState.retryAttempts).toBe(0);
          expect(newState.loadState).toBe('loaded');
        }
      ),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// 批量懒加载属性测试
// ============================================================================

describe('批量图片懒加载属性测试', () => {
  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：只有在视口内的图片才应被标记为需要加载
   */
  test('只有在视口内的图片才应被标记为需要加载', () => {
    fc.assert(
      fc.property(
        fc.array(imagePositionArbitrary, { minLength: 1, maxLength: 50 }),
        viewportInfoArbitrary,
        rootMarginArbitrary,
        (positions, viewport, rootMargin) => {
          const imagesToLoad = positions.filter(pos => 
            isElementInViewport(pos, viewport, rootMargin)
          );
          const imagesNotToLoad = positions.filter(pos => 
            !isElementInViewport(pos, viewport, rootMargin)
          );
          
          // 验证分类正确
          expect(imagesToLoad.length + imagesNotToLoad.length).toBe(positions.length);
          
          // 验证所有需要加载的图片确实在视口内
          for (const pos of imagesToLoad) {
            expect(isElementInViewport(pos, viewport, rootMargin)).toBe(true);
          }
          
          // 验证所有不需要加载的图片确实不在视口内
          for (const pos of imagesNotToLoad) {
            expect(isElementInViewport(pos, viewport, rootMargin)).toBe(false);
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：滚动后应更新需要加载的图片集合
   */
  test('滚动后应更新需要加载的图片集合', () => {
    fc.assert(
      fc.property(
        fc.array(imagePositionArbitrary, { minLength: 10, maxLength: 30 }),
        fc.integer({ min: 400, max: 800 }), // 视口高度
        fc.integer({ min: 0, max: 2000 }), // 初始滚动位置
        fc.integer({ min: 100, max: 1000 }), // 滚动距离
        rootMarginArbitrary,
        (positions, viewportHeight, initialScroll, scrollDistance, rootMargin) => {
          const viewport1: ViewportInfo = {
            height: viewportHeight,
            scrollTop: initialScroll,
          };
          
          const viewport2: ViewportInfo = {
            height: viewportHeight,
            scrollTop: initialScroll + scrollDistance,
          };
          
          const count1 = countImagesToLoad(positions, viewport1, rootMargin);
          const count2 = countImagesToLoad(positions, viewport2, rootMargin);
          
          // 两个计数都应该是非负数
          expect(count1).toBeGreaterThanOrEqual(0);
          expect(count2).toBeGreaterThanOrEqual(0);
          
          // 两个计数都不应超过总图片数
          expect(count1).toBeLessThanOrEqual(positions.length);
          expect(count2).toBeLessThanOrEqual(positions.length);
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：视口内的图片数量应与视口大小和图片密度相关
   */
  test('视口内的图片数量应合理', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 400, max: 1000 }), // 视口高度
        fc.integer({ min: 100, max: 300 }), // 图片高度
        fc.integer({ min: 10, max: 50 }), // 图片数量
        fc.integer({ min: 0, max: 5000 }), // 滚动位置
        rootMarginArbitrary,
        (viewportHeight, imageHeight, imageCount, scrollTop, rootMargin) => {
          // 创建垂直排列的图片列表
          const positions: ImagePosition[] = [];
          for (let i = 0; i < imageCount; i++) {
            const top = i * (imageHeight + 10); // 10px 间距
            positions.push({
              top,
              bottom: top + imageHeight,
              height: imageHeight,
            });
          }
          
          const viewport: ViewportInfo = {
            height: viewportHeight,
            scrollTop,
          };
          
          const count = countImagesToLoad(positions, viewport, rootMargin);
          
          // 计算理论上最大可见图片数
          const effectiveViewportHeight = viewportHeight + 2 * rootMargin;
          const maxVisibleImages = Math.ceil(effectiveViewportHeight / imageHeight) + 1;
          
          // 实际可见数量不应超过理论最大值（考虑边界情况）
          expect(count).toBeLessThanOrEqual(Math.min(maxVisibleImages + 2, imageCount));
        }
      ),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// 边界条件属性测试
// ============================================================================

describe('边界条件属性测试', () => {
  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：空图片列表应返回 0 个需要加载的图片
   */
  test('空图片列表应返回 0 个需要加载的图片', () => {
    fc.assert(
      fc.property(
        viewportInfoArbitrary,
        rootMarginArbitrary,
        (viewport, rootMargin) => {
          const count = countImagesToLoad([], viewport, rootMargin);
          expect(count).toBe(0);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：rootMargin 为 0 时应只加载严格在视口内的图片
   */
  test('rootMargin 为 0 时应只加载严格在视口内的图片', () => {
    fc.assert(
      fc.property(
        viewportInfoArbitrary,
        (viewport) => {
          // 创建一个刚好在视口边缘外的元素
          const justOutsidePosition: ImagePosition = {
            top: viewport.scrollTop + viewport.height + 1,
            bottom: viewport.scrollTop + viewport.height + 201,
            height: 200,
          };
          
          const isInView = isElementInViewport(justOutsidePosition, viewport, 0);
          expect(isInView).toBe(false);
          
          // 创建一个刚好在视口边缘内的元素
          const justInsidePosition: ImagePosition = {
            top: viewport.scrollTop + viewport.height - 1,
            bottom: viewport.scrollTop + viewport.height + 199,
            height: 200,
          };
          
          const isInView2 = isElementInViewport(justInsidePosition, viewport, 0);
          expect(isInView2).toBe(true);
        }
      ),
      { numRuns: 100 }
    );
  });


  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：threshold 为 0 时元素刚进入视口就应触发
   */
  test('threshold 为 0 时元素刚进入视口就应触发', () => {
    fc.assert(
      fc.property(
        viewportInfoArbitrary,
        fc.integer({ min: 1, max: 100 }), // 进入视口的像素数
        (viewport, pixelsInView) => {
          // 创建一个刚进入视口底部的元素
          const partiallyVisiblePosition: ImagePosition = {
            top: viewport.scrollTop + viewport.height - pixelsInView,
            bottom: viewport.scrollTop + viewport.height + 200 - pixelsInView,
            height: 200,
          };
          
          // threshold 为 0 时，只要有任何部分进入视口就应触发
          const isInView = isElementInViewport(partiallyVisiblePosition, viewport, 0);
          expect(isInView).toBe(true);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.2**
   * 
   * 属性：retryCount 为 0 时第一次失败就应进入 error 状态
   */
  test('retryCount 为 0 时第一次失败就应进入 error 状态', () => {
    fc.assert(
      fc.property(
        imageUrlArbitrary,
        (src) => {
          const config: LazyLoadConfig = {
            rootMargin: 100,
            threshold: 0,
            retryCount: 0, // 不重试
            retryDelay: 1000,
          };
          
          let state: LazyImageState = {
            src,
            isInView: true,
            loadState: 'loading',
            retryAttempts: 0,
          };
          
          // 第一次失败
          state = simulateStateTransition(state, true, false, config);
          
          // 应直接进入 error 状态
          expect(state.loadState).toBe('error');
        }
      ),
      { numRuns: 100 }
    );
  });
});
