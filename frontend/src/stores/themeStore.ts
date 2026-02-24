/**
 * 主题状态管理
 * 使用 Zustand 管理主题和颜色模式
 */

import { create } from "zustand";
import { persist, createJSONStorage } from "zustand/middleware";
import type { ThemeType, ColorMode } from "@/types/user";

/**
 * 主题配置
 */
export interface ThemeConfig {
  /** 主题名称 */
  name: ThemeType;
  /** 显示名称 */
  displayName: string;
  /** 主题描述 */
  description: string;
  /** CSS 变量 */
  variables: {
    light: ThemeVariables;
    dark: ThemeVariables;
  };
}

/**
 * 主题 CSS 变量
 */
export interface ThemeVariables {
  /** 背景色 */
  background: string;
  /** 前景色 */
  foreground: string;
  /** 卡片背景色 */
  card: string;
  /** 卡片前景色 */
  cardForeground: string;
  /** 弹出层背景色 */
  popover: string;
  /** 弹出层前景色 */
  popoverForeground: string;
  /** 主色 */
  primary: string;
  /** 主色前景 */
  primaryForeground: string;
  /** 次色 */
  secondary: string;
  /** 次色前景 */
  secondaryForeground: string;
  /** 静音色 */
  muted: string;
  /** 静音色前景 */
  mutedForeground: string;
  /** 强调色 */
  accent: string;
  /** 强调色前景 */
  accentForeground: string;
  /** 边框色 */
  border: string;
  /** 输入框边框色 */
  input: string;
  /** 环形色 */
  ring: string;
  /** 侧边栏背景色 */
  sidebar: string;
  /** 侧边栏前景色 */
  sidebarForeground: string;
  /** 圆角 */
  radius: string;
}

/**
 * 预定义主题配置
 */
export const themes: Record<ThemeType, ThemeConfig> = {
  spaceos: {
    name: "spaceos",
    displayName: "SpaceOS",
    description: "流体渐变深色主题，科技感十足",
    variables: {
      light: {
        background: "220 20% 97%",
        foreground: "220 20% 10%",
        card: "0 0% 100%",
        cardForeground: "220 20% 10%",
        popover: "0 0% 100%",
        popoverForeground: "220 20% 10%",
        primary: "250 100% 60%",
        primaryForeground: "0 0% 100%",
        secondary: "220 15% 92%",
        secondaryForeground: "220 20% 20%",
        muted: "220 15% 95%",
        mutedForeground: "220 10% 45%",
        accent: "280 100% 65%",
        accentForeground: "0 0% 100%",
        border: "220 15% 88%",
        input: "220 15% 88%",
        ring: "250 100% 60%",
        sidebar: "220 20% 95%",
        sidebarForeground: "220 20% 20%",
        radius: "0.75rem",
      },
      dark: {
        background: "220 25% 8%",
        foreground: "220 10% 95%",
        card: "220 25% 12%",
        cardForeground: "220 10% 95%",
        popover: "220 25% 12%",
        popoverForeground: "220 10% 95%",
        primary: "250 100% 65%",
        primaryForeground: "0 0% 100%",
        secondary: "220 20% 18%",
        secondaryForeground: "220 10% 90%",
        muted: "220 20% 15%",
        mutedForeground: "220 10% 55%",
        accent: "280 100% 70%",
        accentForeground: "0 0% 100%",
        border: "220 20% 20%",
        input: "220 20% 20%",
        ring: "250 100% 65%",
        sidebar: "220 25% 6%",
        sidebarForeground: "220 10% 90%",
        radius: "0.75rem",
      },
    },
  },
  apple: {
    name: "apple",
    displayName: "Apple",
    description: "macOS 风格，简洁优雅",
    variables: {
      light: {
        background: "0 0% 100%",
        foreground: "0 0% 10%",
        card: "0 0% 100%",
        cardForeground: "0 0% 10%",
        popover: "0 0% 100%",
        popoverForeground: "0 0% 10%",
        primary: "211 100% 50%",
        primaryForeground: "0 0% 100%",
        secondary: "0 0% 96%",
        secondaryForeground: "0 0% 20%",
        muted: "0 0% 96%",
        mutedForeground: "0 0% 45%",
        accent: "211 100% 50%",
        accentForeground: "0 0% 100%",
        border: "0 0% 90%",
        input: "0 0% 90%",
        ring: "211 100% 50%",
        sidebar: "0 0% 98%",
        sidebarForeground: "0 0% 20%",
        radius: "0.5rem",
      },
      dark: {
        background: "0 0% 10%",
        foreground: "0 0% 95%",
        card: "0 0% 14%",
        cardForeground: "0 0% 95%",
        popover: "0 0% 14%",
        popoverForeground: "0 0% 95%",
        primary: "211 100% 55%",
        primaryForeground: "0 0% 100%",
        secondary: "0 0% 18%",
        secondaryForeground: "0 0% 90%",
        muted: "0 0% 18%",
        mutedForeground: "0 0% 55%",
        accent: "211 100% 55%",
        accentForeground: "0 0% 100%",
        border: "0 0% 22%",
        input: "0 0% 22%",
        ring: "211 100% 55%",
        sidebar: "0 0% 8%",
        sidebarForeground: "0 0% 90%",
        radius: "0.5rem",
      },
    },
  },
  minimal: {
    name: "minimal",
    displayName: "Minimal",
    description: "极简浅色主题，专注内容",
    variables: {
      light: {
        background: "0 0% 100%",
        foreground: "0 0% 5%",
        card: "0 0% 100%",
        cardForeground: "0 0% 5%",
        popover: "0 0% 100%",
        popoverForeground: "0 0% 5%",
        primary: "0 0% 10%",
        primaryForeground: "0 0% 100%",
        secondary: "0 0% 96%",
        secondaryForeground: "0 0% 10%",
        muted: "0 0% 96%",
        mutedForeground: "0 0% 45%",
        accent: "0 0% 96%",
        accentForeground: "0 0% 10%",
        border: "0 0% 92%",
        input: "0 0% 92%",
        ring: "0 0% 10%",
        sidebar: "0 0% 98%",
        sidebarForeground: "0 0% 20%",
        radius: "0.25rem",
      },
      dark: {
        background: "0 0% 5%",
        foreground: "0 0% 95%",
        card: "0 0% 8%",
        cardForeground: "0 0% 95%",
        popover: "0 0% 8%",
        popoverForeground: "0 0% 95%",
        primary: "0 0% 95%",
        primaryForeground: "0 0% 5%",
        secondary: "0 0% 12%",
        secondaryForeground: "0 0% 90%",
        muted: "0 0% 12%",
        mutedForeground: "0 0% 55%",
        accent: "0 0% 12%",
        accentForeground: "0 0% 90%",
        border: "0 0% 18%",
        input: "0 0% 18%",
        ring: "0 0% 95%",
        sidebar: "0 0% 3%",
        sidebarForeground: "0 0% 90%",
        radius: "0.25rem",
      },
    },
  },
};

/**
 * 主题状态接口
 */
interface ThemeState {
  /** 当前主题 */
  theme: ThemeType;
  /** 颜色模式 */
  colorMode: ColorMode;
  /** 实际应用的颜色模式（解析 system 后的值） */
  resolvedColorMode: "light" | "dark";
}

/**
 * 主题操作接口
 */
interface ThemeActions {
  /**
   * 设置主题
   * @param theme - 主题类型
   */
  setTheme: (theme: ThemeType) => void;

  /**
   * 设置颜色模式
   * @param mode - 颜色模式
   */
  setColorMode: (mode: ColorMode) => void;

  /**
   * 切换颜色模式（亮/暗）
   */
  toggleColorMode: () => void;

  /**
   * 获取当前主题配置
   */
  getThemeConfig: () => ThemeConfig;

  /**
   * 获取当前主题变量
   */
  getThemeVariables: () => ThemeVariables;

  /**
   * 应用主题到 DOM
   */
  applyTheme: () => void;
}

/**
 * 主题 Store 类型
 */
type ThemeStore = ThemeState & ThemeActions;

/**
 * 获取系统颜色模式偏好
 */
function getSystemColorMode(): "light" | "dark" {
  if (typeof window === "undefined") return "dark";
  return window.matchMedia("(prefers-color-scheme: dark)").matches
    ? "dark"
    : "light";
}

/**
 * 解析颜色模式
 */
function resolveColorMode(mode: ColorMode): "light" | "dark" {
  if (mode === "system") {
    return getSystemColorMode();
  }
  return mode;
}

/**
 * 主题状态 Store
 */
export const useThemeStore = create<ThemeStore>()(
  persist(
    (set, get) => ({
      theme: "spaceos",
      colorMode: "dark",
      resolvedColorMode: "dark",

      setTheme: (theme) => {
        set({ theme });
        get().applyTheme();
      },

      setColorMode: (colorMode) => {
        const resolvedColorMode = resolveColorMode(colorMode);
        set({ colorMode, resolvedColorMode });
        get().applyTheme();
      },

      toggleColorMode: () => {
        const { colorMode } = get();
        const newMode: ColorMode =
          colorMode === "light"
            ? "dark"
            : colorMode === "dark"
              ? "light"
              : getSystemColorMode() === "dark"
                ? "light"
                : "dark";
        get().setColorMode(newMode);
      },

      getThemeConfig: () => {
        return themes[get().theme];
      },

      getThemeVariables: () => {
        const { theme, resolvedColorMode } = get();
        return themes[theme].variables[resolvedColorMode];
      },

      applyTheme: () => {
        if (typeof window === "undefined") return;

        const state = get();
        const { theme, resolvedColorMode } = state;
        const root = document.documentElement;
        const vars = themes[theme].variables[resolvedColorMode];

        // 移除所有主题类
        root.classList.remove("theme-spaceos", "theme-apple", "theme-minimal");
        root.classList.remove("light", "dark");

        // 添加当前主题和颜色模式类（dark: prefix 和 CSS 选择器仍需要）
        root.classList.add(`theme-${theme}`);
        root.classList.add(resolvedColorMode);

        // 设置数据属性
        root.setAttribute("data-theme", theme);
        root.setAttribute("data-color-mode", resolvedColorMode);

        // 内联设置 CSS 变量（最高优先级，解决 Tailwind CSS 4 @layer 级联问题）
        const varMap: Record<string, string> = {
          "--background": vars.background,
          "--foreground": vars.foreground,
          "--card": vars.card,
          "--card-foreground": vars.cardForeground,
          "--popover": vars.popover,
          "--popover-foreground": vars.popoverForeground,
          "--primary": vars.primary,
          "--primary-foreground": vars.primaryForeground,
          "--secondary": vars.secondary,
          "--secondary-foreground": vars.secondaryForeground,
          "--muted": vars.muted,
          "--muted-foreground": vars.mutedForeground,
          "--accent": vars.accent,
          "--accent-foreground": vars.accentForeground,
          "--border": vars.border,
          "--input": vars.input,
          "--ring": vars.ring,
          "--sidebar-background": vars.sidebar,
          "--sidebar-foreground": vars.sidebarForeground,
          "--radius": vars.radius,
        };
        Object.entries(varMap).forEach(([key, value]) => {
          root.style.setProperty(key, value);
        });
      },
    }),
    {
      name: "nexus-theme-storage",
      storage: createJSONStorage(() => localStorage),
      partialize: (state) => ({
        theme: state.theme,
        colorMode: state.colorMode,
      }),
      onRehydrateStorage: () => (state) => {
        if (state) {
          // 恢复状态后重新解析颜色模式并应用主题
          state.resolvedColorMode = resolveColorMode(state.colorMode);
          // 延迟应用主题，确保 DOM 已准备好
          if (typeof window !== "undefined") {
            setTimeout(() => state.applyTheme(), 0);
          }
        }
      },
    }
  )
);

/**
 * 监听系统颜色模式变化
 */
if (typeof window !== "undefined") {
  const mediaQuery = window.matchMedia("(prefers-color-scheme: dark)");
  mediaQuery.addEventListener("change", () => {
    const store = useThemeStore.getState();
    if (store.colorMode === "system") {
      store.setColorMode("system");
    }
  });
}

/**
 * 选择器：获取当前主题
 */
export const selectTheme = (state: ThemeStore) => state.theme;

/**
 * 选择器：获取颜色模式
 */
export const selectColorMode = (state: ThemeStore) => state.colorMode;

/**
 * 选择器：获取解析后的颜色模式
 */
export const selectResolvedColorMode = (state: ThemeStore) =>
  state.resolvedColorMode;
