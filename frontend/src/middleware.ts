import createMiddleware from 'next-intl/middleware';
import { routing } from './i18n/routing';

/**
 * Next.js 国际化中间件
 *
 * 基于 next-intl 的 createMiddleware 创建，负责：
 * 1. 语言检测：读取浏览器 Accept-Language 头部，自动匹配支持的语言
 * 2. 路由重定向：将不带语言前缀的 URL 重定向到带前缀的 URL
 * 3. 无效语言处理：将无效的语言前缀重定向到默认语言（zh-CN）
 * 4. Cookie 持久化：通过 cookie 记住用户的语言选择
 *
 * 路由策略（localePrefix: 'as-needed'）：
 * - 默认语言（zh-CN）：不显示前缀，如 /files
 * - 其他语言（en）：显示前缀，如 /en/files
 *
 * 示例：
 * - /files → 检测语言，zh-CN 用户直接访问，en 用户重定向到 /en/files
 * - /en/files → 使用英文 locale
 * - /fr/files → 无效语言，重定向到 /files（默认 zh-CN）
 */
export default createMiddleware(routing);

/**
 * 中间件匹配器配置
 *
 * 使用正则排除不需要国际化处理的路径：
 * - api: 后端 API 路由，不受 locale 影响
 * - _next: Next.js 内部资源（静态文件、HMR 等）
 * - .*\\..* : 包含扩展名的静态资源文件（如 .ico、.png、.svg、.js、.css 等）
 */
export const config = {
  matcher: ['/((?!api|_next|.*\\..*).*)'],
};
