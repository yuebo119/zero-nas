/**
 * 备份恢复工具函数属性测试
 * 
 * 使用 fast-check 进行属性测试，验证 calculateSuccessRate() 函数的正确性属性。
 * 
 * Feature: backup-restore-enhancement, Property 1: 成功率计算正确性
 * **Validates: Requirements 1.3**
 */

import * as fc from 'fast-check';
import { calculateSuccessRate, calculateSuccessRateFromStats, formatSuccessRate } from '@/lib/backup-utils';
import type { BackupStats } from '@/types/backup';

describe('Feature: backup-restore-enhancement, Property 1: 成功率计算正确性', () => {
  /**
   * 属性测试：成功率计算公式正确性
   * 
   * 对于任意 BackupStats 数据，successRate 应等于 (successfulBackups / totalBackups) * 100，
   * 当 totalBackups 为 0 时应返回 0。
   * 
   * **Validates: Requirements 1.3**
   */
  test('成功率应等于 (successfulBackups / totalBackups) * 100', () => {
    fc.assert(
      fc.property(
        fc.nat({ max: 10000 }),  // successfulBackups: 0 到 10000
        fc.nat({ max: 10000 }),  // totalBackups: 0 到 10000
        (successfulBackups, totalBackups) => {
          const result = calculateSuccessRate(successfulBackups, totalBackups);
          
          if (totalBackups === 0) {
            // 当 totalBackups 为 0 时应返回 0
            return result === 0;
          }
          
          // 计算期望值
          const expected = (successfulBackups / totalBackups) * 100;
          
          // 由于浮点数精度问题，允许微小误差
          const tolerance = 1e-10;
          return Math.abs(result - Math.min(100, expected)) < tolerance;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：totalBackups 为 0 时返回 0
   * 
   * 对于任意 successfulBackups 值，当 totalBackups 为 0 时，成功率应始终为 0。
   * 
   * **Validates: Requirements 1.3**
   */
  test('当 totalBackups 为 0 时应返回 0', () => {
    fc.assert(
      fc.property(
        fc.nat({ max: 10000 }),  // 任意 successfulBackups
        (successfulBackups) => {
          const result = calculateSuccessRate(successfulBackups, 0);
          return result === 0;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：成功率范围有效性
   * 
   * 对于任意有效输入，成功率应始终在 0 到 100 之间（包含边界）。
   * 
   * **Validates: Requirements 1.3**
   */
  test('成功率应始终在 0 到 100 之间', () => {
    fc.assert(
      fc.property(
        fc.nat({ max: 10000 }),
        fc.nat({ max: 10000 }),
        (successfulBackups, totalBackups) => {
          const result = calculateSuccessRate(successfulBackups, totalBackups);
          return result >= 0 && result <= 100;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：全部成功时返回 100
   * 
   * 当 successfulBackups 等于 totalBackups 且 totalBackups > 0 时，成功率应为 100。
   * 
   * **Validates: Requirements 1.3**
   */
  test('全部成功时应返回 100', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 1, max: 10000 }),  // totalBackups > 0
        (totalBackups) => {
          const result = calculateSuccessRate(totalBackups, totalBackups);
          return result === 100;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：全部失败时返回 0
   * 
   * 当 successfulBackups 为 0 且 totalBackups > 0 时，成功率应为 0。
   * 
   * **Validates: Requirements 1.3**
   */
  test('全部失败时应返回 0', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 1, max: 10000 }),  // totalBackups > 0
        (totalBackups) => {
          const result = calculateSuccessRate(0, totalBackups);
          return result === 0;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：成功率单调性
   * 
   * 对于固定的 totalBackups，successfulBackups 增加时，成功率应单调递增或保持不变。
   * 
   * **Validates: Requirements 1.3**
   */
  test('成功率应随成功数增加而单调递增', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 1, max: 10000 }),  // totalBackups > 0
        fc.nat({ max: 10000 }),              // successfulBackups1
        fc.nat({ max: 10000 }),              // successfulBackups2
        (totalBackups, s1, s2) => {
          const [smaller, larger] = s1 <= s2 ? [s1, s2] : [s2, s1];
          
          const rate1 = calculateSuccessRate(smaller, totalBackups);
          const rate2 = calculateSuccessRate(larger, totalBackups);
          
          return rate1 <= rate2;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：成功数超过总数时上限为 100
   * 
   * 即使 successfulBackups > totalBackups（异常数据），成功率也不应超过 100。
   * 
   * **Validates: Requirements 1.3**
   */
  test('成功数超过总数时成功率上限为 100', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 1, max: 10000 }),  // totalBackups > 0
        fc.integer({ min: 1, max: 10000 }),  // 额外的成功数
        (totalBackups, extra) => {
          const successfulBackups = totalBackups + extra;  // 确保超过总数
          const result = calculateSuccessRate(successfulBackups, totalBackups);
          return result <= 100;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：从 BackupStats 对象计算成功率的一致性
   * 
   * calculateSuccessRateFromStats 应与直接调用 calculateSuccessRate 返回相同结果。
   * 
   * **Validates: Requirements 1.3**
   */
  test('从 BackupStats 计算应与直接计算一致', () => {
    // 使用时间戳生成有效的 ISO 日期字符串
    const validIsoDateArb = fc.integer({
      min: new Date('2020-01-01T00:00:00Z').getTime(),
      max: new Date('2030-12-31T23:59:59Z').getTime(),
    }).map(timestamp => new Date(timestamp).toISOString());
    
    // 创建 BackupStats 生成器
    const backupStatsArb = fc.record({
      totalPlans: fc.nat({ max: 100 }),
      activePlans: fc.nat({ max: 100 }),
      totalBackups: fc.nat({ max: 10000 }),
      totalBackupSize: fc.nat(),
      successfulBackups: fc.nat({ max: 10000 }),
      failedBackups: fc.nat({ max: 10000 }),
      lastBackupTime: fc.option(validIsoDateArb, { nil: null }),
      nextScheduledBackup: fc.option(validIsoDateArb, { nil: null }),
      successRate: fc.nat({ max: 100 }),
      storageUsed: fc.nat(),
      storageAvailable: fc.nat(),
    }) as fc.Arbitrary<BackupStats>;

    fc.assert(
      fc.property(backupStatsArb, (stats) => {
        const fromStats = calculateSuccessRateFromStats(stats);
        const direct = calculateSuccessRate(stats.successfulBackups, stats.totalBackups);
        
        return fromStats === direct;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：格式化成功率字符串格式正确
   * 
   * formatSuccessRate 应返回正确格式的百分比字符串。
   * 
   * **Validates: Requirements 1.3**
   */
  test('格式化成功率应返回正确格式的百分比字符串', () => {
    fc.assert(
      fc.property(
        fc.double({ min: 0, max: 100, noNaN: true }),
        fc.integer({ min: 0, max: 5 }),
        (rate, decimals) => {
          const formatted = formatSuccessRate(rate, decimals);
          
          // 应该以 % 结尾
          if (!formatted.endsWith('%')) {
            return false;
          }
          
          // 去掉 % 后应该是有效数字
          const numericPart = formatted.slice(0, -1);
          const parsed = parseFloat(numericPart);
          
          return !isNaN(parsed) && parsed >= 0 && parsed <= 100;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：计算精度验证
   * 
   * 对于精确的分数（如 1/2, 1/4, 3/4），计算结果应精确匹配期望值。
   * 
   * **Validates: Requirements 1.3**
   */
  test('精确分数的计算结果应精确', () => {
    // 测试一些精确的分数
    const exactFractions = [
      { successful: 1, total: 2, expected: 50 },
      { successful: 1, total: 4, expected: 25 },
      { successful: 3, total: 4, expected: 75 },
      { successful: 1, total: 5, expected: 20 },
      { successful: 2, total: 5, expected: 40 },
      { successful: 3, total: 5, expected: 60 },
      { successful: 4, total: 5, expected: 80 },
      { successful: 1, total: 10, expected: 10 },
      { successful: 5, total: 10, expected: 50 },
      { successful: 9, total: 10, expected: 90 },
    ];

    for (const { successful, total, expected } of exactFractions) {
      const result = calculateSuccessRate(successful, total);
      expect(result).toBe(expected);
    }
  });

  /**
   * 属性测试：大数值处理
   * 
   * 对于大数值输入，函数应正常工作，不会溢出或产生 NaN。
   * 
   * **Validates: Requirements 1.3**
   */
  test('大数值输入应正常处理', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 0, max: Number.MAX_SAFE_INTEGER }),
        fc.integer({ min: 1, max: Number.MAX_SAFE_INTEGER }),
        (successfulBackups, totalBackups) => {
          const result = calculateSuccessRate(successfulBackups, totalBackups);
          
          // 结果不应是 NaN
          if (isNaN(result)) {
            return false;
          }
          
          // 结果应在有效范围内
          return result >= 0 && result <= 100;
        }
      ),
      { numRuns: 100 }
    );
  });
});
