/**
 * AI 相册工具函数属性测试
 * 
 * 使用 fast-check 进行属性测试，验证 AI 相册工具函数的正确性属性。
 * 
 * Feature: page-optimization
 * 
 * 测试的属性：
 * - 属性 1: 搜索结果按分数降序排列
 * - 属性 2: 搜索历史记录管理
 * - 属性 3: AI 处理进度计算
 * 
 * @module ai-utils.property.test
 * @see 需求 2.2, 2.4, 4.1, 4.3
 */

import * as fc from 'fast-check';
import {
  sortByScore,
  addToSearchHistory,
  calculateProgress,
  MAX_SEARCH_HISTORY_LENGTH,
} from '@/lib/ai-utils';
import type { SemanticSearchResult, AIProcessingStatus } from '@/types/ai';

// ============================================================================
// 辅助生成器
// ============================================================================

/**
 * 生成有效的日期字符串
 * 
 * 使用时间戳范围生成有效的 ISO 日期字符串，避免无效日期值
 */
const validDateArb = fc.integer({
  // 2000-01-01 到 2030-12-31 的时间戳范围（毫秒）
  min: 946684800000,  // 2000-01-01T00:00:00.000Z
  max: 1924991999999, // 2030-12-31T23:59:59.999Z
}).map(timestamp => new Date(timestamp).toISOString());

/**
 * 生成有效的语义搜索结果对象
 * 
 * 生成符合 SemanticSearchResult 接口的随机对象
 */
const semanticSearchResultArb: fc.Arbitrary<SemanticSearchResult> = fc.record({
  id: fc.uuid(),
  name: fc.string({ minLength: 1, maxLength: 50 }).map(s => `${s}.jpg`),
  thumbnailUrl: fc.string({ minLength: 1, maxLength: 100 }).map(s => `/thumbnails/${s}`),
  score: fc.double({ min: 0, max: 1, noNaN: true }),
  takenAt: validDateArb,
});

/**
 * 生成语义搜索结果数组
 */
const semanticSearchResultsArb = fc.array(semanticSearchResultArb, { minLength: 0, maxLength: 100 });

/**
 * 生成有效的搜索词
 * 
 * 搜索词应该是非空字符串，可以包含中文、英文、数字等
 */
const validSearchQueryArb = fc.oneof(
  // 英文搜索词
  fc.string({ minLength: 1, maxLength: 50 }).filter(s => s.trim().length > 0),
  // 中文搜索词
  fc.constantFrom(
    '海边日落', '山景', '城市夜景', '人物肖像', '美食',
    '旅行', '风景', '动物', '花卉', '建筑'
  ),
  // 混合搜索词
  fc.tuple(
    fc.constantFrom('美丽的', '壮观的', '可爱的', '精彩的'),
    fc.constantFrom('风景', '照片', '瞬间', '画面')
  ).map(([adj, noun]) => `${adj}${noun}`)
);

/**
 * 生成搜索历史数组
 */
const searchHistoryArb = fc.array(validSearchQueryArb, { minLength: 0, maxLength: 15 });

/**
 * 生成有效的 AI 处理状态对象
 */
const aiProcessingStatusArb: fc.Arbitrary<AIProcessingStatus> = fc.record({
  totalPhotos: fc.nat({ max: 100000 }),
  processedPhotos: fc.nat({ max: 100000 }),
  pendingPhotos: fc.nat({ max: 100000 }),
  detectedFaces: fc.nat({ max: 50000 }),
  identifiedPersons: fc.nat({ max: 10000 }),
  isProcessing: fc.boolean(),
}).map(status => ({
  ...status,
  // 确保 processedPhotos <= totalPhotos
  processedPhotos: Math.min(status.processedPhotos, status.totalPhotos),
  // 确保 pendingPhotos = totalPhotos - processedPhotos
  pendingPhotos: status.totalPhotos - Math.min(status.processedPhotos, status.totalPhotos),
}));

/**
 * 生成边界情况的 AI 处理状态
 */
const edgeCaseAIStatusArb: fc.Arbitrary<AIProcessingStatus> = fc.oneof(
  // 总照片数为 0
  fc.constant({
    totalPhotos: 0,
    processedPhotos: 0,
    pendingPhotos: 0,
    detectedFaces: 0,
    identifiedPersons: 0,
    isProcessing: false,
  }),
  // 全部处理完成
  fc.nat({ max: 10000 }).map(total => ({
    totalPhotos: total,
    processedPhotos: total,
    pendingPhotos: 0,
    detectedFaces: Math.floor(total * 0.5),
    identifiedPersons: Math.floor(total * 0.1),
    isProcessing: false,
  })),
  // 刚开始处理
  fc.nat({ max: 10000 }).filter(n => n > 0).map(total => ({
    totalPhotos: total,
    processedPhotos: 0,
    pendingPhotos: total,
    detectedFaces: 0,
    identifiedPersons: 0,
    isProcessing: true,
  }))
);

// ============================================================================
// 属性 1：搜索结果按分数降序排列
// Feature: page-optimization, Property 1: 搜索结果按分数降序排列
// ============================================================================

describe('Feature: page-optimization, Property 1: 搜索结果按分数降序排列', () => {
  /**
   * 属性测试：排序后的结果应该按分数降序排列
   * 
   * 对于任意语义搜索结果数组，排序后数组中任意相邻的两个元素，
   * 前一个元素的分数应大于或等于后一个元素的分数。
   * 
   * **Validates: Requirements 2.2**
   */
  test('排序后的结果应该按分数降序排列', () => {
    fc.assert(
      fc.property(semanticSearchResultsArb, (results) => {
        const sorted = sortByScore(results);
        
        // 验证降序排列
        for (let i = 0; i < sorted.length - 1; i++) {
          if (sorted[i].score < sorted[i + 1].score) {
            return false;
          }
        }
        return true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：排序不应该改变数组长度
   * 
   * 排序操作应该保持数组长度不变。
   * 
   * **Validates: Requirements 2.2**
   */
  test('排序不应该改变数组长度', () => {
    fc.assert(
      fc.property(semanticSearchResultsArb, (results) => {
        const sorted = sortByScore(results);
        return sorted.length === results.length;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：排序不应该修改原数组
   * 
   * sortByScore 应该返回新数组，不修改原数组。
   * 
   * **Validates: Requirements 2.2**
   */
  test('排序不应该修改原数组', () => {
    fc.assert(
      fc.property(semanticSearchResultsArb, (results) => {
        // 深拷贝原数组用于比较
        const originalCopy = JSON.stringify(results);
        
        sortByScore(results);
        
        // 验证原数组未被修改
        return JSON.stringify(results) === originalCopy;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：排序后的数组应该包含所有原始元素
   * 
   * 排序操作不应该丢失或添加任何元素。
   * 
   * **Validates: Requirements 2.2**
   */
  test('排序后的数组应该包含所有原始元素', () => {
    fc.assert(
      fc.property(semanticSearchResultsArb, (results) => {
        const sorted = sortByScore(results);
        
        // 验证所有原始元素都存在于排序后的数组中
        const originalIds = new Set(results.map(r => r.id));
        const sortedIds = new Set(sorted.map(r => r.id));
        
        if (originalIds.size !== sortedIds.size) {
          return false;
        }
        
        for (const id of originalIds) {
          if (!sortedIds.has(id)) {
            return false;
          }
        }
        
        return true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：空数组排序应该返回空数组
   * 
   * **Validates: Requirements 2.2**
   */
  test('空数组排序应该返回空数组', () => {
    const sorted = sortByScore([]);
    expect(sorted).toEqual([]);
    expect(sorted.length).toBe(0);
  });

  /**
   * 属性测试：单元素数组排序应该返回相同元素
   * 
   * **Validates: Requirements 2.2**
   */
  test('单元素数组排序应该返回相同元素', () => {
    fc.assert(
      fc.property(semanticSearchResultArb, (result) => {
        const sorted = sortByScore([result]);
        return sorted.length === 1 && sorted[0].id === result.id;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：排序是稳定的（相同分数的元素保持相对顺序）
   * 
   * 注意：JavaScript 的 Array.sort 在现代浏览器中是稳定的，
   * 但这个测试验证我们的实现也是稳定的。
   * 
   * **Validates: Requirements 2.2**
   */
  test('相同分数的元素应该保持相对顺序', () => {
    // 创建具有相同分数的结果
    const sameScoreResults: SemanticSearchResult[] = [
      { id: '1', name: 'a.jpg', thumbnailUrl: '/a', score: 0.8, takenAt: '2024-01-01' },
      { id: '2', name: 'b.jpg', thumbnailUrl: '/b', score: 0.8, takenAt: '2024-01-02' },
      { id: '3', name: 'c.jpg', thumbnailUrl: '/c', score: 0.8, takenAt: '2024-01-03' },
    ];
    
    const sorted = sortByScore(sameScoreResults);
    
    // 验证相对顺序保持不变
    expect(sorted[0].id).toBe('1');
    expect(sorted[1].id).toBe('2');
    expect(sorted[2].id).toBe('3');
  });
});

// ============================================================================
// 属性 2：搜索历史记录管理
// Feature: page-optimization, Property 2: 搜索历史记录管理
// ============================================================================

describe('Feature: page-optimization, Property 2: 搜索历史记录管理', () => {
  /**
   * 属性测试：新搜索词应出现在历史记录的第一位
   * 
   * 对于任意有效搜索词和现有搜索历史，添加新搜索词后，
   * 新搜索词应该出现在历史记录的第一位。
   * 
   * **Validates: Requirements 2.4**
   */
  test('新搜索词应出现在历史记录的第一位', () => {
    fc.assert(
      fc.property(searchHistoryArb, validSearchQueryArb, (history, query) => {
        const newHistory = addToSearchHistory(history, query);
        
        // 如果搜索词为空或只有空白，历史不变
        if (query.trim() === '') {
          return JSON.stringify(newHistory) === JSON.stringify(history);
        }
        
        // 新搜索词应该在第一位
        return newHistory[0] === query.trim();
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：已存在的搜索词应移动到第一位而非重复添加
   * 
   * 如果搜索词已存在于历史中，应该将其移动到第一位，
   * 而不是重复添加。
   * 
   * **Validates: Requirements 2.4**
   */
  test('已存在的搜索词应移动到第一位而非重复添加', () => {
    fc.assert(
      fc.property(
        fc.array(validSearchQueryArb, { minLength: 1, maxLength: 10 }),
        fc.nat({ max: 9 }),
        (history, index) => {
          // 确保索引有效
          const validIndex = index % history.length;
          const existingQuery = history[validIndex];
          
          const newHistory = addToSearchHistory(history, existingQuery);
          
          // 验证搜索词在第一位
          if (newHistory[0] !== existingQuery.trim()) {
            return false;
          }
          
          // 验证没有重复
          const occurrences = newHistory.filter(q => q === existingQuery.trim()).length;
          return occurrences === 1;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：历史记录长度不应超过最大限制
   * 
   * 无论添加多少搜索词，历史记录长度都不应超过 MAX_SEARCH_HISTORY_LENGTH。
   * 
   * **Validates: Requirements 2.4**
   */
  test('历史记录长度不应超过最大限制', () => {
    fc.assert(
      fc.property(searchHistoryArb, validSearchQueryArb, (history, query) => {
        const newHistory = addToSearchHistory(history, query);
        return newHistory.length <= MAX_SEARCH_HISTORY_LENGTH;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：连续添加多个搜索词后长度仍不超过限制
   * 
   * **Validates: Requirements 2.4**
   */
  test('连续添加多个搜索词后长度仍不超过限制', () => {
    fc.assert(
      fc.property(
        fc.array(validSearchQueryArb, { minLength: 0, maxLength: 20 }),
        (queries) => {
          let history: string[] = [];
          
          for (const query of queries) {
            history = addToSearchHistory(history, query);
            
            // 每次添加后都验证长度
            if (history.length > MAX_SEARCH_HISTORY_LENGTH) {
              return false;
            }
          }
          
          return true;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：空字符串或只有空白的搜索词应被忽略
   * 
   * **Validates: Requirements 2.4**
   */
  test('空字符串或只有空白的搜索词应被忽略', () => {
    const emptyOrWhitespace = fc.oneof(
      fc.constant(''),
      fc.array(fc.constant(' '), { minLength: 1, maxLength: 10 }).map(arr => arr.join('')),
      fc.array(fc.constant('\t'), { minLength: 1, maxLength: 5 }).map(arr => arr.join('')),
      fc.array(fc.constant('\n'), { minLength: 1, maxLength: 5 }).map(arr => arr.join(''))
    );
    
    fc.assert(
      fc.property(searchHistoryArb, emptyOrWhitespace, (history, query) => {
        const newHistory = addToSearchHistory(history, query);
        
        // 历史应该保持不变
        return JSON.stringify(newHistory) === JSON.stringify(history);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：添加搜索词不应修改原数组
   * 
   * **Validates: Requirements 2.4**
   */
  test('添加搜索词不应修改原数组', () => {
    fc.assert(
      fc.property(searchHistoryArb, validSearchQueryArb, (history, query) => {
        const originalCopy = [...history];
        
        addToSearchHistory(history, query);
        
        // 验证原数组未被修改
        return JSON.stringify(history) === JSON.stringify(originalCopy);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：搜索词应该被 trim 后存储
   * 
   * **Validates: Requirements 2.4**
   */
  test('搜索词应该被 trim 后存储', () => {
    fc.assert(
      fc.property(
        searchHistoryArb,
        validSearchQueryArb,
        fc.array(fc.constant(' '), { minLength: 0, maxLength: 5 }),
        fc.array(fc.constant(' '), { minLength: 0, maxLength: 5 }),
        (history, query, prefixSpaces, suffixSpaces) => {
          const queryWithSpaces = prefixSpaces.join('') + query + suffixSpaces.join('');
          const newHistory = addToSearchHistory(history, queryWithSpaces);
          
          // 验证存储的是 trim 后的值
          if (query.trim() === '') {
            return JSON.stringify(newHistory) === JSON.stringify(history);
          }
          
          return newHistory[0] === query.trim();
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：当历史已满时，添加新搜索词应移除最旧的记录
   * 
   * **Validates: Requirements 2.4**
   */
  test('当历史已满时，添加新搜索词应移除最旧的记录', () => {
    // 创建一个已满的历史记录
    const fullHistory = Array.from(
      { length: MAX_SEARCH_HISTORY_LENGTH },
      (_, i) => `搜索词${i + 1}`
    );
    
    const newQuery = '全新的搜索词';
    const newHistory = addToSearchHistory(fullHistory, newQuery);
    
    // 验证长度不超过限制
    expect(newHistory.length).toBe(MAX_SEARCH_HISTORY_LENGTH);
    
    // 验证新搜索词在第一位
    expect(newHistory[0]).toBe(newQuery);
    
    // 验证最旧的记录被移除
    expect(newHistory).not.toContain(`搜索词${MAX_SEARCH_HISTORY_LENGTH}`);
  });
});

// ============================================================================
// 属性 3：AI 处理进度计算
// Feature: page-optimization, Property 3: AI 处理进度计算
// ============================================================================

describe('Feature: page-optimization, Property 3: AI 处理进度计算', () => {
  /**
   * 属性测试：进度百分比应等于 (已处理照片数 / 总照片数) * 100
   * 
   * 对于任意 AI 处理状态数据，进度百分比应该正确计算。
   * 
   * **Validates: Requirements 4.1, 4.3**
   */
  test('进度百分比应等于 (已处理照片数 / 总照片数) * 100', () => {
    fc.assert(
      fc.property(aiProcessingStatusArb, (status) => {
        const progress = calculateProgress(status);
        
        if (status.totalPhotos === 0) {
          return progress === 0;
        }
        
        const expectedProgress = (status.processedPhotos / status.totalPhotos) * 100;
        
        // 使用近似比较，因为浮点数计算可能有精度问题
        return Math.abs(progress - expectedProgress) < 0.0001;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：进度结果应在 0-100 范围内
   * 
   * 无论输入什么数据，进度百分比都应该在 0 到 100 之间。
   * 
   * **Validates: Requirements 4.1, 4.3**
   */
  test('进度结果应在 0-100 范围内', () => {
    fc.assert(
      fc.property(aiProcessingStatusArb, (status) => {
        const progress = calculateProgress(status);
        return progress >= 0 && progress <= 100;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：当总照片数为 0 时，进度应为 0
   * 
   * **Validates: Requirements 4.1, 4.3**
   */
  test('当总照片数为 0 时，进度应为 0', () => {
    const zeroTotalStatus: AIProcessingStatus = {
      totalPhotos: 0,
      processedPhotos: 0,
      pendingPhotos: 0,
      detectedFaces: 0,
      identifiedPersons: 0,
      isProcessing: false,
    };
    
    const progress = calculateProgress(zeroTotalStatus);
    expect(progress).toBe(0);
  });

  /**
   * 属性测试：边界情况处理
   * 
   * **Validates: Requirements 4.1, 4.3**
   */
  test('边界情况应该正确处理', () => {
    fc.assert(
      fc.property(edgeCaseAIStatusArb, (status) => {
        const progress = calculateProgress(status);
        
        // 进度应该在有效范围内
        if (progress < 0 || progress > 100) {
          return false;
        }
        
        // 总照片数为 0 时进度应为 0
        if (status.totalPhotos === 0) {
          return progress === 0;
        }
        
        // 全部处理完成时进度应为 100
        if (status.processedPhotos === status.totalPhotos && status.totalPhotos > 0) {
          return progress === 100;
        }
        
        // 刚开始处理时进度应为 0
        if (status.processedPhotos === 0 && status.totalPhotos > 0) {
          return progress === 0;
        }
        
        return true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：进度计算应该是确定性的
   * 
   * 对于相同的输入，多次调用应该返回相同的结果。
   * 
   * **Validates: Requirements 4.1, 4.3**
   */
  test('进度计算应该是确定性的', () => {
    fc.assert(
      fc.property(aiProcessingStatusArb, (status) => {
        const progress1 = calculateProgress(status);
        const progress2 = calculateProgress(status);
        return progress1 === progress2;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：进度应该随着已处理照片数增加而增加
   * 
   * 在总照片数不变的情况下，已处理照片数越多，进度越高。
   * 
   * **Validates: Requirements 4.1, 4.3**
   */
  test('进度应该随着已处理照片数增加而增加', () => {
    fc.assert(
      fc.property(
        fc.nat({ max: 10000 }).filter(n => n > 0),
        fc.nat({ max: 10000 }),
        fc.nat({ max: 10000 }),
        (totalPhotos, processed1, processed2) => {
          // 确保 processed1 和 processed2 都不超过 totalPhotos
          const p1 = Math.min(processed1, totalPhotos);
          const p2 = Math.min(processed2, totalPhotos);
          
          const status1: AIProcessingStatus = {
            totalPhotos,
            processedPhotos: p1,
            pendingPhotos: totalPhotos - p1,
            detectedFaces: 0,
            identifiedPersons: 0,
            isProcessing: true,
          };
          
          const status2: AIProcessingStatus = {
            totalPhotos,
            processedPhotos: p2,
            pendingPhotos: totalPhotos - p2,
            detectedFaces: 0,
            identifiedPersons: 0,
            isProcessing: true,
          };
          
          const progress1 = calculateProgress(status1);
          const progress2 = calculateProgress(status2);
          
          // 如果 p1 <= p2，则 progress1 <= progress2
          if (p1 <= p2) {
            return progress1 <= progress2;
          } else {
            return progress1 >= progress2;
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：100% 进度的情况
   * 
   * 当已处理照片数等于总照片数时，进度应该是 100。
   * 
   * **Validates: Requirements 4.1, 4.3**
   */
  test('当已处理照片数等于总照片数时，进度应该是 100', () => {
    fc.assert(
      fc.property(
        fc.nat({ max: 10000 }).filter(n => n > 0),
        (totalPhotos) => {
          const status: AIProcessingStatus = {
            totalPhotos,
            processedPhotos: totalPhotos,
            pendingPhotos: 0,
            detectedFaces: Math.floor(totalPhotos * 0.5),
            identifiedPersons: Math.floor(totalPhotos * 0.1),
            isProcessing: false,
          };
          
          const progress = calculateProgress(status);
          return progress === 100;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：0% 进度的情况
   * 
   * 当已处理照片数为 0 且总照片数大于 0 时，进度应该是 0。
   * 
   * **Validates: Requirements 4.1, 4.3**
   */
  test('当已处理照片数为 0 且总照片数大于 0 时，进度应该是 0', () => {
    fc.assert(
      fc.property(
        fc.nat({ max: 10000 }).filter(n => n > 0),
        (totalPhotos) => {
          const status: AIProcessingStatus = {
            totalPhotos,
            processedPhotos: 0,
            pendingPhotos: totalPhotos,
            detectedFaces: 0,
            identifiedPersons: 0,
            isProcessing: true,
          };
          
          const progress = calculateProgress(status);
          return progress === 0;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：处理异常输入（processedPhotos > totalPhotos）
   * 
   * 即使输入数据不合理（已处理数大于总数），进度也应该被限制在 0-100 范围内。
   * 
   * **Validates: Requirements 4.1, 4.3**
   */
  test('即使已处理数大于总数，进度也应该被限制在 0-100 范围内', () => {
    fc.assert(
      fc.property(
        fc.nat({ max: 10000 }).filter(n => n > 0),
        fc.nat({ max: 20000 }),
        (totalPhotos, processedPhotos) => {
          const status: AIProcessingStatus = {
            totalPhotos,
            processedPhotos, // 可能大于 totalPhotos
            pendingPhotos: Math.max(0, totalPhotos - processedPhotos),
            detectedFaces: 0,
            identifiedPersons: 0,
            isProcessing: false,
          };
          
          const progress = calculateProgress(status);
          
          // 进度应该在 0-100 范围内
          return progress >= 0 && progress <= 100;
        }
      ),
      { numRuns: 100 }
    );
  });
});
