import { defineRouting } from 'next-intl/routing';

/** 静态导出构建（后端单文件 exe 内嵌前端）标记：由 scripts/build-static.js 注入 */
export const isStaticExport = process.env.NEXT_PUBLIC_STATIC_EXPORT === 'true';

/**
 * 解析 URL 语言前缀策略。
 * - 静态导出不支持 middleware 重写/重定向，必须显式前缀（always）才能预生成各语言页面；
 * - Next standalone（Docker 前后端分离部署）保留 as-needed 与 middleware 行为。
 */
export function resolveLocalePrefix(staticExport: boolean): 'as-needed' | 'always' {
  return staticExport ? 'always' : 'as-needed';
}

/**
 * 国际化路由配置
 *
 * 定义支持的语言列表、默认语言和 URL 前缀策略。
 * 该配置被 middleware 和 navigation API 共享使用。
 *
 * - locales: 支持的语言列表（简体中文、英文）
 * - defaultLocale: 默认语言（简体中文）
 * - localePrefix: URL 前缀策略
 *   - standalone：'as-needed' 默认语言不显示前缀（/files），其他语言显示前缀（/en/files）
 *   - 静态导出：'always' 所有路径带语言前缀（/zh-CN/files、/en/files），后端负责旧路径重定向
 */
export const routing = defineRouting({
  locales: ['zh-CN', 'en'],
  defaultLocale: 'zh-CN',
  localePrefix: resolveLocalePrefix(isStaticExport),
});

/** 支持的语言类型 */
export type SupportedLocale = (typeof routing.locales)[number];
