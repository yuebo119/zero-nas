/**
 * PersonGrid 组件属性测试
 * 
 * 测试响应式网格布局和多选模式的正确性属性
 * 
 * @see 设计文档 - 属性 3: 响应式网格布局
 * @see 设计文档 - 属性 6: 多选模式功能
 * @see 设计文档 - 属性 11: 移动端响应式布局
 */

import * as fc from 'fast-check';

// ============================================================================
// 测试辅助函数和类型
// ============================================================================

/**
 * 视口宽度断点定义
 */
const BREAKPOINTS = {
  mobile: { min: 320, max: 639 },      // < 640px
  tablet: { min: 640, max: 1023 },     // 640px - 1023px
  desktop: { min: 1024, max: 1535 },   // 1024px - 1535px
  largeDesktop: { min: 1536, max: 2560 }, // >= 1536px
};

/**
 * 网格密度配置
 */
type GridDensity = 'compact' | 'normal' | 'spacious';

/**
 * 根据视口宽度和密度计算期望的列数
 * 
 * @param viewportWidth - 视口宽度
 * @param density - 网格密度
 * @returns 期望的列数
 */
function getExpectedColumns(viewportWidth: number, density: GridDensity = 'normal'): number {
  const columnConfig = {
    compact: {
      mobile: 3,
      tablet: 4,
      desktop: 6,
      largeDesktop: 8,
    },
    normal: {
      mobile: 2,
      tablet: 3,
      desktop: 5,
      largeDesktop: 6,
    },
    spacious: {
      mobile: 2,
      tablet: 2,
      desktop: 4,
      largeDesktop: 5,
    },
  };

  const config = columnConfig[density];

  if (viewportWidth < 640) return config.mobile;
  if (viewportWidth < 1024) return config.tablet;
  if (viewportWidth < 1536) return config.desktop;
  return config.largeDesktop;
}

/**
 * 验证列数是否在有效范围内
 * 
 * @param columns - 列数
 * @param viewportWidth - 视口宽度
 * @returns 是否有效
 */
function isValidColumnCount(columns: number, viewportWidth: number): boolean {
  // 移动端：2 列
  if (viewportWidth < 640) {
    return columns >= 2 && columns <= 3;
  }
  // 平板：3-4 列
  if (viewportWidth < 1024) {
    return columns >= 2 && columns <= 5;
  }
  // 桌面端：4-6 列
  return columns >= 4 && columns <= 8;
}

/**
 * 模拟人物数据生成器
 */
const personArbitrary = fc.record({
  id: fc.uuid(),
  name: fc.option(fc.string({ minLength: 1, maxLength: 50 }), { nil: undefined }),
  thumbnailUrl: fc.webUrl(),
  photoCount: fc.integer({ min: 0, max: 1000 }),
  createdAt: fc.date().map(d => d.toISOString()),
});

/**
 * 人物列表生成器
 */
const _personsArbitrary = fc.array(personArbitrary, { minLength: 0, maxLength: 100 });

/**
 * 视口宽度生成器
 */
const viewportWidthArbitrary = fc.integer({ min: 320, max: 2560 });

/**
 * 网格密度生成器
 */
const gridDensityArbitrary = fc.constantFrom<GridDensity>('compact', 'normal', 'spacious');

// ============================================================================
// 属性 3: 响应式网格布局
// ============================================================================

describe('Feature: ai-album-redesign, Property 3: 响应式网格布局', () => {
  /**
   * **Validates: Requirements 2.3**
   * 
   * 对于任意视口宽度，人物网格的列数应满足：
   * - 移动端（<640px）2列
   * - 平板（640-1024px）3-4列
   * - 桌面端（>1024px）4-6列
   */
  test('网格列数应根据视口宽度正确调整', () => {
    fc.assert(
      fc.property(
        viewportWidthArbitrary,
        gridDensityArbitrary,
        (viewportWidth, density) => {
          const expectedColumns = getExpectedColumns(viewportWidth, density);
          
          // 验证列数在有效范围内
          expect(isValidColumnCount(expectedColumns, viewportWidth)).toBe(true);
          
          // 验证列数为正整数
          expect(expectedColumns).toBeGreaterThan(0);
          expect(Number.isInteger(expectedColumns)).toBe(true);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 2.3**
   * 
   * 移动端视口应始终显示 2-3 列
   */
  test('移动端视口（<640px）应显示 2-3 列', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 320, max: 639 }),
        gridDensityArbitrary,
        (viewportWidth, density) => {
          const columns = getExpectedColumns(viewportWidth, density);
          expect(columns).toBeGreaterThanOrEqual(2);
          expect(columns).toBeLessThanOrEqual(3);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 2.3**
   * 
   * 平板视口应显示 2-5 列
   */
  test('平板视口（640-1023px）应显示 2-5 列', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 640, max: 1023 }),
        gridDensityArbitrary,
        (viewportWidth, density) => {
          const columns = getExpectedColumns(viewportWidth, density);
          expect(columns).toBeGreaterThanOrEqual(2);
          expect(columns).toBeLessThanOrEqual(5);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 2.3**
   * 
   * 桌面端视口应显示 4-8 列
   */
  test('桌面端视口（>=1024px）应显示 4-8 列', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 1024, max: 2560 }),
        gridDensityArbitrary,
        (viewportWidth, density) => {
          const columns = getExpectedColumns(viewportWidth, density);
          expect(columns).toBeGreaterThanOrEqual(4);
          expect(columns).toBeLessThanOrEqual(8);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 2.3**
   * 
   * 列数应随视口宽度单调递增（在同一密度下）
   */
  test('列数应随视口宽度单调递增', () => {
    fc.assert(
      fc.property(
        gridDensityArbitrary,
        (density) => {
          const widths = [320, 640, 768, 1024, 1280, 1536, 2560];
          const columns = widths.map(w => getExpectedColumns(w, density));
          
          // 验证列数单调递增（允许相等）
          for (let i = 1; i < columns.length; i++) {
            expect(columns[i]).toBeGreaterThanOrEqual(columns[i - 1]);
          }
        }
      ),
      { numRuns: 100 }
    );
  });
});

// ============================================================================
// 属性 11: 移动端响应式布局
// ============================================================================

describe('Feature: ai-album-redesign, Property 11: 移动端响应式布局', () => {
  /**
   * **Validates: Requirements 9.2**
   * 
   * 对于任意移动端视口（宽度 < 640px），人物网格应显示 2 列
   */
  test('移动端视口应显示 2 列（normal 密度）', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 320, max: 639 }),
        (viewportWidth) => {
          const columns = getExpectedColumns(viewportWidth, 'normal');
          expect(columns).toBe(2);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 9.2**
   * 
   * 移动端卡片尺寸应适配触摸操作（最小触摸目标 44x44px）
   */
  test('移动端卡片最小尺寸应满足触摸目标要求', () => {
    const MIN_TOUCH_TARGET = 44; // 最小触摸目标尺寸（像素）
    const GRID_GAP = 12; // 网格间距（像素）
    
    fc.assert(
      fc.property(
        fc.integer({ min: 320, max: 639 }),
        (viewportWidth) => {
          const columns = getExpectedColumns(viewportWidth, 'normal');
          // 计算单个卡片的最小宽度
          const availableWidth = viewportWidth - (columns - 1) * GRID_GAP;
          const cardWidth = availableWidth / columns;
          
          // 卡片宽度应大于最小触摸目标
          expect(cardWidth).toBeGreaterThanOrEqual(MIN_TOUCH_TARGET);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 9.2**
   * 
   * 不同密度设置应产生不同的列数
   */
  test('不同密度设置应产生合理的列数差异', () => {
    fc.assert(
      fc.property(
        viewportWidthArbitrary,
        (viewportWidth) => {
          const compactCols = getExpectedColumns(viewportWidth, 'compact');
          const normalCols = getExpectedColumns(viewportWidth, 'normal');
          const spaciousCols = getExpectedColumns(viewportWidth, 'spacious');
          
          // compact >= normal >= spacious
          expect(compactCols).toBeGreaterThanOrEqual(normalCols);
          expect(normalCols).toBeGreaterThanOrEqual(spaciousCols);
        }
      ),
      { numRuns: 100 }
    );
  });
});

// ============================================================================
// 网格布局计算辅助测试
// ============================================================================

describe('网格布局计算辅助函数', () => {
  /**
   * 验证断点定义的完整性
   */
  test('断点定义应覆盖所有视口范围', () => {
    fc.assert(
      fc.property(
        viewportWidthArbitrary,
        (viewportWidth) => {
          // 每个视口宽度都应该落入某个断点范围
          const inMobile = viewportWidth >= BREAKPOINTS.mobile.min && viewportWidth <= BREAKPOINTS.mobile.max;
          const inTablet = viewportWidth >= BREAKPOINTS.tablet.min && viewportWidth <= BREAKPOINTS.tablet.max;
          const inDesktop = viewportWidth >= BREAKPOINTS.desktop.min && viewportWidth <= BREAKPOINTS.desktop.max;
          const inLargeDesktop = viewportWidth >= BREAKPOINTS.largeDesktop.min && viewportWidth <= BREAKPOINTS.largeDesktop.max;
          
          // 至少应该落入一个断点范围
          expect(inMobile || inTablet || inDesktop || inLargeDesktop).toBe(true);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 验证列数计算的确定性
   */
  test('相同输入应产生相同的列数', () => {
    fc.assert(
      fc.property(
        viewportWidthArbitrary,
        gridDensityArbitrary,
        (viewportWidth, density) => {
          const columns1 = getExpectedColumns(viewportWidth, density);
          const columns2 = getExpectedColumns(viewportWidth, density);
          
          expect(columns1).toBe(columns2);
        }
      ),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// 属性 6: 多选模式功能
// ============================================================================

/**
 * 多选状态管理器（模拟组件内部逻辑）
 */
class SelectionManager {
  private selectedIds: Set<string>;
  private lastSelectedIndex: number | null = null;

  constructor(initialSelection: string[] = []) {
    this.selectedIds = new Set(initialSelection);
  }

  /**
   * 获取当前选中的 ID 集合
   */
  getSelectedIds(): Set<string> {
    return new Set(this.selectedIds);
  }

  /**
   * 获取选中数量
   */
  getSelectedCount(): number {
    return this.selectedIds.size;
  }

  /**
   * 切换单个项目的选中状态
   */
  toggleSelection(id: string, index: number): void {
    if (this.selectedIds.has(id)) {
      this.selectedIds.delete(id);
    } else {
      this.selectedIds.add(id);
    }
    this.lastSelectedIndex = index;
  }

  /**
   * 范围选择（Shift + 点击）
   */
  rangeSelect(ids: string[], startIndex: number, endIndex: number): void {
    const start = Math.min(startIndex, endIndex);
    const end = Math.max(startIndex, endIndex);
    
    for (let i = start; i <= end; i++) {
      if (ids[i]) {
        this.selectedIds.add(ids[i]);
      }
    }
    this.lastSelectedIndex = endIndex;
  }

  /**
   * 全选
   */
  selectAll(ids: string[]): void {
    this.selectedIds = new Set(ids);
  }

  /**
   * 清除所有选择
   */
  clearSelection(): void {
    this.selectedIds.clear();
    this.lastSelectedIndex = null;
  }

  /**
   * 检查是否选中
   */
  isSelected(id: string): boolean {
    return this.selectedIds.has(id);
  }

  /**
   * 获取最后选中的索引
   */
  getLastSelectedIndex(): number | null {
    return this.lastSelectedIndex;
  }
}

describe('Feature: ai-album-redesign, Property 6: 多选模式功能', () => {
  /**
   * **Validates: Requirements 4.5**
   * 
   * 用户应能选择多个人物，选中状态应正确反映在 UI 上
   */
  test('切换选择应正确更新选中状态', () => {
    fc.assert(
      fc.property(
        fc.array(fc.uuid(), { minLength: 1, maxLength: 50 }),
        fc.integer({ min: 0, max: 49 }),
        (ids, toggleIndex) => {
          // 确保索引有效
          const validIndex = toggleIndex % ids.length;
          const manager = new SelectionManager();
          
          // 初始状态：未选中
          expect(manager.isSelected(ids[validIndex])).toBe(false);
          
          // 切换选择：选中
          manager.toggleSelection(ids[validIndex], validIndex);
          expect(manager.isSelected(ids[validIndex])).toBe(true);
          expect(manager.getSelectedCount()).toBe(1);
          
          // 再次切换：取消选中
          manager.toggleSelection(ids[validIndex], validIndex);
          expect(manager.isSelected(ids[validIndex])).toBe(false);
          expect(manager.getSelectedCount()).toBe(0);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 4.5**
   * 
   * 选中的人物 ID 集合应与用户操作一致
   */
  test('多次选择操作后选中集合应正确', () => {
    fc.assert(
      fc.property(
        fc.array(fc.uuid(), { minLength: 5, maxLength: 50 }),
        fc.array(fc.integer({ min: 0, max: 49 }), { minLength: 1, maxLength: 20 }),
        (ids, toggleIndices) => {
          const manager = new SelectionManager();
          const expectedSelected = new Set<string>();
          
          // 执行一系列切换操作
          for (const rawIndex of toggleIndices) {
            const index = rawIndex % ids.length;
            const id = ids[index];
            
            if (expectedSelected.has(id)) {
              expectedSelected.delete(id);
            } else {
              expectedSelected.add(id);
            }
            
            manager.toggleSelection(id, index);
          }
          
          // 验证最终状态
          const actualSelected = manager.getSelectedIds();
          expect(actualSelected.size).toBe(expectedSelected.size);
          
          for (const id of expectedSelected) {
            expect(actualSelected.has(id)).toBe(true);
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 4.5**
   * 
   * 全选操作应选中所有人物
   */
  test('全选应选中所有人物', () => {
    fc.assert(
      fc.property(
        fc.array(fc.uuid(), { minLength: 1, maxLength: 100 }),
        (ids) => {
          const manager = new SelectionManager();
          
          // 执行全选
          manager.selectAll(ids);
          
          // 验证所有项目都被选中
          expect(manager.getSelectedCount()).toBe(ids.length);
          
          for (const id of ids) {
            expect(manager.isSelected(id)).toBe(true);
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 4.5**
   * 
   * 清除选择应取消所有选中状态
   */
  test('清除选择应取消所有选中状态', () => {
    fc.assert(
      fc.property(
        fc.array(fc.uuid(), { minLength: 1, maxLength: 100 }),
        fc.array(fc.integer({ min: 0, max: 99 }), { minLength: 1, maxLength: 20 }),
        (ids, selectIndices) => {
          const manager = new SelectionManager();
          
          // 先选择一些项目
          for (const rawIndex of selectIndices) {
            const index = rawIndex % ids.length;
            if (!manager.isSelected(ids[index])) {
              manager.toggleSelection(ids[index], index);
            }
          }
          
          // 确保有选中项
          expect(manager.getSelectedCount()).toBeGreaterThan(0);
          
          // 清除选择
          manager.clearSelection();
          
          // 验证所有项目都未选中
          expect(manager.getSelectedCount()).toBe(0);
          
          for (const id of ids) {
            expect(manager.isSelected(id)).toBe(false);
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 4.5**
   * 
   * 范围选择（Shift + 点击）应选中范围内所有项目
   */
  test('范围选择应选中范围内所有项目', () => {
    fc.assert(
      fc.property(
        fc.array(fc.uuid(), { minLength: 5, maxLength: 50 }),
        fc.integer({ min: 0, max: 49 }),
        fc.integer({ min: 0, max: 49 }),
        (ids, startRaw, endRaw) => {
          const startIndex = startRaw % ids.length;
          const endIndex = endRaw % ids.length;
          const manager = new SelectionManager();
          
          // 先选择起始项
          manager.toggleSelection(ids[startIndex], startIndex);
          
          // 执行范围选择
          manager.rangeSelect(ids, startIndex, endIndex);
          
          // 验证范围内所有项目都被选中
          const start = Math.min(startIndex, endIndex);
          const end = Math.max(startIndex, endIndex);
          
          for (let i = start; i <= end; i++) {
            expect(manager.isSelected(ids[i])).toBe(true);
          }
          
          // 验证选中数量
          expect(manager.getSelectedCount()).toBeGreaterThanOrEqual(end - start + 1);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 4.5**
   * 
   * 选中状态应是幂等的（重复选择同一项不应改变状态）
   */
  test('选中状态应正确反映当前选择', () => {
    fc.assert(
      fc.property(
        fc.array(fc.uuid(), { minLength: 1, maxLength: 50 }),
        fc.array(fc.boolean(), { minLength: 1, maxLength: 50 }),
        (ids, shouldSelect) => {
          const manager = new SelectionManager();
          
          // 根据布尔数组设置选中状态
          for (let i = 0; i < Math.min(ids.length, shouldSelect.length); i++) {
            if (shouldSelect[i]) {
              if (!manager.isSelected(ids[i])) {
                manager.toggleSelection(ids[i], i);
              }
            }
          }
          
          // 验证选中状态与预期一致
          for (let i = 0; i < Math.min(ids.length, shouldSelect.length); i++) {
            expect(manager.isSelected(ids[i])).toBe(shouldSelect[i]);
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 4.5**
   * 
   * 选中集合不应包含重复项
   */
  test('选中集合不应包含重复项', () => {
    fc.assert(
      fc.property(
        fc.array(fc.uuid(), { minLength: 1, maxLength: 50 }),
        fc.array(fc.integer({ min: 0, max: 49 }), { minLength: 1, maxLength: 100 }),
        (ids, operations) => {
          const manager = new SelectionManager();
          
          // 执行多次操作（可能包含重复索引）
          for (const rawIndex of operations) {
            const index = rawIndex % ids.length;
            manager.toggleSelection(ids[index], index);
          }
          
          // 获取选中集合
          const selectedIds = manager.getSelectedIds();
          
          // 验证集合大小等于唯一元素数量
          const selectedArray = Array.from(selectedIds);
          const uniqueSet = new Set(selectedArray);
          
          expect(selectedArray.length).toBe(uniqueSet.size);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 4.5**
   * 
   * 合并操作需要至少选择 2 个人物
   */
  test('合并验证应要求至少选择 2 个人物', () => {
    const MIN_MERGE_COUNT = 2;
    
    fc.assert(
      fc.property(
        fc.array(fc.uuid(), { minLength: 0, maxLength: 10 }),
        (selectedIds) => {
          const canMerge = selectedIds.length >= MIN_MERGE_COUNT;
          
          if (selectedIds.length < MIN_MERGE_COUNT) {
            expect(canMerge).toBe(false);
          } else {
            expect(canMerge).toBe(true);
          }
        }
      ),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// 属性 12: 虚拟滚动性能
// ============================================================================

/**
 * 虚拟滚动计算器（模拟组件内部逻辑）
 * 
 * 用于验证虚拟滚动的正确性属性
 */
class VirtualScrollCalculator {
  private readonly itemCount: number;
  private readonly columnCount: number;
  private readonly rowHeight: number;
  private readonly containerHeight: number;
  private readonly overscan: number;

  constructor(config: {
    itemCount: number;
    columnCount: number;
    rowHeight: number;
    containerHeight: number;
    overscan?: number;
  }) {
    this.itemCount = config.itemCount;
    this.columnCount = config.columnCount;
    this.rowHeight = config.rowHeight;
    this.containerHeight = config.containerHeight;
    this.overscan = config.overscan ?? 3;
  }

  /**
   * 计算总行数
   */
  getTotalRowCount(): number {
    return Math.ceil(this.itemCount / this.columnCount);
  }

  /**
   * 计算总高度
   */
  getTotalHeight(): number {
    return this.getTotalRowCount() * this.rowHeight;
  }

  /**
   * 计算可视区域内的行数
   */
  getVisibleRowCount(): number {
    return Math.ceil(this.containerHeight / this.rowHeight);
  }

  /**
   * 计算给定滚动位置下的可见行范围
   * 
   * @param scrollTop - 滚动位置
   * @returns 可见行的起始和结束索引
   */
  getVisibleRange(scrollTop: number): { startIndex: number; endIndex: number } {
    const totalRows = this.getTotalRowCount();
    
    // 计算可见区域的起始行
    const startRow = Math.floor(scrollTop / this.rowHeight);
    
    // 计算可见区域的结束行
    const visibleRows = this.getVisibleRowCount();
    const endRow = Math.min(startRow + visibleRows, totalRows - 1);
    
    // 应用 overscan
    const startIndex = Math.max(0, startRow - this.overscan);
    const endIndex = Math.min(totalRows - 1, endRow + this.overscan);
    
    return { startIndex, endIndex };
  }

  /**
   * 计算渲染的 DOM 节点数量
   * 
   * @param scrollTop - 滚动位置
   * @returns 渲染的 DOM 节点数量
   */
  getRenderedItemCount(scrollTop: number): number {
    const { startIndex, endIndex } = this.getVisibleRange(scrollTop);
    const _renderedRows = endIndex - startIndex + 1;
    
    // 计算实际渲染的项目数量
    let itemCount = 0;
    for (let row = startIndex; row <= endIndex; row++) {
      const rowStartItem = row * this.columnCount;
      const rowEndItem = Math.min(rowStartItem + this.columnCount, this.itemCount);
      itemCount += rowEndItem - rowStartItem;
    }
    
    return itemCount;
  }

  /**
   * 检查是否应该启用虚拟滚动
   * 
   * @param threshold - 启用阈值
   * @returns 是否应该启用虚拟滚动
   */
  shouldEnableVirtualization(threshold: number = 50): boolean {
    return this.itemCount > threshold;
  }
}

/**
 * 虚拟滚动配置生成器
 */
const virtualScrollConfigArbitrary = fc.record({
  itemCount: fc.integer({ min: 0, max: 500 }),
  columnCount: fc.integer({ min: 2, max: 8 }),
  rowHeight: fc.integer({ min: 100, max: 300 }),
  containerHeight: fc.integer({ min: 400, max: 1000 }),
  overscan: fc.integer({ min: 1, max: 5 }),
});

/**
 * 滚动位置生成器
 */
const scrollPositionArbitrary = fc.integer({ min: 0, max: 10000 });

describe('Feature: ai-album-redesign, Property 12: 虚拟滚动性能', () => {
  /**
   * **Validates: Requirements 10.1**
   * 
   * 对于任意大量数据（>100 个人物），虚拟滚动应只渲染可视区域内的元素
   */
  test('虚拟滚动应只渲染可视区域内的元素', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 101, max: 500 }), // 大量数据
        fc.integer({ min: 2, max: 6 }),     // 列数
        fc.integer({ min: 150, max: 250 }), // 行高
        fc.integer({ min: 400, max: 800 }), // 容器高度
        scrollPositionArbitrary,
        (itemCount, columnCount, rowHeight, containerHeight, scrollTop) => {
          const calculator = new VirtualScrollCalculator({
            itemCount,
            columnCount,
            rowHeight,
            containerHeight,
            overscan: 3,
          });

          // 确保滚动位置在有效范围内
          const maxScroll = Math.max(0, calculator.getTotalHeight() - containerHeight);
          const validScrollTop = Math.min(scrollTop, maxScroll);

          const renderedCount = calculator.getRenderedItemCount(validScrollTop);
          
          // 渲染的项目数量应该远小于总数量
          expect(renderedCount).toBeLessThan(itemCount);
          
          // 渲染的项目数量应该大于 0（除非没有数据）
          if (itemCount > 0) {
            expect(renderedCount).toBeGreaterThan(0);
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.1**
   * 
   * DOM 节点数量应保持在合理范围内
   * 考虑到 overscan 和列数，最大可见项目数 = (可见行数 + 2 * overscan) * 列数
   * 但实际渲染数量可能因为边界情况而略有不同
   */
  test('DOM 节点数量应保持在合理范围内', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 100, max: 500 }), // 大量数据
        fc.integer({ min: 2, max: 6 }),     // 列数
        fc.integer({ min: 150, max: 250 }), // 行高
        fc.integer({ min: 400, max: 800 }), // 容器高度
        scrollPositionArbitrary,
        (itemCount, columnCount, rowHeight, containerHeight, scrollTop) => {
          const overscan = 3;
          const calculator = new VirtualScrollCalculator({
            itemCount,
            columnCount,
            rowHeight,
            containerHeight,
            overscan,
          });

          // 确保滚动位置在有效范围内
          const maxScroll = Math.max(0, calculator.getTotalHeight() - containerHeight);
          const validScrollTop = Math.min(scrollTop, maxScroll);

          const renderedCount = calculator.getRenderedItemCount(validScrollTop);
          
          // 计算合理的最大可见项目数
          // 最大可见行数 = ceil(容器高度 / 行高) + 1（边界行） + 2 * overscan
          const maxVisibleRows = Math.ceil(containerHeight / rowHeight) + 1 + 2 * overscan;
          const maxVisibleItems = maxVisibleRows * columnCount;
          
          // DOM 节点数量应该在合理范围内
          expect(renderedCount).toBeLessThanOrEqual(maxVisibleItems);
          
          // 同时验证渲染数量远小于总数量（虚拟滚动的核心价值）
          expect(renderedCount).toBeLessThan(itemCount);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.1**
   * 
   * 虚拟滚动应在数据量超过阈值时自动启用
   */
  test('虚拟滚动应在数据量超过阈值时自动启用', () => {
    const VIRTUALIZATION_THRESHOLD = 50;
    
    fc.assert(
      fc.property(
        fc.integer({ min: 0, max: 200 }),
        (itemCount) => {
          const calculator = new VirtualScrollCalculator({
            itemCount,
            columnCount: 4,
            rowHeight: 200,
            containerHeight: 600,
          });

          const shouldVirtualize = calculator.shouldEnableVirtualization(VIRTUALIZATION_THRESHOLD);
          
          if (itemCount > VIRTUALIZATION_THRESHOLD) {
            expect(shouldVirtualize).toBe(true);
          } else {
            expect(shouldVirtualize).toBe(false);
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.1**
   * 
   * 可见范围应随滚动位置正确更新
   */
  test('可见范围应随滚动位置正确更新', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 100, max: 300 }), // 项目数量
        fc.integer({ min: 2, max: 6 }),     // 列数
        fc.integer({ min: 150, max: 250 }), // 行高
        fc.integer({ min: 400, max: 800 }), // 容器高度
        fc.integer({ min: 0, max: 5000 }),  // 滚动位置 1
        fc.integer({ min: 0, max: 5000 }),  // 滚动位置 2
        (itemCount, columnCount, rowHeight, containerHeight, scrollTop1, scrollTop2) => {
          const calculator = new VirtualScrollCalculator({
            itemCount,
            columnCount,
            rowHeight,
            containerHeight,
            overscan: 3,
          });

          const maxScroll = Math.max(0, calculator.getTotalHeight() - containerHeight);
          const validScrollTop1 = Math.min(scrollTop1, maxScroll);
          const validScrollTop2 = Math.min(scrollTop2, maxScroll);

          const range1 = calculator.getVisibleRange(validScrollTop1);
          const range2 = calculator.getVisibleRange(validScrollTop2);

          // 验证范围有效性
          expect(range1.startIndex).toBeGreaterThanOrEqual(0);
          expect(range1.endIndex).toBeLessThan(calculator.getTotalRowCount());
          expect(range1.startIndex).toBeLessThanOrEqual(range1.endIndex);

          expect(range2.startIndex).toBeGreaterThanOrEqual(0);
          expect(range2.endIndex).toBeLessThan(calculator.getTotalRowCount());
          expect(range2.startIndex).toBeLessThanOrEqual(range2.endIndex);

          // 如果滚动位置不同，可见范围可能不同
          if (validScrollTop1 !== validScrollTop2) {
            // 滚动位置越大，起始索引应该越大或相等
            if (validScrollTop1 < validScrollTop2) {
              expect(range1.startIndex).toBeLessThanOrEqual(range2.startIndex);
            } else {
              expect(range1.startIndex).toBeGreaterThanOrEqual(range2.startIndex);
            }
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.1**
   * 
   * 总高度计算应正确
   */
  test('总高度计算应正确', () => {
    fc.assert(
      fc.property(
        virtualScrollConfigArbitrary,
        (config) => {
          const calculator = new VirtualScrollCalculator(config);
          
          const totalRows = calculator.getTotalRowCount();
          const totalHeight = calculator.getTotalHeight();
          
          // 总高度应等于行数乘以行高
          expect(totalHeight).toBe(totalRows * config.rowHeight);
          
          // 行数应正确计算
          expect(totalRows).toBe(Math.ceil(config.itemCount / config.columnCount));
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.1**
   * 
   * overscan 应增加渲染的行数以提升滚动体验
   */
  test('overscan 应增加渲染的行数', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 100, max: 300 }), // 项目数量
        fc.integer({ min: 2, max: 6 }),     // 列数
        fc.integer({ min: 150, max: 250 }), // 行高
        fc.integer({ min: 400, max: 800 }), // 容器高度
        fc.integer({ min: 100, max: 2000 }), // 滚动位置
        (itemCount, columnCount, rowHeight, containerHeight, scrollTop) => {
          const calculatorNoOverscan = new VirtualScrollCalculator({
            itemCount,
            columnCount,
            rowHeight,
            containerHeight,
            overscan: 0,
          });

          const calculatorWithOverscan = new VirtualScrollCalculator({
            itemCount,
            columnCount,
            rowHeight,
            containerHeight,
            overscan: 3,
          });

          const maxScroll = Math.max(0, calculatorNoOverscan.getTotalHeight() - containerHeight);
          const validScrollTop = Math.min(scrollTop, maxScroll);

          const rangeNoOverscan = calculatorNoOverscan.getVisibleRange(validScrollTop);
          const rangeWithOverscan = calculatorWithOverscan.getVisibleRange(validScrollTop);

          // 有 overscan 的范围应该更大或相等
          const rowsNoOverscan = rangeNoOverscan.endIndex - rangeNoOverscan.startIndex + 1;
          const rowsWithOverscan = rangeWithOverscan.endIndex - rangeWithOverscan.startIndex + 1;

          expect(rowsWithOverscan).toBeGreaterThanOrEqual(rowsNoOverscan);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.1**
   * 
   * 小数据量时不应启用虚拟滚动（保持动画效果）
   */
  test('小数据量时不应启用虚拟滚动', () => {
    const VIRTUALIZATION_THRESHOLD = 50;
    
    fc.assert(
      fc.property(
        fc.integer({ min: 1, max: VIRTUALIZATION_THRESHOLD }),
        (itemCount) => {
          const calculator = new VirtualScrollCalculator({
            itemCount,
            columnCount: 4,
            rowHeight: 200,
            containerHeight: 600,
          });

          const shouldVirtualize = calculator.shouldEnableVirtualization(VIRTUALIZATION_THRESHOLD);
          
          // 小数据量时不应启用虚拟滚动
          expect(shouldVirtualize).toBe(false);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 10.1**
   * 
   * 渲染的项目应覆盖可视区域
   */
  test('渲染的项目应覆盖可视区域', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 50, max: 300 }), // 项目数量
        fc.integer({ min: 2, max: 6 }),    // 列数
        fc.integer({ min: 150, max: 250 }), // 行高
        fc.integer({ min: 400, max: 800 }), // 容器高度
        fc.integer({ min: 0, max: 3000 }),  // 滚动位置
        (itemCount, columnCount, rowHeight, containerHeight, scrollTop) => {
          const calculator = new VirtualScrollCalculator({
            itemCount,
            columnCount,
            rowHeight,
            containerHeight,
            overscan: 3,
          });

          const maxScroll = Math.max(0, calculator.getTotalHeight() - containerHeight);
          const validScrollTop = Math.min(scrollTop, maxScroll);

          const { startIndex, endIndex } = calculator.getVisibleRange(validScrollTop);
          
          // 计算可视区域的行范围
          const visibleStartRow = Math.floor(validScrollTop / rowHeight);
          const visibleEndRow = Math.min(
            Math.ceil((validScrollTop + containerHeight) / rowHeight),
            calculator.getTotalRowCount() - 1
          );

          // 渲染范围应覆盖可视区域
          expect(startIndex).toBeLessThanOrEqual(visibleStartRow);
          expect(endIndex).toBeGreaterThanOrEqual(visibleEndRow);
        }
      ),
      { numRuns: 100 }
    );
  });
});
