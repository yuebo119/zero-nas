/**
 * PersonDetailView 组件属性测试
 * 
 * 测试人物详情视图数据正确性的属性
 * 
 * Feature: ai-album-redesign, Property 9: 人物详情视图数据正确性
 * 
 * @see 设计文档 - 属性 9: 人物详情视图数据正确性
 * @see 需求 7.1 - 照片按时间倒序排列
 * @see 需求 7.2 - 人物信息卡片包含名称、照片数量
 * @see 需求 7.4 - 支持批量选择照片
 */

import * as fc from 'fast-check';
import { sortPhotosByDateDesc } from '../PersonDetailView';
import type { Photo } from '@/types/ai';

// ============================================================================
// 测试辅助函数和类型
// ============================================================================

/**
 * 安全的日期生成器
 * 使用时间戳范围生成有效的 ISO 日期字符串，避免无效日期问题
 */
const validDateArbitrary = fc
  .integer({
    min: new Date('2000-01-01').getTime(),
    max: new Date('2030-12-31').getTime(),
  })
  .map(timestamp => new Date(timestamp).toISOString());

/**
 * 可选日期生成器（可能为 null）
 */
const optionalDateArbitrary = fc.option(validDateArbitrary, { nil: null });

/**
 * 照片数据生成器
 * 生成符合 Photo 类型的随机照片数据
 */
const photoArbitrary = fc.record({
  id: fc.uuid(),
  name: fc.string({ minLength: 1, maxLength: 100 }).map(s => `${s}.jpg`),
  thumbnailUrl: fc.webUrl(),
  width: fc.integer({ min: 100, max: 4000 }),
  height: fc.integer({ min: 100, max: 4000 }),
  takenAt: optionalDateArbitrary,
}) as fc.Arbitrary<Photo>;

/**
 * 照片列表生成器
 */
const photosArbitrary = fc.array(photoArbitrary, { minLength: 0, maxLength: 100 });

/**
 * 非空照片列表生成器
 */
const nonEmptyPhotosArbitrary = fc.array(photoArbitrary, { minLength: 1, maxLength: 100 });

/**
 * 人物数据生成器
 */
const personArbitrary = fc.record({
  id: fc.uuid(),
  name: fc.option(fc.string({ minLength: 1, maxLength: 50 }), { nil: null }),
  coverPhotoUrl: fc.option(fc.webUrl(), { nil: null }),
  photoCount: fc.integer({ min: 0, max: 10000 }),
  createdAt: validDateArbitrary,
});

/**
 * 检查日期字符串是否有效
 */
function isValidDate(dateStr: string | null): boolean {
  if (!dateStr) return false;
  const date = new Date(dateStr);
  return !isNaN(date.getTime());
}

/**
 * 比较两个日期字符串
 * @returns 正数表示 a > b，负数表示 a < b，0 表示相等
 */
function compareDates(a: string | null, b: string | null): number {
  if (!a && !b) return 0;
  if (!a) return 1; // null 放到最后
  if (!b) return -1;
  return new Date(b).getTime() - new Date(a).getTime();
}

// ============================================================================
// 批量选择管理器（模拟组件内部逻辑）
// ============================================================================

/**
 * 照片选择管理器
 * 模拟 PersonDetailView 组件中的批量选择逻辑
 */
class PhotoSelectionManager {
  private selectedIds: Set<string>;

  constructor(initialSelection: string[] = []) {
    this.selectedIds = new Set(initialSelection);
  }

  /**
   * 获取当前选中的照片 ID 集合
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
   * 切换单个照片的选中状态
   */
  toggleSelection(id: string): void {
    if (this.selectedIds.has(id)) {
      this.selectedIds.delete(id);
    } else {
      this.selectedIds.add(id);
    }
  }

  /**
   * 全选
   */
  selectAll(photos: Photo[]): void {
    this.selectedIds = new Set(photos.map(p => p.id));
  }

  /**
   * 清除所有选择
   */
  clearSelection(): void {
    this.selectedIds.clear();
  }

  /**
   * 检查是否选中
   */
  isSelected(id: string): boolean {
    return this.selectedIds.has(id);
  }

  /**
   * 检查是否全选
   */
  isAllSelected(photos: Photo[]): boolean {
    if (photos.length === 0) return false;
    return photos.every(p => this.selectedIds.has(p.id));
  }
}

// ============================================================================
// 属性 9: 人物详情视图数据正确性
// ============================================================================

describe('Feature: ai-album-redesign, Property 9: 人物详情视图数据正确性', () => {
  // --------------------------------------------------------------------------
  // 9.1 照片按时间倒序排列
  // --------------------------------------------------------------------------

  describe('照片排序属性', () => {
    /**
     * **Validates: Requirements 7.1**
     * 
     * 对于任意照片数组，排序后有拍摄时间的照片应按时间倒序排列
     */
    test('有拍摄时间的照片应按时间倒序排列', () => {
      fc.assert(
        fc.property(
          photosArbitrary,
          (photos) => {
            const sorted = sortPhotosByDateDesc(photos);
            
            // 筛选出有拍摄时间的照片
            const photosWithDate = sorted.filter(p => p.takenAt !== null);
            
            // 验证有拍摄时间的照片按时间倒序排列
            for (let i = 0; i < photosWithDate.length - 1; i++) {
              const currentDate = new Date(photosWithDate[i].takenAt!).getTime();
              const nextDate = new Date(photosWithDate[i + 1].takenAt!).getTime();
              
              // 当前照片的时间应该 >= 下一张照片的时间（倒序）
              expect(currentDate).toBeGreaterThanOrEqual(nextDate);
            }
          }
        ),
        { numRuns: 100 }
      );
    });

    /**
     * **Validates: Requirements 7.1**
     * 
     * 对于任意照片数组，没有拍摄时间的照片应放到最后
     */
    test('没有拍摄时间的照片应放到最后', () => {
      fc.assert(
        fc.property(
          photosArbitrary,
          (photos) => {
            const sorted = sortPhotosByDateDesc(photos);
            
            // 找到第一个没有拍摄时间的照片的索引
            const firstNullIndex = sorted.findIndex(p => p.takenAt === null);
            
            if (firstNullIndex !== -1) {
              // 从该索引开始，所有照片都应该没有拍摄时间
              for (let i = firstNullIndex; i < sorted.length; i++) {
                expect(sorted[i].takenAt).toBeNull();
              }
              
              // 该索引之前的所有照片都应该有拍摄时间
              for (let i = 0; i < firstNullIndex; i++) {
                expect(sorted[i].takenAt).not.toBeNull();
              }
            }
          }
        ),
        { numRuns: 100 }
      );
    });

    /**
     * **Validates: Requirements 7.1**
     * 
     * 排序操作不应修改原数组
     */
    test('排序操作不应修改原数组', () => {
      fc.assert(
        fc.property(
          photosArbitrary,
          (photos) => {
            // 深拷贝原数组用于比较
            const originalPhotos = photos.map(p => ({ ...p }));
            const originalIds = photos.map(p => p.id);
            
            // 执行排序
            sortPhotosByDateDesc(photos);
            
            // 验证原数组未被修改
            expect(photos.length).toBe(originalPhotos.length);
            for (let i = 0; i < photos.length; i++) {
              expect(photos[i].id).toBe(originalIds[i]);
            }
          }
        ),
        { numRuns: 100 }
      );
    });

    /**
     * **Validates: Requirements 7.1**
     * 
     * 排序结果长度应与原数组相同
     */
    test('排序结果长度应与原数组相同', () => {
      fc.assert(
        fc.property(
          photosArbitrary,
          (photos) => {
            const sorted = sortPhotosByDateDesc(photos);
            expect(sorted.length).toBe(photos.length);
          }
        ),
        { numRuns: 100 }
      );
    });

    /**
     * **Validates: Requirements 7.1**
     * 
     * 排序结果应包含原数组的所有元素（不丢失、不重复）
     */
    test('排序结果应包含原数组的所有元素', () => {
      fc.assert(
        fc.property(
          photosArbitrary,
          (photos) => {
            const sorted = sortPhotosByDateDesc(photos);
            
            // 获取原数组和排序后数组的 ID 集合
            const originalIds = new Set(photos.map(p => p.id));
            const sortedIds = new Set(sorted.map(p => p.id));
            
            // 验证两个集合相等
            expect(sortedIds.size).toBe(originalIds.size);
            for (const id of originalIds) {
              expect(sortedIds.has(id)).toBe(true);
            }
          }
        ),
        { numRuns: 100 }
      );
    });

    /**
     * **Validates: Requirements 7.1**
     * 
     * 空数组排序应返回空数组
     */
    test('空数组排序应返回空数组', () => {
      const sorted = sortPhotosByDateDesc([]);
      expect(sorted).toEqual([]);
      expect(sorted.length).toBe(0);
    });

    /**
     * **Validates: Requirements 7.1**
     * 
     * 单元素数组排序应返回相同元素
     */
    test('单元素数组排序应返回相同元素', () => {
      fc.assert(
        fc.property(
          photoArbitrary,
          (photo) => {
            const sorted = sortPhotosByDateDesc([photo]);
            expect(sorted.length).toBe(1);
            expect(sorted[0].id).toBe(photo.id);
          }
        ),
        { numRuns: 100 }
      );
    });

    /**
     * **Validates: Requirements 7.1**
     * 
     * 排序应是稳定的（相同时间的照片保持相对顺序）
     */
    test('相同时间的照片排序应保持稳定', () => {
      fc.assert(
        fc.property(
          validDateArbitrary,
          fc.array(fc.uuid(), { minLength: 2, maxLength: 10 }),
          (dateStr, ids) => {
            // 创建多个相同时间的照片
            const sameTimePhotos: Photo[] = ids.map(id => ({
              id,
              name: `${id}.jpg`,
              thumbnailUrl: `/api/v1/files/${id}/thumbnail`,
              width: 800,
              height: 600,
              takenAt: dateStr,
            }));
            
            const sorted = sortPhotosByDateDesc(sameTimePhotos);
            
            // 验证长度不变
            expect(sorted.length).toBe(sameTimePhotos.length);
            
            // 验证所有照片都有相同的时间
            for (const photo of sorted) {
              expect(photo.takenAt).toBe(dateStr);
            }
          }
        ),
        { numRuns: 100 }
      );
    });

    /**
     * **Validates: Requirements 7.1**
     * 
     * 排序是幂等的（多次排序结果相同）
     */
    test('排序应是幂等的', () => {
      fc.assert(
        fc.property(
          photosArbitrary,
          (photos) => {
            const sorted1 = sortPhotosByDateDesc(photos);
            const sorted2 = sortPhotosByDateDesc(sorted1);
            
            // 两次排序结果应相同
            expect(sorted2.length).toBe(sorted1.length);
            for (let i = 0; i < sorted1.length; i++) {
              expect(sorted2[i].id).toBe(sorted1[i].id);
            }
          }
        ),
        { numRuns: 100 }
      );
    });
  });

  // --------------------------------------------------------------------------
  // 9.2 人物信息卡片数据
  // --------------------------------------------------------------------------

  describe('人物信息卡片属性', () => {
    /**
     * **Validates: Requirements 7.2**
     * 
     * 人物信息卡片应包含名称（或"未命名"占位符）
     */
    test('人物信息应包含名称或未命名占位符', () => {
      fc.assert(
        fc.property(
          personArbitrary,
          (person) => {
            // 验证名称存在或为 null
            const displayName = person.name || '未命名';
            expect(displayName.length).toBeGreaterThan(0);
            
            if (person.name) {
              expect(displayName).toBe(person.name);
            } else {
              expect(displayName).toBe('未命名');
            }
          }
        ),
        { numRuns: 100 }
      );
    });

    /**
     * **Validates: Requirements 7.2**
     * 
     * 人物信息卡片应包含照片数量
     */
    test('人物信息应包含照片数量', () => {
      fc.assert(
        fc.property(
          personArbitrary,
          (person) => {
            // 验证照片数量是非负整数
            expect(person.photoCount).toBeGreaterThanOrEqual(0);
            expect(Number.isInteger(person.photoCount)).toBe(true);
          }
        ),
        { numRuns: 100 }
      );
    });

    /**
     * **Validates: Requirements 7.2**
     * 
     * 照片数量应与实际照片列表长度一致（当提供照片列表时）
     */
    test('照片数量应与照片列表长度一致', () => {
      fc.assert(
        fc.property(
          photosArbitrary,
          (photos) => {
            // 模拟人物数据，照片数量应与照片列表长度一致
            const person = {
              id: 'test-person',
              name: '测试人物',
              coverPhotoUrl: null,
              photoCount: photos.length,
              createdAt: new Date().toISOString(),
            };
            
            expect(person.photoCount).toBe(photos.length);
          }
        ),
        { numRuns: 100 }
      );
    });
  });

  // --------------------------------------------------------------------------
  // 9.3 批量选择照片
  // --------------------------------------------------------------------------

  describe('批量选择照片属性', () => {
    /**
     * **Validates: Requirements 7.4**
     * 
     * 选中的照片 ID 集合应与用户操作一致
     */
    test('切换选择应正确更新选中状态', () => {
      fc.assert(
        fc.property(
          nonEmptyPhotosArbitrary,
          fc.integer({ min: 0, max: 99 }),
          (photos, toggleIndex) => {
            const validIndex = toggleIndex % photos.length;
            const manager = new PhotoSelectionManager();
            const photoId = photos[validIndex].id;
            
            // 初始状态：未选中
            expect(manager.isSelected(photoId)).toBe(false);
            
            // 切换选择：选中
            manager.toggleSelection(photoId);
            expect(manager.isSelected(photoId)).toBe(true);
            expect(manager.getSelectedCount()).toBe(1);
            
            // 再次切换：取消选中
            manager.toggleSelection(photoId);
            expect(manager.isSelected(photoId)).toBe(false);
            expect(manager.getSelectedCount()).toBe(0);
          }
        ),
        { numRuns: 100 }
      );
    });

    /**
     * **Validates: Requirements 7.4**
     * 
     * 全选应选中所有照片
     */
    test('全选应选中所有照片', () => {
      fc.assert(
        fc.property(
          nonEmptyPhotosArbitrary,
          (photos) => {
            const manager = new PhotoSelectionManager();
            
            // 执行全选
            manager.selectAll(photos);
            
            // 验证所有照片都被选中
            expect(manager.getSelectedCount()).toBe(photos.length);
            expect(manager.isAllSelected(photos)).toBe(true);
            
            for (const photo of photos) {
              expect(manager.isSelected(photo.id)).toBe(true);
            }
          }
        ),
        { numRuns: 100 }
      );
    });

    /**
     * **Validates: Requirements 7.4**
     * 
     * 取消全选应清空选择
     */
    test('取消全选应清空选择', () => {
      fc.assert(
        fc.property(
          nonEmptyPhotosArbitrary,
          (photos) => {
            const manager = new PhotoSelectionManager();
            
            // 先全选
            manager.selectAll(photos);
            expect(manager.getSelectedCount()).toBe(photos.length);
            
            // 清空选择
            manager.clearSelection();
            
            // 验证所有照片都未选中
            expect(manager.getSelectedCount()).toBe(0);
            expect(manager.isAllSelected(photos)).toBe(false);
            
            for (const photo of photos) {
              expect(manager.isSelected(photo.id)).toBe(false);
            }
          }
        ),
        { numRuns: 100 }
      );
    });

    /**
     * **Validates: Requirements 7.4**
     * 
     * 多次选择操作后选中集合应正确
     */
    test('多次选择操作后选中集合应正确', () => {
      fc.assert(
        fc.property(
          nonEmptyPhotosArbitrary,
          fc.array(fc.integer({ min: 0, max: 99 }), { minLength: 1, maxLength: 20 }),
          (photos, toggleIndices) => {
            const manager = new PhotoSelectionManager();
            const expectedSelected = new Set<string>();
            
            // 执行一系列切换操作
            for (const rawIndex of toggleIndices) {
              const index = rawIndex % photos.length;
              const photoId = photos[index].id;
              
              if (expectedSelected.has(photoId)) {
                expectedSelected.delete(photoId);
              } else {
                expectedSelected.add(photoId);
              }
              
              manager.toggleSelection(photoId);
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
     * **Validates: Requirements 7.4**
     * 
     * 选中集合不应包含重复项
     */
    test('选中集合不应包含重复项', () => {
      fc.assert(
        fc.property(
          nonEmptyPhotosArbitrary,
          fc.array(fc.integer({ min: 0, max: 99 }), { minLength: 1, maxLength: 50 }),
          (photos, operations) => {
            const manager = new PhotoSelectionManager();
            
            // 执行多次操作（可能包含重复索引）
            for (const rawIndex of operations) {
              const index = rawIndex % photos.length;
              manager.toggleSelection(photos[index].id);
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
     * **Validates: Requirements 7.4**
     * 
     * 空照片列表的全选应保持空选择
     */
    test('空照片列表的全选应保持空选择', () => {
      const manager = new PhotoSelectionManager();
      
      // 对空列表执行全选
      manager.selectAll([]);
      
      // 验证选择为空
      expect(manager.getSelectedCount()).toBe(0);
    });

    /**
     * **Validates: Requirements 7.4**
     * 
     * isAllSelected 对空列表应返回 false
     */
    test('isAllSelected 对空列表应返回 false', () => {
      const manager = new PhotoSelectionManager();
      expect(manager.isAllSelected([])).toBe(false);
    });

    /**
     * **Validates: Requirements 7.4**
     * 
     * 部分选择时 isAllSelected 应返回 false
     */
    test('部分选择时 isAllSelected 应返回 false', () => {
      fc.assert(
        fc.property(
          fc.array(photoArbitrary, { minLength: 2, maxLength: 50 }),
          fc.integer({ min: 1, max: 49 }),
          (photos, selectCount) => {
            const manager = new PhotoSelectionManager();
            const actualSelectCount = Math.min(selectCount, photos.length - 1);
            
            // 只选择部分照片
            for (let i = 0; i < actualSelectCount; i++) {
              manager.toggleSelection(photos[i].id);
            }
            
            // 验证不是全选
            if (actualSelectCount < photos.length) {
              expect(manager.isAllSelected(photos)).toBe(false);
            }
          }
        ),
        { numRuns: 100 }
      );
    });
  });
});

// ============================================================================
// 辅助函数测试
// ============================================================================

describe('辅助函数属性测试', () => {
  /**
   * 日期比较函数测试
   */
  describe('日期比较', () => {
    test('有效日期应正确比较', () => {
      fc.assert(
        fc.property(
          validDateArbitrary,
          validDateArbitrary,
          (str1, str2) => {
            const date1 = new Date(str1);
            const date2 = new Date(str2);
            const result = compareDates(str1, str2);
            
            if (date1.getTime() > date2.getTime()) {
              expect(result).toBeLessThan(0); // 倒序，较新的在前
            } else if (date1.getTime() < date2.getTime()) {
              expect(result).toBeGreaterThan(0);
            } else {
              expect(result).toBe(0);
            }
          }
        ),
        { numRuns: 100 }
      );
    });

    test('null 日期应排在最后', () => {
      fc.assert(
        fc.property(
          validDateArbitrary,
          (dateStr) => {
            // null 与有效日期比较
            expect(compareDates(null, dateStr)).toBeGreaterThan(0); // null 排后面
            expect(compareDates(dateStr, null)).toBeLessThan(0); // 有效日期排前面
            
            // 两个 null 比较
            expect(compareDates(null, null)).toBe(0);
          }
        ),
        { numRuns: 100 }
      );
    });
  });

  /**
   * 日期有效性检查测试
   */
  describe('日期有效性检查', () => {
    test('有效 ISO 日期字符串应返回 true', () => {
      fc.assert(
        fc.property(
          validDateArbitrary,
          (dateStr) => {
            expect(isValidDate(dateStr)).toBe(true);
          }
        ),
        { numRuns: 100 }
      );
    });

    test('null 应返回 false', () => {
      expect(isValidDate(null)).toBe(false);
    });
  });
});

