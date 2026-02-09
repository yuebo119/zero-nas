/**
 * 语言切换组件
 *
 * 提供下拉菜单让用户手动切换界面语言。
 * 支持 compact（紧凑）和 full（完整）两种变体。
 *
 * 功能特性：
 * - 使用 shadcn/ui DropdownMenu 组件构建下拉菜单
 * - 展示所有支持语言的原生名称（中文、English）
 * - 切换时通过 next-intl useRouter 进行路由切换，保持当前路径
 * - 同时更新 Locale Store 持久化语言偏好到 localStorage
 * - compact 变体：仅显示 Globe 图标 + 当前语言代码，适合导航栏紧凑布局
 * - full 变体：显示 Globe 图标 + 当前语言原生名称 + 下拉箭头，适合设置页面
 *
 * @module LanguageSwitcher
 * @see 需求 4.1 - 在导航栏或设置页面中展示可用语言列表
 * @see 需求 4.2 - 立即切换界面语言，无需刷新页面
 * @see 需求 4.3 - 显示当前选中的语言标识
 * @see 需求 4.4 - 以各语言的原生名称展示语言选项
 */

'use client';

import { useLocale } from 'next-intl';
import { Globe, Check, ChevronDown } from 'lucide-react';
import { useRouter, usePathname } from '@/i18n/navigation';
import {
  useLocaleStore,
  SUPPORTED_LOCALES,
  LOCALE_NAMES,
  type SupportedLocale,
} from '@/stores/localeStore';
import { Button } from '@/components/ui/button';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu';
import { cn } from '@/lib/utils';

// ============================================================================
// 类型定义
// ============================================================================

/**
 * LanguageSwitcher 组件属性
 */
interface LanguageSwitcherProps {
  /**
   * 组件尺寸变体
   * - compact: 仅显示 Globe 图标 + 语言代码（如 "中" / "EN"），适合导航栏
   * - full: 显示 Globe 图标 + 完整语言名称 + 下拉箭头，适合设置页面
   * @default 'full'
   */
  variant?: 'compact' | 'full';
  /** 自定义 className */
  className?: string;
}

// ============================================================================
// 常量
// ============================================================================

/**
 * 语言短标签映射（用于 compact 变体显示）
 */
const LOCALE_SHORT_LABELS: Record<SupportedLocale, string> = {
  'zh-CN': '中',
  en: 'EN',
};

// ============================================================================
// 组件实现
// ============================================================================

/**
 * 语言切换组件
 *
 * 使用 shadcn/ui DropdownMenu 构建，支持 compact 和 full 两种变体。
 * 切换语言时同时更新路由（next-intl useRouter）和持久化状态（Locale Store）。
 *
 * @example
 * ```tsx
 * // 导航栏中使用紧凑模式
 * <LanguageSwitcher variant="compact" />
 *
 * // 设置页面中使用完整模式
 * <LanguageSwitcher variant="full" />
 * ```
 */
export function LanguageSwitcher({
  variant = 'full',
  className,
}: LanguageSwitcherProps) {
  // 从 next-intl 获取当前 locale（路由级别的真实 locale）
  const currentLocale = useLocale() as SupportedLocale;
  // next-intl 本地化路由工具
  const router = useRouter();
  const pathname = usePathname();
  // Locale Store 的 setLocale 用于持久化偏好
  const setLocale = useLocaleStore((state) => state.setLocale);

  /**
   * 处理语言切换
   * 1. 通过 next-intl useRouter 切换路由（触发页面语言切换，无需刷新）
   * 2. 更新 Locale Store 持久化偏好到 localStorage
   */
  const handleLocaleChange = (locale: SupportedLocale) => {
    // 如果选择的语言与当前语言相同，不做任何操作
    if (locale === currentLocale) return;

    // 使用 next-intl 的 useRouter 进行路由切换
    // 这会自动更新 URL 中的 locale 前缀并重新渲染页面
    router.replace(pathname, { locale });

    // 同时更新 Locale Store，持久化到 localStorage
    setLocale(locale);
  };

  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        {variant === 'compact' ? (
          /* compact 变体：紧凑按钮，仅图标 + 语言短标签 */
          <Button
            variant="ghost"
            size="icon"
            className={cn('h-9 w-9 relative', className)}
            aria-label={`当前语言: ${LOCALE_NAMES[currentLocale]}`}
          >
            <Globe className="h-4 w-4" />
            <span className="absolute -bottom-0.5 -right-0.5 text-[10px] font-medium leading-none">
              {LOCALE_SHORT_LABELS[currentLocale]}
            </span>
          </Button>
        ) : (
          /* full 变体：完整按钮，图标 + 语言名称 + 下拉箭头 */
          <Button
            variant="outline"
            className={cn('gap-2', className)}
            aria-label={`当前语言: ${LOCALE_NAMES[currentLocale]}`}
          >
            <Globe className="h-4 w-4" />
            <span>{LOCALE_NAMES[currentLocale]}</span>
            <ChevronDown className="h-3 w-3 opacity-50" />
          </Button>
        )}
      </DropdownMenuTrigger>

      <DropdownMenuContent align="end" className="min-w-[140px]">
        {SUPPORTED_LOCALES.map((locale) => (
          <DropdownMenuItem
            key={locale}
            onClick={() => handleLocaleChange(locale)}
            className={cn(
              'flex items-center justify-between gap-2 cursor-pointer',
              locale === currentLocale && 'bg-accent'
            )}
          >
            {/* 语言原生名称（需求 4.4） */}
            <span>{LOCALE_NAMES[locale]}</span>
            {/* 当前选中语言显示勾选标记（需求 4.3） */}
            {locale === currentLocale && (
              <Check className="h-4 w-4 text-primary" />
            )}
          </DropdownMenuItem>
        ))}
      </DropdownMenuContent>
    </DropdownMenu>
  );
}
