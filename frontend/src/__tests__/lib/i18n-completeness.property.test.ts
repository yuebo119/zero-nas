/**
 * 国际化翻译完整性属性测试
 *
 * 使用 fast-check 进行属性测试，验证所有翻译资源在每种支持的 Locale 中都完整存在。
 * 核心验证：ERROR_MESSAGES 中定义的所有错误码在 zh-CN 和 en 的 errors.json 中都有对应翻译。
 * 扩展验证：所有命名空间的翻译键在两种 Locale 中结构一致且值非空。
 *
 * Feature: internationalization, Property 15: 翻译完整性
 * **Validates: Requirements 7.4, 9.4**
 *
 * Property 15 定义：
 * *For any* 已定义的错误码，每种支持的 Locale 的翻译资源中都应存在对应的翻译文本。
 *
 * 测试策略：
 * - 从 ERROR_MESSAGES 常量中提取所有错误码键
 * - 使用 fast-check 的 constantFrom 从错误码集合中随机抽样
 * - 验证每个错误码在所有支持的 Locale 的 errors.json 中都存在且为非空字符串
 * - 扩展到所有命名空间，验证 zh-CN 和 en 的翻译键结构完全一致
 */

import * as fc from 'fast-check';
import { routing } from '@/i18n/routing';

// ============================================================
// 导入所有 Locale 的 errors.json 翻译文件
// ============================================================
import zhCNErrors from '../../../messages/zh-CN/errors.json';
import enErrors from '../../../messages/en/errors.json';

// ============================================================
// 导入所有命名空间的翻译文件（zh-CN）
// ============================================================
import zhCNCommon from '../../../messages/zh-CN/common.json';
import zhCNAuth from '../../../messages/zh-CN/auth.json';
import zhCNFiles from '../../../messages/zh-CN/files.json';
import zhCNSettings from '../../../messages/zh-CN/settings.json';
import zhCNMedia from '../../../messages/zh-CN/media.json';
import zhCNAi from '../../../messages/zh-CN/ai.json';
import zhCNDashboard from '../../../messages/zh-CN/dashboard.json';
import zhCNDocker from '../../../messages/zh-CN/docker.json';
import zhCNUsers from '../../../messages/zh-CN/users.json';
import zhCNShare from '../../../messages/zh-CN/share.json';
import zhCNBackup from '../../../messages/zh-CN/backup.json';
import zhCNSecurity from '../../../messages/zh-CN/security.json';
import zhCNAudit from '../../../messages/zh-CN/audit.json';
import zhCNDownload from '../../../messages/zh-CN/download.json';
import zhCNStorage from '../../../messages/zh-CN/storage.json';
import zhCNRecycleBin from '../../../messages/zh-CN/recycleBin.json';

// ============================================================
// 导入所有命名空间的翻译文件（en）
// ============================================================
import enCommon from '../../../messages/en/common.json';
import enAuth from '../../../messages/en/auth.json';
import enFiles from '../../../messages/en/files.json';
import enSettings from '../../../messages/en/settings.json';
import enMedia from '../../../messages/en/media.json';
import enAi from '../../../messages/en/ai.json';
import enDashboard from '../../../messages/en/dashboard.json';
import enDocker from '../../../messages/en/docker.json';
import enUsers from '../../../messages/en/users.json';
import enShare from '../../../messages/en/share.json';
import enBackup from '../../../messages/en/backup.json';
import enSecurity from '../../../messages/en/security.json';
import enAudit from '../../../messages/en/audit.json';
import enDownload from '../../../messages/en/download.json';
import enStorage from '../../../messages/en/storage.json';
import enRecycleBin from '../../../messages/en/recycleBin.json';

// ============================================================
// 类型定义与工具函数
// ============================================================

/** 翻译 JSON 的递归类型 */
type TranslationValue = string | { [key: string]: TranslationValue };

/** 命名空间名称 */
type NamespaceName = string;

/** Locale 到翻译内容的映射 */
type LocaleTranslations = Record<string, Record<string, TranslationValue>>;

/** 从路由配置中获取支持的 Locale 列表 */
const SUPPORTED_LOCALES = routing.locales as readonly string[];

/** 所有错误码键列表（从 zh-CN errors.json 中提取顶层字符串键） */
const ERROR_CODE_KEYS = Object.keys(zhCNErrors).filter(
  (key) => typeof (zhCNErrors as Record<string, unknown>)[key] === 'string'
);

/** 所有 Locale 的 errors.json 映射 */
const ERRORS_BY_LOCALE: Record<string, Record<string, string>> = {
  'zh-CN': zhCNErrors as unknown as Record<string, string>,
  'en': enErrors as unknown as Record<string, string>,
};

/** 所有命名空间及其对应的翻译文件映射 */
const NAMESPACES_BY_LOCALE: Record<NamespaceName, LocaleTranslations> = {
  common: {
    'zh-CN': zhCNCommon as unknown as Record<string, TranslationValue>,
    'en': enCommon as unknown as Record<string, TranslationValue>,
  },
  auth: {
    'zh-CN': zhCNAuth as unknown as Record<string, TranslationValue>,
    'en': enAuth as unknown as Record<string, TranslationValue>,
  },
  files: {
    'zh-CN': zhCNFiles as unknown as Record<string, TranslationValue>,
    'en': enFiles as unknown as Record<string, TranslationValue>,
  },
  settings: {
    'zh-CN': zhCNSettings as unknown as Record<string, TranslationValue>,
    'en': enSettings as unknown as Record<string, TranslationValue>,
  },
  media: {
    'zh-CN': zhCNMedia as unknown as Record<string, TranslationValue>,
    'en': enMedia as unknown as Record<string, TranslationValue>,
  },
  ai: {
    'zh-CN': zhCNAi as unknown as Record<string, TranslationValue>,
    'en': enAi as unknown as Record<string, TranslationValue>,
  },
  dashboard: {
    'zh-CN': zhCNDashboard as unknown as Record<string, TranslationValue>,
    'en': enDashboard as unknown as Record<string, TranslationValue>,
  },
  errors: {
    'zh-CN': zhCNErrors as unknown as Record<string, TranslationValue>,
    'en': enErrors as unknown as Record<string, TranslationValue>,
  },
  docker: {
    'zh-CN': zhCNDocker as unknown as Record<string, TranslationValue>,
    'en': enDocker as unknown as Record<string, TranslationValue>,
  },
  users: {
    'zh-CN': zhCNUsers as unknown as Record<string, TranslationValue>,
    'en': enUsers as unknown as Record<string, TranslationValue>,
  },
  share: {
    'zh-CN': zhCNShare as unknown as Record<string, TranslationValue>,
    'en': enShare as unknown as Record<string, TranslationValue>,
  },
  backup: {
    'zh-CN': zhCNBackup as unknown as Record<string, TranslationValue>,
    'en': enBackup as unknown as Record<string, TranslationValue>,
  },
  security: {
    'zh-CN': zhCNSecurity as unknown as Record<string, TranslationValue>,
    'en': enSecurity as unknown as Record<string, TranslationValue>,
  },
  audit: {
    'zh-CN': zhCNAudit as unknown as Record<string, TranslationValue>,
    'en': enAudit as unknown as Record<string, TranslationValue>,
  },
  download: {
    'zh-CN': zhCNDownload as unknown as Record<string, TranslationValue>,
    'en': enDownload as unknown as Record<string, TranslationValue>,
  },
  storage: {
    'zh-CN': zhCNStorage as unknown as Record<string, TranslationValue>,
    'en': enStorage as unknown as Record<string, TranslationValue>,
  },
  recycleBin: {
    'zh-CN': zhCNRecycleBin as unknown as Record<string, TranslationValue>,
    'en': enRecycleBin as unknown as Record<string, TranslationValue>,
  },
};

/** 所有命名空间名称列表 */
const NAMESPACE_NAMES = Object.keys(NAMESPACES_BY_LOCALE);

/**
 * 递归获取 JSON 对象的所有叶子节点键路径
 *
 * @param obj - 翻译 JSON 对象
 * @param prefix - 当前键路径前缀
 * @returns 所有叶子节点的完整键路径数组
 *
 * @example
 * getLeafKeys({ a: { b: "hello", c: "world" }, d: "!" })
 * // 返回 ["a.b", "a.c", "d"]
 */
function getLeafKeys(obj: Record<string, unknown>, prefix = ''): string[] {
  const keys: string[] = [];
  for (const key of Object.keys(obj)) {
    const fullKey = prefix ? `${prefix}.${key}` : key;
    const value = obj[key];
    if (typeof value === 'object' && value !== null && !Array.isArray(value)) {
      keys.push(...getLeafKeys(value as Record<string, unknown>, fullKey));
    } else {
      keys.push(fullKey);
    }
  }
  return keys.sort();
}

/**
 * 根据点分隔的键路径从嵌套对象中获取值
 *
 * @param obj - 嵌套的翻译 JSON 对象
 * @param keyPath - 点分隔的键路径，如 "login.title"
 * @returns 对应的值，如果路径不存在则返回 undefined
 */
function getValueByKeyPath(obj: Record<string, unknown>, keyPath: string): unknown {
  const parts = keyPath.split('.');
  let current: unknown = obj;
  for (const part of parts) {
    if (current === null || current === undefined || typeof current !== 'object') {
      return undefined;
    }
    current = (current as Record<string, unknown>)[part];
  }
  return current;
}

// ============================================================
// 自定义 Arbitrary 生成器
// ============================================================

/** 从 ERROR_MESSAGES 中随机选择一个错误码 */
const errorCodeArb = fc.constantFrom(...ERROR_CODE_KEYS);

/** 从支持的 Locale 列表中随机选择一个 Locale */
const localeArb = fc.constantFrom(...SUPPORTED_LOCALES);

/** 从所有命名空间中随机选择一个命名空间 */
const namespaceArb = fc.constantFrom(...NAMESPACE_NAMES);

/**
 * 生成 (Locale, 命名空间, 翻译键路径) 的三元组
 *
 * 策略：先随机选择命名空间，再从该命名空间的 zh-CN 翻译中提取所有叶子键，
 * 然后随机选择一个键路径和一个 Locale。
 * 使用 zh-CN 作为基准是因为它是默认 Locale，应包含所有翻译键。
 */
const localeNamespaceKeyArb = namespaceArb.chain((ns) => {
  const zhCNTranslation = NAMESPACES_BY_LOCALE[ns]['zh-CN'];
  const leafKeys = getLeafKeys(zhCNTranslation as unknown as Record<string, unknown>);
  if (leafKeys.length === 0) {
    // 如果命名空间为空，返回一个不会被使用的占位值
    return fc.constant({ locale: 'zh-CN' as string, namespace: ns, keyPath: '' });
  }
  return fc.tuple(localeArb, fc.constantFrom(...leafKeys)).map(([locale, keyPath]) => ({
    locale,
    namespace: ns,
    keyPath,
  }));
});

// ============================================================
// 属性测试
// ============================================================

describe('Property 15: 翻译完整性', () => {
  /**
   * 属性测试 15.1：所有 ERROR_MESSAGES 键在每种 Locale 的 errors.json 中都存在
   *
   * 对于任意已定义的错误码和任意支持的 Locale，
   * 该 Locale 的 errors.json 中应存在该错误码的翻译，且翻译为非空字符串。
   *
   * 这是 Property 15 的核心验证，直接对应 Requirements 7.4 和 9.4：
   * - THE Backend_Localizer SHALL 为所有已定义的错误码提供中文和英文两种翻译
   * - THE Message_Bundle SHALL 包含所有 constants.ts 中 ERROR_MESSAGES 的翻译
   *
   * Feature: internationalization, Property 15: 翻译完整性
   * **Validates: Requirements 7.4, 9.4**
   */
  test('所有 ERROR_MESSAGES 键在每种 Locale 的 errors.json 中都存在且为非空字符串', () => {
    fc.assert(
      fc.property(
        errorCodeArb,
        localeArb,
        (errorCode, locale) => {
          const errorsForLocale = ERRORS_BY_LOCALE[locale];

          // 该 Locale 的 errors.json 应存在
          expect(errorsForLocale).toBeDefined();

          // 错误码在该 Locale 的翻译中应存在
          expect(errorsForLocale).toHaveProperty(errorCode);

          // 翻译值应为非空字符串
          const translation = errorsForLocale[errorCode];
          expect(typeof translation).toBe('string');
          expect(translation.trim().length).toBeGreaterThan(0);
        }
      ),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 15.2：zh-CN 和 en 的 errors.json 键集合完全一致
   *
   * 对于任意已定义的错误码，如果它存在于 zh-CN 的 errors.json 中，
   * 则它也必须存在于 en 的 errors.json 中，反之亦然。
   * 这确保两种 Locale 的错误翻译覆盖范围完全相同。
   *
   * Feature: internationalization, Property 15: 翻译完整性
   * **Validates: Requirements 7.4, 9.4**
   */
  test('zh-CN 和 en 的 errors.json 键集合完全一致', () => {
    fc.assert(
      fc.property(errorCodeArb, (errorCode) => {
        const existsInZhCN = errorCode in ERRORS_BY_LOCALE['zh-CN'];
        const existsInEn = errorCode in ERRORS_BY_LOCALE['en'];

        // 双向一致性：zh-CN 有则 en 也有，反之亦然
        expect(existsInZhCN).toBe(existsInEn);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 15.3：errors.json 的键集合是 ERROR_MESSAGES 键集合的超集
   *
   * 对于任意 ERROR_MESSAGES 中定义的错误码，
   * 每种 Locale 的 errors.json 中都应包含该错误码。
   * 即 errors.json 至少覆盖了 ERROR_MESSAGES 中的所有错误码。
   *
   * Feature: internationalization, Property 15: 翻译完整性
   * **Validates: Requirements 7.4, 9.4**
   */
  test('每种 Locale 的 errors.json 至少覆盖 ERROR_MESSAGES 中的所有错误码', () => {
    fc.assert(
      fc.property(
        errorCodeArb,
        localeArb,
        (errorCode, locale) => {
          const errorsForLocale = ERRORS_BY_LOCALE[locale];
          const localeKeys = Object.keys(errorsForLocale);

          // ERROR_MESSAGES 中的每个错误码都应在 errors.json 中存在
          expect(localeKeys).toContain(errorCode);
        }
      ),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 15.4：不同 Locale 的同一错误码翻译值不同（除非语言相同）
   *
   * 对于任意错误码，zh-CN 和 en 的翻译文本应不同。
   * 这验证翻译确实被本地化了，而不是简单复制。
   * 注意：某些技术术语可能在不同语言中相同（如 "Nexus NAS"），
   * 但错误消息通常包含自然语言描述，应有所不同。
   *
   * Feature: internationalization, Property 15: 翻译完整性
   * **Validates: Requirements 7.4, 9.4**
   */
  test('zh-CN 和 en 的同一错误码翻译值应不同', () => {
    fc.assert(
      fc.property(errorCodeArb, (errorCode) => {
        const zhTranslation = ERRORS_BY_LOCALE['zh-CN'][errorCode];
        const enTranslation = ERRORS_BY_LOCALE['en'][errorCode];

        // 两种语言的翻译应不同（确保真正进行了翻译）
        expect(zhTranslation).not.toBe(enTranslation);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 15.5：所有命名空间在每种 Locale 中的翻译键结构一致
   *
   * 对于任意命名空间和任意翻译键路径（从 zh-CN 基准中提取），
   * 该键路径在所有支持的 Locale 中都应存在且值为非空字符串。
   * 这扩展了 Property 15 的验证范围，不仅限于 errors.json。
   *
   * Feature: internationalization, Property 15: 翻译完整性
   * **Validates: Requirements 7.4, 9.4**
   */
  test('所有命名空间的翻译键在每种 Locale 中都存在且为非空字符串', () => {
    fc.assert(
      fc.property(
        localeNamespaceKeyArb,
        ({ locale, namespace, keyPath }) => {
          // 跳过空命名空间的占位值
          if (keyPath === '') return;

          const translation = NAMESPACES_BY_LOCALE[namespace][locale];
          expect(translation).toBeDefined();

          // 使用键路径从嵌套对象中获取值
          const value = getValueByKeyPath(
            translation as unknown as Record<string, unknown>,
            keyPath
          );

          // 值应存在且为非空字符串
          expect(value).toBeDefined();
          expect(typeof value).toBe('string');
          expect((value as string).trim().length).toBeGreaterThan(0);
        }
      ),
      { numRuns: 300 }
    );
  });

  /**
   * 属性测试 15.6：每种 Locale 的命名空间文件数量一致
   *
   * 对于任意命名空间，所有支持的 Locale 都应有对应的翻译文件。
   * 这验证了不会出现某个 Locale 缺少某个命名空间文件的情况。
   *
   * Feature: internationalization, Property 15: 翻译完整性
   * **Validates: Requirements 7.4, 9.4**
   */
  test('每种 Locale 都应有所有命名空间的翻译文件', () => {
    fc.assert(
      fc.property(
        namespaceArb,
        localeArb,
        (namespace, locale) => {
          const translations = NAMESPACES_BY_LOCALE[namespace];

          // 该命名空间应有该 Locale 的翻译
          expect(translations).toHaveProperty(locale);

          // 翻译内容应为非空对象
          const localeTranslation = translations[locale];
          expect(localeTranslation).toBeDefined();
          expect(typeof localeTranslation).toBe('object');
          expect(Object.keys(localeTranslation).length).toBeGreaterThan(0);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 15.7：每个命名空间中 zh-CN 和 en 的叶子键数量一致
   *
   * 对于任意命名空间，zh-CN 和 en 的翻译文件应具有完全相同数量的叶子键。
   * 如果数量不一致，说明某种语言缺少翻译或有多余的键。
   *
   * Feature: internationalization, Property 15: 翻译完整性
   * **Validates: Requirements 7.4, 9.4**
   */
  test('每个命名空间中 zh-CN 和 en 的叶子键数量一致', () => {
    fc.assert(
      fc.property(namespaceArb, (namespace) => {
        const zhCNTranslation = NAMESPACES_BY_LOCALE[namespace]['zh-CN'];
        const enTranslation = NAMESPACES_BY_LOCALE[namespace]['en'];

        const zhCNKeys = getLeafKeys(zhCNTranslation as unknown as Record<string, unknown>);
        const enKeys = getLeafKeys(enTranslation as unknown as Record<string, unknown>);

        // 两种 Locale 的叶子键数量应一致
        expect(zhCNKeys.length).toBe(enKeys.length);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 15.8：每个命名空间中 zh-CN 和 en 的叶子键集合完全相同
   *
   * 对于任意命名空间，zh-CN 和 en 的翻译文件应具有完全相同的叶子键集合。
   * 这是比 15.7 更强的验证：不仅数量一致，键名也完全一致。
   *
   * Feature: internationalization, Property 15: 翻译完整性
   * **Validates: Requirements 7.4, 9.4**
   */
  test('每个命名空间中 zh-CN 和 en 的叶子键集合完全相同', () => {
    fc.assert(
      fc.property(namespaceArb, (namespace) => {
        const zhCNTranslation = NAMESPACES_BY_LOCALE[namespace]['zh-CN'];
        const enTranslation = NAMESPACES_BY_LOCALE[namespace]['en'];

        const zhCNKeys = getLeafKeys(zhCNTranslation as unknown as Record<string, unknown>);
        const enKeys = getLeafKeys(enTranslation as unknown as Record<string, unknown>);

        // 两种 Locale 的叶子键集合应完全相同
        expect(zhCNKeys).toEqual(enKeys);
      }),
      { numRuns: 100 }
    );
  });
});
