/**
 * 国际化工具函数属性测试
 *
 * 使用 fast-check 进行属性测试，验证语言检测匹配逻辑的正确性。
 *
 * Feature: internationalization, Property 4: 语言检测匹配
 * **Validates: Requirements 3.1, 3.2**
 *
 * Property 4 定义：
 * *For any* 支持的 Locale 值作为浏览器 Accept-Language，
 * Locale_Detector 应返回该 Locale。
 */

import * as fc from 'fast-check';
import {
  resolveLocale,
  resolveLocaleFromAcceptLanguage,
  parseAcceptLanguage,
} from '@/lib/i18n-utils';
import { routing } from '@/i18n/routing';

/** 从路由配置中获取支持的 Locale 列表和默认 Locale */
const SUPPORTED_LOCALES = routing.locales as readonly string[];
const DEFAULT_LOCALE = routing.defaultLocale;

/**
 * 自定义 Arbitrary：生成支持的 Locale 值
 *
 * 从路由配置中定义的 locales 列表中随机选取一个 Locale。
 * 这确保生成的值始终是系统实际支持的语言标识符。
 */
const supportedLocaleArb = fc.constantFrom(...SUPPORTED_LOCALES);

/**
 * 自定义 Arbitrary：生成有效的质量因子（q 值）
 *
 * 质量因子范围为 0.1 到 1.0（排除 0 以确保语言不被忽略），
 * 精度为一位小数，符合 HTTP Accept-Language 规范。
 */
const qualityArb = fc.integer({ min: 1, max: 10 }).map((n) => n / 10);

/**
 * 自定义 Arbitrary：生成包含指定 Locale 的 Accept-Language 头部
 *
 * 生成策略：
 * 1. 将目标 Locale 放在头部中，赋予最高质量因子（1.0，即无 q 参数）
 * 2. 可选地在其后追加其他随机语言条目（质量因子较低）
 *
 * 这确保目标 Locale 始终是 Accept-Language 中优先级最高的语言。
 */
function acceptLanguageWithLocaleArb(locale: string) {
  // 生成 0-3 个额外的随机语言标签作为低优先级条目
  const extraEntriesArb = fc.array(
    fc.tuple(
      fc.stringMatching(/^[a-z]{2}(-[A-Z]{2})?$/),
      qualityArb
    ),
    { minLength: 0, maxLength: 3 }
  );

  return extraEntriesArb.map((extras) => {
    // 目标 Locale 放在最前面，质量因子为 1.0（省略 q 参数）
    const parts = [locale];

    // 追加额外的语言条目，质量因子递减
    for (const [lang, q] of extras) {
      // 确保额外条目不与目标 Locale 相同
      if (lang.toLowerCase() !== locale.toLowerCase()) {
        parts.push(`${lang};q=${q.toFixed(1)}`);
      }
    }

    return parts.join(',');
  });
}

describe('Property 4: 语言检测匹配', () => {
  /**
   * 属性测试 4.1：resolveLocale 精确匹配支持的 Locale
   *
   * 对于任意支持的 Locale 值，直接传入 resolveLocale 函数，
   * 应精确返回该 Locale（不回退到默认值）。
   *
   * 这验证了 Locale_Detector 的核心匹配逻辑：
   * 当浏览器语言与支持的 Locale 完全匹配时，应选择该 Locale。
   *
   * Feature: internationalization, Property 4: 语言检测匹配
   * **Validates: Requirements 3.1, 3.2**
   */
  test('对于任意支持的 Locale，resolveLocale 应精确返回该 Locale', () => {
    fc.assert(
      fc.property(supportedLocaleArb, (locale) => {
        const result = resolveLocale(
          locale,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );
        return result === locale;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 4.2：resolveLocaleFromAcceptLanguage 匹配 Accept-Language 中的支持 Locale
   *
   * 对于任意支持的 Locale 值构造为 Accept-Language 头部（最高优先级），
   * resolveLocaleFromAcceptLanguage 应返回该 Locale。
   *
   * 这验证了完整的语言检测流程：
   * 解析 Accept-Language → 匹配支持的 Locale → 返回匹配结果。
   *
   * Feature: internationalization, Property 4: 语言检测匹配
   * **Validates: Requirements 3.1, 3.2**
   */
  test('对于任意支持的 Locale 作为 Accept-Language，应返回该 Locale', () => {
    fc.assert(
      fc.property(
        supportedLocaleArb.chain((locale) =>
          acceptLanguageWithLocaleArb(locale).map((header) => ({
            locale,
            header,
          }))
        ),
        ({ locale, header }) => {
          const result = resolveLocaleFromAcceptLanguage(
            header,
            [...SUPPORTED_LOCALES],
            DEFAULT_LOCALE
          );
          return result === locale;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 4.3：单独的支持 Locale 作为 Accept-Language 头部
   *
   * 对于任意支持的 Locale 值，直接作为 Accept-Language 头部（无额外条目），
   * resolveLocaleFromAcceptLanguage 应返回该 Locale。
   *
   * 这是最简单的场景：Accept-Language 头部只包含一个语言标识符。
   *
   * Feature: internationalization, Property 4: 语言检测匹配
   * **Validates: Requirements 3.1, 3.2**
   */
  test('单独的支持 Locale 作为 Accept-Language 应精确匹配', () => {
    fc.assert(
      fc.property(supportedLocaleArb, (locale) => {
        const result = resolveLocaleFromAcceptLanguage(
          locale,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );
        return result === locale;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 4.4：大小写不敏感匹配
   *
   * 对于任意支持的 Locale 值，无论大小写如何变化（全大写、全小写），
   * resolveLocale 应返回原始的 Locale 值。
   *
   * 这验证了语言检测的健壮性：浏览器可能发送不同大小写的语言标识符。
   *
   * Feature: internationalization, Property 4: 语言检测匹配
   * **Validates: Requirements 3.1, 3.2**
   */
  test('大小写不敏感：任意支持的 Locale 的大小写变体应匹配', () => {
    // 生成大小写变体的 Arbitrary
    const caseVariantArb = fc.tuple(
      supportedLocaleArb,
      fc.constantFrom('upper', 'lower', 'original')
    ).map(([locale, caseType]) => {
      switch (caseType) {
        case 'upper':
          return { original: locale, variant: locale.toUpperCase() };
        case 'lower':
          return { original: locale, variant: locale.toLowerCase() };
        default:
          return { original: locale, variant: locale };
      }
    });

    fc.assert(
      fc.property(caseVariantArb, ({ original, variant }) => {
        const result = resolveLocale(
          variant,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );
        return result === original;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 4.5：parseAcceptLanguage 正确解析支持的 Locale
   *
   * 对于任意支持的 Locale 值构造的 Accept-Language 头部，
   * parseAcceptLanguage 解析结果的第一个条目应包含该 Locale。
   *
   * 这验证了 Accept-Language 解析器能正确提取语言标识符。
   *
   * Feature: internationalization, Property 4: 语言检测匹配
   * **Validates: Requirements 3.1, 3.2**
   */
  test('parseAcceptLanguage 应将支持的 Locale 解析为最高优先级条目', () => {
    fc.assert(
      fc.property(supportedLocaleArb, (locale) => {
        const entries = parseAcceptLanguage(locale);
        // 解析结果应至少包含一个条目
        if (entries.length === 0) return false;
        // 第一个条目应为该 Locale
        return entries[0].locale === locale;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 4.6：resolveLocale 返回值始终在支持列表中
   *
   * 对于任意支持的 Locale 值，resolveLocale 的返回值
   * 必须是支持的 Locale 列表中的一个成员。
   *
   * 这是一个不变量属性：无论输入什么，输出必须是有效的 Locale。
   *
   * Feature: internationalization, Property 4: 语言检测匹配
   * **Validates: Requirements 3.1, 3.2**
   */
  test('resolveLocale 返回值始终在支持的 Locale 列表中', () => {
    fc.assert(
      fc.property(supportedLocaleArb, (locale) => {
        const result = resolveLocale(
          locale,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );
        return SUPPORTED_LOCALES.includes(result);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 4.7：带质量因子的 Accept-Language 匹配
   *
   * 对于任意支持的 Locale 值，即使带有质量因子 q=1.0，
   * resolveLocaleFromAcceptLanguage 也应正确匹配。
   *
   * Feature: internationalization, Property 4: 语言检测匹配
   * **Validates: Requirements 3.1, 3.2**
   */
  test('带质量因子 q=1.0 的支持 Locale 应正确匹配', () => {
    fc.assert(
      fc.property(supportedLocaleArb, (locale) => {
        const header = `${locale};q=1.0`;
        const result = resolveLocaleFromAcceptLanguage(
          header,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );
        return result === locale;
      }),
      { numRuns: 100 }
    );
  });
});

/**
 * Property 5: 不支持语言的回退
 *
 * Feature: internationalization, Property 5: 不支持语言的回退
 * **Validates: Requirements 3.3**
 *
 * Property 5 定义：
 * *For any* 不在支持列表中的语言标识符，
 * Locale_Detector 应回退到默认 Locale（zh-CN）。
 *
 * 测试策略：
 * 使用 fast-check 生成不在支持列表（zh-CN、en）中的语言标识符，
 * 验证 resolveLocale 和 resolveLocaleFromAcceptLanguage 均回退到默认 Locale。
 *
 * 生成器设计：
 * 1. 从已知的非支持语言列表中随机选取（如 fr、de、ja、ko 等）
 * 2. 生成符合 BCP 47 格式的随机语言标签，并过滤掉支持的 Locale
 * 3. 生成包含非支持语言的 Accept-Language 头部
 */
describe('Property 5: 不支持语言的回退', () => {
  /**
   * 自定义 Arbitrary：从已知的非支持语言列表中选取
   *
   * 这些语言标识符都不在支持列表 ['zh-CN', 'en'] 中，
   * 涵盖了常见的语言代码和区域变体。
   */
  const knownUnsupportedLocaleArb = fc.constantFrom(
    'fr',       // 法语
    'de',       // 德语
    'ja',       // 日语
    'ko',       // 韩语
    'es',       // 西班牙语
    'pt',       // 葡萄牙语
    'ru',       // 俄语
    'ar',       // 阿拉伯语
    'it',       // 意大利语
    'nl',       // 荷兰语
    'sv',       // 瑞典语
    'pl',       // 波兰语
    'tr',       // 土耳其语
    'th',       // 泰语
    'vi',       // 越南语
    'fr-FR',    // 法语（法国）
    'de-DE',    // 德语（德国）
    'ja-JP',    // 日语（日本）
    'ko-KR',    // 韩语（韩国）
    'es-ES',    // 西班牙语（西班牙）
    'pt-BR',    // 葡萄牙语（巴西）
    'ru-RU',    // 俄语（俄罗斯）
  );

  /**
   * 自定义 Arbitrary：生成符合 BCP 47 格式的随机语言标签
   *
   * 生成格式为 xx 或 xx-YY 的语言标签，然后过滤掉支持的 Locale。
   * 排除规则：
   * - 排除 'zh'（因为 'zh' 会前缀匹配到 'zh-CN'）
   * - 排除 'en'（因为 'en' 是支持的 Locale）
   * - 排除 'zh-cn'（大小写不敏感匹配 'zh-CN'）
   * - 排除以 'en-' 开头的标签（会反向前缀匹配到 'en'）
   */
  const randomUnsupportedLocaleArb = fc
    .stringMatching(/^[a-z]{2}(-[A-Z]{2})?$/)
    .filter((lang) => {
      const lower = lang.toLowerCase();
      // 排除能匹配到支持 Locale 的语言标签
      // 精确匹配
      if (lower === 'zh-cn' || lower === 'en') return false;
      // 前缀匹配：'zh' 会匹配 'zh-CN'
      if (lower === 'zh') return false;
      // 反向前缀匹配：'en-xx' 会匹配 'en'
      if (lower.startsWith('en-')) return false;
      return true;
    });

  /**
   * 自定义 Arbitrary：生成仅包含非支持语言的 Accept-Language 头部
   *
   * 生成 1-4 个非支持语言条目，带有随机质量因子。
   * 确保头部中没有任何能匹配到支持 Locale 的语言。
   */
  const unsupportedAcceptLanguageArb = fc
    .array(
      fc.tuple(
        knownUnsupportedLocaleArb,
        fc.integer({ min: 1, max: 10 }).map((n) => n / 10)
      ),
      { minLength: 1, maxLength: 4 }
    )
    .map((entries) => {
      return entries
        .map(([lang, q], index) =>
          index === 0 ? lang : `${lang};q=${q.toFixed(1)}`
        )
        .join(',');
    });

  /**
   * 属性测试 5.1：resolveLocale 对不支持的语言回退到默认 Locale
   *
   * 对于任意不在支持列表中的语言标识符，
   * resolveLocale 应返回默认 Locale（zh-CN）。
   *
   * Feature: internationalization, Property 5: 不支持语言的回退
   * **Validates: Requirements 3.3**
   */
  test('对于任意不支持的语言标识符，resolveLocale 应回退到默认 Locale（zh-CN）', () => {
    fc.assert(
      fc.property(knownUnsupportedLocaleArb, (unsupportedLocale) => {
        const result = resolveLocale(
          unsupportedLocale,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );
        return result === DEFAULT_LOCALE;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 5.2：resolveLocale 对随机生成的不支持语言回退到默认 Locale
   *
   * 使用随机生成的 BCP 47 格式语言标签（已过滤掉支持的 Locale），
   * 验证 resolveLocale 始终回退到默认 Locale。
   *
   * Feature: internationalization, Property 5: 不支持语言的回退
   * **Validates: Requirements 3.3**
   */
  test('对于随机生成的不支持语言标签，resolveLocale 应回退到默认 Locale（zh-CN）', () => {
    fc.assert(
      fc.property(randomUnsupportedLocaleArb, (unsupportedLocale) => {
        const result = resolveLocale(
          unsupportedLocale,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );
        return result === DEFAULT_LOCALE;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 5.3：resolveLocaleFromAcceptLanguage 对不支持的 Accept-Language 回退到默认 Locale
   *
   * 对于仅包含不支持语言的 Accept-Language 头部，
   * resolveLocaleFromAcceptLanguage 应回退到默认 Locale（zh-CN）。
   *
   * Feature: internationalization, Property 5: 不支持语言的回退
   * **Validates: Requirements 3.3**
   */
  test('对于仅包含不支持语言的 Accept-Language，应回退到默认 Locale（zh-CN）', () => {
    fc.assert(
      fc.property(unsupportedAcceptLanguageArb, (header) => {
        const result = resolveLocaleFromAcceptLanguage(
          header,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );
        return result === DEFAULT_LOCALE;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 5.4：空字符串和无效输入回退到默认 Locale
   *
   * 对于空字符串、纯空白字符串等无效输入，
   * resolveLocale 和 resolveLocaleFromAcceptLanguage 都应回退到默认 Locale。
   *
   * Feature: internationalization, Property 5: 不支持语言的回退
   * **Validates: Requirements 3.3**
   */
  test('空字符串和纯空白输入应回退到默认 Locale（zh-CN）', () => {
    const emptyInputArb = fc.constantFrom('', '  ', '\t', '\n', '  \t\n  ');

    fc.assert(
      fc.property(emptyInputArb, (emptyInput) => {
        const resolveResult = resolveLocale(
          emptyInput,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );
        const acceptLangResult = resolveLocaleFromAcceptLanguage(
          emptyInput,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );
        return resolveResult === DEFAULT_LOCALE && acceptLangResult === DEFAULT_LOCALE;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 5.5：resolveLocale 对不支持语言的返回值始终是默认 Locale
   *
   * 这是一个不变量属性：对于任意不支持的语言标识符，
   * resolveLocale 的返回值必须等于 DEFAULT_LOCALE，
   * 且该值必须在支持的 Locale 列表中。
   *
   * Feature: internationalization, Property 5: 不支持语言的回退
   * **Validates: Requirements 3.3**
   */
  test('不支持语言的回退结果始终等于默认 Locale 且在支持列表中', () => {
    fc.assert(
      fc.property(knownUnsupportedLocaleArb, (unsupportedLocale) => {
        const result = resolveLocale(
          unsupportedLocale,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );
        // 回退结果必须等于默认 Locale
        const isDefault = result === DEFAULT_LOCALE;
        // 回退结果必须在支持列表中
        const isInSupported = SUPPORTED_LOCALES.includes(result);
        return isDefault && isInSupported;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 5.6：多个不支持语言组合的 Accept-Language 仍回退到默认 Locale
   *
   * 对于包含多个不支持语言（不同质量因子）的 Accept-Language 头部，
   * 即使有多个候选语言，只要都不在支持列表中，就应回退到默认 Locale。
   *
   * Feature: internationalization, Property 5: 不支持语言的回退
   * **Validates: Requirements 3.3**
   */
  test('多个不支持语言组合的 Accept-Language 应回退到默认 Locale（zh-CN）', () => {
    // 生成包含 2-5 个不同非支持语言的 Accept-Language 头部
    const multiUnsupportedArb = fc
      .uniqueArray(knownUnsupportedLocaleArb, { minLength: 2, maxLength: 5 })
      .map((locales) => {
        return locales
          .map((lang, index) => {
            const q = (1 - index * 0.1).toFixed(1);
            return index === 0 ? lang : `${lang};q=${q}`;
          })
          .join(',');
      });

    fc.assert(
      fc.property(multiUnsupportedArb, (header) => {
        const result = resolveLocaleFromAcceptLanguage(
          header,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );
        return result === DEFAULT_LOCALE;
      }),
      { numRuns: 100 }
    );
  });
});
