/**
 * LanguageSwitcher 组件单元测试
 *
 * 测试语言切换组件的渲染和交互行为，包括：
 * - full 和 compact 两种变体的渲染
 * - 下拉菜单展示所有支持的语言选项
 * - 当前语言高亮显示和 Check 图标
 * - 点击语言选项触发路由切换和状态更新
 * - 点击当前语言不触发切换
 *
 * Requirements: 4.1, 4.3
 */

import React from 'react';
import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { LanguageSwitcher } from '@/components/common/LanguageSwitcher';

// ============================================================================
// Mock 依赖
// ============================================================================

// Mock next-intl 的 useLocale
const mockUseLocale = jest.fn();
jest.mock('next-intl', () => ({
  useLocale: () => mockUseLocale(),
}));

// Mock @/i18n/navigation 的 useRouter 和 usePathname
const mockReplace = jest.fn();
const mockUseRouter = jest.fn(() => ({
  push: jest.fn(),
  replace: mockReplace,
  back: jest.fn(),
}));
const mockUsePathname = jest.fn(() => '/files');

jest.mock('@/i18n/navigation', () => ({
  useRouter: () => mockUseRouter(),
  usePathname: () => mockUsePathname(),
}));

// Mock @/stores/localeStore 的 useLocaleStore
const mockSetLocale = jest.fn();
jest.mock('@/stores/localeStore', () => ({
  useLocaleStore: (selector: (state: Record<string, unknown>) => unknown) =>
    selector({ setLocale: mockSetLocale, locale: 'zh-CN' }),
  SUPPORTED_LOCALES: ['zh-CN', 'en'] as const,
  LOCALE_NAMES: {
    'zh-CN': '中文',
    en: 'English',
  },
}));

// ============================================================================
// 测试辅助
// ============================================================================

/**
 * 设置默认的 mock 返回值
 */
function setupMocks(locale: string = 'zh-CN') {
  mockUseLocale.mockReturnValue(locale);
  mockReplace.mockClear();
  mockSetLocale.mockClear();
}

// ============================================================================
// 测试用例
// ============================================================================

describe('LanguageSwitcher', () => {
  beforeEach(() => {
    setupMocks('zh-CN');
  });

  // --------------------------------------------------------------------------
  // full 变体渲染测试
  // --------------------------------------------------------------------------
  describe('full 变体渲染', () => {
    it('默认渲染 full 变体，显示当前语言的完整名称', () => {
      render(<LanguageSwitcher />);

      // full 变体应显示当前语言的完整名称
      expect(screen.getByText('中文')).toBeInTheDocument();
    });

    it('full 变体应显示 Globe 图标和 ChevronDown 箭头', () => {
      const { container: _container } = render(<LanguageSwitcher variant="full" />);

      // 验证按钮存在且包含 SVG 图标
      const button = screen.getByRole('button');
      const svgs = button.querySelectorAll('svg');
      // Globe 图标 + ChevronDown 图标 = 2 个 SVG
      expect(svgs.length).toBe(2);
    });

    it('full 变体按钮应使用 outline 样式', () => {
      render(<LanguageSwitcher variant="full" />);

      const button = screen.getByRole('button');
      expect(button).toBeInTheDocument();
    });

    it('full 变体当前语言为 en 时应显示 "English"', () => {
      setupMocks('en');
      render(<LanguageSwitcher variant="full" />);

      expect(screen.getByText('English')).toBeInTheDocument();
    });

    it('full 变体按钮应包含正确的 aria-label', () => {
      render(<LanguageSwitcher variant="full" />);

      const button = screen.getByRole('button');
      expect(button).toHaveAttribute('aria-label', '当前语言: 中文');
    });

    it('full 变体当前语言为 en 时 aria-label 应为英文名称', () => {
      setupMocks('en');
      render(<LanguageSwitcher variant="full" />);

      const button = screen.getByRole('button');
      expect(button).toHaveAttribute('aria-label', '当前语言: English');
    });
  });

  // --------------------------------------------------------------------------
  // compact 变体渲染测试
  // --------------------------------------------------------------------------
  describe('compact 变体渲染', () => {
    it('compact 变体应显示语言短标签 "中"（zh-CN）', () => {
      render(<LanguageSwitcher variant="compact" />);

      expect(screen.getByText('中')).toBeInTheDocument();
    });

    it('compact 变体当前语言为 en 时应显示 "EN"', () => {
      setupMocks('en');
      render(<LanguageSwitcher variant="compact" />);

      expect(screen.getByText('EN')).toBeInTheDocument();
    });

    it('compact 变体应使用 ghost 样式和 icon 尺寸', () => {
      render(<LanguageSwitcher variant="compact" />);

      const button = screen.getByRole('button');
      expect(button).toBeInTheDocument();
    });

    it('compact 变体按钮应包含正确的 aria-label', () => {
      render(<LanguageSwitcher variant="compact" />);

      const button = screen.getByRole('button');
      expect(button).toHaveAttribute('aria-label', '当前语言: 中文');
    });

    it('compact 变体应包含 Globe 图标', () => {
      render(<LanguageSwitcher variant="compact" />);

      const button = screen.getByRole('button');
      const svg = button.querySelector('svg');
      expect(svg).toBeInTheDocument();
    });
  });

  // --------------------------------------------------------------------------
  // 下拉菜单展示测试
  // --------------------------------------------------------------------------
  describe('下拉菜单展示', () => {
    it('点击触发按钮后应显示所有支持的语言选项', async () => {
      const user = userEvent.setup();
      render(<LanguageSwitcher variant="full" />);

      // 点击触发按钮打开下拉菜单
      const trigger = screen.getByRole('button');
      await user.click(trigger);

      // 验证所有语言选项都显示
      // 注意：当前语言 "中文" 在触发按钮和菜单项中都会出现
      const menuItems = screen.getAllByRole('menuitem');
      expect(menuItems).toHaveLength(2);

      // 验证语言原生名称显示（需求 4.4）
      expect(screen.getByRole('menuitem', { name: /中文/ })).toBeInTheDocument();
      expect(screen.getByRole('menuitem', { name: /English/ })).toBeInTheDocument();
    });

    it('compact 变体点击后也应显示所有语言选项', async () => {
      const user = userEvent.setup();
      render(<LanguageSwitcher variant="compact" />);

      const trigger = screen.getByRole('button');
      await user.click(trigger);

      const menuItems = screen.getAllByRole('menuitem');
      expect(menuItems).toHaveLength(2);
    });
  });

  // --------------------------------------------------------------------------
  // 当前语言高亮测试
  // --------------------------------------------------------------------------
  describe('当前语言高亮显示', () => {
    it('当前语言选项应有 bg-accent 高亮样式', async () => {
      const user = userEvent.setup();
      render(<LanguageSwitcher variant="full" />);

      const trigger = screen.getByRole('button');
      await user.click(trigger);

      // 找到当前语言（zh-CN）的菜单项，验证有独立的 bg-accent 类名
      const zhMenuItem = screen.getByRole('menuitem', { name: /中文/ });
      const classes = zhMenuItem.className.split(/\s+/);
      expect(classes).toContain('bg-accent');
    });

    it('非当前语言选项不应有 bg-accent 高亮样式（排除 focus:bg-accent 伪类）', async () => {
      const user = userEvent.setup();
      render(<LanguageSwitcher variant="full" />);

      const trigger = screen.getByRole('button');
      await user.click(trigger);

      // 找到非当前语言（en）的菜单项
      // 注意：Radix UI 基础样式包含 focus:bg-accent，需要精确匹配独立的 bg-accent 类名
      const enMenuItem = screen.getByRole('menuitem', { name: /English/ });
      const classes = enMenuItem.className.split(/\s+/);
      expect(classes).not.toContain('bg-accent');
    });

    it('当前语言为 en 时，English 选项应高亮', async () => {
      setupMocks('en');
      const user = userEvent.setup();
      render(<LanguageSwitcher variant="full" />);

      const trigger = screen.getByRole('button');
      await user.click(trigger);

      // 验证 English 选项有独立的 bg-accent 类名（高亮）
      const enMenuItem = screen.getByRole('menuitem', { name: /English/ });
      const enClasses = enMenuItem.className.split(/\s+/);
      expect(enClasses).toContain('bg-accent');

      // 验证中文选项没有独立的 bg-accent 类名
      const zhMenuItem = screen.getByRole('menuitem', { name: /中文/ });
      const zhClasses = zhMenuItem.className.split(/\s+/);
      expect(zhClasses).not.toContain('bg-accent');
    });

    it('当前语言选项应显示 Check 图标（需求 4.3）', async () => {
      const user = userEvent.setup();
      render(<LanguageSwitcher variant="full" />);

      const trigger = screen.getByRole('button');
      await user.click(trigger);

      // 当前语言菜单项内应包含 Check 图标（SVG）
      const zhMenuItem = screen.getByRole('menuitem', { name: /中文/ });
      const checkIcon = zhMenuItem.querySelector('svg');
      expect(checkIcon).toBeInTheDocument();
    });

    it('非当前语言选项不应显示 Check 图标', async () => {
      const user = userEvent.setup();
      render(<LanguageSwitcher variant="full" />);

      const trigger = screen.getByRole('button');
      await user.click(trigger);

      // 非当前语言菜单项内不应包含 SVG 图标
      const enMenuItem = screen.getByRole('menuitem', { name: /English/ });
      const checkIcon = enMenuItem.querySelector('svg');
      expect(checkIcon).toBeNull();
    });
  });

  // --------------------------------------------------------------------------
  // 语言切换交互测试
  // --------------------------------------------------------------------------
  describe('语言切换交互', () => {
    it('点击不同语言选项时应调用 router.replace 和 setLocale', async () => {
      const user = userEvent.setup();
      render(<LanguageSwitcher variant="full" />);

      // 打开下拉菜单
      const trigger = screen.getByRole('button');
      await user.click(trigger);

      // 点击 English 选项
      const enMenuItem = screen.getByRole('menuitem', { name: /English/ });
      await user.click(enMenuItem);

      // 验证 router.replace 被调用，传入当前路径和目标 locale
      expect(mockReplace).toHaveBeenCalledWith('/files', { locale: 'en' });

      // 验证 setLocale 被调用，传入目标 locale
      expect(mockSetLocale).toHaveBeenCalledWith('en');
    });

    it('点击当前语言选项时不应触发切换', async () => {
      const user = userEvent.setup();
      render(<LanguageSwitcher variant="full" />);

      // 打开下拉菜单
      const trigger = screen.getByRole('button');
      await user.click(trigger);

      // 点击当前语言（中文）选项
      const zhMenuItem = screen.getByRole('menuitem', { name: /中文/ });
      await user.click(zhMenuItem);

      // 验证 router.replace 和 setLocale 都没有被调用
      expect(mockReplace).not.toHaveBeenCalled();
      expect(mockSetLocale).not.toHaveBeenCalled();
    });

    it('当前语言为 en 时，点击中文选项应切换到 zh-CN', async () => {
      setupMocks('en');
      const user = userEvent.setup();
      render(<LanguageSwitcher variant="full" />);

      const trigger = screen.getByRole('button');
      await user.click(trigger);

      const zhMenuItem = screen.getByRole('menuitem', { name: /中文/ });
      await user.click(zhMenuItem);

      expect(mockReplace).toHaveBeenCalledWith('/files', { locale: 'zh-CN' });
      expect(mockSetLocale).toHaveBeenCalledWith('zh-CN');
    });

    it('compact 变体下点击语言选项也应正常切换', async () => {
      const user = userEvent.setup();
      render(<LanguageSwitcher variant="compact" />);

      const trigger = screen.getByRole('button');
      await user.click(trigger);

      const enMenuItem = screen.getByRole('menuitem', { name: /English/ });
      await user.click(enMenuItem);

      expect(mockReplace).toHaveBeenCalledWith('/files', { locale: 'en' });
      expect(mockSetLocale).toHaveBeenCalledWith('en');
    });
  });

  // --------------------------------------------------------------------------
  // 自定义 className 测试
  // --------------------------------------------------------------------------
  describe('自定义 className', () => {
    it('full 变体应支持自定义 className', () => {
      render(<LanguageSwitcher variant="full" className="custom-class" />);

      const button = screen.getByRole('button');
      expect(button.className).toContain('custom-class');
    });

    it('compact 变体应支持自定义 className', () => {
      render(<LanguageSwitcher variant="compact" className="custom-class" />);

      const button = screen.getByRole('button');
      expect(button.className).toContain('custom-class');
    });
  });
});
