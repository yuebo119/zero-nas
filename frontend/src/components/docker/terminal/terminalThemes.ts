/**
 * 终端主题配置
 * 定义三套终端主题，与系统主题（SpaceOS / Apple / Minimal）协调
 * Requirements: 8.5
 */

import type { TerminalTheme } from '@/types/terminal';
import type { ThemeType } from '@/types/user';

// ============================================
// SpaceOS 主题：深色背景 + 流体渐变色调
// ============================================

const spaceosTheme: TerminalTheme = {
  background: '#0d1117',
  foreground: '#e6edf3',
  cursor: '#a371f7',
  cursorAccent: '#0d1117',
  selectionBackground: 'rgba(163, 113, 247, 0.3)',
  selectionForeground: '#e6edf3',
  // ANSI 标准 8 色
  black: '#484f58',
  red: '#ff7b72',
  green: '#3fb950',
  yellow: '#d29922',
  blue: '#58a6ff',
  magenta: '#bc8cff',
  cyan: '#39d2c0',
  white: '#b1bac4',
  // ANSI 高亮 8 色
  brightBlack: '#6e7681',
  brightRed: '#ffa198',
  brightGreen: '#56d364',
  brightYellow: '#e3b341',
  brightBlue: '#79c0ff',
  brightMagenta: '#d2a8ff',
  brightCyan: '#56d4cf',
  brightWhite: '#f0f6fc',
};

// ============================================
// Apple 主题：macOS Terminal 风格配色
// ============================================

const appleTheme: TerminalTheme = {
  background: '#1e1e1e',
  foreground: '#cccccc',
  cursor: '#ffffff',
  cursorAccent: '#1e1e1e',
  selectionBackground: 'rgba(82, 139, 255, 0.35)',
  selectionForeground: '#ffffff',
  // ANSI 标准 8 色
  black: '#000000',
  red: '#cd3131',
  green: '#0dbc79',
  yellow: '#e5e510',
  blue: '#2472c8',
  magenta: '#bc3fbc',
  cyan: '#11a8cd',
  white: '#e5e5e5',
  // ANSI 高亮 8 色
  brightBlack: '#666666',
  brightRed: '#f14c4c',
  brightGreen: '#23d18b',
  brightYellow: '#f5f543',
  brightBlue: '#3b8eea',
  brightMagenta: '#d670d6',
  brightCyan: '#29b8db',
  brightWhite: '#ffffff',
};

// ============================================
// Minimal 主题：极简黑白配色
// ============================================

const minimalTheme: TerminalTheme = {
  background: '#0a0a0a',
  foreground: '#d4d4d4',
  cursor: '#d4d4d4',
  cursorAccent: '#0a0a0a',
  selectionBackground: 'rgba(212, 212, 212, 0.2)',
  selectionForeground: '#ffffff',
  // ANSI 标准 8 色
  black: '#333333',
  red: '#e06c75',
  green: '#98c379',
  yellow: '#d19a66',
  blue: '#61afef',
  magenta: '#c678dd',
  cyan: '#56b6c2',
  white: '#abb2bf',
  // ANSI 高亮 8 色
  brightBlack: '#5c6370',
  brightRed: '#e06c75',
  brightGreen: '#98c379',
  brightYellow: '#d19a66',
  brightBlue: '#61afef',
  brightMagenta: '#c678dd',
  brightCyan: '#56b6c2',
  brightWhite: '#ffffff',
};

// ============================================
// 主题映射表
// ============================================

const themeMap: Record<ThemeType, TerminalTheme> = {
  spaceos: spaceosTheme,
  apple: appleTheme,
  minimal: minimalTheme,
};

// ============================================
// 导出函数
// ============================================

/**
 * 根据系统主题名称获取对应的终端主题配置
 * @param themeName - 系统主题名称
 * @returns 终端主题配置对象
 */
export function getTerminalTheme(themeName: ThemeType): TerminalTheme {
  return themeMap[themeName] ?? spaceosTheme;
}

/**
 * 获取所有可用的终端主题名称
 * @returns 主题名称数组
 */
export function getAvailableThemeNames(): ThemeType[] {
  return Object.keys(themeMap) as ThemeType[];
}
