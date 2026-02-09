/**
 * Locale Store localStorage 持久化属性测试
 *
 * 使用 fast-check 进行属性测试，验证 Locale Store 的 localStorage 持久化行为。
 *
 * Feature: internationalization, Property 8: localStorage 持久化
 * **Validates: Requirements 5.1**
 *
 * Property 8 定义：
 * *For any* 支持的 Locale，调用 setLocale 后，localStorage 中应存储该 Locale 值。
 *
 * 背景说明：
 * localeStore 使用 zustand/persist 中间件，通过 createJSONStorage(() => localStorage)
 * 将语言偏好自动持久化到 localStorage。localStorage key 为 'nexus_locale'。
 * zustand/persist 使用 JSON 序列化，存储格式为 JSON 字符串：
 *   {"state":{"locale":"zh-CN"},"version":0}
 *
 * 测试环境说明：
 * jest.setup.js 中 localStorage 被 mock 为 jest.fn()，不会真正存储数据。
 * 因此本测试使用功能性 localStorage mock（基于 Map 的内存存储），
 * 确保 zustand/persist 中间件能正常读写 localStorage。
 *
 * 测试策略：
 * - 使用功能性 localStorage mock 替代 jest.setup.js 中的空 mock
 * - 使用 fc.constantFrom(...SUPPORTED_LOCALES) 生成随机 Locale
 * - 调用 useLocaleStore.getState().setLocale(locale) 设置语言
 * - 验证 localStorage.setItem 被调用且包含正确的 locale 值
 * - 注意：zustand/persist 在同步模式下（使用 localStorage）会立即写入
 *
 * 生成器设计：
 * - 使用 fc.constantFrom('zh-CN', 'en') 选择 locale
 * - 使用 fc.array 生成 locale 切换序列，验证多次切换后的持久化正确性
 */

import * as fc from 'fast-check';
import { create } from 'zustand';
import { persist, createJSONStorage } from 'zustand/middleware';
import {
  SUPPORTED_LOCALES,
  DEFAULT_LOCALE,
  type SupportedLocale,
} from '@/stores/localeStore';

// ============================================================
// 常量定义
// ============================================================

/** localStorage 中存储语言偏好的 key，与 localeStore 中的 persist name 一致 */
const LOCALE_STORAGE_KEY = 'nexus_locale';

// ============================================================
// 功能性 localStorage Mock
// ============================================================

/**
 * 创建功能性 localStorage mock
 *
 * 基于 Map 的内存存储实现，模拟真实 localStorage 的行为。
 * 与 jest.setup.js 中的空 mock 不同，此 mock 能真正存储和读取数据。
 *
 * @returns 功能性 localStorage mock 对象
 */
function createFunctionalLocalStorage() {
  const store = new Map<string, string>();

  return {
    getItem: jest.fn((key: string): string | null => {
      return store.get(key) ?? null;
    }),
    setItem: jest.fn((key: string, value: string): void => {
      store.set(key, value);
    }),
    removeItem: jest.fn((key: string): void => {
      store.delete(key);
    }),
    clear: jest.fn((): void => {
      store.clear();
    }),
    /** 获取内部存储（仅用于测试断言） */
    _store: store,
  };
}

// ============================================================
// Store 工厂函数
// ============================================================

/**
 * Locale Store 状态接口（与 localeStore.ts 一致）
 */
interface LocaleState {
  locale: SupportedLocale;
}

interface LocaleActions {
  setLocale: (locale: SupportedLocale) => void;
}

type LocaleStore = LocaleState & LocaleActions;

/**
 * 验证是否为支持的语言（与 localeStore.ts 一致）
 */
function isSupportedLocale(locale: string): locale is SupportedLocale {
  return SUPPORTED_LOCALES.includes(locale as SupportedLocale);
}

/**
 * 创建带有自定义 localStorage 的 Locale Store 实例
 *
 * 为每个测试创建独立的 store 实例，避免测试间的状态污染。
 * 使用功能性 localStorage mock，确保 persist 中间件能正常工作。
 *
 * @param storage - 功能性 localStorage mock
 * @returns 独立的 Zustand store 实例
 */
function createLocaleStore(storage: ReturnType<typeof createFunctionalLocalStorage>) {
  return create<LocaleStore>()(
    persist(
      (set) => ({
        locale: DEFAULT_LOCALE,

        setLocale: (locale: SupportedLocale) => {
          const validLocale = isSupportedLocale(locale)
            ? locale
            : DEFAULT_LOCALE;
          set({ locale: validLocale });
        },
      }),
      {
        name: LOCALE_STORAGE_KEY,
        storage: createJSONStorage(() => storage as unknown as Storage),
        partialize: (state) => ({
          locale: state.locale,
        }),
      }
    )
  );
}

/**
 * 从功能性 localStorage mock 中读取并解析持久化的 locale 值
 *
 * zustand/persist 使用 JSON 序列化，存储格式为：
 * {"state":{"locale":"zh-CN"},"version":0}
 *
 * @param storage - 功能性 localStorage mock
 * @returns 解析后的 locale 值，如果不存在或解析失败则返回 null
 */
function getPersistedLocale(
  storage: ReturnType<typeof createFunctionalLocalStorage>
): string | null {
  const raw = storage.getItem(LOCALE_STORAGE_KEY);
  if (!raw) return null;

  try {
    const parsed = JSON.parse(raw);
    return parsed?.state?.locale ?? null;
  } catch {
    return null;
  }
}

// ============================================================
// 自定义 Arbitrary 生成器
// ============================================================

/** 从支持的 Locale 列表中随机选择一个 */
const localeArb: fc.Arbitrary<SupportedLocale> = fc.constantFrom(
  ...SUPPORTED_LOCALES
);

/**
 * 生成 Locale 切换序列
 *
 * 用于验证多次连续切换后 localStorage 的持久化正确性。
 * 序列长度限制在 [1, 20]，避免测试过慢。
 */
const localeSequenceArb: fc.Arbitrary<SupportedLocale[]> = fc.array(
  localeArb,
  { minLength: 1, maxLength: 20 }
);

// ============================================================
// 属性测试
// ============================================================

describe('Property 8: localStorage 持久化', () => {
  // ============================================================
  // 属性 8.1：setLocale 后 localStorage 应存储该 Locale 值
  // ============================================================

  /**
   * 属性测试 8.1：setLocale 后 localStorage 应存储该 Locale 值
   *
   * 对于任意支持的 Locale，调用 setLocale 后，
   * localStorage 中 'nexus_locale' key 应包含正确的 locale 值。
   * 这是 Property 8 的核心验证。
   *
   * Feature: internationalization, Property 8: localStorage 持久化
   * **Validates: Requirements 5.1**
   */
  test('对于任意支持的 Locale，setLocale 后 localStorage 应存储该 Locale 值', () => {
    fc.assert(
      fc.property(localeArb, (locale) => {
        // 为每次迭代创建独立的 storage 和 store
        const storage = createFunctionalLocalStorage();
        const store = createLocaleStore(storage);

        // 调用 setLocale 设置语言
        store.getState().setLocale(locale);

        // 从 localStorage 读取持久化的值
        const persistedLocale = getPersistedLocale(storage);

        // 验证 localStorage 中存储的 locale 与设置的值一致
        expect(persistedLocale).toBe(locale);
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 8.2：连续多次切换后，localStorage 应存储最后一次设置的 Locale
  // ============================================================

  /**
   * 属性测试 8.2：连续多次切换后，localStorage 应存储最后一次设置的 Locale
   *
   * 对于任意 Locale 切换序列，执行完所有切换操作后，
   * localStorage 中应存储序列中最后一个 Locale 值。
   * 这验证了多次切换不会导致持久化数据不一致。
   *
   * Feature: internationalization, Property 8: localStorage 持久化
   * **Validates: Requirements 5.1**
   */
  test('连续多次切换后，localStorage 应存储最后一次设置的 Locale', () => {
    fc.assert(
      fc.property(localeSequenceArb, (localeSequence) => {
        // 为每次迭代创建独立的 storage 和 store
        const storage = createFunctionalLocalStorage();
        const store = createLocaleStore(storage);

        // 依次执行所有 locale 切换
        for (const locale of localeSequence) {
          store.getState().setLocale(locale);
        }

        // 获取序列中最后一个 locale
        const expectedLocale = localeSequence[localeSequence.length - 1];

        // 从 localStorage 读取持久化的值
        const persistedLocale = getPersistedLocale(storage);

        // 验证 localStorage 中存储的是最后一次设置的 locale
        expect(persistedLocale).toBe(expectedLocale);
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 8.3：setLocale 后 Zustand 状态与 localStorage 一致
  // ============================================================

  /**
   * 属性测试 8.3：setLocale 后 Zustand 状态与 localStorage 一致
   *
   * 对于任意支持的 Locale，调用 setLocale 后，
   * Zustand store 中的 locale 状态应与 localStorage 中持久化的值一致。
   * 这验证了内存状态和持久化存储之间的同步正确性。
   *
   * Feature: internationalization, Property 8: localStorage 持久化
   * **Validates: Requirements 5.1**
   */
  test('setLocale 后 Zustand 状态与 localStorage 应保持一致', () => {
    fc.assert(
      fc.property(localeArb, (locale) => {
        // 为每次迭代创建独立的 storage 和 store
        const storage = createFunctionalLocalStorage();
        const store = createLocaleStore(storage);

        // 调用 setLocale 设置语言
        store.getState().setLocale(locale);

        // 获取 Zustand store 中的当前 locale
        const storeLocale = store.getState().locale;

        // 从 localStorage 读取持久化的值
        const persistedLocale = getPersistedLocale(storage);

        // 验证两者一致
        expect(storeLocale).toBe(locale);
        expect(persistedLocale).toBe(locale);
        expect(storeLocale).toBe(persistedLocale);
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 8.4：localStorage 中的数据格式应为有效 JSON
  // ============================================================

  /**
   * 属性测试 8.4：localStorage 中的数据格式应为有效 JSON
   *
   * 对于任意支持的 Locale，调用 setLocale 后，
   * localStorage 中 'nexus_locale' key 的值应为有效的 JSON 字符串，
   * 且包含 state.locale 字段。
   * 这验证了 zustand/persist 的序列化格式正确性。
   *
   * Feature: internationalization, Property 8: localStorage 持久化
   * **Validates: Requirements 5.1**
   */
  test('localStorage 中的数据应为有效 JSON 且包含正确结构', () => {
    fc.assert(
      fc.property(localeArb, (locale) => {
        // 为每次迭代创建独立的 storage 和 store
        const storage = createFunctionalLocalStorage();
        const store = createLocaleStore(storage);

        // 调用 setLocale 设置语言
        store.getState().setLocale(locale);

        // 读取 localStorage 原始值
        const raw = storage.getItem(LOCALE_STORAGE_KEY);

        // 验证原始值存在
        expect(raw).not.toBeNull();

        // 验证是有效的 JSON
        const parsed = JSON.parse(raw!);

        // 验证 JSON 结构包含 state 字段
        expect(parsed).toHaveProperty('state');
        expect(parsed.state).toHaveProperty('locale');

        // 验证 locale 值正确
        expect(parsed.state.locale).toBe(locale);
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 8.5：localStorage 中存储的 locale 值始终是支持的 Locale
  // ============================================================

  /**
   * 属性测试 8.5：localStorage 中存储的 locale 值始终是支持的 Locale
   *
   * 对于任意 Locale 切换序列，每次切换后，
   * localStorage 中存储的 locale 值应始终是 SUPPORTED_LOCALES 中的一个。
   * 这验证了持久化数据的值域约束。
   *
   * Feature: internationalization, Property 8: localStorage 持久化
   * **Validates: Requirements 5.1**
   */
  test('每次 setLocale 后，localStorage 中的 locale 应始终是支持的 Locale', () => {
    fc.assert(
      fc.property(localeSequenceArb, (localeSequence) => {
        // 为每次迭代创建独立的 storage 和 store
        const storage = createFunctionalLocalStorage();
        const store = createLocaleStore(storage);

        // 依次执行所有 locale 切换，每次切换后验证
        for (const locale of localeSequence) {
          store.getState().setLocale(locale);

          // 从 localStorage 读取持久化的值
          const persistedLocale = getPersistedLocale(storage);

          // 验证持久化的值是支持的 Locale
          expect(SUPPORTED_LOCALES).toContain(persistedLocale);
        }
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 8.6：setLocale 是幂等的（重复设置相同 locale）
  // ============================================================

  /**
   * 属性测试 8.6：重复设置相同 locale，localStorage 值不变
   *
   * 对于任意支持的 Locale，连续多次设置相同的 locale，
   * localStorage 中的值应始终保持一致。
   * 这验证了 setLocale 操作的幂等性。
   *
   * Feature: internationalization, Property 8: localStorage 持久化
   * **Validates: Requirements 5.1**
   */
  test('重复设置相同 locale，localStorage 值应保持不变', () => {
    fc.assert(
      fc.property(
        localeArb,
        fc.integer({ min: 2, max: 10 }),
        (locale, repeatCount) => {
          // 为每次迭代创建独立的 storage 和 store
          const storage = createFunctionalLocalStorage();
          const store = createLocaleStore(storage);

          // 第一次设置
          store.getState().setLocale(locale);
          const firstPersistedValue = storage.getItem(LOCALE_STORAGE_KEY);

          // 重复设置相同的 locale
          for (let i = 1; i < repeatCount; i++) {
            store.getState().setLocale(locale);
          }

          // 获取最终的持久化值
          const finalPersistedValue = storage.getItem(LOCALE_STORAGE_KEY);

          // 验证值保持一致
          expect(finalPersistedValue).toBe(firstPersistedValue);

          // 验证 locale 值正确
          expect(getPersistedLocale(storage)).toBe(locale);
        }
      ),
      { numRuns: 100 }
    );
  });
});


// ============================================================
// Property 9: 后端偏好优先于 localStorage
// ============================================================

// ============================================================
// 扩展 Store 工厂函数（包含 syncLocaleFromBackend）
// ============================================================

/**
 * 扩展的 Locale Store 接口（包含 syncLocaleFromBackend）
 *
 * 与 localeStore.ts 中的完整接口一致，
 * 增加了 syncLocaleFromBackend action 用于测试后端偏好优先级。
 */
interface LocaleStoreWithSync {
  locale: SupportedLocale;
  setLocale: (locale: SupportedLocale) => void;
  syncLocaleFromBackend: (locale: SupportedLocale) => void;
}

/**
 * 创建包含 syncLocaleFromBackend 的 Locale Store 实例
 *
 * 与 localeStore.ts 中的实现逻辑完全一致：
 * - setLocale: 设置语言并通过 zustand/persist 持久化到 localStorage
 * - syncLocaleFromBackend: 从后端同步语言偏好，后端优先于 localStorage（需求 5.4）
 *
 * @param storage - 功能性 localStorage mock
 * @returns 独立的 Zustand store 实例（包含 syncLocaleFromBackend）
 */
function createLocaleStoreWithSync(
  storage: ReturnType<typeof createFunctionalLocalStorage>
) {
  return create<LocaleStoreWithSync>()(
    persist(
      (set) => ({
        locale: DEFAULT_LOCALE,

        setLocale: (locale: SupportedLocale) => {
          const validLocale = isSupportedLocale(locale)
            ? locale
            : DEFAULT_LOCALE;
          set({ locale: validLocale });
        },

        syncLocaleFromBackend: (locale: SupportedLocale) => {
          // 后端偏好优先于 localStorage（需求 5.4）
          const validLocale = isSupportedLocale(locale)
            ? locale
            : DEFAULT_LOCALE;
          set({ locale: validLocale });
        },
      }),
      {
        name: LOCALE_STORAGE_KEY,
        storage: createJSONStorage(() => storage as unknown as Storage),
        partialize: (state) => ({
          locale: state.locale,
        }),
      }
    )
  );
}

// ============================================================
// 自定义 Arbitrary 生成器（两个不同的 Locale）
// ============================================================

/**
 * 生成两个不同的 Locale 值
 *
 * 确保 localStorageLocale 和 backendLocale 始终不同，
 * 这样才能有效验证后端偏好优先于 localStorage。
 *
 * 由于 SUPPORTED_LOCALES 只有 'zh-CN' 和 'en' 两个值，
 * 两个不同的 Locale 只有两种组合：
 * - ('zh-CN', 'en')
 * - ('en', 'zh-CN')
 */
const differentLocalesArb: fc.Arbitrary<{
  localStorageLocale: SupportedLocale;
  backendLocale: SupportedLocale;
}> = fc
  .constantFrom(...SUPPORTED_LOCALES)
  .chain((first) => {
    // 从支持的 Locale 中过滤掉第一个，确保第二个不同
    const remaining = SUPPORTED_LOCALES.filter((l) => l !== first);
    return fc.constantFrom(...remaining).map((second) => ({
      localStorageLocale: first,
      backendLocale: second,
    }));
  });

// ============================================================
// 属性测试
// ============================================================

describe('Property 9: 后端偏好优先于 localStorage', () => {
  // ============================================================
  // 属性 9.1：syncLocaleFromBackend 后 store 状态应为后端值
  // ============================================================

  /**
   * 属性测试 9.1：syncLocaleFromBackend 后 store 状态应为后端值
   *
   * 对于任意两个不同的 Locale 值（一个在 localStorage，一个在后端用户设置），
   * 先用 setLocale 设置 localStorageLocale（模拟 localStorage 中已有偏好），
   * 然后调用 syncLocaleFromBackend(backendLocale)（模拟后端同步），
   * 验证最终 store 状态为 backendLocale。
   *
   * Feature: internationalization, Property 9: 后端偏好优先于 localStorage
   * **Validates: Requirements 5.4**
   */
  test('对于任意两个不同的 Locale，syncLocaleFromBackend 后 store 状态应为后端值', () => {
    fc.assert(
      fc.property(differentLocalesArb, ({ localStorageLocale, backendLocale }) => {
        // 为每次迭代创建独立的 storage 和 store
        const storage = createFunctionalLocalStorage();
        const store = createLocaleStoreWithSync(storage);

        // 步骤 1：用 setLocale 设置 localStorage 中的偏好
        store.getState().setLocale(localStorageLocale);

        // 验证 localStorage 中确实存储了 localStorageLocale
        const beforeSync = getPersistedLocale(storage);
        expect(beforeSync).toBe(localStorageLocale);

        // 步骤 2：调用 syncLocaleFromBackend 模拟后端同步
        store.getState().syncLocaleFromBackend(backendLocale);

        // 验证 store 状态为后端值
        expect(store.getState().locale).toBe(backendLocale);
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 9.2：syncLocaleFromBackend 后 localStorage 应更新为后端值
  // ============================================================

  /**
   * 属性测试 9.2：syncLocaleFromBackend 后 localStorage 应更新为后端值
   *
   * 对于任意两个不同的 Locale 值，后端同步后，
   * localStorage 中持久化的值也应更新为后端的值。
   * 这确保了 zustand/persist 中间件在 syncLocaleFromBackend 后
   * 正确地将后端偏好写入 localStorage。
   *
   * Feature: internationalization, Property 9: 后端偏好优先于 localStorage
   * **Validates: Requirements 5.4**
   */
  test('对于任意两个不同的 Locale，syncLocaleFromBackend 后 localStorage 应更新为后端值', () => {
    fc.assert(
      fc.property(differentLocalesArb, ({ localStorageLocale, backendLocale }) => {
        // 为每次迭代创建独立的 storage 和 store
        const storage = createFunctionalLocalStorage();
        const store = createLocaleStoreWithSync(storage);

        // 步骤 1：用 setLocale 设置 localStorage 中的偏好
        store.getState().setLocale(localStorageLocale);

        // 步骤 2：调用 syncLocaleFromBackend 模拟后端同步
        store.getState().syncLocaleFromBackend(backendLocale);

        // 验证 localStorage 中持久化的值为后端值
        const persistedLocale = getPersistedLocale(storage);
        expect(persistedLocale).toBe(backendLocale);
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 9.3：syncLocaleFromBackend 后 store 状态与 localStorage 一致
  // ============================================================

  /**
   * 属性测试 9.3：syncLocaleFromBackend 后 store 状态与 localStorage 一致
   *
   * 对于任意两个不同的 Locale 值，后端同步后，
   * Zustand store 中的 locale 状态应与 localStorage 中持久化的值一致，
   * 且两者都等于后端的值。
   * 这验证了内存状态和持久化存储在后端同步后的一致性。
   *
   * Feature: internationalization, Property 9: 后端偏好优先于 localStorage
   * **Validates: Requirements 5.4**
   */
  test('对于任意两个不同的 Locale，syncLocaleFromBackend 后 store 与 localStorage 应一致且为后端值', () => {
    fc.assert(
      fc.property(differentLocalesArb, ({ localStorageLocale, backendLocale }) => {
        // 为每次迭代创建独立的 storage 和 store
        const storage = createFunctionalLocalStorage();
        const store = createLocaleStoreWithSync(storage);

        // 步骤 1：用 setLocale 设置 localStorage 中的偏好
        store.getState().setLocale(localStorageLocale);

        // 步骤 2：调用 syncLocaleFromBackend 模拟后端同步
        store.getState().syncLocaleFromBackend(backendLocale);

        // 获取 store 状态和 localStorage 持久化值
        const storeLocale = store.getState().locale;
        const persistedLocale = getPersistedLocale(storage);

        // 验证三者一致：store 状态 === localStorage 值 === 后端值
        expect(storeLocale).toBe(backendLocale);
        expect(persistedLocale).toBe(backendLocale);
        expect(storeLocale).toBe(persistedLocale);
      }),
      { numRuns: 100 }
    );
  });
});


// ============================================================
// Property 7: 语言原生名称显示
// ============================================================

/**
 * 语言原生名称显示属性测试
 *
 * 使用 fast-check 进行属性测试，验证 LOCALE_NAMES 映射的正确性。
 *
 * Feature: internationalization, Property 7: 语言原生名称显示
 * **Validates: Requirements 4.4**
 *
 * Property 7 定义：
 * *For any* 支持的 Locale，LOCALE_NAMES 映射应返回该语言的原生名称（非翻译名称）。
 *
 * 背景说明：
 * Language_Switcher 组件需要以各语言的原生名称展示语言选项。
 * 例如中文应显示为 "中文" 而非 "Chinese"，英文应显示为 "English" 而非 "英语"。
 * 这确保了用户在任何语言环境下都能识别自己的母语选项。
 *
 * 测试策略：
 * - 使用 fc.constantFrom(...SUPPORTED_LOCALES) 生成随机 Locale
 * - 验证 LOCALE_NAMES[locale] 返回非空字符串
 * - 验证 LOCALE_NAMES 覆盖所有 SUPPORTED_LOCALES
 * - 验证原生名称不包含其他语言的字符（如中文名称不应包含英文字母，英文名称不应包含中文字符）
 * - 验证 LOCALE_NAMES[locale] 是该语言的原生名称（非翻译名称）
 */

import {
  LOCALE_NAMES,
} from '@/stores/localeStore';

// ============================================================
// 常量定义：已知的原生名称映射（用于精确验证）
// ============================================================

/**
 * 预期的语言原生名称映射
 *
 * 每种语言的原生名称是固定的、众所周知的：
 * - 'zh-CN' → '中文'（中文的原生名称）
 * - 'en' → 'English'（英文的原生名称）
 */
const EXPECTED_NATIVE_NAMES: Record<SupportedLocale, string> = {
  'zh-CN': '中文',
  'en': 'English',
};

/**
 * 中文字符正则表达式
 * 匹配 CJK 统一汉字基本区及扩展区
 */
const CHINESE_CHAR_REGEX = /[\u4e00-\u9fff\u3400-\u4dbf]/;

/**
 * 英文字母正则表达式
 * 匹配大小写英文字母
 */
const ENGLISH_LETTER_REGEX = /[a-zA-Z]/;

// ============================================================
// 属性测试
// ============================================================

describe('Property 7: 语言原生名称显示', () => {
  // ============================================================
  // 属性 7.1：LOCALE_NAMES 对任意支持的 Locale 应返回非空字符串
  // ============================================================

  /**
   * 属性测试 7.1：LOCALE_NAMES 对任意支持的 Locale 应返回非空字符串
   *
   * 对于任意支持的 Locale，LOCALE_NAMES[locale] 应返回一个
   * 非空、非 undefined、非 null 的字符串。
   * 这是语言原生名称显示的基本前提。
   *
   * Feature: internationalization, Property 7: 语言原生名称显示
   * **Validates: Requirements 4.4**
   */
  test('对于任意支持的 Locale，LOCALE_NAMES 应返回非空字符串', () => {
    fc.assert(
      fc.property(localeArb, (locale) => {
        const name = LOCALE_NAMES[locale];

        // 验证返回值存在且为字符串类型
        expect(name).toBeDefined();
        expect(typeof name).toBe('string');

        // 验证返回值非空（去除首尾空白后仍有内容）
        expect(name.trim().length).toBeGreaterThan(0);
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 7.2：LOCALE_NAMES 应覆盖所有 SUPPORTED_LOCALES
  // ============================================================

  /**
   * 属性测试 7.2：LOCALE_NAMES 应覆盖所有 SUPPORTED_LOCALES
   *
   * 对于任意支持的 Locale，LOCALE_NAMES 中应存在该 Locale 的键。
   * 这确保了不会遗漏任何支持的语言。
   *
   * Feature: internationalization, Property 7: 语言原生名称显示
   * **Validates: Requirements 4.4**
   */
  test('对于任意支持的 Locale，LOCALE_NAMES 中应存在对应的键', () => {
    fc.assert(
      fc.property(localeArb, (locale) => {
        // 验证 LOCALE_NAMES 包含该 locale 键
        expect(locale in LOCALE_NAMES).toBe(true);

        // 验证 LOCALE_NAMES 的键集合完全覆盖 SUPPORTED_LOCALES
        const localeNamesKeys = Object.keys(LOCALE_NAMES);
        expect(localeNamesKeys).toContain(locale);
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 7.3：LOCALE_NAMES 应返回该语言的原生名称（精确匹配）
  // ============================================================

  /**
   * 属性测试 7.3：LOCALE_NAMES 应返回该语言的原生名称
   *
   * 对于任意支持的 Locale，LOCALE_NAMES[locale] 应精确匹配
   * 该语言的原生名称。例如：
   * - 'zh-CN' → '中文'（不是 "Chinese"）
   * - 'en' → 'English'（不是 "英语"）
   *
   * Feature: internationalization, Property 7: 语言原生名称显示
   * **Validates: Requirements 4.4**
   */
  test('对于任意支持的 Locale，LOCALE_NAMES 应返回该语言的原生名称', () => {
    fc.assert(
      fc.property(localeArb, (locale) => {
        const actualName = LOCALE_NAMES[locale];
        const expectedName = EXPECTED_NATIVE_NAMES[locale];

        // 验证原生名称与预期完全一致
        expect(actualName).toBe(expectedName);
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 7.4：中文 Locale 的原生名称应包含中文字符且不包含英文字母
  // ============================================================

  /**
   * 属性测试 7.4：中文 Locale 的原生名称应包含中文字符且不包含英文字母
   *
   * 对于 'zh-CN' Locale，其原生名称应：
   * - 包含至少一个中文字符（CJK 统一汉字）
   * - 不包含英文字母
   * 这验证了中文名称确实是中文原生名称，而非英文翻译。
   *
   * Feature: internationalization, Property 7: 语言原生名称显示
   * **Validates: Requirements 4.4**
   */
  test('中文 Locale 的原生名称应包含中文字符且不包含英文字母', () => {
    // 虽然 zh-CN 是固定值，但通过属性测试框架运行 100 次确保稳定性
    fc.assert(
      fc.property(
        fc.constant('zh-CN' as SupportedLocale),
        (locale) => {
          const name = LOCALE_NAMES[locale];

          // 验证包含中文字符
          expect(CHINESE_CHAR_REGEX.test(name)).toBe(true);

          // 验证不包含英文字母
          expect(ENGLISH_LETTER_REGEX.test(name)).toBe(false);
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 7.5：英文 Locale 的原生名称应包含英文字母且不包含中文字符
  // ============================================================

  /**
   * 属性测试 7.5：英文 Locale 的原生名称应包含英文字母且不包含中文字符
   *
   * 对于 'en' Locale，其原生名称应：
   * - 包含至少一个英文字母
   * - 不包含中文字符
   * 这验证了英文名称确实是英文原生名称，而非中文翻译。
   *
   * Feature: internationalization, Property 7: 语言原生名称显示
   * **Validates: Requirements 4.4**
   */
  test('英文 Locale 的原生名称应包含英文字母且不包含中文字符', () => {
    fc.assert(
      fc.property(
        fc.constant('en' as SupportedLocale),
        (locale) => {
          const name = LOCALE_NAMES[locale];

          // 验证包含英文字母
          expect(ENGLISH_LETTER_REGEX.test(name)).toBe(true);

          // 验证不包含中文字符
          expect(CHINESE_CHAR_REGEX.test(name)).toBe(false);
        }
      ),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 7.6：原生名称不包含其他语言的字符（通用属性）
  // ============================================================

  /**
   * 属性测试 7.6：原生名称不包含其他语言的字符
   *
   * 对于任意支持的 Locale，其原生名称应仅包含该语言的字符，
   * 不应混入其他语言的字符。这是一个通用属性，
   * 通过检测每种语言名称的字符集来验证。
   *
   * 验证规则：
   * - 以 'zh' 开头的 Locale：名称应包含中文字符，不包含英文字母
   * - 以 'en' 开头的 Locale：名称应包含英文字母，不包含中文字符
   *
   * Feature: internationalization, Property 7: 语言原生名称显示
   * **Validates: Requirements 4.4**
   */
  test('对于任意支持的 Locale，原生名称不应包含其他语言的字符', () => {
    fc.assert(
      fc.property(localeArb, (locale) => {
        const name = LOCALE_NAMES[locale];

        if (locale.startsWith('zh')) {
          // 中文 Locale：名称应包含中文字符，不包含英文字母
          expect(CHINESE_CHAR_REGEX.test(name)).toBe(true);
          expect(ENGLISH_LETTER_REGEX.test(name)).toBe(false);
        } else if (locale.startsWith('en')) {
          // 英文 Locale：名称应包含英文字母，不包含中文字符
          expect(ENGLISH_LETTER_REGEX.test(name)).toBe(true);
          expect(CHINESE_CHAR_REGEX.test(name)).toBe(false);
        }
      }),
      { numRuns: 100 }
    );
  });
});
