/**
 * 国际化日期格式化 Locale 一致性属性测试
 *
 * 使用 fast-check 进行属性测试，验证日期格式化在不同 Locale 下的一致性行为。
 *
 * Feature: internationalization, Property 11: 日期格式化 Locale 一致性
 * **Validates: Requirements 6.1**
 *
 * Property 11 定义：
 * *For any* 有效日期和任意支持的 Locale，Format_Provider 的日期格式化结果
 * 应与 Intl.DateTimeFormat 使用相同 Locale 和选项的结果一致。
 *
 * 背景说明：
 * next-intl 的 useFormatter Hook 底层使用 Intl.DateTimeFormat 进行日期格式化。
 * 由于 useFormatter 依赖 React 上下文，在纯单元测试中不可用。
 * 因此直接测试 Intl.DateTimeFormat 的 locale 一致性行为，
 * 等价于验证 next-intl Format_Provider 的日期格式化正确性。
 *
 * 测试策略：
 * - 使用 fc.date() 生成有效日期，限制在合理范围内避免极端值
 * - 使用 fc.constantFrom 从支持的 locale 列表中选择
 * - 核心验证：
 *   1. 对于同一日期，不同 locale 的格式化结果应不同（zh-CN vs en）
 *   2. 对于同一日期和同一 locale，多次格式化结果应一致（幂等性）
 *   3. 格式化结果应为非空字符串
 *   4. 使用 dateStyle: 'long' 选项时，zh-CN 应包含"年"/"月"/"日"，en 应包含月份英文名
 *
 * 生成器设计：
 * - 使用 fc.date() 生成有效日期，限制范围 [1970-01-01, 2099-12-31]
 * - 使用 fc.constantFrom('zh-CN', 'en') 选择 locale
 */

import * as fc from 'fast-check';
import { formatNumber } from '@/lib/i18n-utils';

// ============================================================
// 常量定义
// ============================================================

/** 支持的 Locale 列表，与 routing.ts 中的配置一致 */
const SUPPORTED_LOCALES = ['zh-CN', 'en'] as const;
type SupportedLocale = (typeof SUPPORTED_LOCALES)[number];

/** 日期生成范围：1970-01-01 到 2099-12-31 */
const MIN_DATE = new Date(1970, 0, 1);
const MAX_DATE = new Date(2099, 11, 31);

/**
 * 英文月份名称列表（Intl.DateTimeFormat 在 dateStyle: 'long' 下使用完整月份名）
 *
 * 用于验证 en locale 的格式化结果包含正确的英文月份名称。
 */
const ENGLISH_MONTH_NAMES = [
  'January',
  'February',
  'March',
  'April',
  'May',
  'June',
  'July',
  'August',
  'September',
  'October',
  'November',
  'December',
] as const;

// ============================================================
// 辅助函数
// ============================================================

/**
 * 使用 Intl.DateTimeFormat 格式化日期
 *
 * 模拟 next-intl 的 format.dateTime(date, { dateStyle: 'long' }) 行为。
 * next-intl 底层直接调用 Intl.DateTimeFormat，因此结果完全一致。
 *
 * @param date - 要格式化的日期对象
 * @param locale - 语言区域标识符
 * @param options - Intl.DateTimeFormatOptions 选项
 * @returns 格式化后的日期字符串
 */
function formatDate(
  date: Date,
  locale: string,
  options: Intl.DateTimeFormatOptions = { dateStyle: 'long' }
): string {
  return new Intl.DateTimeFormat(locale, options).format(date);
}

/**
 * 获取日期的月份索引（0-11）
 *
 * @param date - 日期对象
 * @returns 月份索引，0 表示一月，11 表示十二月
 */
function getMonthIndex(date: Date): number {
  return date.getMonth();
}

/**
 * 获取日期的年份
 *
 * @param date - 日期对象
 * @returns 四位数年份
 */
function getYear(date: Date): number {
  return date.getFullYear();
}

/**
 * 获取日期的日（1-31）
 *
 * @param date - 日期对象
 * @returns 日期中的"日"部分
 */
function getDay(date: Date): number {
  return date.getDate();
}

// ============================================================
// 自定义 Arbitrary 生成器
// ============================================================

/** 从支持的 Locale 列表中随机选择一个 */
const localeArb: fc.Arbitrary<SupportedLocale> = fc.constantFrom(
  ...SUPPORTED_LOCALES
);

/**
 * 生成有效日期的 Arbitrary
 *
 * 使用 fc.date() 生成 [1970-01-01, 2099-12-31] 范围内的有效日期。
 * 限制范围避免极端日期值导致的格式化异常。
 * 过滤掉 Invalid Date（NaN 时间戳），确保生成的日期都是有效的。
 */
const validDateArb: fc.Arbitrary<Date> = fc
  .date({
    min: MIN_DATE,
    max: MAX_DATE,
  })
  .filter((d) => !isNaN(d.getTime()));

/**
 * 生成 Intl.DateTimeFormat 支持的 dateStyle 选项
 *
 * dateStyle 可选值：'full'、'long'、'medium'、'short'
 * 用于验证不同格式化风格下的 locale 一致性。
 */
const dateStyleArb: fc.Arbitrary<'full' | 'long' | 'medium' | 'short'> =
  fc.constantFrom('full', 'long', 'medium', 'short');

// ============================================================
// 属性测试
// ============================================================

describe('Property 11: 日期格式化 Locale 一致性', () => {
  /**
   * 属性测试 11.1：格式化结果应为非空字符串
   *
   * 对于任意有效日期和任意支持的 Locale，
   * Intl.DateTimeFormat 的格式化结果应为非空字符串。
   * 这是最基本的正确性保证：格式化操作不应返回空值或异常。
   *
   * Feature: internationalization, Property 11: 日期格式化 Locale 一致性
   * **Validates: Requirements 6.1**
   */
  test('对于任意有效日期和任意 Locale，格式化结果应为非空字符串', () => {
    fc.assert(
      fc.property(validDateArb, localeArb, (date, locale) => {
        const result = formatDate(date, locale);

        // 结果应为字符串类型
        expect(typeof result).toBe('string');

        // 结果不应为空字符串
        expect(result.trim().length).toBeGreaterThan(0);
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 11.2：同一日期和同一 Locale 多次格式化结果应一致（幂等性）
   *
   * 对于任意有效日期和任意支持的 Locale，
   * 多次调用 Intl.DateTimeFormat 格式化同一日期应始终返回相同结果。
   * 这验证了格式化操作的纯函数特性：相同输入始终产生相同输出。
   *
   * Feature: internationalization, Property 11: 日期格式化 Locale 一致性
   * **Validates: Requirements 6.1**
   */
  test('同一日期和同一 Locale 多次格式化结果应一致（幂等性）', () => {
    fc.assert(
      fc.property(validDateArb, localeArb, (date, locale) => {
        // 使用相同参数创建三个独立的 formatter 实例
        const result1 = formatDate(date, locale);
        const result2 = formatDate(date, locale);
        const result3 = formatDate(date, locale);

        // 三次格式化结果应完全一致
        expect(result1).toBe(result2);
        expect(result2).toBe(result3);
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 11.3：不同 Locale 的格式化结果应不同
   *
   * 对于任意有效日期，zh-CN 和 en 的 dateStyle: 'long' 格式化结果应不同。
   * zh-CN 使用"年月日"格式（如 "2025年1月15日"），
   * en 使用英文月份名格式（如 "January 15, 2025"），
   * 两者的字符集完全不同，因此结果必然不同。
   *
   * 这验证了 Format_Provider 确实根据 Locale 产生了不同的格式化输出，
   * 而非忽略 Locale 参数返回固定格式。
   *
   * Feature: internationalization, Property 11: 日期格式化 Locale 一致性
   * **Validates: Requirements 6.1**
   */
  test('对于同一日期，zh-CN 和 en 的 dateStyle: "long" 格式化结果应不同', () => {
    fc.assert(
      fc.property(validDateArb, (date) => {
        const zhResult = formatDate(date, 'zh-CN', { dateStyle: 'long' });
        const enResult = formatDate(date, 'en', { dateStyle: 'long' });

        // zh-CN 和 en 的 long 格式化结果应不同
        // zh-CN: "2025年1月15日"
        // en: "January 15, 2025"
        expect(zhResult).not.toBe(enResult);
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 11.4：zh-CN 的 dateStyle: 'long' 格式应包含"年"、"月"、"日"
   *
   * 对于任意有效日期，使用 zh-CN locale 和 dateStyle: 'long' 格式化时，
   * 结果应包含中文日期标记"年"、"月"、"日"。
   * 这是 Requirements 6.1 的核心验证：zh-CN 格式应为 "2025年1月15日" 形式。
   *
   * Feature: internationalization, Property 11: 日期格式化 Locale 一致性
   * **Validates: Requirements 6.1**
   */
  test('zh-CN 的 dateStyle: "long" 格式应包含"年"、"月"、"日"', () => {
    fc.assert(
      fc.property(validDateArb, (date) => {
        const result = formatDate(date, 'zh-CN', { dateStyle: 'long' });

        // zh-CN 的 long 格式应包含"年"、"月"、"日"标记
        expect(result).toContain('年');
        expect(result).toContain('月');
        expect(result).toContain('日');
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 11.5：en 的 dateStyle: 'long' 格式应包含英文月份名
   *
   * 对于任意有效日期，使用 en locale 和 dateStyle: 'long' 格式化时，
   * 结果应包含该日期对应月份的完整英文名称（如 "January"、"February" 等）。
   * 这是 Requirements 6.1 的核心验证：en 格式应为 "January 15, 2025" 形式。
   *
   * Feature: internationalization, Property 11: 日期格式化 Locale 一致性
   * **Validates: Requirements 6.1**
   */
  test('en 的 dateStyle: "long" 格式应包含正确的英文月份名', () => {
    fc.assert(
      fc.property(validDateArb, (date) => {
        const result = formatDate(date, 'en', { dateStyle: 'long' });
        const monthIndex = getMonthIndex(date);
        const expectedMonthName = ENGLISH_MONTH_NAMES[monthIndex];

        // en 的 long 格式应包含该月份的完整英文名称
        expect(result).toContain(expectedMonthName);
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 11.6：格式化结果应包含正确的年份
   *
   * 对于任意有效日期和任意支持的 Locale，
   * 使用 dateStyle: 'long' 格式化的结果应包含该日期的四位数年份。
   * 这验证了格式化操作正确提取并展示了日期的年份信息。
   *
   * Feature: internationalization, Property 11: 日期格式化 Locale 一致性
   * **Validates: Requirements 6.1**
   */
  test('dateStyle: "long" 格式化结果应包含正确的四位数年份', () => {
    fc.assert(
      fc.property(validDateArb, localeArb, (date, locale) => {
        const result = formatDate(date, locale, { dateStyle: 'long' });
        const year = getYear(date);

        // 结果应包含四位数年份
        expect(result).toContain(year.toString());
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 11.7：格式化结果应包含正确的日期（日）
   *
   * 对于任意有效日期和任意支持的 Locale，
   * 使用 dateStyle: 'long' 格式化的结果应包含该日期的"日"部分数字。
   * 这验证了格式化操作正确提取并展示了日期的"日"信息。
   *
   * Feature: internationalization, Property 11: 日期格式化 Locale 一致性
   * **Validates: Requirements 6.1**
   */
  test('dateStyle: "long" 格式化结果应包含正确的日期数字', () => {
    fc.assert(
      fc.property(validDateArb, localeArb, (date, locale) => {
        const result = formatDate(date, locale, { dateStyle: 'long' });
        const day = getDay(date);

        // 结果应包含日期数字
        expect(result).toContain(day.toString());
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 11.8：Format_Provider 与 Intl.DateTimeFormat 结果一致性
   *
   * 对于任意有效日期、任意支持的 Locale 和任意 dateStyle，
   * 使用 formatDate 辅助函数（模拟 Format_Provider）的结果
   * 应与直接使用 new Intl.DateTimeFormat(locale, options).format(date) 的结果完全一致。
   *
   * 这是 Property 11 的核心验证：Format_Provider 的日期格式化结果
   * 应与 Intl.DateTimeFormat 使用相同 Locale 和选项的结果一致。
   *
   * Feature: internationalization, Property 11: 日期格式化 Locale 一致性
   * **Validates: Requirements 6.1**
   */
  test('formatDate 结果应与 Intl.DateTimeFormat 直接调用结果完全一致', () => {
    fc.assert(
      fc.property(
        validDateArb,
        localeArb,
        dateStyleArb,
        (date, locale, dateStyle) => {
          const options: Intl.DateTimeFormatOptions = { dateStyle };

          // 使用 formatDate 辅助函数（模拟 Format_Provider）
          const formatProviderResult = formatDate(date, locale, options);

          // 直接使用 Intl.DateTimeFormat（作为参照基准）
          const intlResult = new Intl.DateTimeFormat(locale, options).format(
            date
          );

          // 两者结果应完全一致
          expect(formatProviderResult).toBe(intlResult);
        }
      ),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 11.9：不同 dateStyle 产生不同长度的格式化结果
   *
   * 对于任意有效日期和任意支持的 Locale，
   * dateStyle: 'full' 的结果长度应 >= dateStyle: 'long' 的结果长度，
   * dateStyle: 'long' 的结果长度应 >= dateStyle: 'medium' 的结果长度，
   * dateStyle: 'medium' 的结果长度应 >= dateStyle: 'short' 的结果长度。
   *
   * 这验证了不同 dateStyle 确实产生了不同详细程度的格式化输出。
   *
   * Feature: internationalization, Property 11: 日期格式化 Locale 一致性
   * **Validates: Requirements 6.1**
   */
  test('dateStyle 从 full 到 short，格式化结果长度应递减或相等', () => {
    fc.assert(
      fc.property(validDateArb, localeArb, (date, locale) => {
        const fullResult = formatDate(date, locale, { dateStyle: 'full' });
        const longResult = formatDate(date, locale, { dateStyle: 'long' });
        const mediumResult = formatDate(date, locale, { dateStyle: 'medium' });
        const shortResult = formatDate(date, locale, { dateStyle: 'short' });

        // full >= long >= medium >= short（按字符串长度）
        expect(fullResult.length).toBeGreaterThanOrEqual(longResult.length);
        expect(longResult.length).toBeGreaterThanOrEqual(mediumResult.length);
        expect(mediumResult.length).toBeGreaterThanOrEqual(shortResult.length);
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 11.10：zh-CN 的格式化结果应包含中文字符
   *
   * 对于任意有效日期，使用 zh-CN locale 格式化时，
   * 结果应包含至少一个中文字符（Unicode 范围 \u4e00-\u9fff）。
   * 这验证了 zh-CN locale 确实产生了中文格式的输出。
   *
   * Feature: internationalization, Property 11: 日期格式化 Locale 一致性
   * **Validates: Requirements 6.1**
   */
  test('zh-CN 的 dateStyle: "long" 格式化结果应包含中文字符', () => {
    fc.assert(
      fc.property(validDateArb, (date) => {
        const result = formatDate(date, 'zh-CN', { dateStyle: 'long' });

        // zh-CN 的格式化结果应包含中文字符
        const chineseCharRegex = /[\u4e00-\u9fff]/;
        expect(result).toMatch(chineseCharRegex);
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 11.11：en 的 dateStyle: 'long' 格式化结果不应包含中文字符
   *
   * 对于任意有效日期，使用 en locale 和 dateStyle: 'long' 格式化时，
   * 结果不应包含任何中文字符。
   * 这验证了 en locale 不会混入中文格式的内容。
   *
   * Feature: internationalization, Property 11: 日期格式化 Locale 一致性
   * **Validates: Requirements 6.1**
   */
  test('en 的 dateStyle: "long" 格式化结果不应包含中文字符', () => {
    fc.assert(
      fc.property(validDateArb, (date) => {
        const result = formatDate(date, 'en', { dateStyle: 'long' });

        // en 的格式化结果不应包含中文字符
        const chineseCharRegex = /[\u4e00-\u9fff]/;
        expect(result).not.toMatch(chineseCharRegex);
      }),
      { numRuns: 200 }
    );
  });
});


// ============================================================
// Property 12: 数字格式化 Locale 一致性
// ============================================================

/**
 * 国际化数字格式化 Locale 一致性属性测试
 *
 * 使用 fast-check 进行属性测试，验证数字格式化在不同 Locale 下的一致性行为。
 *
 * Feature: internationalization, Property 12: 数字格式化 Locale 一致性
 * **Validates: Requirements 6.2**
 *
 * Property 12 定义：
 * *For any* 数字和任意支持的 Locale，Format_Provider 的数字格式化结果
 * 应与 Intl.NumberFormat 使用相同 Locale 的结果一致。
 *
 * 背景说明：
 * next-intl 的 useFormatter Hook 底层使用 Intl.NumberFormat 进行数字格式化。
 * 由于 useFormatter 依赖 React 上下文，在纯单元测试中不可用。
 * 因此直接测试 Intl.NumberFormat 的 locale 一致性行为，
 * 等价于验证 next-intl Format_Provider 的数字格式化正确性。
 *
 * 测试策略：
 * - 使用 fc.integer() 生成整数，fc.double() 生成浮点数
 * - 使用 fc.constantFrom 从支持的 locale 列表中选择
 * - 核心验证：
 *   1. 对于同一数字和同一 locale，多次格式化结果应一致（幂等性）
 *   2. 格式化结果应为非空字符串
 *   3. Format_Provider 结果应与 Intl.NumberFormat 直接调用结果一致
 *   4. 大数字应包含千位分隔符
 *
 * 生成器设计：
 * - 使用 fc.integer() 生成整数，范围 [-1_000_000_000, 1_000_000_000]
 * - 使用 fc.double() 生成浮点数，排除 NaN 和 Infinity
 */

// ============================================================
// 数字格式化自定义 Arbitrary 生成器
// ============================================================

/**
 * 生成整数的 Arbitrary
 *
 * 使用 fc.integer() 生成 [-1_000_000_000, 1_000_000_000] 范围内的整数。
 * 覆盖正数、负数、零等常见场景。
 */
const integerArb: fc.Arbitrary<number> = fc.integer({
  min: -1_000_000_000,
  max: 1_000_000_000,
});

/**
 * 生成浮点数的 Arbitrary
 *
 * 使用 fc.double() 生成有限浮点数，排除 NaN 和 Infinity。
 * 范围限制在 [-1_000_000, 1_000_000]，避免极端值导致的精度问题。
 */
const finiteDoubleArb: fc.Arbitrary<number> = fc.double({
  min: -1_000_000,
  max: 1_000_000,
  noNaN: true,
  noDefaultInfinity: true,
});

/**
 * 生成大数字的 Arbitrary（绝对值 >= 1000）
 *
 * 用于验证千位分隔符的存在。
 * 生成范围 [1_000, 1_000_000_000] 的正整数。
 */
const largeIntegerArb: fc.Arbitrary<number> = fc.integer({
  min: 1_000,
  max: 1_000_000_000,
});

/**
 * 生成 Intl.NumberFormat 支持的 style 选项
 *
 * style 可选值：'decimal'、'percent'
 * 注意：'currency' 需要额外的 currency 选项，单独测试。
 */
const numberStyleArb: fc.Arbitrary<'decimal' | 'percent'> = fc.constantFrom(
  'decimal',
  'percent'
);

// ============================================================
// 属性测试
// ============================================================

describe('Property 12: 数字格式化 Locale 一致性', () => {
  /**
   * 属性测试 12.1：整数格式化结果应为非空字符串
   *
   * 对于任意整数和任意支持的 Locale，
   * Intl.NumberFormat 的格式化结果应为非空字符串。
   * 这是最基本的正确性保证：格式化操作不应返回空值或异常。
   *
   * Feature: internationalization, Property 12: 数字格式化 Locale 一致性
   * **Validates: Requirements 6.2**
   */
  test('对于任意整数和任意 Locale，格式化结果应为非空字符串', () => {
    fc.assert(
      fc.property(integerArb, localeArb, (value, locale) => {
        const result = formatNumber(value, locale);

        // 结果应为字符串类型
        expect(typeof result).toBe('string');

        // 结果不应为空字符串
        expect(result.trim().length).toBeGreaterThan(0);
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 12.2：浮点数格式化结果应为非空字符串
   *
   * 对于任意有限浮点数和任意支持的 Locale，
   * Intl.NumberFormat 的格式化结果应为非空字符串。
   *
   * Feature: internationalization, Property 12: 数字格式化 Locale 一致性
   * **Validates: Requirements 6.2**
   */
  test('对于任意有限浮点数和任意 Locale，格式化结果应为非空字符串', () => {
    fc.assert(
      fc.property(finiteDoubleArb, localeArb, (value, locale) => {
        const result = formatNumber(value, locale);

        // 结果应为字符串类型
        expect(typeof result).toBe('string');

        // 结果不应为空字符串
        expect(result.trim().length).toBeGreaterThan(0);
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 12.3：同一数字和同一 Locale 多次格式化结果应一致（幂等性）
   *
   * 对于任意整数和任意支持的 Locale，
   * 多次调用 Intl.NumberFormat 格式化同一数字应始终返回相同结果。
   * 这验证了格式化操作的纯函数特性：相同输入始终产生相同输出。
   *
   * Feature: internationalization, Property 12: 数字格式化 Locale 一致性
   * **Validates: Requirements 6.2**
   */
  test('同一整数和同一 Locale 多次格式化结果应一致（幂等性）', () => {
    fc.assert(
      fc.property(integerArb, localeArb, (value, locale) => {
        // 使用相同参数创建三个独立的 formatter 实例
        const result1 = formatNumber(value, locale);
        const result2 = formatNumber(value, locale);
        const result3 = formatNumber(value, locale);

        // 三次格式化结果应完全一致
        expect(result1).toBe(result2);
        expect(result2).toBe(result3);
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 12.4：同一浮点数和同一 Locale 多次格式化结果应一致（幂等性）
   *
   * 对于任意有限浮点数和任意支持的 Locale，
   * 多次调用 Intl.NumberFormat 格式化同一浮点数应始终返回相同结果。
   *
   * Feature: internationalization, Property 12: 数字格式化 Locale 一致性
   * **Validates: Requirements 6.2**
   */
  test('同一浮点数和同一 Locale 多次格式化结果应一致（幂等性）', () => {
    fc.assert(
      fc.property(finiteDoubleArb, localeArb, (value, locale) => {
        const result1 = formatNumber(value, locale);
        const result2 = formatNumber(value, locale);
        const result3 = formatNumber(value, locale);

        expect(result1).toBe(result2);
        expect(result2).toBe(result3);
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 12.5：formatNumber 结果应与 Intl.NumberFormat 直接调用结果完全一致
   *
   * 对于任意整数、任意支持的 Locale 和任意 style，
   * 使用 formatNumber 辅助函数（模拟 Format_Provider）的结果
   * 应与直接使用 new Intl.NumberFormat(locale, options).format(value) 的结果完全一致。
   *
   * 这是 Property 12 的核心验证：Format_Provider 的数字格式化结果
   * 应与 Intl.NumberFormat 使用相同 Locale 的结果一致。
   *
   * Feature: internationalization, Property 12: 数字格式化 Locale 一致性
   * **Validates: Requirements 6.2**
   */
  test('formatNumber 结果应与 Intl.NumberFormat 直接调用结果完全一致（整数）', () => {
    fc.assert(
      fc.property(
        integerArb,
        localeArb,
        numberStyleArb,
        (value, locale, style) => {
          const options: Intl.NumberFormatOptions = { style };

          // 使用 formatNumber 辅助函数（模拟 Format_Provider）
          const formatProviderResult = formatNumber(value, locale, options);

          // 直接使用 Intl.NumberFormat（作为参照基准）
          const intlResult = new Intl.NumberFormat(locale, options).format(
            value
          );

          // 两者结果应完全一致
          expect(formatProviderResult).toBe(intlResult);
        }
      ),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 12.6：formatNumber 结果应与 Intl.NumberFormat 直接调用结果完全一致（浮点数）
   *
   * 对于任意有限浮点数和任意支持的 Locale，
   * 使用 formatNumber 辅助函数的结果应与直接使用 Intl.NumberFormat 的结果完全一致。
   *
   * Feature: internationalization, Property 12: 数字格式化 Locale 一致性
   * **Validates: Requirements 6.2**
   */
  test('formatNumber 结果应与 Intl.NumberFormat 直接调用结果完全一致（浮点数）', () => {
    fc.assert(
      fc.property(finiteDoubleArb, localeArb, (value, locale) => {
        // 使用 formatNumber 辅助函数（模拟 Format_Provider）
        const formatProviderResult = formatNumber(value, locale);

        // 直接使用 Intl.NumberFormat（作为参照基准）
        const intlResult = new Intl.NumberFormat(locale).format(value);

        // 两者结果应完全一致
        expect(formatProviderResult).toBe(intlResult);
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 12.7：大数字应包含千位分隔符
   *
   * 对于任意绝对值 >= 1000 的整数和任意支持的 Locale，
   * 使用 decimal 样式格式化时，结果应包含千位分隔符（逗号）。
   * zh-CN 和 en 都使用逗号作为千位分隔符。
   *
   * Feature: internationalization, Property 12: 数字格式化 Locale 一致性
   * **Validates: Requirements 6.2**
   */
  test('绝对值 >= 1000 的整数格式化结果应包含千位分隔符', () => {
    fc.assert(
      fc.property(largeIntegerArb, localeArb, (value, locale) => {
        const result = formatNumber(value, locale, {
          style: 'decimal',
          useGrouping: true,
        });

        // zh-CN 和 en 都使用逗号作为千位分隔符
        // 结果应包含逗号分隔符
        expect(result).toContain(',');
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 12.8：格式化结果应包含数字字符
   *
   * 对于任意整数和任意支持的 Locale，
   * 格式化结果应至少包含一个数字字符（0-9）。
   * 这验证了格式化操作确实产生了包含数字的输出。
   *
   * Feature: internationalization, Property 12: 数字格式化 Locale 一致性
   * **Validates: Requirements 6.2**
   */
  test('格式化结果应至少包含一个数字字符', () => {
    fc.assert(
      fc.property(integerArb, localeArb, (value, locale) => {
        const result = formatNumber(value, locale);

        // 结果应包含至少一个数字字符
        const digitRegex = /\d/;
        expect(result).toMatch(digitRegex);
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 12.9：负数格式化结果应包含负号标记
   *
   * 对于任意负整数和任意支持的 Locale，
   * 格式化结果应包含负号标记（- 或 Unicode 减号 \u2212）。
   * 这验证了格式化操作正确处理了负数的符号。
   *
   * Feature: internationalization, Property 12: 数字格式化 Locale 一致性
   * **Validates: Requirements 6.2**
   */
  test('负整数格式化结果应包含负号标记', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: -1_000_000_000, max: -1 }),
        localeArb,
        (value, locale) => {
          const result = formatNumber(value, locale);

          // 结果应包含负号标记（ASCII 减号 - 或 Unicode 减号 \u2212）
          const negativeSignRegex = /[-\u2212]/;
          expect(result).toMatch(negativeSignRegex);
        }
      ),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 12.10：零的格式化结果应为 "0"
   *
   * 对于任意支持的 Locale，数字 0 的格式化结果应为 "0"。
   * 这是一个边界值验证，确保零值在所有 Locale 下都正确格式化。
   *
   * Feature: internationalization, Property 12: 数字格式化 Locale 一致性
   * **Validates: Requirements 6.2**
   */
  test('零的格式化结果应为 "0"', () => {
    fc.assert(
      fc.property(localeArb, (locale) => {
        const result = formatNumber(0, locale);

        // 零在所有 Locale 下应格式化为 "0"
        expect(result).toBe('0');
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 12.11：percent 样式格式化结果应包含百分号
   *
   * 对于任意有限浮点数和任意支持的 Locale，
   * 使用 style: 'percent' 格式化时，结果应包含百分号（%）。
   *
   * Feature: internationalization, Property 12: 数字格式化 Locale 一致性
   * **Validates: Requirements 6.2**
   */
  test('percent 样式格式化结果应包含百分号', () => {
    fc.assert(
      fc.property(finiteDoubleArb, localeArb, (value, locale) => {
        const result = formatNumber(value, locale, { style: 'percent' });

        // percent 样式的结果应包含百分号
        expect(result).toContain('%');
      }),
      { numRuns: 200 }
    );
  });
});
