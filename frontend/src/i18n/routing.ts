import { defineRouting } from 'next-intl/routing';

/**
 * 国际化路由配置
 *
 * 定义支持的语言列表、默认语言和 URL 前缀策略。
 * 该配置被 middleware 和 navigation API 共享使用。
 *
 * - locales: 支持的语言列表（简体中文、英文）
 * - defaultLocale: 默认语言（简体中文）
 * - localePrefix: URL 前缀策略
 *   - 'as-needed': 默认语言不显示前缀（/files），其他语言显示前缀（/en/files）
 */
export const routing = defineRouting({
  locales: ['zh-CN', 'en'],
  defaultLocale: 'zh-CN',
  localePrefix: 'as-needed',
});

/** 支持的语言类型 */
export type SupportedLocale = (typeof routing.locales)[number];
