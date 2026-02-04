/**
 * 存储大小格式化工具函数属性测试
 * 
 * 使用 fast-check 进行属性测试，验证 formatStorageSize() 和 parseStorageSize() 函数
 * 的正确性属性。
 * 
 * Feature: user-management-redesign
 * Property 7: 存储大小格式化正确性
 * Validates: Requirements 3.5
 */

import * as fc from 'fast-check';
import { formatStorageSize, parseStorageSize } from '@/lib/utils';

describe('Property 7: 存储大小格式化正确性', () => {
  /**
   * 属性测试：存储大小格式化往返一致性
   * 
   * 对于任意字节数值，存储大小格式化函数应正确换算为人类可读格式（B/KB/MB/GB/TB），
   * 且格式化后再解析应得到原始值（允许精度损失在 1% 以内）。
   * 
   * **Validates: Requirements 3.5**
   */
  test('存储大小格式化往返一致性', () => {
    fc.assert(
      fc.property(fc.nat(), (bytes) => {
        const formatted = formatStorageSize(bytes);
        const parsed = parseStorageSize(formatted);
        
        // 对于 0 的特殊情况，应该精确匹配
        if (bytes === 0) {
          return parsed === 0;
        }
        
        // 允许精度损失在 1% 以内
        const tolerance = bytes * 0.01;
        return Math.abs(parsed - bytes) <= Math.max(tolerance, 1);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：格式化结果包含有效单位
   * 
   * 对于任意非负字节数值，格式化结果应该包含有效的存储单位（B/KB/MB/GB/TB）。
   * 
   * **Validates: Requirements 3.5**
   */
  test('格式化结果包含有效单位', () => {
    const validUnits = ['B', 'KB', 'MB', 'GB', 'TB'];
    
    fc.assert(
      fc.property(fc.nat(), (bytes) => {
        const formatted = formatStorageSize(bytes);
        
        // 检查格式化结果是否包含有效单位
        return validUnits.some(unit => formatted.endsWith(` ${unit}`));
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：格式化结果格式正确
   * 
   * 对于任意非负字节数值，格式化结果应该符合 "数字 单位" 的格式。
   * 
   * **Validates: Requirements 3.5**
   */
  test('格式化结果格式正确', () => {
    // 正则匹配：数字（可带小数）+ 空格 + 单位
    const formatRegex = /^\d+(\.\d+)?\s+(B|KB|MB|GB|TB)$/;
    
    fc.assert(
      fc.property(fc.nat(), (bytes) => {
        const formatted = formatStorageSize(bytes);
        return formatRegex.test(formatted);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：格式化数值非负
   * 
   * 对于任意非负字节数值，格式化结果中的数值部分应该是非负数。
   * 
   * **Validates: Requirements 3.5**
   */
  test('格式化数值非负', () => {
    fc.assert(
      fc.property(fc.nat(), (bytes) => {
        const formatted = formatStorageSize(bytes);
        const numericPart = parseFloat(formatted.split(' ')[0]);
        return numericPart >= 0;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：单位选择合理性
   * 
   * 对于任意非负字节数值，格式化结果中的数值部分应该在合理范围内（0-1024）。
   * 这确保了选择了最合适的单位。
   * 
   * **Validates: Requirements 3.5**
   */
  test('单位选择合理性', () => {
    fc.assert(
      fc.property(fc.nat(), (bytes) => {
        const formatted = formatStorageSize(bytes);
        const numericPart = parseFloat(formatted.split(' ')[0]);
        
        // 数值部分应该在 0 到 1024 之间（不包括 1024，除非是最大单位 TB）
        // 对于 0 的特殊情况
        if (bytes === 0) {
          return numericPart === 0;
        }
        
        // 对于 TB 单位，数值可以超过 1024
        if (formatted.endsWith(' TB')) {
          return numericPart >= 1;
        }
        
        // 对于其他单位，数值应该在 [1, 1024) 范围内
        return numericPart >= 1 && numericPart < 1024;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：解析函数大小写不敏感
   * 
   * 对于任意格式化结果，无论单位大小写如何变化，解析结果应该相同。
   * 
   * **Validates: Requirements 3.5**
   */
  test('解析函数大小写不敏感', () => {
    fc.assert(
      fc.property(fc.nat(), (bytes) => {
        const formatted = formatStorageSize(bytes);
        const lowerCase = formatted.toLowerCase();
        const upperCase = formatted.toUpperCase();
        
        const parsedOriginal = parseStorageSize(formatted);
        const parsedLower = parseStorageSize(lowerCase);
        const parsedUpper = parseStorageSize(upperCase);
        
        return parsedOriginal === parsedLower && parsedOriginal === parsedUpper;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：格式化函数单调性
   * 
   * 对于任意两个字节数值 a 和 b，如果 a < b，则格式化后解析的值也应该满足 parsed(a) <= parsed(b)。
   * 
   * **Validates: Requirements 3.5**
   */
  test('格式化函数单调性', () => {
    fc.assert(
      fc.property(fc.nat(), fc.nat(), (a, b) => {
        const [smaller, larger] = a <= b ? [a, b] : [b, a];
        
        const formattedSmaller = formatStorageSize(smaller);
        const formattedLarger = formatStorageSize(larger);
        
        const parsedSmaller = parseStorageSize(formattedSmaller);
        const parsedLarger = parseStorageSize(formattedLarger);
        
        return parsedSmaller <= parsedLarger;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：大数值处理
   * 
   * 对于任意大的字节数值（包括超过 TB 的值），格式化函数应该正常工作，
   * 不会抛出异常，且结果可以被正确解析。
   * 
   * **Validates: Requirements 3.5**
   */
  test('大数值处理', () => {
    // 生成大数值：从 1 TB 到 100 PB 范围
    const largeBytesArb = fc.integer({ min: 1024 ** 4, max: 100 * 1024 ** 5 });
    
    fc.assert(
      fc.property(largeBytesArb, (bytes) => {
        // 格式化不应抛出异常
        const formatted = formatStorageSize(bytes);
        
        // 结果应该可以被解析
        const parsed = parseStorageSize(formatted);
        
        // 允许精度损失在 1% 以内
        const tolerance = bytes * 0.01;
        return Math.abs(parsed - bytes) <= tolerance;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：小数位数参数有效性
   * 
   * 对于任意字节数值和小数位数参数，格式化函数应该正常工作。
   * 精度损失与小数位数相关：小数位数越少，允许的精度损失越大。
   * 
   * **Validates: Requirements 3.5**
   */
  test('小数位数参数有效性', () => {
    fc.assert(
      fc.property(
        fc.nat(),
        fc.integer({ min: 0, max: 10 }),
        (bytes, decimals) => {
          // 格式化不应抛出异常
          const formatted = formatStorageSize(bytes, decimals);
          
          // 结果应该可以被解析
          const parsed = parseStorageSize(formatted);
          
          // 对于 0 的特殊情况
          if (bytes === 0) {
            return parsed === 0;
          }
          
          // 精度损失与小数位数相关
          // decimals=0 时，最大误差约为 50%（四舍五入）
          // decimals=1 时，最大误差约为 5%
          // decimals=2 时，最大误差约为 0.5%
          // 通用公式：最大误差 ≈ 0.5 * 10^(-decimals) = 50 / 10^decimals %
          const maxErrorPercent = 50 / Math.pow(10, decimals);
          const tolerance = bytes * (maxErrorPercent / 100);
          
          return Math.abs(parsed - bytes) <= Math.max(tolerance, 1);
        }
      ),
      { numRuns: 100 }
    );
  });
});
