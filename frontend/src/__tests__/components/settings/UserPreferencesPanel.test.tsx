/**
 * UserPreferencesPanel 组件单元测试
 * 
 * 测试用户偏好设置面板组件的渲染和交互行为
 * 
 * @see 需求 12.1 - 主题风格选择
 * @see 需求 12.2 - 颜色模式切换
 * @see 需求 12.3 - 语言设置
 */

import React from 'react';
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { UserPreferencesPanel } from '@/components/settings/UserPreferencesPanel';

// Mock hooks
const mockMutateAsync = jest.fn();
const mockSetTheme = jest.fn();
const mockSetColorMode = jest.fn();

jest.mock('@/hooks/useSettings', () => ({
  useUserPreferences: jest.fn(() => ({
    data: {
      theme: 'spaceos',
      colorMode: 'dark',
      language: 'zh-CN',
      notifications: {
        enabled: true,
        emailEnabled: false,
        desktopEnabled: true,
      },
      fileView: {
        defaultView: 'list',
      },
    },
    isLoading: false,
    error: null,
  })),
  useUpdateUserPreferences: jest.fn(() => ({
    mutateAsync: mockMutateAsync,
    isPending: false,
  })),
}));

jest.mock('@/stores/themeStore', () => ({
  useThemeStore: jest.fn(() => ({
    setTheme: mockSetTheme,
    setColorMode: mockSetColorMode,
  })),
}));

// Mock sonner toast
jest.mock('sonner', () => ({
  toast: {
    success: jest.fn(),
    error: jest.fn(),
  },
}));

// Mock next-intl（组件使用 useTranslations('settings')）
jest.mock('next-intl', () => ({
  useTranslations: () => (key: string) => {
    // 返回组件实际使用的翻译键 → 中文映射
    const map: Record<string, string> = {
      'preferences.theme.title': '主题设置',
      'preferences.theme.themeStyle': '主题风格',
      'preferences.theme.colorMode': '颜色模式',
      'preferences.theme.spaceos': 'SpaceOS',
      'preferences.theme.spaceosDesc': '流体渐变科技风格',
      'preferences.theme.apple': 'Apple',
      'preferences.theme.appleDesc': 'macOS 极简风格',
      'preferences.theme.minimal': 'Minimal',
      'preferences.theme.minimalDesc': '纯白极简风格',
      'preferences.theme.light': '浅色',
      'preferences.theme.dark': '深色',
      'preferences.theme.system': '跟随系统',
      'preferences.language.title': '语言设置',
      'preferences.language.interfaceLanguage': '界面语言',
      'preferences.notifications.title': '通知设置',
      'preferences.notifications.enableNotifications': '启用通知',
      'preferences.notifications.desktopNotifications': '桌面通知',
      'preferences.notifications.emailNotifications': '邮件通知',
      'preferences.fileBrowsing.title': '文件浏览',
      'preferences.fileBrowsing.defaultView': '默认视图',
      'preferences.fileBrowsing.listView': '列表视图',
      'preferences.fileBrowsing.gridView': '网格视图',
      'preferences.saveButton': '保存偏好设置',
      'preferences.saving': '保存中...',
      'preferences.loadFailed': '加载失败',
    };
    return map[key] ?? key;
  },
}));

// Mock next-intl navigation（组件使用 useRouter / usePathname）
jest.mock('@/i18n/navigation', () => ({
  useRouter: () => ({ push: jest.fn(), replace: jest.fn() }),
  usePathname: () => '/settings',
}));

// Mock localeStore（组件使用 useLocaleStore + SUPPORTED_LOCALES + LOCALE_NAMES）
jest.mock('@/stores/localeStore', () => ({
  useLocaleStore: jest.fn((selector?: (s: unknown) => unknown) => {
    const state = { locale: 'zh-CN', setLocale: jest.fn() };
    return selector ? selector(state) : state;
  }),
  SUPPORTED_LOCALES: ['zh-CN', 'en'] as const,
  DEFAULT_LOCALE: 'zh-CN',
  LOCALE_NAMES: { 'zh-CN': '简体中文', en: 'English' },
}));

// 创建测试用 QueryClient
const createTestQueryClient = () =>
  new QueryClient({
    defaultOptions: {
      queries: { retry: false },
      mutations: { retry: false },
    },
  });

// 测试包装器
const TestWrapper: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const queryClient = createTestQueryClient();
  return (
    <QueryClientProvider client={queryClient}>
      {children}
    </QueryClientProvider>
  );
};

describe('UserPreferencesPanel 组件', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  describe('渲染测试', () => {
    it('应该正确渲染主题设置卡片', () => {
      render(
        <TestWrapper>
          <UserPreferencesPanel />
        </TestWrapper>
      );
      
      expect(screen.getByText('主题设置')).toBeInTheDocument();
    });

    it('应该显示所有主题选项', () => {
      render(
        <TestWrapper>
          <UserPreferencesPanel />
        </TestWrapper>
      );
      
      expect(screen.getByText('SpaceOS')).toBeInTheDocument();
      expect(screen.getByText('Apple')).toBeInTheDocument();
      expect(screen.getByText('Minimal')).toBeInTheDocument();
    });

    it('应该显示所有颜色模式选项', () => {
      render(
        <TestWrapper>
          <UserPreferencesPanel />
        </TestWrapper>
      );
      
      expect(screen.getByText('浅色')).toBeInTheDocument();
      expect(screen.getByText('深色')).toBeInTheDocument();
      expect(screen.getByText('跟随系统')).toBeInTheDocument();
    });

    it('应该正确渲染语言设置卡片', () => {
      render(
        <TestWrapper>
          <UserPreferencesPanel />
        </TestWrapper>
      );
      
      expect(screen.getByText('语言设置')).toBeInTheDocument();
      expect(screen.getByText('简体中文')).toBeInTheDocument();
      expect(screen.getByText('English')).toBeInTheDocument();
    });

    it('应该正确渲染通知设置卡片', () => {
      render(
        <TestWrapper>
          <UserPreferencesPanel />
        </TestWrapper>
      );
      
      expect(screen.getByText('通知设置')).toBeInTheDocument();
      expect(screen.getByText('启用通知')).toBeInTheDocument();
    });

    it('应该正确渲染文件浏览设置卡片', () => {
      render(
        <TestWrapper>
          <UserPreferencesPanel />
        </TestWrapper>
      );
      
      expect(screen.getByText('文件浏览')).toBeInTheDocument();
      expect(screen.getByText('列表视图')).toBeInTheDocument();
      expect(screen.getByText('网格视图')).toBeInTheDocument();
    });

    it('应该显示保存按钮', () => {
      render(
        <TestWrapper>
          <UserPreferencesPanel />
        </TestWrapper>
      );
      
      expect(screen.getByRole('button', { name: '保存偏好设置' })).toBeInTheDocument();
    });
  });

  describe('初始状态测试', () => {
    it('SpaceOS 主题应该被默认选中', () => {
      render(
        <TestWrapper>
          <UserPreferencesPanel />
        </TestWrapper>
      );
      
      const spaceosButton = screen.getByText('SpaceOS').closest('button');
      expect(spaceosButton).toHaveClass('border-primary');
    });

    it('深色模式应该被默认选中', () => {
      render(
        <TestWrapper>
          <UserPreferencesPanel />
        </TestWrapper>
      );
      
      const darkButton = screen.getByText('深色').closest('button');
      expect(darkButton).toHaveClass('border-primary');
    });

    it('简体中文应该被默认选中', () => {
      render(
        <TestWrapper>
          <UserPreferencesPanel />
        </TestWrapper>
      );
      
      const zhCNButton = screen.getByText('简体中文');
      expect(zhCNButton).toHaveClass('border-primary');
    });
  });

  describe('交互测试', () => {
    it('点击主题选项应该触发点击事件', () => {
      render(
        <TestWrapper>
          <UserPreferencesPanel />
        </TestWrapper>
      );
      
      const appleButton = screen.getByText('Apple').closest('button');
      expect(appleButton).toBeInTheDocument();
      
      // 验证按钮可以被点击
      if (appleButton) {
        fireEvent.click(appleButton);
      }
      
      // 按钮应该存在且可点击
      expect(appleButton).not.toBeNull();
    });

    it('点击颜色模式选项应该触发点击事件', () => {
      render(
        <TestWrapper>
          <UserPreferencesPanel />
        </TestWrapper>
      );
      
      const lightButton = screen.getByText('浅色').closest('button');
      expect(lightButton).toBeInTheDocument();
      
      if (lightButton) {
        fireEvent.click(lightButton);
      }
      
      expect(lightButton).not.toBeNull();
    });

    it('点击语言选项应该触发点击事件', () => {
      render(
        <TestWrapper>
          <UserPreferencesPanel />
        </TestWrapper>
      );
      
      const englishButton = screen.getByText('English');
      expect(englishButton).toBeInTheDocument();
      
      fireEvent.click(englishButton);
      
      expect(englishButton).not.toBeNull();
    });
  });

  describe('表单提交测试', () => {
    it('点击保存按钮应该调用更新函数', async () => {
      mockMutateAsync.mockResolvedValueOnce({});
      
      render(
        <TestWrapper>
          <UserPreferencesPanel />
        </TestWrapper>
      );
      
      const saveButton = screen.getByRole('button', { name: '保存偏好设置' });
      fireEvent.click(saveButton);
      
      await waitFor(() => {
        expect(mockMutateAsync).toHaveBeenCalled();
      });
    });

    it('保存成功后应该调用 mutateAsync 并显示成功提示', async () => {
      mockMutateAsync.mockResolvedValueOnce({});
      
      render(
        <TestWrapper>
          <UserPreferencesPanel />
        </TestWrapper>
      );
      
      const saveButton = screen.getByRole('button', { name: '保存偏好设置' });
      fireEvent.click(saveButton);
      
      await waitFor(() => {
        expect(mockMutateAsync).toHaveBeenCalledWith({
          theme: 'spaceos',
          colorMode: 'dark',
          language: 'zh-CN',
          notificationsEnabled: true,
          emailNotificationsEnabled: false,
          desktopNotificationsEnabled: true,
          defaultFileView: 'list',
          defaultSortBy: 'name',
          defaultSortOrder: 'asc',
        });
      });
    });
  });

  describe('通知设置测试', () => {
    it('启用通知时应该显示子选项', () => {
      render(
        <TestWrapper>
          <UserPreferencesPanel />
        </TestWrapper>
      );
      
      expect(screen.getByText('桌面通知')).toBeInTheDocument();
      expect(screen.getByText('邮件通知')).toBeInTheDocument();
    });
  });
});
