'use client';

import { memo, useState, useEffect, useCallback } from 'react';
import { useTranslations } from 'next-intl';
import { NotificationCenter } from '@/components/notifications';
import { ThemeSwitcher } from '@/components/theme';
import { GlobalSearch } from '@/components/common/GlobalSearch';
import { LanguageSwitcher } from '@/components/common/LanguageSwitcher';
import { UpdateAvailableIndicator } from '@/components/layout/UpdateAvailableIndicator';

interface DashboardHeaderProps {
  onOpenMobileMenu: () => void;
}

/**
 * Dashboard 顶部导航栏
 * 独立组件，减少主布局复杂度
 * 
 * 国际化：使用 useTranslations 从 common.search 命名空间获取搜索框占位文本
 * 集成 LanguageSwitcher 组件，支持用户在导航栏中切换语言
 */
export const DashboardHeader = memo(function DashboardHeader({
  onOpenMobileMenu,
}: DashboardHeaderProps) {
  const [isSearchOpen, setIsSearchOpen] = useState(false);
  const t = useTranslations('common');

  // 监听全局搜索快捷键
  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if ((e.metaKey || e.ctrlKey) && e.key === 'k') {
        e.preventDefault();
        setIsSearchOpen(true);
      }
    };
    document.addEventListener('keydown', handleKeyDown);
    return () => document.removeEventListener('keydown', handleKeyDown);
  }, []);

  const openSearch = useCallback(() => setIsSearchOpen(true), []);
  const closeSearch = useCallback(() => setIsSearchOpen(false), []);

  return (
    <header className="sticky top-0 z-30 flex h-16 items-center gap-4 border-b border-border bg-background/95 backdrop-blur supports-[backdrop-filter]:bg-background/60 px-6">
      {/* 移动端菜单按钮 */}
      <button
        className="lg:hidden p-2 hover:bg-accent rounded-md"
        onClick={onOpenMobileMenu}
      >
        <svg
          className="w-5 h-5"
          fill="none"
          stroke="currentColor"
          viewBox="0 0 24 24"
        >
          <path
            strokeLinecap="round"
            strokeLinejoin="round"
            strokeWidth={2}
            d="M4 6h16M4 12h16M4 18h16"
          />
        </svg>
      </button>

      {/* 搜索框 */}
      <div className="flex-1 max-w-md">
        <button onClick={openSearch} className="w-full relative">
          <svg
            className="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-muted-foreground"
            fill="none"
            stroke="currentColor"
            viewBox="0 0 24 24"
          >
            <path
              strokeLinecap="round"
              strokeLinejoin="round"
              strokeWidth={2}
              d="M21 21l-6-6m2-5a7 7 0 11-14 0 7 7 0 0114 0z"
            />
          </svg>
          <div className="w-full h-9 pl-9 pr-4 rounded-md border border-input bg-transparent text-sm text-muted-foreground text-left flex items-center hover:bg-accent/50 transition-colors cursor-pointer">
            {t('search.placeholder')}
          </div>
        </button>
      </div>

      {/* 全局搜索弹窗 */}
      <GlobalSearch isOpen={isSearchOpen} onClose={closeSearch} />

      {/* 右侧操作区 - 集成 Language Switcher */}
      <div className="flex items-center gap-2">
        <UpdateAvailableIndicator />
        <LanguageSwitcher variant="compact" />
        <NotificationCenter />
        <ThemeSwitcher />
      </div>
    </header>
  );
});
