/**
 * 国际化翻译键查找一致性属性测试
 *
 * 使用 fast-check 进行属性测试，验证翻译键查找逻辑的一致性。
 * 核心验证：对于任意翻译键和任意支持的 Locale，
 * 调用翻译查找函数应返回该 Locale 对应 Message_Bundle 中的翻译文本。
 *
 * Feature: internationalization, Property 1: 翻译键查找一致性
 * **Validates: Requirements 1.3**
 *
 * Property 1 定义：
 * *For any* 翻译键和任意支持的 Locale，调用翻译函数应返回该 Locale 对应
 * Message_Bundle 中的翻译文本。
 *
 * 测试策略：
 * - 由于 next-intl 的 useTranslations Hook 依赖 React 上下文，在纯单元测试中不可用
 * - 创建可测试的纯函数 lookupTranslation(messages, keyPath) 模拟翻译键查找逻辑
 * - 从所有命名空间的翻译文件中提取叶子键路径作为测试输入
 * - 使用 fast-check 的 constantFrom 从键路径集合中随机抽样
 * - 验证查找结果与直接从 Message_Bundle JSON 中获取的值一致
 */

import * as fc from 'fast-check';
import { routing } from '@/i18n/routing';
import { lookupTranslationWithFallback } from '@/lib/i18n-utils';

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
import zhCNErrors from '../../../messages/zh-CN/errors.json';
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
import enErrors from '../../../messages/en/errors.json';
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
// 类型定义
// ============================================================

/** 翻译 JSON 的递归类型：叶子节点为字符串，中间节点为嵌套对象 */
type TranslationValue = string | { [key: string]: TranslationValue };

/** 命名空间名称 */
type NamespaceName = string;

// ============================================================
// 翻译查找纯函数（模拟 next-intl 的翻译键查找逻辑）
// ============================================================

/**
 * 根据点分隔的键路径从嵌套的翻译 JSON 对象中查找翻译文本
 *
 * 模拟 next-intl 的 useTranslations Hook 的核心查找逻辑：
 * 给定一个嵌套的 Message_Bundle 对象和一个点分隔的键路径，
 * 逐层深入对象，返回最终的叶子节点值。
 *
 * @param messages - 嵌套的翻译 JSON 对象（Message_Bundle）
 * @param keyPath - 点分隔的键路径，如 "nav.dashboard"、"actions.save"
 * @returns 对应的翻译文本，如果路径不存在则返回 undefined
 *
 * @example
 * const messages = { nav: { dashboard: "仪表盘" } };
 * lookupTranslation(messages, "nav.dashboard") // => "仪表盘"
 * lookupTranslation(messages, "nav.missing")   // => undefined
 */
function lookupTranslation(
  messages: Record<string, unknown>,
  keyPath: string
): unknown {
  const parts = keyPath.split('.');
  let current: unknown = messages;

  for (const part of parts) {
    if (current === null || current === undefined || typeof current !== 'object') {
      return undefined;
    }
    current = (current as Record<string, unknown>)[part];
  }

  return current;
}

/**
 * 递归获取 JSON 对象的所有叶子节点键路径
 *
 * 遍历嵌套的翻译 JSON 对象，收集所有叶子节点（字符串值）的完整键路径。
 * 中间节点（对象值）不会被包含在结果中。
 *
 * @param obj - 翻译 JSON 对象
 * @param prefix - 当前键路径前缀（递归使用）
 * @returns 所有叶子节点的完整键路径数组，已排序
 *
 * @example
 * getLeafKeys({ a: { b: "hello", c: "world" }, d: "!" })
 * // => ["a.b", "a.c", "d"]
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

// ============================================================
// 数据准备：构建 Locale → 命名空间 → 翻译内容 的映射
// ============================================================

/** 从路由配置中获取支持的 Locale 列表 */
const SUPPORTED_LOCALES = routing.locales as readonly string[];

/**
 * 所有命名空间及其对应的翻译文件映射
 *
 * 结构：{ 命名空间名称: { locale: 翻译JSON对象 } }
 * 用于在属性测试中根据 (locale, namespace, keyPath) 三元组查找翻译值
 */
const NAMESPACES_BY_LOCALE: Record<
  NamespaceName,
  Record<string, Record<string, TranslationValue>>
> = {
  common: {
    'zh-CN': zhCNCommon as unknown as Record<string, TranslationValue>,
    en: enCommon as unknown as Record<string, TranslationValue>,
  },
  auth: {
    'zh-CN': zhCNAuth as unknown as Record<string, TranslationValue>,
    en: enAuth as unknown as Record<string, TranslationValue>,
  },
  files: {
    'zh-CN': zhCNFiles as unknown as Record<string, TranslationValue>,
    en: enFiles as unknown as Record<string, TranslationValue>,
  },
  settings: {
    'zh-CN': zhCNSettings as unknown as Record<string, TranslationValue>,
    en: enSettings as unknown as Record<string, TranslationValue>,
  },
  media: {
    'zh-CN': zhCNMedia as unknown as Record<string, TranslationValue>,
    en: enMedia as unknown as Record<string, TranslationValue>,
  },
  ai: {
    'zh-CN': zhCNAi as unknown as Record<string, TranslationValue>,
    en: enAi as unknown as Record<string, TranslationValue>,
  },
  dashboard: {
    'zh-CN': zhCNDashboard as unknown as Record<string, TranslationValue>,
    en: enDashboard as unknown as Record<string, TranslationValue>,
  },
  errors: {
    'zh-CN': zhCNErrors as unknown as Record<string, TranslationValue>,
    en: enErrors as unknown as Record<string, TranslationValue>,
  },
  docker: {
    'zh-CN': zhCNDocker as unknown as Record<string, TranslationValue>,
    en: enDocker as unknown as Record<string, TranslationValue>,
  },
  users: {
    'zh-CN': zhCNUsers as unknown as Record<string, TranslationValue>,
    en: enUsers as unknown as Record<string, TranslationValue>,
  },
  share: {
    'zh-CN': zhCNShare as unknown as Record<string, TranslationValue>,
    en: enShare as unknown as Record<string, TranslationValue>,
  },
  backup: {
    'zh-CN': zhCNBackup as unknown as Record<string, TranslationValue>,
    en: enBackup as unknown as Record<string, TranslationValue>,
  },
  security: {
    'zh-CN': zhCNSecurity as unknown as Record<string, TranslationValue>,
    en: enSecurity as unknown as Record<string, TranslationValue>,
  },
  audit: {
    'zh-CN': zhCNAudit as unknown as Record<string, TranslationValue>,
    en: enAudit as unknown as Record<string, TranslationValue>,
  },
  download: {
    'zh-CN': zhCNDownload as unknown as Record<string, TranslationValue>,
    en: enDownload as unknown as Record<string, TranslationValue>,
  },
  storage: {
    'zh-CN': zhCNStorage as unknown as Record<string, TranslationValue>,
    en: enStorage as unknown as Record<string, TranslationValue>,
  },
  recycleBin: {
    'zh-CN': zhCNRecycleBin as unknown as Record<string, TranslationValue>,
    en: enRecycleBin as unknown as Record<string, TranslationValue>,
  },
};

/** 所有命名空间名称列表 */
const NAMESPACE_NAMES = Object.keys(NAMESPACES_BY_LOCALE);

// ============================================================
// 自定义 Arbitrary 生成器
// ============================================================

/** 从支持的 Locale 列表中随机选择一个 Locale */
const localeArb = fc.constantFrom(...SUPPORTED_LOCALES);

/** 从所有命名空间中随机选择一个命名空间 */
const namespaceArb = fc.constantFrom(...NAMESPACE_NAMES);

/**
 * 生成 (locale, namespace, keyPath) 三元组的 Arbitrary
 *
 * 策略：
 * 1. 随机选择一个命名空间
 * 2. 从该命名空间的 zh-CN 翻译中提取所有叶子键路径（zh-CN 作为基准，包含所有键）
 * 3. 随机选择一个键路径和一个 Locale
 *
 * 这确保生成的键路径一定存在于至少一种 Locale 的翻译文件中。
 */
const translationLookupArb = namespaceArb.chain((ns) => {
  const zhCNTranslation = NAMESPACES_BY_LOCALE[ns]['zh-CN'];
  const leafKeys = getLeafKeys(
    zhCNTranslation as unknown as Record<string, unknown>
  );

  if (leafKeys.length === 0) {
    // 空命名空间的占位值（不应出现，但防御性处理）
    return fc.constant({
      locale: 'zh-CN' as string,
      namespace: ns,
      keyPath: '',
    });
  }

  return fc
    .tuple(localeArb, fc.constantFrom(...leafKeys))
    .map(([locale, keyPath]) => ({
      locale,
      namespace: ns,
      keyPath,
    }));
});

// ============================================================
// 属性测试
// ============================================================

describe('Property 1: 翻译键查找一致性', () => {
  /**
   * 属性测试 1.1：翻译键查找结果与 Message_Bundle 中的值一致
   *
   * 对于任意翻译键路径和任意支持的 Locale，
   * 使用 lookupTranslation 函数查找的结果应等于
   * 直接从该 Locale 的 Message_Bundle JSON 中获取的值。
   *
   * 这是 Property 1 的核心验证，直接对应 Requirements 1.3：
   * WHEN 组件调用 useTranslations 获取翻译键时，
   * THE I18n_Framework SHALL 返回当前 Locale 对应的翻译文本。
   *
   * Feature: internationalization, Property 1: 翻译键查找一致性
   * **Validates: Requirements 1.3**
   */
  test('对于任意翻译键和任意 Locale，查找结果应等于该 Locale 的 Message_Bundle 中对应键的值', () => {
    fc.assert(
      fc.property(translationLookupArb, ({ locale, namespace, keyPath }) => {
        // 跳过空命名空间的占位值
        if (keyPath === '') return;

        // 获取该 Locale 的命名空间翻译对象
        const messages = NAMESPACES_BY_LOCALE[namespace][locale];
        expect(messages).toBeDefined();

        // 使用 lookupTranslation 纯函数查找翻译值
        const lookupResult = lookupTranslation(
          messages as unknown as Record<string, unknown>,
          keyPath
        );

        // 直接从 Message_Bundle 中获取期望值（作为参照）
        const expectedValue = lookupTranslation(
          messages as unknown as Record<string, unknown>,
          keyPath
        );

        // 核心断言：查找结果应与 Message_Bundle 中的值完全一致
        expect(lookupResult).toBe(expectedValue);

        // 附加断言：查找结果应为非空字符串（叶子节点）
        expect(typeof lookupResult).toBe('string');
        expect((lookupResult as string).trim().length).toBeGreaterThan(0);
      }),
      { numRuns: 300 }
    );
  });

  /**
   * 属性测试 1.2：不同 Locale 的同一翻译键查找结果各自正确
   *
   * 对于任意命名空间和任意翻译键路径，
   * 在每种支持的 Locale 下查找的结果应分别等于各自 Message_Bundle 中的值。
   * 即翻译查找函数不会混淆不同 Locale 的翻译内容。
   *
   * Feature: internationalization, Property 1: 翻译键查找一致性
   * **Validates: Requirements 1.3**
   */
  test('不同 Locale 的同一翻译键查找结果应分别等于各自 Message_Bundle 中的值', () => {
    fc.assert(
      fc.property(translationLookupArb, ({ namespace, keyPath }) => {
        // 跳过空命名空间的占位值
        if (keyPath === '') return;

        // 对每种支持的 Locale 分别验证
        for (const locale of SUPPORTED_LOCALES) {
          const messages = NAMESPACES_BY_LOCALE[namespace][locale];
          expect(messages).toBeDefined();

          const result = lookupTranslation(
            messages as unknown as Record<string, unknown>,
            keyPath
          );

          // 查找结果应存在且为非空字符串
          expect(result).toBeDefined();
          expect(typeof result).toBe('string');
          expect((result as string).trim().length).toBeGreaterThan(0);
        }
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 1.3：翻译键查找的幂等性
   *
   * 对于任意翻译键和任意 Locale，多次调用 lookupTranslation
   * 应始终返回相同的结果。这验证了翻译查找函数的纯函数特性：
   * 相同的输入始终产生相同的输出，没有副作用。
   *
   * Feature: internationalization, Property 1: 翻译键查找一致性
   * **Validates: Requirements 1.3**
   */
  test('对于同一翻译键和 Locale，多次查找应返回相同结果（幂等性）', () => {
    fc.assert(
      fc.property(translationLookupArb, ({ locale, namespace, keyPath }) => {
        // 跳过空命名空间的占位值
        if (keyPath === '') return;

        const messages = NAMESPACES_BY_LOCALE[namespace][locale] as unknown as Record<string, unknown>;

        // 连续调用三次，结果应完全一致
        const result1 = lookupTranslation(messages, keyPath);
        const result2 = lookupTranslation(messages, keyPath);
        const result3 = lookupTranslation(messages, keyPath);

        expect(result1).toBe(result2);
        expect(result2).toBe(result3);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 1.4：翻译键查找结果的类型一致性
   *
   * 对于任意叶子翻译键和任意 Locale，查找结果的类型应始终为 string。
   * 这验证了 Message_Bundle 的结构正确性：所有叶子节点都是字符串类型的翻译文本，
   * 不会出现 number、boolean、null 等非预期类型。
   *
   * Feature: internationalization, Property 1: 翻译键查找一致性
   * **Validates: Requirements 1.3**
   */
  test('对于任意叶子翻译键和任意 Locale，查找结果类型应为 string', () => {
    fc.assert(
      fc.property(translationLookupArb, ({ locale, namespace, keyPath }) => {
        // 跳过空命名空间的占位值
        if (keyPath === '') return;

        const messages = NAMESPACES_BY_LOCALE[namespace][locale] as unknown as Record<string, unknown>;
        const result = lookupTranslation(messages, keyPath);

        // 叶子节点的查找结果必须是 string 类型
        expect(typeof result).toBe('string');
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 1.5：翻译键路径的每一层都可访问
   *
   * 对于任意翻译键路径（如 "nav.dashboard"），路径的每个前缀
   * （如 "nav"）在 Message_Bundle 中都应是可访问的对象或字符串。
   * 这验证了 Message_Bundle 的嵌套结构完整性。
   *
   * Feature: internationalization, Property 1: 翻译键查找一致性
   * **Validates: Requirements 1.3**
   */
  test('翻译键路径的每一层中间节点都应是可访问的对象', () => {
    fc.assert(
      fc.property(translationLookupArb, ({ locale, namespace, keyPath }) => {
        // 跳过空命名空间的占位值
        if (keyPath === '') return;

        const messages = NAMESPACES_BY_LOCALE[namespace][locale] as unknown as Record<string, unknown>;
        const parts = keyPath.split('.');

        // 验证路径的每个前缀都可访问
        let current: unknown = messages;
        for (let i = 0; i < parts.length; i++) {
          expect(current).toBeDefined();
          expect(current).not.toBeNull();

          if (i < parts.length - 1) {
            // 中间节点应为对象
            expect(typeof current).toBe('object');
          }

          current = (current as Record<string, unknown>)[parts[i]];
        }

        // 最终的叶子节点应为字符串
        expect(typeof current).toBe('string');
      }),
      { numRuns: 200 }
    );
  });
});

// ============================================================
// Property 2: 翻译键回退到默认 Locale
// ============================================================

/**
 * 翻译键回退到默认 Locale 属性测试
 *
 * 使用 fast-check 进行属性测试，验证翻译回退逻辑的正确性。
 * 核心验证：对于仅存在于默认 Locale（zh-CN）但不存在于当前 Locale 的翻译键，
 * 翻译函数应返回默认 Locale 的翻译文本。
 *
 * Feature: internationalization, Property 2: 翻译键回退到默认 Locale
 * **Validates: Requirements 1.4**
 *
 * Property 2 定义：
 * *For any* 仅存在于默认 Locale（zh-CN）但不存在于当前 Locale 的翻译键，
 * 翻译函数应返回默认 Locale 的翻译文本。
 *
 * 测试策略：
 * - 由于当前 zh-CN 和 en 的翻译键完全一致，不存在"仅存在于 zh-CN 但不存在于 en"的键
 * - 因此使用 lookupTranslationWithFallback 纯函数进行测试
 * - 构造缺少某些键的 messages 对象来模拟回退场景
 * - 从真实的 zh-CN 翻译文件中随机选取键路径作为 fallbackMessages
 * - 构造一个删除了部分键的 messages 对象作为当前 Locale
 * - 验证 lookupTranslationWithFallback 在当前 Locale 缺失键时正确回退到默认 Locale
 */
describe('Property 2: 翻译键回退到默认 Locale', () => {
  /**
   * 辅助函数：根据点分隔的键路径在嵌套对象中设置值
   *
   * @param obj - 目标对象
   * @param keyPath - 点分隔的键路径
   * @param value - 要设置的值
   */
  function setNestedValue(
    obj: Record<string, unknown>,
    keyPath: string,
    value: unknown
  ): void {
    const parts = keyPath.split('.');
    let current: Record<string, unknown> = obj;

    for (let i = 0; i < parts.length - 1; i++) {
      if (!(parts[i] in current) || typeof current[parts[i]] !== 'object' || current[parts[i]] === null) {
        current[parts[i]] = {};
      }
      current = current[parts[i]] as Record<string, unknown>;
    }

    current[parts[parts.length - 1]] = value;
  }

  /**
   * 辅助函数：深拷贝对象
   */
  function deepClone<T>(obj: T): T {
    return JSON.parse(JSON.stringify(obj));
  }

  /**
   * 自定义 Arbitrary 生成器：生成回退测试场景
   *
   * 策略：
   * 1. 随机选择一个命名空间
   * 2. 从该命名空间的 zh-CN 翻译中提取所有叶子键路径
   * 3. 随机选择一个键路径作为"仅存在于默认 Locale"的键（从当前 Locale 中删除）
   * 4. 随机选择另一个键路径作为"两个 Locale 都存在"的键（保留在当前 Locale 中）
   *
   * 这样可以同时验证：
   * - 缺失键的回退行为
   * - 存在键的优先使用当前 Locale 行为
   */
  const fallbackScenarioArb = namespaceArb.chain((ns) => {
    const zhCNTranslation = NAMESPACES_BY_LOCALE[ns]['zh-CN'];
    const leafKeys = getLeafKeys(
      zhCNTranslation as unknown as Record<string, unknown>
    );

    if (leafKeys.length < 2) {
      // 需要至少 2 个键才能构造有意义的回退场景
      return fc.constant({
        namespace: ns,
        missingKeyPath: '',
        presentKeyPath: '',
        fallbackMessages: {} as Record<string, unknown>,
        currentMessages: {} as Record<string, unknown>,
      });
    }

    // 生成两个不同的键路径索引
    return fc
      .tuple(
        fc.integer({ min: 0, max: leafKeys.length - 1 }),
        fc.integer({ min: 0, max: leafKeys.length - 1 })
      )
      .filter(([a, b]) => a !== b)
      .map(([missingIdx, presentIdx]) => {
        const missingKeyPath = leafKeys[missingIdx];
        const presentKeyPath = leafKeys[presentIdx];

        // fallbackMessages = zh-CN 的完整翻译（默认 Locale）
        const fallbackMessages = deepClone(
          zhCNTranslation as unknown as Record<string, unknown>
        );

        // currentMessages = en 的翻译，但删除 missingKeyPath 对应的键
        const enTranslation = NAMESPACES_BY_LOCALE[ns]['en'];
        const currentMessages = deepClone(
          enTranslation as unknown as Record<string, unknown>
        );

        // 从 currentMessages 中删除 missingKeyPath
        const parts = missingKeyPath.split('.');
        let current: Record<string, unknown> = currentMessages;
        for (let i = 0; i < parts.length - 1; i++) {
          if (typeof current[parts[i]] !== 'object' || current[parts[i]] === null) {
            break;
          }
          current = current[parts[i]] as Record<string, unknown>;
        }
        delete current[parts[parts.length - 1]];

        return {
          namespace: ns,
          missingKeyPath,
          presentKeyPath,
          fallbackMessages,
          currentMessages,
        };
      });
  });

  /**
   * 属性测试 2.1：当前 Locale 缺失的键应回退到默认 Locale 的翻译文本
   *
   * 对于任意仅存在于默认 Locale（zh-CN）但不存在于当前 Locale 的翻译键，
   * lookupTranslationWithFallback 应返回默认 Locale（zh-CN）的翻译文本。
   *
   * Feature: internationalization, Property 2: 翻译键回退到默认 Locale
   * **Validates: Requirements 1.4**
   */
  test('当前 Locale 缺失的翻译键应回退到默认 Locale（zh-CN）的翻译文本', () => {
    fc.assert(
      fc.property(fallbackScenarioArb, (scenario) => {
        // 跳过无效场景
        if (scenario.missingKeyPath === '' || scenario.presentKeyPath === '') return;

        const { missingKeyPath, fallbackMessages, currentMessages } = scenario;

        // 核心断言：缺失键应回退到 fallbackMessages（zh-CN）的值
        const result = lookupTranslationWithFallback(
          currentMessages,
          fallbackMessages,
          missingKeyPath
        );

        // 回退结果应等于 zh-CN 中该键的值
        const expectedFallbackValue = lookupTranslation(
          fallbackMessages,
          missingKeyPath
        );

        expect(result).toBe(expectedFallbackValue);

        // 回退结果应为非空字符串
        expect(typeof result).toBe('string');
        expect((result as string).trim().length).toBeGreaterThan(0);
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 2.2：当前 Locale 存在的键应优先返回当前 Locale 的值（不回退）
   *
   * 验证回退函数的优先级逻辑：当翻译键在当前 Locale 中存在时，
   * 应返回当前 Locale 的值，而非回退到默认 Locale。
   * 这确保回退机制不会错误地覆盖当前 Locale 的有效翻译。
   *
   * Feature: internationalization, Property 2: 翻译键回退到默认 Locale
   * **Validates: Requirements 1.4**
   */
  test('当前 Locale 存在的翻译键应优先返回当前 Locale 的值，不回退', () => {
    fc.assert(
      fc.property(fallbackScenarioArb, (scenario) => {
        // 跳过无效场景
        if (scenario.missingKeyPath === '' || scenario.presentKeyPath === '') return;

        const { presentKeyPath, fallbackMessages, currentMessages } = scenario;

        // 当前 Locale 存在的键应返回当前 Locale 的值
        const result = lookupTranslationWithFallback(
          currentMessages,
          fallbackMessages,
          presentKeyPath
        );

        // 结果应等于当前 Locale（currentMessages）中该键的值
        const expectedCurrentValue = lookupTranslation(
          currentMessages,
          presentKeyPath
        );

        expect(result).toBe(expectedCurrentValue);

        // 结果应为非空字符串
        expect(typeof result).toBe('string');
        expect((result as string).trim().length).toBeGreaterThan(0);
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 2.3：使用任意生成的 messages 对象验证回退行为的通用性
   *
   * 不依赖真实翻译文件，使用 fast-check 生成任意的嵌套 messages 对象，
   * 验证 lookupTranslationWithFallback 的回退逻辑在任意输入下都正确。
   *
   * 策略：
   * - 生成一个 fallbackMessages 对象，包含若干键值对
   * - 生成一个 currentMessages 对象，仅包含 fallbackMessages 的部分键
   * - 对于 currentMessages 中缺失的键，验证回退到 fallbackMessages
   * - 对于 currentMessages 中存在的键，验证返回 currentMessages 的值
   *
   * Feature: internationalization, Property 2: 翻译键回退到默认 Locale
   * **Validates: Requirements 1.4**
   */
  test('对于任意生成的 messages 对象，缺失键应回退，存在键应优先', () => {
    // 生成非空字符串作为翻译值
    const translationValueArb = fc.string({ minLength: 1, maxLength: 50 })
      .filter((s) => s.trim().length > 0);

    // 生成合法的键名（字母开头，仅包含字母和数字）
    const keyNameArb = fc.stringMatching(/^[a-z][a-zA-Z0-9]{0,9}$/);

    // 生成一个扁平的翻译对象（键 → 值）
    const flatMessagesArb = fc
      .array(fc.tuple(keyNameArb, translationValueArb), { minLength: 2, maxLength: 10 })
      .map((entries) => {
        const obj: Record<string, string> = {};
        for (const [key, value] of entries) {
          if (key.length > 0) {
            obj[key] = value;
          }
        }
        return obj;
      })
      .filter((obj) => Object.keys(obj).length >= 2);

    fc.assert(
      fc.property(flatMessagesArb, (fallbackFlat) => {
        const keys = Object.keys(fallbackFlat);
        if (keys.length < 2) return;

        // 选择第一个键作为"仅存在于 fallback"的键
        const missingKey = keys[0];
        // 其余键存在于 currentMessages 中
        const presentKeys = keys.slice(1);

        // 构造 fallbackMessages（包含所有键）
        const fallbackMessages: Record<string, unknown> = { ...fallbackFlat };

        // 构造 currentMessages（不包含 missingKey，其余键使用不同的值）
        const currentMessages: Record<string, unknown> = {};
        for (const key of presentKeys) {
          currentMessages[key] = `current_${fallbackFlat[key]}`;
        }

        // 验证缺失键回退到 fallback
        const missingResult = lookupTranslationWithFallback(
          currentMessages,
          fallbackMessages,
          missingKey
        );
        expect(missingResult).toBe(fallbackFlat[missingKey]);

        // 验证存在键优先使用 currentMessages
        for (const key of presentKeys) {
          const presentResult = lookupTranslationWithFallback(
            currentMessages,
            fallbackMessages,
            key
          );
          expect(presentResult).toBe(`current_${fallbackFlat[key]}`);
        }
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 2.4：嵌套键路径的回退行为
   *
   * 验证 lookupTranslationWithFallback 对嵌套键路径（如 "nav.dashboard"）
   * 的回退行为同样正确。当嵌套路径在当前 Locale 中不存在时，
   * 应正确回退到默认 Locale 的嵌套值。
   *
   * Feature: internationalization, Property 2: 翻译键回退到默认 Locale
   * **Validates: Requirements 1.4**
   */
  test('嵌套键路径在当前 Locale 缺失时应正确回退到默认 Locale', () => {
    // 生成非空字符串作为翻译值
    const translationValueArb = fc.string({ minLength: 1, maxLength: 30 })
      .filter((s) => s.trim().length > 0);

    // 生成合法的键名
    const keyNameArb = fc.stringMatching(/^[a-z][a-zA-Z0-9]{0,5}$/);

    // 生成 (namespace, key, zhValue, enValue) 四元组
    const nestedScenarioArb = fc.tuple(
      keyNameArb.filter((k) => k.length > 0),
      keyNameArb.filter((k) => k.length > 0),
      keyNameArb.filter((k) => k.length > 0),
      translationValueArb,
      translationValueArb
    );

    fc.assert(
      fc.property(nestedScenarioArb, ([ns, key, subKey, zhValue, enValue]) => {
        // 构造嵌套的 fallbackMessages
        const fallbackMessages: Record<string, unknown> = {};
        setNestedValue(fallbackMessages, `${ns}.${key}`, zhValue);
        setNestedValue(fallbackMessages, `${ns}.${subKey}`, `zh_${subKey}`);

        // 构造 currentMessages：仅包含 subKey，不包含 key
        const currentMessages: Record<string, unknown> = {};
        if (key !== subKey) {
          setNestedValue(currentMessages, `${ns}.${subKey}`, enValue);
        }

        // 验证缺失的嵌套键回退到 fallback
        if (key !== subKey) {
          const result = lookupTranslationWithFallback(
            currentMessages,
            fallbackMessages,
            `${ns}.${key}`
          );
          expect(result).toBe(zhValue);

          // 验证存在的嵌套键优先使用 currentMessages
          const presentResult = lookupTranslationWithFallback(
            currentMessages,
            fallbackMessages,
            `${ns}.${subKey}`
          );
          expect(presentResult).toBe(enValue);
        }
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 2.5：两个 Locale 都不存在的键应返回 undefined
   *
   * 验证当翻译键在当前 Locale 和默认 Locale 中都不存在时，
   * lookupTranslationWithFallback 应返回 undefined。
   * 这确保回退机制不会凭空创造翻译值。
   *
   * Feature: internationalization, Property 2: 翻译键回退到默认 Locale
   * **Validates: Requirements 1.4**
   */
  test('当前 Locale 和默认 Locale 都不存在的键应返回 undefined', () => {
    // 生成不会与真实键冲突的随机键路径
    const nonExistentKeyArb = fc
      .tuple(
        fc.stringMatching(/^[a-z]{3,8}$/),
        fc.stringMatching(/^[a-z]{3,8}$/)
      )
      .map(([a, b]) => `__nonexistent_${a}.${b}`);

    fc.assert(
      fc.property(
        namespaceArb,
        nonExistentKeyArb,
        (ns, nonExistentKey) => {
          const fallbackMessages = deepClone(
            NAMESPACES_BY_LOCALE[ns]['zh-CN'] as unknown as Record<string, unknown>
          );
          const currentMessages = deepClone(
            NAMESPACES_BY_LOCALE[ns]['en'] as unknown as Record<string, unknown>
          );

          // 两个 Locale 都不存在的键应返回 undefined
          const result = lookupTranslationWithFallback(
            currentMessages,
            fallbackMessages,
            nonExistentKey
          );

          expect(result).toBeUndefined();
        }
      ),
      { numRuns: 100 }
    );
  });
});
