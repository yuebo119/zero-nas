'use client';

import { useEffect } from 'react';
import { useThemeStore } from '@/stores/themeStore';

/**
 * 主题提供者组件
 * 负责在客户端初始化和应用主题
 */
export function ThemeProvider({ children }: { children: React.ReactNode }) {
  const { applyTheme, colorMode } = useThemeStore();

  // 初始化时应用主题
  useEffect(() => {
    applyTheme();
  }, [applyTheme]);

  // 监听系统颜色模式变化
  useEffect(() => {
    if (colorMode !== 'system') return;

    const mediaQuery = window.matchMedia('(prefers-color-scheme: dark)');
    const handleChange = () => {
      applyTheme();
    };

    mediaQuery.addEventListener('change', handleChange);
    return () => mediaQuery.removeEventListener('change', handleChange);
  }, [colorMode, applyTheme]);

  return <>{children}</>;
}
