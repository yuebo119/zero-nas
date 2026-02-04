/**
 * 响应式布局工具函数属性测试
 * 
 * 测试响应式网格列数计算和断点逻辑
 * 
 * @see 需求 15.1 - 移动端 2 列，桌面端 4-6 列
 * @see 设计文档 - 属性 12: 响应式网格列数
 */

import * as fc from 'fast-check';

// ============================================================================
// 响应式工具函数
// ============================================================================

/**
 * 断点配置
 * 与 Tailwind CSS 断点保持一致
 */
export const BREAKPOINTS = {
  sm: 640,   // small
  md: 768,   // medium
  lg: 1024,  // large
  xl: 1280,  // extra large
  '2xl': 1536, // 2x extra large
} as const;

/**
 * 网格列数配置
 * 根据屏幕宽度返回对应的列数
 */
export const GRID_COLUMNS = {
  xs: 2,     // < 640px
  sm: 3,     // >= 640px
  md: 4,     // >= 768px
  lg: 5,     // >= 1024px
  xl: 6,     // >= 1280px
} as const;

/**
 * 根据屏幕宽度计算网格列数
 * 
 * @param width - 屏幕宽度（像素）
 * @returns 网格列数
 * 
 * @see 需求 15.1 - 响应式网格列数
 */
export function getGridColumns(width: number): number {
  if (width < 0) return GRID_COLUMNS.xs;
  if (width >= BREAKPOINTS.xl) return GRID_COLUMNS.xl;
  if (width >= BREAKPOINTS.lg) return GRID_COLUMNS.lg;
  if (width >= BREAKPOINTS.md) return GRID_COLUMNS.md;
  if (width >= BREAKPOINTS.sm) return GRID_COLUMNS.sm;
  return GRID_COLUMNS.xs;
}

/**
 * 获取当前断点名称
 * 
 * @param width - 屏幕宽度（像素）
 * @returns 断点名称
 */
export function getBreakpointName(width: number): 'xs' | 'sm' | 'md' | 'lg' | 'xl' {
  if (width < 0) return 'xs';
  if (width >= BREAKPOINTS.xl) return 'xl';
  if (width >= BREAKPOINTS.lg) return 'lg';
  if (width >= BREAKPOINTS.md) return 'md';
  if (width >= BREAKPOINTS.sm) return 'sm';
  return 'xs';
}

/**
 * 检查是否为移动端
 * 
 * @param width - 屏幕宽度（像素）
 * @returns 是否为移动端
 */
export function isMobile(width: number): boolean {
  return width < BREAKPOINTS.md;
}

/**
 * 检查是否为平板
 * 
 * @param width - 屏幕宽度（像素）
 * @returns 是否为平板
 */
export function isTablet(width: number): boolean {
  return width >= BREAKPOINTS.md && width < BREAKPOINTS.lg;
}

/**
 * 检查是否为桌面端
 * 
 * @param width - 屏幕宽度（像素）
 * @returns 是否为桌面端
 */
export function isDesktop(width: number): boolean {
  return width >= BREAKPOINTS.lg;
}

/**
 * 计算响应式间距
 * 
 * @param width - 屏幕宽度（像素）
 * @returns 间距值（rem）
 */
export function getResponsiveGap(width: number): number {
  if (width < BREAKPOINTS.sm) return 0.75;  // gap-3 = 0.75rem
  if (width < BREAKPOINTS.md) return 1;     // gap-4 = 1rem
  return 1.5;                                // gap-6 = 1.5rem
}

/**
 * 计算响应式内边距
 * 
 * @param width - 屏幕宽度（像素）
 * @returns 内边距值（rem）
 */
export function getResponsivePadding(width: number): number {
  if (width < BREAKPOINTS.sm) return 1;     // p-4 = 1rem
  return 1.5;                                // p-6 = 1.5rem
}

// ============================================================================
// 属性测试
// ============================================================================

describe('Feature: page-optimization, Property 12: 响应式网格列数', () => {
  /**
   * 属性 12.1: 网格列数始终为正整数
   * 
   * **Validates: Requirements 15.1**
   */
  it('网格列数始终为正整数', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: -1000, max: 5000 }),
        (width) => {
          const columns = getGridColumns(width);
          return Number.isInteger(columns) && columns > 0;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性 12.2: 移动端（< 768px）列数不超过 3
   * 
   * **Validates: Requirements 15.1**
   */
  it('移动端列数不超过 3', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 0, max: BREAKPOINTS.md - 1 }),
        (width) => {
          const columns = getGridColumns(width);
          return columns <= 3;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性 12.3: 桌面端（>= 1024px）列数至少为 5
   * 
   * **Validates: Requirements 15.1**
   */
  it('桌面端列数至少为 5', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: BREAKPOINTS.lg, max: 5000 }),
        (width) => {
          const columns = getGridColumns(width);
          return columns >= 5;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性 12.4: 列数随屏幕宽度单调递增
   * 
   * **Validates: Requirements 15.1**
   */
  it('列数随屏幕宽度单调递增', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 0, max: 3000 }),
        fc.integer({ min: 0, max: 3000 }),
        (width1, width2) => {
          const columns1 = getGridColumns(width1);
          const columns2 = getGridColumns(width2);
          
          if (width1 <= width2) {
            return columns1 <= columns2;
          } else {
            return columns1 >= columns2;
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性 12.5: 断点边界值正确处理
   * 
   * **Validates: Requirements 15.1**
   */
  it('断点边界值正确处理', () => {
    // 测试每个断点的边界
    expect(getGridColumns(BREAKPOINTS.sm - 1)).toBe(GRID_COLUMNS.xs);
    expect(getGridColumns(BREAKPOINTS.sm)).toBe(GRID_COLUMNS.sm);
    
    expect(getGridColumns(BREAKPOINTS.md - 1)).toBe(GRID_COLUMNS.sm);
    expect(getGridColumns(BREAKPOINTS.md)).toBe(GRID_COLUMNS.md);
    
    expect(getGridColumns(BREAKPOINTS.lg - 1)).toBe(GRID_COLUMNS.md);
    expect(getGridColumns(BREAKPOINTS.lg)).toBe(GRID_COLUMNS.lg);
    
    expect(getGridColumns(BREAKPOINTS.xl - 1)).toBe(GRID_COLUMNS.lg);
    expect(getGridColumns(BREAKPOINTS.xl)).toBe(GRID_COLUMNS.xl);
  });

  /**
   * 属性 12.6: 负数宽度返回最小列数
   * 
   * **Validates: Requirements 15.1**
   */
  it('负数宽度返回最小列数', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: -10000, max: -1 }),
        (width) => {
          const columns = getGridColumns(width);
          return columns === GRID_COLUMNS.xs;
        }
      ),
      { numRuns: 100 }
    );
  });
});

describe('Feature: page-optimization, Property 12: 断点检测', () => {
  /**
   * 属性 12.7: 断点名称与列数一致
   * 
   * **Validates: Requirements 15.1**
   */
  it('断点名称与列数一致', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 0, max: 3000 }),
        (width) => {
          const breakpoint = getBreakpointName(width);
          const columns = getGridColumns(width);
          
          return columns === GRID_COLUMNS[breakpoint];
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性 12.8: 设备类型互斥
   * 
   * **Validates: Requirements 15.1**
   */
  it('设备类型互斥', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 0, max: 3000 }),
        (width) => {
          const mobile = isMobile(width);
          const tablet = isTablet(width);
          const desktop = isDesktop(width);
          
          // 只能是其中一种设备类型
          const count = [mobile, tablet, desktop].filter(Boolean).length;
          return count === 1;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性 12.9: 移动端定义正确
   * 
   * **Validates: Requirements 15.1**
   */
  it('移动端定义正确', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 0, max: 3000 }),
        (width) => {
          const mobile = isMobile(width);
          return mobile === (width < BREAKPOINTS.md);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性 12.10: 桌面端定义正确
   * 
   * **Validates: Requirements 15.1**
   */
  it('桌面端定义正确', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 0, max: 3000 }),
        (width) => {
          const desktop = isDesktop(width);
          return desktop === (width >= BREAKPOINTS.lg);
        }
      ),
      { numRuns: 100 }
    );
  });
});

describe('Feature: page-optimization, Property 12: 响应式间距', () => {
  /**
   * 属性 12.11: 间距始终为正数
   * 
   * **Validates: Requirements 15.1**
   */
  it('间距始终为正数', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: -1000, max: 5000 }),
        (width) => {
          const gap = getResponsiveGap(width);
          return gap > 0;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性 12.12: 间距随屏幕宽度单调递增
   * 
   * **Validates: Requirements 15.1**
   */
  it('间距随屏幕宽度单调递增', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 0, max: 3000 }),
        fc.integer({ min: 0, max: 3000 }),
        (width1, width2) => {
          const gap1 = getResponsiveGap(width1);
          const gap2 = getResponsiveGap(width2);
          
          if (width1 <= width2) {
            return gap1 <= gap2;
          } else {
            return gap1 >= gap2;
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性 12.13: 内边距始终为正数
   * 
   * **Validates: Requirements 15.1**
   */
  it('内边距始终为正数', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: -1000, max: 5000 }),
        (width) => {
          const padding = getResponsivePadding(width);
          return padding > 0;
        }
      ),
      { numRuns: 100 }
    );
  });
});
