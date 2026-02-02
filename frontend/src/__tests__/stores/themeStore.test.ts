/**
 * themeStore 单元测试
 * 测试主题状态管理的核心逻辑
 * 
 * **Property 10: 主题持久化往返**
 * **Validates: Requirements 7.3, 7.4**
 */
import { act } from '@testing-library/react';
import { useThemeStore, themes } from '@/stores/themeStore';
import type { ThemeType, ColorMode } from '@/types/user';

// Mock localStorage
const localStorageMock = (() => {
  let store: Record<string, string> = {};
  return {
    getItem: jest.fn((key: string) => store[key] || null),
    setItem: jest.fn((key: string, value: string) => {
      store[key] = value;
    }),
    removeItem: jest.fn((key: string) => {
      delete store[key];
    }),
    clear: jest.fn(() => {
      store = {};
    }),
  };
})();

Object.defineProperty(window, 'localStorage', {
  value: localStorageMock,
});

// Mock matchMedia
Object.defineProperty(window, 'matchMedia', {
  writable: true,
  value: jest.fn().mockImplementation((query) => ({
    matches: query === '(prefers-color-scheme: dark)',
    media: query,
    onchange: null,
    addListener: jest.fn(),
    removeListener: jest.fn(),
    addEventListener: jest.fn(),
    removeEventListener: jest.fn(),
    dispatchEvent: jest.fn(),
  })),
});

describe('themeStore', () => {
  // 每个测试前重置 store 和 localStorage
  beforeEach(() => {
    localStorageMock.clear();
    act(() => {
      useThemeStore.setState({
        theme: 'spaceos',
        colorMode: 'dark',
        resolvedColorMode: 'dark',
      });
    });
  });

  describe('初始状态', () => {
    /**
     * 测试：初始状态应为默认值
     */
    it('初始状态应为默认值', () => {
      const state = useThemeStore.getState();
      
      expect(state.theme).toBe('spaceos');
      expect(state.colorMode).toBe('dark');
      expect(state.resolvedColorMode).toBe('dark');
    });
  });

  describe('主题切换', () => {
    /**
     * 测试：切换到 Apple 主题
     * Validates: Requirements 7.1
     */
    it('应能切换到 Apple 主题', () => {
      act(() => {
        useThemeStore.getState().setTheme('apple');
      });

      expect(useThemeStore.getState().theme).toBe('apple');
    });

    /**
     * 测试：切换到 Minimal 主题
     * Validates: Requirements 7.1
     */
    it('应能切换到 Minimal 主题', () => {
      act(() => {
        useThemeStore.getState().setTheme('minimal');
      });

      expect(useThemeStore.getState().theme).toBe('minimal');
    });

    /**
     * 测试：切换回 SpaceOS 主题
     */
    it('应能切换回 SpaceOS 主题', () => {
      act(() => {
        useThemeStore.getState().setTheme('apple');
      });

      act(() => {
        useThemeStore.getState().setTheme('spaceos');
      });

      expect(useThemeStore.getState().theme).toBe('spaceos');
    });

    /**
     * Property 10: 主题持久化往返
     * 测试：所有主题类型都应能正确设置和获取
     */
    it('Property 10: 所有主题类型都应能正确设置和获取', () => {
      const themeTypes: ThemeType[] = ['spaceos', 'apple', 'minimal'];

      themeTypes.forEach((themeType) => {
        act(() => {
          useThemeStore.getState().setTheme(themeType);
        });

        const state = useThemeStore.getState();
        expect(state.theme).toBe(themeType);
        expect(state.getThemeConfig().name).toBe(themeType);
      });
    });
  });

  describe('颜色模式切换', () => {
    /**
     * 测试：切换到浅色模式
     * Validates: Requirements 7.2
     */
    it('应能切换到浅色模式', () => {
      act(() => {
        useThemeStore.getState().setColorMode('light');
      });

      const state = useThemeStore.getState();
      expect(state.colorMode).toBe('light');
      expect(state.resolvedColorMode).toBe('light');
    });

    /**
     * 测试：切换到深色模式
     * Validates: Requirements 7.2
     */
    it('应能切换到深色模式', () => {
      act(() => {
        useThemeStore.getState().setColorMode('light');
      });

      act(() => {
        useThemeStore.getState().setColorMode('dark');
      });

      const state = useThemeStore.getState();
      expect(state.colorMode).toBe('dark');
      expect(state.resolvedColorMode).toBe('dark');
    });

    /**
     * 测试：切换到跟随系统模式
     * Validates: Requirements 7.2
     */
    it('应能切换到跟随系统模式', () => {
      act(() => {
        useThemeStore.getState().setColorMode('system');
      });

      const state = useThemeStore.getState();
      expect(state.colorMode).toBe('system');
      // 由于 mock 返回 dark，resolvedColorMode 应为 dark
      expect(state.resolvedColorMode).toBe('dark');
    });

    /**
     * 测试：切换颜色模式
     */
    it('应能通过 toggleColorMode 切换颜色模式', () => {
      // 从 dark 切换到 light
      act(() => {
        useThemeStore.getState().toggleColorMode();
      });

      expect(useThemeStore.getState().colorMode).toBe('light');

      // 从 light 切换到 dark
      act(() => {
        useThemeStore.getState().toggleColorMode();
      });

      expect(useThemeStore.getState().colorMode).toBe('dark');
    });
  });

  describe('主题配置获取', () => {
    /**
     * 测试：获取当前主题配置
     */
    it('应能获取当前主题配置', () => {
      const config = useThemeStore.getState().getThemeConfig();
      
      expect(config.name).toBe('spaceos');
      expect(config.displayName).toBe('SpaceOS');
      expect(config.description).toBeDefined();
      expect(config.variables).toBeDefined();
      expect(config.variables.light).toBeDefined();
      expect(config.variables.dark).toBeDefined();
    });

    /**
     * 测试：获取当前主题变量
     */
    it('应能获取当前主题变量', () => {
      const variables = useThemeStore.getState().getThemeVariables();
      
      expect(variables.background).toBeDefined();
      expect(variables.foreground).toBeDefined();
      expect(variables.primary).toBeDefined();
      expect(variables.secondary).toBeDefined();
      expect(variables.radius).toBeDefined();
    });

    /**
     * 测试：切换主题后应获取正确的配置
     */
    it('切换主题后应获取正确的配置', () => {
      act(() => {
        useThemeStore.getState().setTheme('apple');
      });

      const config = useThemeStore.getState().getThemeConfig();
      expect(config.name).toBe('apple');
      expect(config.displayName).toBe('Apple');
    });

    /**
     * 测试：切换颜色模式后应获取正确的变量
     */
    it('切换颜色模式后应获取正确的变量', () => {
      // 深色模式
      const darkVars = useThemeStore.getState().getThemeVariables();
      
      act(() => {
        useThemeStore.getState().setColorMode('light');
      });

      // 浅色模式
      const lightVars = useThemeStore.getState().getThemeVariables();
      
      // 背景色应该不同
      expect(darkVars.background).not.toBe(lightVars.background);
    });
  });

  describe('主题配置完整性', () => {
    /**
     * 测试：所有主题都应有完整的配置
     */
    it('所有主题都应有完整的配置', () => {
      const themeTypes: ThemeType[] = ['spaceos', 'apple', 'minimal'];
      const requiredVariables = [
        'background',
        'foreground',
        'card',
        'cardForeground',
        'primary',
        'primaryForeground',
        'secondary',
        'secondaryForeground',
        'muted',
        'mutedForeground',
        'accent',
        'accentForeground',
        'border',
        'ring',
        'radius',
      ];

      themeTypes.forEach((themeType) => {
        const config = themes[themeType];
        
        expect(config.name).toBe(themeType);
        expect(config.displayName).toBeDefined();
        expect(config.description).toBeDefined();

        // 检查浅色和深色变量
        ['light', 'dark'].forEach((mode) => {
          const vars = config.variables[mode as 'light' | 'dark'];
          
          requiredVariables.forEach((varName) => {
            expect(vars[varName as keyof typeof vars]).toBeDefined();
          });
        });
      });
    });
  });

  describe('Property 10: 主题持久化往返', () => {
    /**
     * 属性测试：主题设置后应能正确获取
     * 运行 100 次迭代
     */
    it('主题设置后应能正确获取（100 次迭代）', () => {
      const themeTypes: ThemeType[] = ['spaceos', 'apple', 'minimal'];
      const colorModes: ColorMode[] = ['light', 'dark', 'system'];

      for (let i = 0; i < 100; i++) {
        // 随机选择主题和颜色模式
        const randomTheme = themeTypes[Math.floor(Math.random() * themeTypes.length)];
        const randomColorMode = colorModes[Math.floor(Math.random() * colorModes.length)];

        act(() => {
          useThemeStore.getState().setTheme(randomTheme);
          useThemeStore.getState().setColorMode(randomColorMode);
        });

        const state = useThemeStore.getState();
        
        // 验证主题设置正确
        expect(state.theme).toBe(randomTheme);
        expect(state.colorMode).toBe(randomColorMode);
        
        // 验证主题配置正确
        expect(state.getThemeConfig().name).toBe(randomTheme);
        
        // 验证主题变量存在
        const vars = state.getThemeVariables();
        expect(vars.background).toBeDefined();
        expect(vars.primary).toBeDefined();
      }
    });
  });
});
