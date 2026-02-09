import { createNavigation } from 'next-intl/navigation';
import { routing } from './routing';

/**
 * 本地化导航 API
 *
 * 基于 next-intl 的 createNavigation 创建本地化的导航工具。
 * 这些工具会自动处理 URL 中的语言前缀，确保导航时保持当前语言上下文。
 *
 * 导出的 API：
 * - Link: 本地化的 <Link> 组件，替代 next/link
 * - useRouter: 本地化的 useRouter Hook，替代 next/navigation 的 useRouter
 * - usePathname: 本地化的 usePathname Hook，返回不含 locale 前缀的路径
 * - getPathname: 根据 locale 和 href 生成本地化路径
 *
 * 使用示例：
 * ```tsx
 * import { Link, useRouter, usePathname } from '@/i18n/navigation';
 *
 * // 本地化链接（自动添加语言前缀）
 * <Link href="/files">文件管理</Link>
 *
 * // 本地化路由跳转
 * const router = useRouter();
 * router.push('/settings');
 *
 * // 获取不含 locale 前缀的当前路径
 * const pathname = usePathname(); // '/files' 而非 '/zh-CN/files'
 * ```
 */
export const { Link, useRouter, usePathname, getPathname } =
  createNavigation(routing);
