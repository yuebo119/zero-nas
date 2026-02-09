/**
 * 语言偏好状态管理
 * 使用 Zustand + persist 中间件管理语言偏好
 *
 * 功能：
 * - 管理当前语言状态（zh-CN / en）
 * - 通过 zustand/persist 自动持久化到 localStorage
 * - 支持从后端用户设置同步语言偏好
 * - 后端偏好优先于 localStorage（需求 5.4）
 */

import { create } from "zustand";
import { persist, createJSONStorage } from "zustand/middleware";

/**
 * 支持的语言类型
 */
export type SupportedLocale = "zh-CN" | "en";

/**
 * 支持的语言列表（只读元组）
 */
export const SUPPORTED_LOCALES: readonly SupportedLocale[] = [
  "zh-CN",
  "en",
] as const;

/**
 * 默认语言
 */
export const DEFAULT_LOCALE: SupportedLocale = "zh-CN";

/**
 * 语言显示名称映射（使用各语言的原生名称）
 */
export const LOCALE_NAMES: Record<SupportedLocale, string> = {
  "zh-CN": "中文",
  en: "English",
};

/**
 * 语言状态接口
 */
interface LocaleState {
  /** 当前语言 */
  locale: SupportedLocale;
}

/**
 * 语言操作接口
 */
interface LocaleActions {
  /**
   * 设置语言
   * 更新 Zustand 状态，zustand/persist 自动同步到 localStorage
   * @param locale - 目标语言
   */
  setLocale: (locale: SupportedLocale) => void;

  /**
   * 从后端用户设置同步语言偏好
   * 当用户在新设备登录时，从后端恢复语言偏好
   * 后端偏好优先于 localStorage（需求 5.4）
   * @param locale - 后端返回的语言偏好
   */
  syncLocaleFromBackend: (locale: SupportedLocale) => void;
}

/**
 * 语言 Store 完整类型
 */
type LocaleStore = LocaleState & LocaleActions;

/**
 * 验证是否为支持的语言
 * @param locale - 待验证的语言标识
 * @returns 是否为支持的语言
 */
function isSupportedLocale(locale: string): locale is SupportedLocale {
  return SUPPORTED_LOCALES.includes(locale as SupportedLocale);
}

/**
 * 语言偏好 Store
 *
 * 使用 zustand/persist 中间件自动持久化到 localStorage
 * localStorage key: 'nexus_locale'
 */
export const useLocaleStore = create<LocaleStore>()(
  persist(
    (set) => ({
      locale: DEFAULT_LOCALE,

      setLocale: (locale: SupportedLocale) => {
        // 验证语言是否支持，不支持则回退到默认语言
        const validLocale = isSupportedLocale(locale)
          ? locale
          : DEFAULT_LOCALE;
        set({ locale: validLocale });
      },

      syncLocaleFromBackend: (locale: SupportedLocale) => {
        // 后端偏好优先于 localStorage（需求 5.4）
        // 验证后端返回的语言是否支持
        const validLocale = isSupportedLocale(locale)
          ? locale
          : DEFAULT_LOCALE;
        set({ locale: validLocale });
      },
    }),
    {
      name: "nexus_locale",
      storage: createJSONStorage(() => localStorage),
      partialize: (state) => ({
        locale: state.locale,
      }),
    }
  )
);

/**
 * 选择器：获取当前语言
 */
export const selectLocale = (state: LocaleStore) => state.locale;
