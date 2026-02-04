'use client';

import { useEffect, useLayoutEffect } from 'react';
import { useThemeStore } from '@/stores/themeStore';

// 使用 useLayoutEffect 在 SSR 时避免警告
const useIsomorphicLayoutEffect = typeof window !== 'undefined' ? useLayoutEffect : useEffect;

/**
 * 主题提供者组件
 * 负责在客户端初始化和应用主题
 */
export function ThemeProvider({ children }: { children: React.ReactNode }) {
  const theme = useThemeStore((state) => state.theme);
  const colorMode = useThemeStore((state) => state.colorMode);
  const resolvedColorMode = useThemeStore((state) => state.resolvedColorMode);
  const setColorMode = useThemeStore((state) => state.setColorMode);
  const applyTheme = useThemeStore((state) => state.applyTheme);

  // 初始化时解析颜色模式
  useEffect(() => {
    // 重新解析颜色模式以确保 system 模式正确处理
    setColorMode(colorMode);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // 主题或颜色模式变化时立即应用（使用 useLayoutEffect 避免闪烁）
  useIsomorphicLayoutEffect(() => {
    const root = document.documentElement;
    
    // 移除所有主题类
    root.classList.remove('theme-spaceos', 'theme-apple', 'theme-minimal');
    root.classList.remove('light', 'dark');
    
    // 添加当前主题和颜色模式类
    root.classList.add(`theme-${theme}`);
    root.classList.add(resolvedColorMode);
    
    // 设置 data 属性（用于调试）
    root.setAttribute('data-theme', theme);
    root.setAttribute('data-color-mode', resolvedColorMode);
    
    // 同时调用 store 的 applyTheme 确保一致性
    applyTheme();
  }, [theme, resolvedColorMode, applyTheme]);

  return <>{children}</>;
}
