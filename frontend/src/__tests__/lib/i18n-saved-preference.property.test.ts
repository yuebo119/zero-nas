/**
 * 已保存偏好优先级属性测试
 *
 * 使用 fast-check 进行属性测试，验证 Locale_Detector 在用户已保存语言偏好时的优先级行为。
 *
 * Feature: internationalization, Property 6: 已保存偏好优先级
 * **Validates: Requirements 3.4**
 *
 * Property 6 定义：
 * *For any* 已保存的语言偏好和任意浏览器语言，当两者不同时，
 * Locale_Detector 应使用已保存的偏好。
 *
 * 背景说明：
 * 需求 3.4 规定：WHEN 用户已保存语言偏好时，THE Locale_Detector SHALL 优先使用
 * 已保存的偏好而非浏览器语言。
 *
 * resolveLocaleWithSavedPreference 函数实现了完整的优先级逻辑：
 * 1. 如果有已保存的语言偏好（savedLocale），且在支持列表中，直接使用
 * 2. 否则，从浏览器 Accept-Language 头部检测
 * 3. 最后回退到默认 Locale
 *
 * 测试策略：
 * - 生成两个不同的支持 Locale（savedLocale 和 browserLocale）
 * - 验证当 savedLocale 存在时，结果应为 savedLocale 而非 browserLocale
 * - 验证当 savedLocale 为 null 时，回退到浏览器语言检测
 * - 验证当 savedLocale 不在支持列表中时，回退到浏览器语言检测
 *
 * 生成器设计：
 * - 使用 fc.constantFrom(...SUPPORTED_LOCALES) 生成支持的 Locale
 * - 使用 fc.string / fc.stringOf 生成随机的不支持的语言标识符
 * - 使用 chain + filter 确保 savedLocale 和 browserLocale 不同
 */

import * as fc from 'fast-check';
import {
  resolveLocaleWithSavedPreference,
  resolveLocaleFromAcceptLanguage,
} from '@/lib/i18n-utils';
import {
  SUPPORTED_LOCALES,
  DEFAULT_LOCALE,
  type SupportedLocale,
} from '@/stores/localeStore';

// ============================================================
// 常量定义
// ============================================================

/** 支持的 Locale 列表（字符串数组形式，用于传递给工具函数） */
const SUPPORTED_LIST: string[] = [...SUPPORTED_LOCALES];

// ============================================================
// 自定义 Arbitrary 生成器
// ============================================================

/** 从支持的 Locale 列表中随机选择一个 */
const supportedLocaleArb: fc.Arbitrary<SupportedLocale> = fc.constantFrom(
  ...SUPPORTED_LOCALES
);

/**
 * 生成两个不同的支持 Locale
 *
 * 确保 savedLocale 和 browserLocale 始终不同，
 * 这样才能有效验证已保存偏好优先于浏览器语言。
 *
 * 由于 SUPPORTED_LOCALES 只有 'zh-CN' 和 'en' 两个值，
 * 两个不同的 Locale 只有两种组合：
 * - ('zh-CN', 'en')
 * - ('en', 'zh-CN')
 */
const differentSupportedLocalesArb: fc.Arbitrary<{
  savedLocale: SupportedLocale;
  browserLocale: SupportedLocale;
}> = supportedLocaleArb.chain((first) => {
  const remaining = SUPPORTED_LOCALES.filter((l) => l !== first);
  return fc.constantFrom(...remaining).map((second) => ({
    savedLocale: first,
    browserLocale: second,
  }));
});

/**
 * 生成不在支持列表中的语言标识符
 *
 * 生成符合 BCP 47 格式但不在 SUPPORTED_LOCALES 中的语言标识符，
 * 用于测试不支持的浏览器语言场景。
 *
 * 使用预定义的常见不支持语言列表，确保生成的值有效且不在支持列表中。
 */
const unsupportedLocaleArb: fc.Arbitrary<string> = fc.constantFrom(
  'fr',
  'de',
  'ja',
  'ko',
  'es',
  'pt',
  'ru',
  'ar',
  'it',
  'nl',
  'sv',
  'pl',
  'tr',
  'th',
  'vi',
  'fr-FR',
  'de-DE',
  'ja-JP',
  'ko-KR',
  'es-ES'
);

/**
 * 生成随机的 Accept-Language 头部字符串
 *
 * 基于给定的主要语言生成 Accept-Language 头部，
 * 可能包含额外的语言条目和质量因子。
 *
 * @param primaryLocale - 主要语言标识符（质量因子最高）
 */
function _acceptLanguageFromLocale(primaryLocale: string): fc.Arbitrary<string> {
  return fc.constant(primaryLocale);
}

// ============================================================
// 属性测试
// ============================================================

describe('Property 6: 已保存偏好优先级', () => {
  // ============================================================
  // 属性 6.1：当已保存偏好与浏览器语言不同时，应使用已保存偏好
  // ============================================================

  /**
   * 属性测试 6.1：当已保存偏好与浏览器语言不同时，应使用已保存偏好
   *
   * 这是 Property 6 的核心验证。
   * 对于任意两个不同的支持 Locale（savedLocale 和 browserLocale），
   * 当 savedLocale 存在时，resolveLocaleWithSavedPreference 应返回 savedLocale，
   * 而非 browserLocale。
   *
   * Feature: internationalization, Property 6: 已保存偏好优先级
   * **Validates: Requirements 3.4**
   */
  test('对于任意两个不同的支持 Locale，已保存偏好应优先于浏览器语言', () => {
    fc.assert(
      fc.property(
        differentSupportedLocalesArb,
        ({ savedLocale, browserLocale }) => {
          // 调用 resolveLocaleWithSavedPreference，传入已保存偏好和浏览器语言
          const result = resolveLocaleWithSavedPreference(
            savedLocale,
            browserLocale,
            SUPPORTED_LIST,
            DEFAULT_LOCALE
          );

          // 验证结果为已保存偏好，而非浏览器语言
          expect(result).toBe(savedLocale);
          expect(result).not.toBe(browserLocale);
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 6.2：当已保存偏好存在时，浏览器语言不影响结果
  // ============================================================

  /**
   * 属性测试 6.2：当已保存偏好存在时，任意浏览器语言不影响结果
   *
   * 对于任意支持的 savedLocale 和任意不支持的浏览器语言，
   * resolveLocaleWithSavedPreference 应始终返回 savedLocale。
   * 这验证了即使浏览器语言是不支持的语言，已保存偏好仍然优先。
   *
   * Feature: internationalization, Property 6: 已保存偏好优先级
   * **Validates: Requirements 3.4**
   */
  test('当已保存偏好存在时，不支持的浏览器语言不影响结果', () => {
    fc.assert(
      fc.property(
        supportedLocaleArb,
        unsupportedLocaleArb,
        (savedLocale, browserLocale) => {
          const result = resolveLocaleWithSavedPreference(
            savedLocale,
            browserLocale,
            SUPPORTED_LIST,
            DEFAULT_LOCALE
          );

          // 验证结果为已保存偏好
          expect(result).toBe(savedLocale);
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 6.3：当已保存偏好为 null 时，应回退到浏览器语言检测
  // ============================================================

  /**
   * 属性测试 6.3：当已保存偏好为 null 时，应回退到浏览器语言检测
   *
   * 对于任意支持的浏览器语言，当 savedLocale 为 null 时，
   * resolveLocaleWithSavedPreference 应回退到浏览器语言检测逻辑，
   * 返回与 resolveLocaleFromAcceptLanguage 相同的结果。
   *
   * Feature: internationalization, Property 6: 已保存偏好优先级
   * **Validates: Requirements 3.4**
   */
  test('当已保存偏好为 null 时，应回退到浏览器语言检测', () => {
    fc.assert(
      fc.property(supportedLocaleArb, (browserLocale) => {
        const result = resolveLocaleWithSavedPreference(
          null,
          browserLocale,
          SUPPORTED_LIST,
          DEFAULT_LOCALE
        );

        // 验证结果与直接使用浏览器语言检测的结果一致
        const expectedFromBrowser = resolveLocaleFromAcceptLanguage(
          browserLocale,
          SUPPORTED_LIST,
          DEFAULT_LOCALE
        );
        expect(result).toBe(expectedFromBrowser);
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 6.4：已保存偏好的结果始终是支持的 Locale
  // ============================================================

  /**
   * 属性测试 6.4：已保存偏好的结果始终是支持的 Locale
   *
   * 对于任意两个不同的支持 Locale，resolveLocaleWithSavedPreference 的返回值
   * 应始终是 SUPPORTED_LOCALES 中的一个有效值。
   * 这验证了函数不会返回无效的 Locale。
   *
   * Feature: internationalization, Property 6: 已保存偏好优先级
   * **Validates: Requirements 3.4**
   */
  test('已保存偏好的解析结果始终是支持的 Locale', () => {
    fc.assert(
      fc.property(
        differentSupportedLocalesArb,
        ({ savedLocale, browserLocale }) => {
          const result = resolveLocaleWithSavedPreference(
            savedLocale,
            browserLocale,
            SUPPORTED_LIST,
            DEFAULT_LOCALE
          );

          // 验证结果在支持的 Locale 列表中
          expect(SUPPORTED_LIST).toContain(result);
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 6.5：已保存偏好不在支持列表中时，应回退到浏览器语言
  // ============================================================

  /**
   * 属性测试 6.5：已保存偏好不在支持列表中时，应回退到浏览器语言检测
   *
   * 对于任意不支持的 savedLocale 和任意支持的浏览器语言，
   * resolveLocaleWithSavedPreference 应忽略无效的已保存偏好，
   * 回退到浏览器语言检测逻辑。
   *
   * Feature: internationalization, Property 6: 已保存偏好优先级
   * **Validates: Requirements 3.4**
   */
  test('已保存偏好不在支持列表中时，应回退到浏览器语言检测', () => {
    fc.assert(
      fc.property(
        unsupportedLocaleArb,
        supportedLocaleArb,
        (unsupportedSaved, browserLocale) => {
          const result = resolveLocaleWithSavedPreference(
            unsupportedSaved,
            browserLocale,
            SUPPORTED_LIST,
            DEFAULT_LOCALE
          );

          // 验证结果与直接使用浏览器语言检测的结果一致
          const expectedFromBrowser = resolveLocaleFromAcceptLanguage(
            browserLocale,
            SUPPORTED_LIST,
            DEFAULT_LOCALE
          );
          expect(result).toBe(expectedFromBrowser);
        }
      ),
      { numRuns: 100 }
    );
  });


  // ============================================================
  // 属性 6.6：已保存偏好为空字符串时，应回退到浏览器语言检测
  // ============================================================

  /**
   * 属性测试 6.6：已保存偏好为空字符串时，应回退到浏览器语言检测
   *
   * 对于任意支持的浏览器语言，当 savedLocale 为空字符串或仅包含空白字符时，
   * resolveLocaleWithSavedPreference 应视为无保存偏好，
   * 回退到浏览器语言检测逻辑。
   *
   * Feature: internationalization, Property 6: 已保存偏好优先级
   * **Validates: Requirements 3.4**
   */
  test('已保存偏好为空字符串时，应回退到浏览器语言检测', () => {
    // 生成空字符串或仅包含空白字符的字符串
    const emptyOrWhitespaceArb: fc.Arbitrary<string> = fc.constantFrom(
      '',
      ' ',
      '  ',
      '\t',
      '\n',
      ' \t\n '
    );

    fc.assert(
      fc.property(
        emptyOrWhitespaceArb,
        supportedLocaleArb,
        (emptySaved, browserLocale) => {
          const result = resolveLocaleWithSavedPreference(
            emptySaved,
            browserLocale,
            SUPPORTED_LIST,
            DEFAULT_LOCALE
          );

          // 验证结果与直接使用浏览器语言检测的结果一致
          const expectedFromBrowser = resolveLocaleFromAcceptLanguage(
            browserLocale,
            SUPPORTED_LIST,
            DEFAULT_LOCALE
          );
          expect(result).toBe(expectedFromBrowser);
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 6.7：已保存偏好的幂等性
  // ============================================================

  /**
   * 属性测试 6.7：相同输入多次调用应返回相同结果（纯函数幂等性）
   *
   * 对于任意两个不同的支持 Locale，多次调用 resolveLocaleWithSavedPreference
   * 使用相同的参数应始终返回相同的结果。
   * 这验证了函数是纯函数，没有副作用或隐藏状态。
   *
   * Feature: internationalization, Property 6: 已保存偏好优先级
   * **Validates: Requirements 3.4**
   */
  test('相同输入多次调用应返回相同结果（纯函数幂等性）', () => {
    fc.assert(
      fc.property(
        differentSupportedLocalesArb,
        fc.integer({ min: 2, max: 10 }),
        ({ savedLocale, browserLocale }, repeatCount) => {
          const results: string[] = [];

          // 多次调用相同参数
          for (let i = 0; i < repeatCount; i++) {
            results.push(
              resolveLocaleWithSavedPreference(
                savedLocale,
                browserLocale,
                SUPPORTED_LIST,
                DEFAULT_LOCALE
              )
            );
          }

          // 验证所有结果一致
          const firstResult = results[0];
          for (const result of results) {
            expect(result).toBe(firstResult);
          }

          // 验证结果为已保存偏好
          expect(firstResult).toBe(savedLocale);
        }
      ),
      { numRuns: 100 }
    );
  });
});
