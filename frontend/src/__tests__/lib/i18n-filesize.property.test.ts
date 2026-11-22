/**
 * 国际化文件大小格式化正确性属性测试
 *
 * 使用 fast-check 进行属性测试，验证 formatFileSize 函数的格式化正确性。
 *
 * Feature: internationalization, Property 10: 文件大小格式化正确性
 * **Validates: Requirements 6.3**
 *
 * Property 10 定义：
 * *For any* 非负字节数，formatFileSize 函数应返回包含正确单位（B/KB/MB/GB/TB）的字符串，
 * 且数值部分应等于原始字节数除以对应单位的换算值。
 *
 * 测试策略：
 * - 使用 fc.nat() 和 fc.integer() 生成非负整数作为字节数
 * - 使用分层生成器覆盖不同单位范围（B/KB/MB/GB/TB）
 * - 验证返回字符串包含正确的单位后缀
 * - 验证数值部分等于原始字节数除以对应单位换算值（允许 2 位小数精度误差）
 * - 验证单位选择正确：bytes < 1024 用 B，1024 <= bytes < 1024^2 用 KB，以此类推
 * - 验证 0 字节返回 '0 B'
 *
 * 生成器设计：
 * - 使用 fc.nat() 生成通用非负整数
 * - 使用 fc.integer({ min, max }) 针对每个单位范围生成精确的字节数
 * - 使用 fc.constantFrom 从支持的 locale 列表中选择
 */

import * as fc from 'fast-check';
import { formatFileSize } from '@/lib/i18n-utils';

// ============================================================
// 常量定义
// ============================================================

/** 文件大小单位列表，与 formatFileSize 函数内部一致 */
const FILE_SIZE_UNITS = ['B', 'KB', 'MB', 'GB', 'TB'] as const;

/** 每个单位对应的字节数换算值 */
const _UNIT_BYTES: Record<string, number> = {
  B: 1,
  KB: 1024,
  MB: 1024 ** 2,
  GB: 1024 ** 3,
  TB: 1024 ** 4,
};

/** 每个单位的字节数范围 [min, max)，TB 的 max 为 Infinity */
const UNIT_RANGES: Array<{ unit: string; min: number; max: number }> = [
  { unit: 'B', min: 0, max: 1024 },
  { unit: 'KB', min: 1024, max: 1024 ** 2 },
  { unit: 'MB', min: 1024 ** 2, max: 1024 ** 3 },
  { unit: 'GB', min: 1024 ** 3, max: 1024 ** 4 },
  { unit: 'TB', min: 1024 ** 4, max: Infinity },
];

/** 支持的 locale 列表 */
const SUPPORTED_LOCALES = ['zh-CN', 'en'] as const;

// ============================================================
// 辅助函数
// ============================================================

/**
 * 根据字节数计算期望的单位
 *
 * 模拟 formatFileSize 的单位选择逻辑：
 * 从 B 开始，每次除以 1024，直到值小于 1024 或到达最大单位 TB。
 *
 * @param bytes - 非负字节数
 * @returns 期望的单位字符串
 */
function expectedUnit(bytes: number): string {
  let size = bytes;
  let unitIndex = 0;
  while (size >= 1024 && unitIndex < FILE_SIZE_UNITS.length - 1) {
    size /= 1024;
    unitIndex++;
  }
  return FILE_SIZE_UNITS[unitIndex];
}

/**
 * 根据字节数计算期望的数值部分（未格式化）
 *
 * @param bytes - 非负字节数
 * @returns 期望的数值（浮点数）
 */
function expectedNumericValue(bytes: number): number {
  let size = bytes;
  let unitIndex = 0;
  while (size >= 1024 && unitIndex < FILE_SIZE_UNITS.length - 1) {
    size /= 1024;
    unitIndex++;
  }
  return size;
}

/**
 * 从格式化结果中提取数值部分
 *
 * formatFileSize 返回格式为 "数值 单位" 的字符串（如 "1.5 KB"）。
 * 此函数提取数值部分并解析为浮点数。
 *
 * 注意：不同 locale 的数字格式化可能使用不同的千位分隔符和小数点符号，
 * 需要使用 Intl.NumberFormat 的 formatToParts 来正确解析。
 *
 * @param formatted - formatFileSize 的返回值
 * @param unit - 期望的单位字符串
 * @returns 解析出的数值
 */
function extractNumericValue(formatted: string, unit: string): number {
  // 去掉单位后缀和空格，得到数值字符串
  const numericStr = formatted.replace(` ${unit}`, '').trim();

  // 移除所有非数字、非小数点字符（如千位分隔符 ','）
  // 注意：某些 locale 使用 '.' 作为千位分隔符，',' 作为小数点
  // 但 zh-CN 和 en 都使用 ',' 作为千位分隔符，'.' 作为小数点
  const cleaned = numericStr.replace(/,/g, '');
  return parseFloat(cleaned);
}

// ============================================================
// 自定义 Arbitrary 生成器
// ============================================================

/** 从支持的 locale 中随机选择 */
const localeArb = fc.constantFrom(...SUPPORTED_LOCALES);

/**
 * 生成覆盖各单位范围的非负字节数
 *
 * 使用 fc.oneof 均匀覆盖所有单位范围，确保每个单位都有足够的测试用例。
 * 对于 TB 范围，限制最大值以避免浮点精度问题。
 */
const bytesInRangeArb = fc.oneof(
  // B 范围: [0, 1023]
  fc.integer({ min: 0, max: 1023 }),
  // KB 范围: [1024, 1024^2 - 1]
  fc.integer({ min: 1024, max: 1024 ** 2 - 1 }),
  // MB 范围: [1024^2, 1024^3 - 1]
  fc.integer({ min: 1024 ** 2, max: 1024 ** 3 - 1 }),
  // GB 范围: [1024^3, 1024^4 - 1]
  fc.integer({ min: 1024 ** 3, max: 1024 ** 4 - 1 }),
  // TB 范围: [1024^4, 1024^5]（限制上界避免精度问题）
  fc.integer({ min: 1024 ** 4, max: 1024 ** 5 })
);

/**
 * 生成通用的非负整数字节数
 *
 * 使用 fc.nat() 生成 [0, 2^31-1] 范围内的非负整数，
 * 覆盖 B、KB、MB、GB 范围的大部分值。
 */
const generalBytesArb = fc.nat();

// ============================================================
// 属性测试
// ============================================================

describe('Property 10: 文件大小格式化正确性', () => {
  /**
   * 属性测试 10.1：返回的字符串应包含正确的单位后缀
   *
   * 对于任意非负字节数和任意支持的 locale，
   * formatFileSize 返回的字符串应以正确的单位后缀结尾。
   * 单位选择规则：bytes < 1024 用 B，1024 <= bytes < 1024^2 用 KB，以此类推。
   *
   * Feature: internationalization, Property 10: 文件大小格式化正确性
   * **Validates: Requirements 6.3**
   */
  test('返回的字符串应包含正确的单位后缀（B/KB/MB/GB/TB）', () => {
    fc.assert(
      fc.property(bytesInRangeArb, localeArb, (bytes, locale) => {
        const result = formatFileSize(bytes, locale);
        const unit = expectedUnit(bytes);

        // 结果应以 " 单位" 结尾
        expect(result).toMatch(new RegExp(`\\s${unit}$`));
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 10.2：数值部分应等于原始字节数除以对应单位的换算值
   *
   * 对于任意非负字节数和任意支持的 locale，
   * formatFileSize 返回的数值部分应等于 bytes / unitBytes，
   * 允许 2 位小数截断带来的精度误差（最大误差 0.01）。
   *
   * Feature: internationalization, Property 10: 文件大小格式化正确性
   * **Validates: Requirements 6.3**
   */
  test('数值部分应等于原始字节数除以对应单位的换算值（允许精度误差）', () => {
    fc.assert(
      fc.property(bytesInRangeArb, localeArb, (bytes, locale) => {
        const result = formatFileSize(bytes, locale);
        const unit = expectedUnit(bytes);
        const expectedValue = expectedNumericValue(bytes);

        // 从格式化结果中提取数值
        const actualValue = extractNumericValue(result, unit);

        // 允许 2 位小数截断带来的精度误差
        // maximumFractionDigits: 2 意味着值会被四舍五入到 2 位小数
        // 所以误差不应超过 0.005（四舍五入的最大误差）+ 浮点精度误差
        expect(Math.abs(actualValue - expectedValue)).toBeLessThanOrEqual(0.01);
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 10.3：单位选择正确性
   *
   * 对于每个单位范围内的字节数，formatFileSize 应选择正确的单位。
   * 验证单位边界：
   * - [0, 1024): B
   * - [1024, 1024^2): KB
   * - [1024^2, 1024^3): MB
   * - [1024^3, 1024^4): GB
   * - [1024^4, ∞): TB
   *
   * Feature: internationalization, Property 10: 文件大小格式化正确性
   * **Validates: Requirements 6.3**
   */
  test('单位选择应与字节数范围一致', () => {
    fc.assert(
      fc.property(bytesInRangeArb, localeArb, (bytes, locale) => {
        const result = formatFileSize(bytes, locale);

        // 确定期望的单位范围
        const range = UNIT_RANGES.find(
          (r) => bytes >= r.min && bytes < r.max
        );
        expect(range).toBeDefined();

        // 结果应包含期望的单位
        expect(result).toContain(range!.unit);

        // 结果不应包含其他单位（排除当前单位后检查）
        const otherUnits = FILE_SIZE_UNITS.filter((u) => u !== range!.unit);
        for (const otherUnit of otherUnits) {
          // 注意：'B' 是 'KB'、'MB'、'GB'、'TB' 的子串，需要精确匹配
          // 使用正则确保是独立的单位后缀
          const unitRegex = new RegExp(`\\s${otherUnit}$`);
          expect(result).not.toMatch(unitRegex);
        }
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 10.4：0 字节应返回 '0 B'
   *
   * 对于任意支持的 locale，formatFileSize(0, locale) 应返回 '0 B'。
   * 这是一个重要的边界条件。
   *
   * Feature: internationalization, Property 10: 文件大小格式化正确性
   * **Validates: Requirements 6.3**
   */
  test('0 字节应返回 "0 B"（对所有 locale）', () => {
    fc.assert(
      fc.property(localeArb, (locale) => {
        const result = formatFileSize(0, locale);
        expect(result).toBe('0 B');
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 10.5：格式化结果的格式一致性
   *
   * 对于任意非负字节数和任意支持的 locale，
   * formatFileSize 返回的字符串应匹配 "数值 单位" 的格式：
   * - 数值部分由数字、逗号（千位分隔符）和小数点组成
   * - 数值和单位之间有一个空格
   * - 单位是 B/KB/MB/GB/TB 之一
   *
   * Feature: internationalization, Property 10: 文件大小格式化正确性
   * **Validates: Requirements 6.3**
   */
  test('格式化结果应匹配 "数值 单位" 的格式', () => {
    fc.assert(
      fc.property(generalBytesArb, localeArb, (bytes, locale) => {
        const result = formatFileSize(bytes, locale);

        // 结果应匹配 "数值 单位" 格式
        // 数值部分：数字、逗号、小数点的组合
        // 单位部分：B、KB、MB、GB、TB 之一
        const formatRegex = /^[\d,.]+\s(B|KB|MB|GB|TB)$/;
        expect(result).toMatch(formatRegex);
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 10.6：单位边界值的精确验证
   *
   * 对于 1024 的精确幂次（1024^0, 1024^1, ..., 1024^4），
   * formatFileSize 应返回精确的 "1 单位" 格式。
   * 这验证了单位切换的边界行为。
   *
   * Feature: internationalization, Property 10: 文件大小格式化正确性
   * **Validates: Requirements 6.3**
   */
  test('1024 的精确幂次应返回 "1 单位" 格式', () => {
    // 生成单位索引 [0, 4]，对应 B、KB、MB、GB、TB
    const unitIndexArb = fc.integer({ min: 0, max: 4 });

    fc.assert(
      fc.property(unitIndexArb, localeArb, (unitIndex, locale) => {
        const bytes = 1024 ** unitIndex;
        const result = formatFileSize(bytes, locale);
        const unit = FILE_SIZE_UNITS[unitIndex];

        // 对于 1024^0 = 1，应返回 "1 B"
        // 对于 1024^1 = 1024，应返回 "1 KB"
        // 以此类推
        expect(result).toBe(`1 ${unit}`);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 10.7：数值部分最多保留 2 位小数
   *
   * 对于任意非负字节数和任意支持的 locale，
   * formatFileSize 返回的数值部分的小数位数不应超过 2 位。
   * 这验证了 Intl.NumberFormat 的 maximumFractionDigits: 2 配置。
   *
   * Feature: internationalization, Property 10: 文件大小格式化正确性
   * **Validates: Requirements 6.3**
   */
  test('数值部分最多保留 2 位小数', () => {
    fc.assert(
      fc.property(bytesInRangeArb, localeArb, (bytes, locale) => {
        const result = formatFileSize(bytes, locale);
        const unit = expectedUnit(bytes);

        // 提取数值字符串部分
        const numericStr = result.replace(` ${unit}`, '').trim();

        // 检查小数位数
        const dotIndex = numericStr.indexOf('.');
        if (dotIndex !== -1) {
          const decimalPart = numericStr.substring(dotIndex + 1);
          expect(decimalPart.length).toBeLessThanOrEqual(2);
        }
        // 如果没有小数点，则小数位数为 0，满足条件
      }),
      { numRuns: 200 }
    );
  });
});
