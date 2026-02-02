'use client';

import { useCallback, useEffect } from 'react';
import { useThemeStore } from '@/stores/themeStore';

/**
 * 主题相关的自定义 Hook
 * 提供主题切换和亮暗模式管理功能
 */

export type ThemeType = 'spaceos' | 'apple' | 'minimal';
export type ColorMode = 'light' | 'dark' | 'system';

// 主题配色定义
const themeColors = {
  spaceos: {
    light: {
      '--background': '220 20% 97%',
      '--foreground': '220 20% 10%',
      '--card': '0 0% 100%',
      '--card-foreground': '220 20% 10%',
      '--primary': '250 100% 60%',
      '--primary-foreground': '0 0% 100%',
      '--secondary': '220 15% 92%',
      '--secondary-foreground': '220 20% 20%',
      '--muted': '220 15% 95%',
      '--muted-foreground': '220 10% 45%',
      '--accent': '280 100% 65%',
      '--accent-foreground': '0 0% 100%',
      '--border': '220 15% 90%',
      '--ring': '250 100% 60%',
      '--radius': '0.75rem',
    },
    dark: {
      '--background': '220 25% 8%',
      '--foreground': '220 10% 95%',
      '--card': '220 25% 12%',
      '--card-foreground': '220 10% 95%',
      '--primary': '250 100% 65%',
      '--primary-foreground': '0 0% 100%',
      '--secondary': '220 20% 18%',
      '--secondary-foreground': '220 10% 90%',
      '--muted': '220 20% 15%',
      '--muted-foreground': '220 10% 55%',
      '--accent': '280 100% 70%',
      '--accent-foreground': '0 0% 100%',
      '--border': '220 20% 20%',
      '--ring': '250 100% 65%',
      '--radius': '0.75rem',
    },
  },
  apple: {
    light: {
      '--background': '0 0% 98%',
      '--foreground': '0 0% 10%',
      '--card': '0 0% 100%',
      '--card-foreground': '0 0% 10%',
      '--primary': '211 100% 50%',
      '--primary-foreground': '0 0% 100%',
      '--secondary': '0 0% 95%',
      '--secondary-foreground': '0 0% 20%',
      '--muted': '0 0% 96%',
      '--muted-foreground': '0 0% 45%',
      '--accent': '211 100% 50%',
      '--accent-foreground': '0 0% 100%',
      '--border': '0 0% 90%',
      '--ring': '211 100% 50%',
      '--radius': '0.5rem',
    },
    dark: {
      '--background': '0 0% 8%',
      '--foreground': '0 0% 95%',
      '--card': '0 0% 12%',
      '--card-foreground': '0 0% 95%',
      '--primary': '211 100% 55%',
      '--primary-foreground': '0 0% 100%',
      '--secondary': '0 0% 18%',
      '--secondary-foreground': '0 0% 90%',
      '--muted': '0 0% 15%',
      '--muted-foreground': '0 0% 55%',
      '--accent': '211 100% 55%',
      '--accent-foreground': '0 0% 100%',
      '--border': '0 0% 20%',
      '--ring': '211 100% 55%',
      '--radius': '0.5rem',
    },
  },
  minimal: {
    light: {
      '--background': '0 0% 100%',
      '--foreground': '0 0% 5%',
      '--card': '0 0% 100%',
      '--card-foreground': '0 0% 5%',
      '--primary': '0 0% 10%',
      '--primary-foreground': '0 0% 100%',
      '--secondary': '0 0% 96%',
      '--secondary-foreground': '0 0% 10%',
      '--muted': '0 0% 96%',
      '--muted-foreground': '0 0% 45%',
      '--accent': '0 0% 96%',
      '--accent-foreground': '0 0% 10%',
      '--border': '0 0% 92%',
      '--ring': '0 0% 10%',
      '--radius': '0.25rem',
    },
    dark: {
      '--background': '0 0% 5%',
      '--foreground': '0 0% 95%',
      '--card': '0 0% 8%',
      '--card-foreground': '0 0% 95%',
      '--primary': '0 0% 95%',
      '--primary-foreground': '0 0% 5%',
      '--secondary': '0 0% 12%',
      '--secondary-foreground': '0 0% 90%',
      '--muted': '0 0% 12%',
      '--muted-foreground': '0 0% 55%',
      '--accent': '0 0% 15%',
      '--accent-foreground': '0 0% 95%',
      '--border': '0 0% 15%',
      '--ring': '0 0% 95%',
      '--radius': '0.25rem',
    },
  },
};

export function useTheme() {
  const { theme, colorMode, setTheme, setColorMode } = useThemeStore();

  // 获取实际的颜色模式（处理 system 选项）
  const getEffectiveColorMode = useCallback((): 'light' | 'dark' => {
    if (colorMode === 'system') {
      if (typeof window !== 'undefined') {
        return window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
      }
      return 'dark';
    }
    return colorMode;
  }, [colorMode]);

  // 应用主题样式
  const applyTheme = useCallback(() => {
    if (typeof document === 'undefined') return;

    const effectiveMode = getEffectiveColorMode();
    const colors = themeColors[theme][effectiveMode];
    const root = document.documentElement;

    // 设置 CSS 变量
    Object.entries(colors).forEach(([key, value]) => {
      root.style.setProperty(key, value);
    });

    // 设置 dark 类
    if (effectiveMode === 'dark') {
      root.classList.add('dark');
    } else {
      root.classList.remove('dark');
    }

    // 设置主题属性
    root.setAttribute('data-theme', theme);
    root.setAttribute('data-color-mode', effectiveMode);
  }, [theme, getEffectiveColorMode]);

  // 监听系统主题变化
  useEffect(() => {
    applyTheme();

    if (colorMode === 'system' && typeof window !== 'undefined') {
      const mediaQuery = window.matchMedia('(prefers-color-scheme: dark)');
      const handleChange = () => applyTheme();
      
      mediaQuery.addEventListener('change', handleChange);
      return () => mediaQuery.removeEventListener('change', handleChange);
    }
  }, [applyTheme, colorMode]);

  // 切换主题
  const switchTheme = useCallback((newTheme: ThemeType) => {
    setTheme(newTheme);
  }, [setTheme]);

  // 切换颜色模式
  const switchColorMode = useCallback((newMode: ColorMode) => {
    setColorMode(newMode);
  }, [setColorMode]);

  // 切换亮暗模式
  const toggleColorMode = useCallback(() => {
    const effectiveMode = getEffectiveColorMode();
    setColorMode(effectiveMode === 'dark' ? 'light' : 'dark');
  }, [getEffectiveColorMode, setColorMode]);

  return {
    theme,
    colorMode,
    effectiveColorMode: getEffectiveColorMode(),
    setTheme: switchTheme,
    setColorMode: switchColorMode,
    toggleColorMode,
    themeColors,
  };
}
