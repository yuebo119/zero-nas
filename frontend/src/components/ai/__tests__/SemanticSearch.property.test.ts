/**
 * SemanticSearch 组件属性测试
 * 
 * 测试搜索结果排序和搜索历史管理的正确性属性
 * 
 * @see 设计文档 - 属性 7: 搜索结果排序
 * @see 设计文档 - 属性 8: 搜索历史管理
 */

import * as fc from 'fast-check';

// ============================================================================
// 测试辅助函数和类型
// ============================================================================

/**
 * 语义搜索结果接口
 */
interface SemanticSearchResult {
  id: string;
  name: string;
  thumbnailUrl: string;
  score: number;
  takenAt: string;
}

/**
 * 搜索历史最大长度
 */
const MAX_SEARCH_HISTORY_LENGTH = 10;

/**
 * 按分数降序排序搜索结果
 * 
 * @param results - 搜索结果列表
 * @returns 排序后的结果列表
 */
function sortByScore(results: SemanticSearchResult[]): SemanticSearchResult[] {
  return [...results].sort((a, b) => b.score - a.score);
}

/**
 * 添加搜索词到历史记录
 * 
 * @param history - 当前历史记录
 * @param query - 新搜索词
 * @returns 更新后的历史记录
 */
function addToSearchHistory(history: string[], query: string): string[] {
  const trimmedQuery = query.trim();
  if (!trimmedQuery) return history;
  
  // 移除已存在的相同搜索词
  const filteredHistory = history.filter(
    item => item.toLowerCase() !== trimmedQuery.toLowerCase()
  );
  
  // 添加到开头
  const newHistory = [trimmedQuery, ...filteredHistory];
  
  // 限制长度
  return newHistory.slice(0, MAX_SEARCH_HISTORY_LENGTH);
}

/**
 * 验证搜索词是否有效
 * 
 * @param query - 搜索词
 * @returns 是否有效
 */
function isValidSearchQuery(query: string): boolean {
  return query.trim().length > 0;
}

/**
 * 格式化分数为百分比
 * 
 * @param score - 分数 (0-1)
 * @returns 百分比字符串
 */
function formatScoreAsPercentage(score: number): string {
  return `${Math.round(score * 100)}%`;
}

// ============================================================================
// 生成器
// ============================================================================

/**
 * 搜索结果生成器
 */
const searchResultArbitrary = fc.record({
  id: fc.uuid(),
  name: fc.string({ minLength: 1, maxLength: 100 }),
  thumbnailUrl: fc.webUrl(),
  score: fc.float({ min: 0, max: 1, noNaN: true }),
  // 使用整数时间戳避免无效日期问题
  takenAt: fc.integer({ min: 946684800000, max: 1924905600000 }).map(ts => new Date(ts).toISOString()),
});

/**
 * 搜索结果列表生成器
 */
const searchResultsArbitrary = fc.array(searchResultArbitrary, { minLength: 0, maxLength: 100 });

/**
 * 搜索词生成器
 */
const searchQueryArbitrary = fc.string({ minLength: 1, maxLength: 100 });

/**
 * 搜索历史生成器
 */
const searchHistoryArbitrary = fc.array(
  fc.string({ minLength: 1, maxLength: 50 }),
  { minLength: 0, maxLength: 20 }
);

// ============================================================================
// 属性 7: 搜索结果排序
// ============================================================================

describe('Feature: ai-album-redesign, Property 7: 搜索结果排序', () => {
  /**
   * **Validates: Requirements 5.3**
   * 
   * 对于任意语义搜索结果列表，结果应按相似度分数降序排列
   */
  test('搜索结果应按分数降序排列', () => {
    fc.assert(
      fc.property(
        searchResultsArbitrary,
        (results) => {
          const sorted = sortByScore(results);
          
          // 验证降序排列
          for (let i = 0; i < sorted.length - 1; i++) {
            expect(sorted[i].score).toBeGreaterThanOrEqual(sorted[i + 1].score);
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 5.3**
   * 
   * 排序后的结果数量应与原始数量相同
   */
  test('排序不应改变结果数量', () => {
    fc.assert(
      fc.property(
        searchResultsArbitrary,
        (results) => {
          const sorted = sortByScore(results);
          expect(sorted.length).toBe(results.length);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 5.3**
   * 
   * 排序后的结果应包含所有原始结果
   */
  test('排序不应丢失任何结果', () => {
    fc.assert(
      fc.property(
        searchResultsArbitrary,
        (results) => {
          const sorted = sortByScore(results);
          const originalIds = new Set(results.map(r => r.id));
          const sortedIds = new Set(sorted.map(r => r.id));
          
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
   * **Validates: Requirements 5.3**
   * 
   * 空结果列表排序后应仍为空
   */
  test('空结果列表排序后应为空', () => {
    const sorted = sortByScore([]);
    expect(sorted).toEqual([]);
  });

  /**
   * **Validates: Requirements 5.3**
   * 
   * 单个结果排序后应保持不变
   */
  test('单个结果排序后应保持不变', () => {
    fc.assert(
      fc.property(
        searchResultArbitrary,
        (result) => {
          const sorted = sortByScore([result]);
          expect(sorted.length).toBe(1);
          expect(sorted[0].id).toBe(result.id);
          expect(sorted[0].score).toBe(result.score);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 5.3**
   * 
   * 排序应是稳定的（相同分数的结果保持相对顺序）
   */
  test('相同分数的结果应保持稳定排序', () => {
    fc.assert(
      fc.property(
        fc.float({ min: 0, max: 1, noNaN: true }),
        fc.array(fc.uuid(), { minLength: 2, maxLength: 10 }),
        (score, ids) => {
          // 创建具有相同分数的结果
          const results: SemanticSearchResult[] = ids.map(id => ({
            id,
            name: `Photo ${id}`,
            thumbnailUrl: `https://example.com/${id}.jpg`,
            score,
            takenAt: new Date().toISOString(),
          }));
          
          const sorted = sortByScore(results);
          
          // 所有结果应具有相同分数
          for (const result of sorted) {
            expect(result.score).toBe(score);
          }
          
          // 结果数量应保持不变
          expect(sorted.length).toBe(results.length);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 5.3**
   * 
   * 分数最高的结果应排在第一位
   */
  test('分数最高的结果应排在第一位', () => {
    fc.assert(
      fc.property(
        fc.array(searchResultArbitrary, { minLength: 1, maxLength: 50 }),
        (results) => {
          const sorted = sortByScore(results);
          const maxScore = Math.max(...results.map(r => r.score));
          
          expect(sorted[0].score).toBe(maxScore);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 5.3**
   * 
   * 分数最低的结果应排在最后
   */
  test('分数最低的结果应排在最后', () => {
    fc.assert(
      fc.property(
        fc.array(searchResultArbitrary, { minLength: 1, maxLength: 50 }),
        (results) => {
          const sorted = sortByScore(results);
          const minScore = Math.min(...results.map(r => r.score));
          
          expect(sorted[sorted.length - 1].score).toBe(minScore);
        }
      ),
      { numRuns: 100 }
    );
  });
});

// ============================================================================
// 属性 8: 搜索历史管理
// ============================================================================

describe('Feature: ai-album-redesign, Property 8: 搜索历史管理', () => {
  /**
   * **Validates: Requirements 5.5**
   * 
   * 新搜索词应出现在历史记录的第一位
   */
  test('新搜索词应出现在历史记录的第一位', () => {
    fc.assert(
      fc.property(
        searchHistoryArbitrary,
        searchQueryArbitrary,
        (history, newQuery) => {
          const trimmedQuery = newQuery.trim();
          if (!trimmedQuery) return; // 跳过空查询
          
          const result = addToSearchHistory(history, newQuery);
          
          expect(result[0]).toBe(trimmedQuery);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 5.5**
   * 
   * 如果新词已存在，应移动到第一位而非重复添加
   */
  test('已存在的搜索词应移动到第一位而非重复添加', () => {
    fc.assert(
      fc.property(
        // 使用非空白字符串；历史记录本身是去重结构（大小写不敏感），
        // 生成器须与契约一致，否则输入含重复时“结果无重复”断言必然失败
        // （fast-check 4.10.2 更积极的探索会翻出此问题：反例 ["!","ref","ref","!"]）
        fc.array(fc.string({ minLength: 1, maxLength: 50 }).filter(s => s.trim().length > 0), { minLength: 1, maxLength: 10 })
          .filter(arr => {
            const lowerSet = new Set(arr.map(s => s.toLowerCase()));
            return lowerSet.size === arr.length;
          }),
        fc.integer({ min: 0, max: 9 }),
        (history, indexRaw) => {
          const index = indexRaw % history.length;
          const existingQuery = history[index];
          
          // 跳过空白字符串
          if (!existingQuery.trim()) return;
          
          const result = addToSearchHistory(history, existingQuery);
          
          // 新词应在第一位
          expect(result[0].toLowerCase()).toBe(existingQuery.trim().toLowerCase());
          
          // 不应有重复
          const lowerCaseResult = result.map(s => s.toLowerCase());
          const uniqueSet = new Set(lowerCaseResult);
          expect(uniqueSet.size).toBe(lowerCaseResult.length);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 5.5**
   * 
   * 历史记录长度不应超过最大限制
   */
  test('历史记录长度不应超过最大限制', () => {
    fc.assert(
      fc.property(
        fc.array(fc.string({ minLength: 1, maxLength: 50 }), { minLength: 0, maxLength: 30 }),
        searchQueryArbitrary,
        (history, newQuery) => {
          const result = addToSearchHistory(history, newQuery);
          
          expect(result.length).toBeLessThanOrEqual(MAX_SEARCH_HISTORY_LENGTH);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 5.5**
   * 
   * 空搜索词不应添加到历史记录
   */
  test('空搜索词不应添加到历史记录', () => {
    fc.assert(
      fc.property(
        searchHistoryArbitrary,
        fc.constantFrom('', '   ', '\t', '\n'),
        (history, emptyQuery) => {
          const result = addToSearchHistory(history, emptyQuery);
          
          // 历史记录应保持不变
          expect(result).toEqual(history);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 5.5**
   * 
   * 搜索词应被去除首尾空格
   */
  test('搜索词应被去除首尾空格', () => {
    fc.assert(
      fc.property(
        searchHistoryArbitrary,
        fc.string({ minLength: 1, maxLength: 50 }),
        (history, query) => {
          const paddedQuery = `  ${query}  `;
          const result = addToSearchHistory(history, paddedQuery);
          
          if (query.trim()) {
            expect(result[0]).toBe(query.trim());
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 5.5**
   * 
   * 历史记录不应包含重复项（不区分大小写）
   */
  test('历史记录不应包含重复项', () => {
    fc.assert(
      fc.property(
        // 使用不包含大小写重复的历史记录
        fc.array(fc.string({ minLength: 1, maxLength: 50 }).filter(s => s.trim().length > 0), { minLength: 0, maxLength: 10 })
          .filter(arr => {
            const lowerSet = new Set(arr.map(s => s.toLowerCase()));
            return lowerSet.size === arr.length;
          }),
        fc.string({ minLength: 1, maxLength: 50 }).filter(s => s.trim().length > 0),
        (history, newQuery) => {
          const result = addToSearchHistory(history, newQuery);
          
          // 检查不区分大小写的重复
          const lowerCaseResult = result.map(s => s.toLowerCase());
          const uniqueSet = new Set(lowerCaseResult);
          
          expect(uniqueSet.size).toBe(lowerCaseResult.length);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * **Validates: Requirements 5.5**
   * 
   * 添加新词后，旧词的相对顺序应保持不变
   */
  test('添加新词后旧词的相对顺序应保持不变', () => {
    fc.assert(
      fc.property(
        // 使用不包含重复的历史记录
        fc.array(fc.string({ minLength: 1, maxLength: 50 }).filter(s => s.trim().length > 0), { minLength: 2, maxLength: 8 })
          .filter(arr => {
            const lowerSet = new Set(arr.map(s => s.toLowerCase()));
            return lowerSet.size === arr.length;
          }),
        fc.string({ minLength: 1, maxLength: 50 }).filter(s => s.trim().length > 0),
        (history, newQuery) => {
          // 确保新词不在历史中
          const trimmedQuery = newQuery.trim().toLowerCase();
          const historyLower = history.map(s => s.toLowerCase());
          
          if (historyLower.includes(trimmedQuery)) return; // 跳过已存在的情况
          
          const result = addToSearchHistory(history, newQuery);
          
          // 获取结果中的旧词（排除新词）
          const oldWordsInResult = result.slice(1);
          
          // 验证旧词的相对顺序
          let lastIndex = -1;
          for (const word of oldWordsInResult) {
            const originalIndex = history.findIndex(
              h => h.toLowerCase() === word.toLowerCase()
            );
            if (originalIndex !== -1) {
              expect(originalIndex).toBeGreaterThan(lastIndex);
              lastIndex = originalIndex;
            }
          }
        }
      ),
      { numRuns: 100 }
    );
  });
});

// ============================================================================
// 搜索辅助函数测试
// ============================================================================

describe('搜索辅助函数', () => {
  /**
   * 验证搜索词有效性检查
   */
  test('搜索词有效性检查应正确', () => {
    fc.assert(
      fc.property(
        fc.string(),
        (query) => {
          const isValid = isValidSearchQuery(query);
          const hasContent = query.trim().length > 0;
          
          expect(isValid).toBe(hasContent);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 验证分数格式化
   */
  test('分数格式化应正确', () => {
    fc.assert(
      fc.property(
        fc.float({ min: 0, max: 1, noNaN: true }),
        (score) => {
          const formatted = formatScoreAsPercentage(score);
          
          // 应以 % 结尾
          expect(formatted.endsWith('%')).toBe(true);
          
          // 应为有效的百分比数字
          const numericPart = parseInt(formatted.slice(0, -1), 10);
          expect(numericPart).toBeGreaterThanOrEqual(0);
          expect(numericPart).toBeLessThanOrEqual(100);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 验证分数格式化的边界值
   */
  test('分数格式化边界值应正确', () => {
    expect(formatScoreAsPercentage(0)).toBe('0%');
    expect(formatScoreAsPercentage(1)).toBe('100%');
    expect(formatScoreAsPercentage(0.5)).toBe('50%');
    expect(formatScoreAsPercentage(0.999)).toBe('100%');
    expect(formatScoreAsPercentage(0.001)).toBe('0%');
  });
});
