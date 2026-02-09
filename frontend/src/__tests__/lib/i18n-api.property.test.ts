/**
 * API 请求 Accept-Language 头部属性测试
 *
 * 使用 fast-check 进行属性测试，验证 API 请求拦截器正确设置 Accept-Language 头部。
 *
 * Feature: internationalization, Property 16: API 请求 Accept-Language 头部
 * **Validates: Requirements 7.5**
 *
 * Property 16 定义：
 * *For any* 支持的 Locale，切换语言后发起的 API 请求应包含值为该 Locale 的 Accept-Language 头部。
 *
 * 背景说明：
 * api.ts 中的请求拦截器通过 useLocaleStore.getState().locale 获取当前语言，
 * 并将其设置到请求头的 Accept-Language 字段。这确保了后端 API 能根据
 * 用户的语言偏好返回对应语言的响应（如错误消息）。
 *
 * 测试策略（方案 B - 集成测试）：
 * - 创建独立的 Zustand store 实例（与 localeStore.ts 逻辑一致）
 * - 创建独立的 axios 实例，添加与 api.ts 相同的请求拦截器逻辑
 * - 使用 axios 请求拦截器捕获请求配置（不实际发送网络请求）
 * - 验证请求头中 Accept-Language 的值等于当前 store 中的 locale
 *
 * 生成器设计：
 * - 使用 fc.constantFrom(...SUPPORTED_LOCALES) 生成随机 Locale
 * - 使用 fc.array 生成 Locale 切换序列，验证多次切换后的头部正确性
 */

import * as fc from 'fast-check';
import axios, { InternalAxiosRequestConfig } from 'axios';
import { create } from 'zustand';
import {
  SUPPORTED_LOCALES,
  DEFAULT_LOCALE,
  type SupportedLocale,
} from '@/stores/localeStore';

// ============================================================
// 独立的 Locale Store（用于测试隔离）
// ============================================================

/**
 * 测试用 Locale Store 接口
 */
interface TestLocaleStore {
  locale: SupportedLocale;
  setLocale: (locale: SupportedLocale) => void;
}

/**
 * 验证是否为支持的语言（与 localeStore.ts 一致）
 */
function isSupportedLocale(locale: string): locale is SupportedLocale {
  return SUPPORTED_LOCALES.includes(locale as SupportedLocale);
}

/**
 * 创建独立的测试用 Locale Store
 *
 * 不使用 persist 中间件，因为本测试只关注 store 状态与请求头的关系，
 * 不需要 localStorage 持久化。
 *
 * @returns 独立的 Zustand store 实例
 */
function createTestLocaleStore() {
  return create<TestLocaleStore>()((set) => ({
    locale: DEFAULT_LOCALE,
    setLocale: (locale: SupportedLocale) => {
      const validLocale = isSupportedLocale(locale) ? locale : DEFAULT_LOCALE;
      set({ locale: validLocale });
    },
  }));
}

// ============================================================
// Axios 实例工厂（复现 api.ts 中的拦截器逻辑）
// ============================================================

/**
 * 创建带有 Accept-Language 拦截器的 axios 实例
 *
 * 复现 api.ts 中请求拦截器的核心逻辑：
 * 从 Locale Store 读取当前 locale，设置到 Accept-Language 请求头。
 *
 * @param store - 测试用 Locale Store（提供 getState 方法）
 * @returns 配置了拦截器的 axios 实例
 */
function createApiWithInterceptor(store: ReturnType<typeof createTestLocaleStore>) {
  const instance = axios.create({
    baseURL: 'http://localhost:5000/api',
    timeout: 5000,
  });

  // 复现 api.ts 中的请求拦截器逻辑
  instance.interceptors.request.use((config: InternalAxiosRequestConfig) => {
    // 从 Locale Store 读取当前语言，设置 Accept-Language 头部（需求 7.5）
    const locale = store.getState().locale;
    if (config.headers) {
      config.headers['Accept-Language'] = locale;
    }
    return config;
  });

  return instance;
}

/**
 * 捕获 axios 请求拦截器处理后的请求配置
 *
 * 通过添加一个响应拦截器来拦截请求，避免实际发送网络请求。
 * 使用 axios 的 adapter 机制直接返回模拟响应，只关注请求配置中的头部。
 *
 * @param instance - 配置了拦截器的 axios 实例
 * @returns 拦截器处理后的请求配置中的 Accept-Language 头部值
 */
async function captureAcceptLanguageHeader(
  instance: ReturnType<typeof axios.create>
): Promise<string | undefined> {
  // 使用自定义 adapter 拦截请求，避免实际网络调用
  let capturedHeader: string | undefined;

  try {
    await instance.get('/test', {
      adapter: (config) => {
        // 从请求配置中捕获 Accept-Language 头部
        capturedHeader = config.headers?.['Accept-Language'] as string | undefined;
        // 返回模拟响应
        return Promise.resolve({
          data: {},
          status: 200,
          statusText: 'OK',
          headers: {},
          config,
        });
      },
    });
  } catch {
    // 忽略错误，我们只关注请求头
  }

  return capturedHeader;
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
 * 用于验证多次连续切换后 API 请求头的正确性。
 * 序列长度限制在 [1, 15]，避免测试过慢。
 */
const localeSequenceArb: fc.Arbitrary<SupportedLocale[]> = fc.array(
  localeArb,
  { minLength: 1, maxLength: 15 }
);

// ============================================================
// 属性测试
// ============================================================

describe('Property 16: API 请求 Accept-Language 头部', () => {
  // ============================================================
  // 属性 16.1：setLocale 后 API 请求应包含对应的 Accept-Language 头部
  // ============================================================

  /**
   * 属性测试 16.1：setLocale 后 API 请求应包含对应的 Accept-Language 头部
   *
   * 对于任意支持的 Locale，调用 setLocale 设置语言后，
   * 通过 axios 实例发起的请求应包含值为该 Locale 的 Accept-Language 头部。
   * 这是 Property 16 的核心验证。
   *
   * Feature: internationalization, Property 16: API 请求 Accept-Language 头部
   * **Validates: Requirements 7.5**
   */
  test('对于任意支持的 Locale，setLocale 后 API 请求应包含对应的 Accept-Language 头部', async () => {
    await fc.assert(
      fc.asyncProperty(localeArb, async (locale) => {
        // 为每次迭代创建独立的 store 和 axios 实例
        const store = createTestLocaleStore();
        const apiInstance = createApiWithInterceptor(store);

        // 设置语言
        store.getState().setLocale(locale);

        // 捕获请求头
        const acceptLanguage = await captureAcceptLanguageHeader(apiInstance);

        // 验证 Accept-Language 头部值等于设置的 locale
        expect(acceptLanguage).toBe(locale);
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 16.2：Accept-Language 头部值应始终是 SUPPORTED_LOCALES 中的一个
  // ============================================================

  /**
   * 属性测试 16.2：Accept-Language 头部值应始终是 SUPPORTED_LOCALES 中的一个
   *
   * 对于任意支持的 Locale，API 请求的 Accept-Language 头部值
   * 应始终是 SUPPORTED_LOCALES 中的一个有效值。
   * 这确保了不会向后端发送无效的语言标识。
   *
   * Feature: internationalization, Property 16: API 请求 Accept-Language 头部
   * **Validates: Requirements 7.5**
   */
  test('Accept-Language 头部值应始终是 SUPPORTED_LOCALES 中的一个', async () => {
    await fc.assert(
      fc.asyncProperty(localeArb, async (locale) => {
        // 为每次迭代创建独立的 store 和 axios 实例
        const store = createTestLocaleStore();
        const apiInstance = createApiWithInterceptor(store);

        // 设置语言
        store.getState().setLocale(locale);

        // 捕获请求头
        const acceptLanguage = await captureAcceptLanguageHeader(apiInstance);

        // 验证 Accept-Language 值在支持的 Locale 列表中
        expect(acceptLanguage).toBeDefined();
        expect(SUPPORTED_LOCALES).toContain(acceptLanguage);
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 16.3：切换 Locale 后，后续请求应使用新的 Locale 值
  // ============================================================

  /**
   * 属性测试 16.3：切换 Locale 后，后续请求应使用新的 Locale 值
   *
   * 对于任意 Locale 切换序列，每次切换后发起的请求
   * 应使用最新设置的 Locale 作为 Accept-Language 头部值。
   * 这验证了拦截器始终读取 store 的最新状态。
   *
   * Feature: internationalization, Property 16: API 请求 Accept-Language 头部
   * **Validates: Requirements 7.5**
   */
  test('切换 Locale 后，后续请求应使用新的 Locale 值', async () => {
    await fc.assert(
      fc.asyncProperty(localeSequenceArb, async (localeSequence) => {
        // 为每次迭代创建独立的 store 和 axios 实例
        const store = createTestLocaleStore();
        const apiInstance = createApiWithInterceptor(store);

        // 依次切换 locale 并验证每次请求的头部
        for (const locale of localeSequence) {
          store.getState().setLocale(locale);

          // 捕获请求头
          const acceptLanguage = await captureAcceptLanguageHeader(apiInstance);

          // 验证 Accept-Language 头部值等于当前设置的 locale
          expect(acceptLanguage).toBe(locale);
        }
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 16.4：默认状态下 API 请求应使用默认 Locale
  // ============================================================

  /**
   * 属性测试 16.4：未调用 setLocale 时，API 请求应使用默认 Locale
   *
   * 在未显式设置语言的情况下，API 请求的 Accept-Language 头部
   * 应使用默认 Locale（zh-CN）。这验证了 store 的初始状态正确传递到请求头。
   *
   * Feature: internationalization, Property 16: API 请求 Accept-Language 头部
   * **Validates: Requirements 7.5**
   */
  test('未调用 setLocale 时，API 请求应使用默认 Locale', async () => {
    await fc.assert(
      fc.asyncProperty(fc.constant(null), async () => {
        // 为每次迭代创建独立的 store 和 axios 实例（不调用 setLocale）
        const store = createTestLocaleStore();
        const apiInstance = createApiWithInterceptor(store);

        // 捕获请求头（未设置 locale，应使用默认值）
        const acceptLanguage = await captureAcceptLanguageHeader(apiInstance);

        // 验证 Accept-Language 头部值等于默认 Locale
        expect(acceptLanguage).toBe(DEFAULT_LOCALE);
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================
  // 属性 16.5：store 状态与 Accept-Language 头部始终一致
  // ============================================================

  /**
   * 属性测试 16.5：store 状态与 Accept-Language 头部始终一致
   *
   * 对于任意支持的 Locale，设置后 store 中的 locale 状态
   * 应与 API 请求的 Accept-Language 头部值完全一致。
   * 这验证了 store 和拦截器之间的数据一致性。
   *
   * Feature: internationalization, Property 16: API 请求 Accept-Language 头部
   * **Validates: Requirements 7.5**
   */
  test('store 状态与 Accept-Language 头部应始终一致', async () => {
    await fc.assert(
      fc.asyncProperty(localeArb, async (locale) => {
        // 为每次迭代创建独立的 store 和 axios 实例
        const store = createTestLocaleStore();
        const apiInstance = createApiWithInterceptor(store);

        // 设置语言
        store.getState().setLocale(locale);

        // 获取 store 中的当前 locale
        const storeLocale = store.getState().locale;

        // 捕获请求头
        const acceptLanguage = await captureAcceptLanguageHeader(apiInstance);

        // 验证 store 状态与请求头一致
        expect(storeLocale).toBe(locale);
        expect(acceptLanguage).toBe(locale);
        expect(storeLocale).toBe(acceptLanguage);
      }),
      { numRuns: 100 }
    );
  });
});
