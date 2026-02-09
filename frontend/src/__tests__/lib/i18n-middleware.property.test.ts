/**
 * 国际化中间件路由重定向属性测试
 *
 * 使用 fast-check 进行属性测试，验证中间件路由重定向逻辑的正确性。
 * 由于 next-intl 的中间件依赖 Next.js 的 Request/Response 对象，
 * 在 jsdom 测试环境中不可用，因此测试基于可测试的纯函数 resolveLocalePath。
 *
 * Feature: internationalization, Property 17: 中间件路由重定向
 * **Validates: Requirements 8.2, 8.4**
 *
 * Property 17 定义：
 * *For any* 无效或缺失的 Locale 前缀和任意路径，
 * Locale_Middleware 应重定向到包含正确 Locale 前缀的路径。
 *
 * 路由策略（localePrefix: 'as-needed'）：
 * - 默认语言（zh-CN）：不显示前缀，如 /files
 * - 其他语言（en）：显示前缀，如 /en/files
 * - 无效前缀（如 /fr/files）：重定向到去掉前缀的路径 /files（使用默认 Locale）
 * - 缺失前缀（如 /files）：不需要重定向，使用默认 Locale
 */

import * as fc from 'fast-check';
import { resolveLocalePath } from '@/lib/i18n-utils';
import { routing } from '@/i18n/routing';

/** 从路由配置中获取支持的 Locale 列表和默认 Locale */
const SUPPORTED_LOCALES = routing.locales as readonly string[];
const DEFAULT_LOCALE = routing.defaultLocale;

/**
 * 自定义 Arbitrary：生成有效的 URL 路径段
 *
 * 生成不包含斜杠、不为空、不像 Locale 前缀的路径段。
 * 用于构造测试路径，如 /files、/settings/profile 等。
 */
const pathSegmentArb = fc.constantFrom(
  'files',
  'settings',
  'dashboard',
  'media',
  'login',
  'register',
  'users',
  'docker',
  'backup',
  'storage',
  'security',
  'audit',
  'share',
  'profile',
  'documents',
  'reports',
  'images',
  'videos',
  'music',
  'downloads'
);

/**
 * 自定义 Arbitrary：生成 1-3 段的路径
 *
 * 生成如 /files、/settings/profile、/files/documents/reports 等路径。
 */
const validPathArb = fc
  .array(pathSegmentArb, { minLength: 1, maxLength: 3 })
  .map((segments) => `/${segments.join('/')}`);

/**
 * 自定义 Arbitrary：生成无效的 Locale 前缀
 *
 * 这些前缀符合 BCP 47 格式但不在支持列表中，
 * 中间件应将其识别为无效前缀并重定向。
 */
const invalidLocaleArb = fc.constantFrom(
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
 * 自定义 Arbitrary：生成支持的 Locale
 */
const supportedLocaleArb = fc.constantFrom(...SUPPORTED_LOCALES);

describe('Property 17: 中间件路由重定向', () => {
  /**
   * 属性测试 17.1：无效 Locale 前缀应触发重定向
   *
   * 对于任意无效的 Locale 前缀和任意路径，
   * resolveLocalePath 应返回 shouldRedirect: true，
   * 且重定向路径应去掉无效前缀。
   *
   * 这验证了 Requirements 8.4：
   * IF URL 中的语言前缀无效，THEN THE Locale_Middleware SHALL 重定向到默认 Locale 的对应路径
   *
   * Feature: internationalization, Property 17: 中间件路由重定向
   * **Validates: Requirements 8.2, 8.4**
   */
  test('无效 Locale 前缀应触发重定向到去掉前缀的路径', () => {
    fc.assert(
      fc.property(
        invalidLocaleArb,
        validPathArb,
        (invalidLocale, path) => {
          const fullPath = `/${invalidLocale}${path}`;
          const result = resolveLocalePath(
            fullPath,
            [...SUPPORTED_LOCALES],
            DEFAULT_LOCALE
          );

          // 应触发重定向
          expect(result.shouldRedirect).toBe(true);
          // 重定向路径应为去掉无效前缀后的路径
          expect(result.redirectPath).toBe(path);
          // 解析出的 Locale 应为默认 Locale
          expect(result.resolvedLocale).toBe(DEFAULT_LOCALE);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 17.2：缺失 Locale 前缀的路径不需要重定向
   *
   * 对于任意不带 Locale 前缀的路径（如 /files、/settings），
   * 在 as-needed 策略下，默认 Locale 不需要前缀，
   * 因此不需要重定向。
   *
   * 这验证了 Requirements 8.2：
   * WHEN 用户访问不带语言前缀的 URL 时，THE Locale_Middleware SHALL 根据语言检测结果重定向到带前缀的 URL
   * 注意：在 as-needed 策略下，默认语言不需要前缀，所以不需要重定向
   *
   * Feature: internationalization, Property 17: 中间件路由重定向
   * **Validates: Requirements 8.2, 8.4**
   */
  test('缺失 Locale 前缀的路径使用默认 Locale，不需要重定向', () => {
    fc.assert(
      fc.property(validPathArb, (path) => {
        const result = resolveLocalePath(
          path,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );

        // 不需要重定向（as-needed 策略下默认语言不需要前缀）
        expect(result.shouldRedirect).toBe(false);
        // 解析出的 Locale 应为默认 Locale
        expect(result.resolvedLocale).toBe(DEFAULT_LOCALE);
        // 路径保持不变
        expect(result.redirectPath).toBe(path);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 17.3：默认 Locale 前缀应触发重定向（去掉前缀）
   *
   * 对于任意带默认 Locale（zh-CN）前缀的路径，
   * 在 as-needed 策略下应重定向到去掉前缀的路径。
   *
   * 例如：/zh-CN/files → /files
   *
   * Feature: internationalization, Property 17: 中间件路由重定向
   * **Validates: Requirements 8.2, 8.4**
   */
  test('默认 Locale 前缀应触发重定向到去掉前缀的路径', () => {
    fc.assert(
      fc.property(validPathArb, (path) => {
        const fullPath = `/${DEFAULT_LOCALE}${path}`;
        const result = resolveLocalePath(
          fullPath,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );

        // 应触发重定向（默认 Locale 不需要前缀）
        expect(result.shouldRedirect).toBe(true);
        // 重定向路径应为去掉默认 Locale 前缀后的路径
        expect(result.redirectPath).toBe(path);
        // 解析出的 Locale 应为默认 Locale
        expect(result.resolvedLocale).toBe(DEFAULT_LOCALE);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 17.4：无效前缀重定向后的路径不包含无效 Locale
   *
   * 对于任意无效 Locale 前缀，重定向后的路径不应包含该无效前缀。
   * 这是一个安全性属性：确保无效 Locale 不会泄漏到最终路径中。
   *
   * Feature: internationalization, Property 17: 中间件路由重定向
   * **Validates: Requirements 8.2, 8.4**
   */
  test('无效前缀重定向后的路径不包含该无效 Locale', () => {
    fc.assert(
      fc.property(
        invalidLocaleArb,
        validPathArb,
        (invalidLocale, path) => {
          const fullPath = `/${invalidLocale}${path}`;
          const result = resolveLocalePath(
            fullPath,
            [...SUPPORTED_LOCALES],
            DEFAULT_LOCALE
          );

          // 重定向路径不应以无效 Locale 开头
          const redirectSegments = result.redirectPath.split('/').filter(Boolean);
          if (redirectSegments.length > 0) {
            expect(redirectSegments[0].toLowerCase()).not.toBe(
              invalidLocale.toLowerCase()
            );
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 17.5：resolvedLocale 始终在支持列表中或为默认 Locale
   *
   * 对于任意路径（无论前缀是否有效），
   * resolveLocalePath 返回的 resolvedLocale 必须是支持的 Locale 之一。
   * 这是一个不变量属性：确保系统不会产生无效的 Locale。
   *
   * Feature: internationalization, Property 17: 中间件路由重定向
   * **Validates: Requirements 8.2, 8.4**
   */
  test('resolvedLocale 始终在支持的 Locale 列表中', () => {
    // 混合生成各种路径：无前缀、有效前缀、无效前缀
    const anyPathArb = fc.oneof(
      // 无前缀路径
      validPathArb,
      // 有效 Locale 前缀路径
      fc.tuple(supportedLocaleArb, validPathArb).map(
        ([locale, path]) => `/${locale}${path}`
      ),
      // 无效 Locale 前缀路径
      fc.tuple(invalidLocaleArb, validPathArb).map(
        ([locale, path]) => `/${locale}${path}`
      )
    );

    fc.assert(
      fc.property(anyPathArb, (path) => {
        const result = resolveLocalePath(
          path,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );

        // resolvedLocale 必须在支持列表中
        expect(SUPPORTED_LOCALES).toContain(result.resolvedLocale);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 17.6：重定向路径始终以 / 开头
   *
   * 对于任意输入路径，resolveLocalePath 返回的 redirectPath
   * 必须以 / 开头，确保路径格式的一致性。
   *
   * Feature: internationalization, Property 17: 中间件路由重定向
   * **Validates: Requirements 8.2, 8.4**
   */
  test('重定向路径始终以 / 开头', () => {
    const anyPathArb = fc.oneof(
      validPathArb,
      fc.tuple(supportedLocaleArb, validPathArb).map(
        ([locale, path]) => `/${locale}${path}`
      ),
      fc.tuple(invalidLocaleArb, validPathArb).map(
        ([locale, path]) => `/${locale}${path}`
      ),
      // 根路径
      fc.constant('/')
    );

    fc.assert(
      fc.property(anyPathArb, (path) => {
        const result = resolveLocalePath(
          path,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );

        expect(result.redirectPath.startsWith('/')).toBe(true);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 17.7：无效前缀重定向保留原始路径内容
   *
   * 对于任意无效 Locale 前缀和路径，重定向后的路径
   * 应保留原始路径中除无效前缀外的所有段。
   *
   * 例如：/fr/files/documents → /files/documents
   *
   * Feature: internationalization, Property 17: 中间件路由重定向
   * **Validates: Requirements 8.2, 8.4**
   */
  test('无效前缀重定向应保留原始路径的其余部分', () => {
    fc.assert(
      fc.property(
        invalidLocaleArb,
        validPathArb,
        (invalidLocale, path) => {
          const fullPath = `/${invalidLocale}${path}`;
          const result = resolveLocalePath(
            fullPath,
            [...SUPPORTED_LOCALES],
            DEFAULT_LOCALE
          );

          // 重定向路径应等于原始路径（去掉无效前缀后的部分）
          expect(result.redirectPath).toBe(path);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 17.8：根路径不需要重定向
   *
   * 根路径 / 没有 Locale 前缀，在 as-needed 策略下
   * 使用默认 Locale，不需要重定向。
   *
   * Feature: internationalization, Property 17: 中间件路由重定向
   * **Validates: Requirements 8.2, 8.4**
   */
  test('根路径不需要重定向，使用默认 Locale', () => {
    const result = resolveLocalePath(
      '/',
      [...SUPPORTED_LOCALES],
      DEFAULT_LOCALE
    );

    expect(result.shouldRedirect).toBe(false);
    expect(result.redirectPath).toBe('/');
    expect(result.resolvedLocale).toBe(DEFAULT_LOCALE);
  });
});

/**
 * 国际化有效 Locale 前缀路由属性测试
 *
 * 使用 fast-check 进行属性测试，验证有效 Locale 前缀路由逻辑的正确性。
 * 基于可测试的纯函数 resolveLocalePath 进行验证。
 *
 * Feature: internationalization, Property 18: 有效 Locale 前缀路由
 * **Validates: Requirements 8.1, 8.3**
 *
 * Property 18 定义：
 * *For any* 支持的 Locale 和任意有效路径，
 * 带该 Locale 前缀的 URL 应正确路由且使用该 Locale。
 *
 * 路由策略（localePrefix: 'as-needed'）：
 * - 非默认 Locale（en）：带前缀的路径正确路由，不需要重定向
 * - 默认 Locale（zh-CN）：带前缀的路径会重定向到去掉前缀的路径，但 resolvedLocale 仍为该 Locale
 * - 核心不变量：resolvedLocale 始终等于路径中的 Locale 前缀
 */
describe('Property 18: 有效 Locale 前缀路由', () => {
  /**
   * 自定义 Arbitrary：生成有效的 URL 路径段（与 Property 17 一致）
   */
  const pathSegmentArb18 = fc.constantFrom(
    'files',
    'settings',
    'dashboard',
    'media',
    'login',
    'register',
    'users',
    'docker',
    'backup',
    'storage',
    'security',
    'audit',
    'share',
    'profile',
    'documents',
    'reports',
    'images',
    'videos',
    'music',
    'downloads'
  );

  /**
   * 自定义 Arbitrary：生成 1-3 段的有效路径
   */
  const validPathArb18 = fc
    .array(pathSegmentArb18, { minLength: 1, maxLength: 3 })
    .map((segments) => `/${segments.join('/')}`);

  /**
   * 自定义 Arbitrary：生成支持的 Locale
   */
  const supportedLocaleArb18 = fc.constantFrom(...SUPPORTED_LOCALES);

  /**
   * 自定义 Arbitrary：生成非默认的支持 Locale
   *
   * 过滤掉默认 Locale（zh-CN），仅保留其他支持的 Locale（如 en）。
   * 用于测试非默认 Locale 前缀的路由行为。
   */
  const nonDefaultLocaleArb = fc.constantFrom(
    ...SUPPORTED_LOCALES.filter((l) => l !== DEFAULT_LOCALE)
  );

  /**
   * 属性测试 18.1：有效 Locale 前缀的 resolvedLocale 等于该 Locale
   *
   * 对于任意支持的 Locale 和任意有效路径，
   * 带该 Locale 前缀的 URL 解析后的 resolvedLocale 应等于该 Locale。
   * 这是 Property 18 的核心不变量。
   *
   * 这验证了 Requirements 8.1 和 8.3：
   * - THE Locale_Middleware SHALL 支持 URL 路由中的语言前缀
   * - WHEN 用户访问带有效语言前缀的 URL 时，THE Locale_Middleware SHALL 使用该前缀指定的 Locale
   *
   * Feature: internationalization, Property 18: 有效 Locale 前缀路由
   * **Validates: Requirements 8.1, 8.3**
   */
  test('有效 Locale 前缀的 resolvedLocale 应等于路径中的 Locale', () => {
    fc.assert(
      fc.property(
        supportedLocaleArb18,
        validPathArb18,
        (locale, path) => {
          const fullPath = `/${locale}${path}`;
          const result = resolveLocalePath(
            fullPath,
            [...SUPPORTED_LOCALES],
            DEFAULT_LOCALE
          );

          // 核心验证：resolvedLocale 必须等于路径中的 Locale 前缀
          expect(result.resolvedLocale).toBe(locale);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 18.2：非默认 Locale 前缀路径不需要重定向
   *
   * 对于任意非默认的支持 Locale（如 en）和任意有效路径，
   * 带该 Locale 前缀的 URL 应正确路由，不需要重定向。
   * 在 as-needed 策略下，非默认 Locale 必须显示前缀。
   *
   * Feature: internationalization, Property 18: 有效 Locale 前缀路由
   * **Validates: Requirements 8.1, 8.3**
   */
  test('非默认 Locale 前缀路径不需要重定向', () => {
    fc.assert(
      fc.property(
        nonDefaultLocaleArb,
        validPathArb18,
        (locale, path) => {
          const fullPath = `/${locale}${path}`;
          const result = resolveLocalePath(
            fullPath,
            [...SUPPORTED_LOCALES],
            DEFAULT_LOCALE
          );

          // 非默认 Locale 前缀不需要重定向
          expect(result.shouldRedirect).toBe(false);
          // resolvedLocale 等于路径中的 Locale
          expect(result.resolvedLocale).toBe(locale);
          // 路径保持不变
          expect(result.redirectPath).toBe(fullPath);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 18.3：默认 Locale 前缀路径在 as-needed 策略下重定向
   *
   * 对于任意有效路径，带默认 Locale（zh-CN）前缀的 URL
   * 在 as-needed 策略下应重定向到去掉前缀的路径，
   * 但 resolvedLocale 仍为默认 Locale。
   *
   * 例如：/zh-CN/files → 重定向到 /files，resolvedLocale = 'zh-CN'
   *
   * Feature: internationalization, Property 18: 有效 Locale 前缀路由
   * **Validates: Requirements 8.1, 8.3**
   */
  test('默认 Locale 前缀路径重定向但 resolvedLocale 正确', () => {
    fc.assert(
      fc.property(validPathArb18, (path) => {
        const fullPath = `/${DEFAULT_LOCALE}${path}`;
        const result = resolveLocalePath(
          fullPath,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );

        // 默认 Locale 前缀在 as-needed 策略下需要重定向
        expect(result.shouldRedirect).toBe(true);
        // resolvedLocale 仍为默认 Locale
        expect(result.resolvedLocale).toBe(DEFAULT_LOCALE);
        // 重定向路径为去掉默认 Locale 前缀后的路径
        expect(result.redirectPath).toBe(path);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 18.4：有效 Locale 前缀路径保留原始路径内容
   *
   * 对于任意非默认 Locale 和任意有效路径，
   * 带该 Locale 前缀的 URL 解析后的 redirectPath 应保留完整路径（包含前缀）。
   * 这确保路由不会丢失或修改路径中的任何段。
   *
   * Feature: internationalization, Property 18: 有效 Locale 前缀路由
   * **Validates: Requirements 8.1, 8.3**
   */
  test('非默认 Locale 前缀路径保留完整路径内容', () => {
    fc.assert(
      fc.property(
        nonDefaultLocaleArb,
        validPathArb18,
        (locale, path) => {
          const fullPath = `/${locale}${path}`;
          const result = resolveLocalePath(
            fullPath,
            [...SUPPORTED_LOCALES],
            DEFAULT_LOCALE
          );

          // 路径应完整保留，包含 Locale 前缀和后续路径段
          expect(result.redirectPath).toBe(fullPath);

          // 验证路径中包含原始路径的所有段
          const originalSegments = path.split('/').filter(Boolean);
          const resultSegments = result.redirectPath.split('/').filter(Boolean);
          // 结果路径的第一段应为 Locale
          expect(resultSegments[0]).toBe(locale);
          // 后续段应与原始路径一致
          expect(resultSegments.slice(1)).toEqual(originalSegments);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 18.5：所有支持的 Locale 前缀都被正确识别
   *
   * 对于任意支持的 Locale 和任意有效路径，
   * resolveLocalePath 不应将有效 Locale 前缀误判为无效前缀。
   * 即：有效 Locale 前缀不应导致 resolvedLocale 回退到默认 Locale
   * （除非该 Locale 本身就是默认 Locale）。
   *
   * Feature: internationalization, Property 18: 有效 Locale 前缀路由
   * **Validates: Requirements 8.1, 8.3**
   */
  test('有效 Locale 前缀不会被误判为无效前缀', () => {
    fc.assert(
      fc.property(
        supportedLocaleArb18,
        validPathArb18,
        (locale, path) => {
          const fullPath = `/${locale}${path}`;
          const result = resolveLocalePath(
            fullPath,
            [...SUPPORTED_LOCALES],
            DEFAULT_LOCALE
          );

          // resolvedLocale 必须精确等于输入的 Locale，不会回退到其他 Locale
          expect(result.resolvedLocale).toBe(locale);

          // 如果是非默认 Locale，不应触发重定向
          if (locale !== DEFAULT_LOCALE) {
            expect(result.shouldRedirect).toBe(false);
          }
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 18.6：有效 Locale 前缀路由的幂等性
   *
   * 对于任意非默认 Locale 和任意有效路径，
   * 对 resolveLocalePath 的结果再次调用 resolveLocalePath，
   * 应得到相同的结果（幂等性）。
   * 这确保路由解析是稳定的，不会产生无限重定向。
   *
   * Feature: internationalization, Property 18: 有效 Locale 前缀路由
   * **Validates: Requirements 8.1, 8.3**
   */
  test('非默认 Locale 前缀路由解析具有幂等性', () => {
    fc.assert(
      fc.property(
        nonDefaultLocaleArb,
        validPathArb18,
        (locale, path) => {
          const fullPath = `/${locale}${path}`;

          // 第一次解析
          const result1 = resolveLocalePath(
            fullPath,
            [...SUPPORTED_LOCALES],
            DEFAULT_LOCALE
          );

          // 对结果路径再次解析
          const result2 = resolveLocalePath(
            result1.redirectPath,
            [...SUPPORTED_LOCALES],
            DEFAULT_LOCALE
          );

          // 两次解析结果应完全一致
          expect(result2.shouldRedirect).toBe(result1.shouldRedirect);
          expect(result2.redirectPath).toBe(result1.redirectPath);
          expect(result2.resolvedLocale).toBe(result1.resolvedLocale);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 18.7：默认 Locale 前缀重定向后的路径使用默认 Locale 且不再重定向
   *
   * 对于任意有效路径，带默认 Locale 前缀的 URL 重定向后，
   * 对重定向目标路径再次解析应不再需要重定向。
   * 这确保默认 Locale 的重定向是收敛的，不会产生重定向循环。
   *
   * Feature: internationalization, Property 18: 有效 Locale 前缀路由
   * **Validates: Requirements 8.1, 8.3**
   */
  test('默认 Locale 前缀重定向后不再需要二次重定向', () => {
    fc.assert(
      fc.property(validPathArb18, (path) => {
        const fullPath = `/${DEFAULT_LOCALE}${path}`;

        // 第一次解析：默认 Locale 前缀应触发重定向
        const result1 = resolveLocalePath(
          fullPath,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );
        expect(result1.shouldRedirect).toBe(true);

        // 对重定向目标路径再次解析
        const result2 = resolveLocalePath(
          result1.redirectPath,
          [...SUPPORTED_LOCALES],
          DEFAULT_LOCALE
        );

        // 重定向后的路径不应再需要重定向
        expect(result2.shouldRedirect).toBe(false);
        // 仍使用默认 Locale
        expect(result2.resolvedLocale).toBe(DEFAULT_LOCALE);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 18.8：有效 Locale 前缀路径的 redirectPath 始终以 / 开头
   *
   * 对于任意支持的 Locale 和任意有效路径，
   * resolveLocalePath 返回的 redirectPath 必须以 / 开头，
   * 确保路径格式的一致性和有效性。
   *
   * Feature: internationalization, Property 18: 有效 Locale 前缀路由
   * **Validates: Requirements 8.1, 8.3**
   */
  test('有效 Locale 前缀路径的 redirectPath 始终以 / 开头', () => {
    fc.assert(
      fc.property(
        supportedLocaleArb18,
        validPathArb18,
        (locale, path) => {
          const fullPath = `/${locale}${path}`;
          const result = resolveLocalePath(
            fullPath,
            [...SUPPORTED_LOCALES],
            DEFAULT_LOCALE
          );

          expect(result.redirectPath.startsWith('/')).toBe(true);
        }
      ),
      { numRuns: 100 }
    );
  });
});

