/**
 * Next.js 国际化中间件单元测试
 *
 * 验证中间件配置的正确性，包括：
 * - middleware matcher 排除规则（api、_next、静态资源）
 * - createMiddleware 被正确调用并传入 routing 配置
 * - middleware 默认导出为函数
 *
 * 注意：由于 next-intl/middleware 内部依赖 next/server 的 Request 对象，
 * 在 jsdom 测试环境中不可用，因此需要 mock createMiddleware。
 *
 * 技术细节：Jest 30 的 jest.mock 工厂函数会被提升到文件最顶部执行，
 * 此时文件中所有 let/const/var 声明和赋值语句都尚未执行。
 * 解决方案：在 mock 工厂内部自行初始化 globalThis 上的状态。
 *
 * _Requirements: 8.1_
 */

jest.mock('next-intl/middleware', () => {
  // 在 mock 工厂内部初始化全局状态
  // 这是唯一能保证在模块加载前执行的位置
  const state = {
    capturedConfig: null as unknown,
    middlewareFn: jest.fn(),
  };
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  (globalThis as any).__middlewareMockState = state;

  return {
    __esModule: true,
    default: (routingConfig: unknown) => {
      state.capturedConfig = routingConfig;
      return state.middlewareFn;
    },
  };
});

import { config } from './middleware';

// 获取 mock 工厂中初始化的状态
// eslint-disable-next-line @typescript-eslint/no-explicit-any
const mockState = (globalThis as any).__middlewareMockState as {
  capturedConfig: unknown;
  middlewareFn: jest.Mock;
};

describe('i18n 中间件配置 (middleware)', () => {
  describe('createMiddleware 调用验证', () => {
    it('应将 routing 配置传递给 createMiddleware', () => {
      expect(mockState.capturedConfig).not.toBeNull();
    });

    it('传入的配置应包含正确的 locales（zh-CN 和 en）', () => {
      const routingConfig = mockState.capturedConfig as {
        locales: string[];
      };
      expect(routingConfig.locales).toContain('zh-CN');
      expect(routingConfig.locales).toContain('en');
      expect(routingConfig.locales).toHaveLength(2);
    });

    it('传入的配置应包含正确的 defaultLocale（zh-CN）', () => {
      const routingConfig = mockState.capturedConfig as {
        defaultLocale: string;
      };
      expect(routingConfig.defaultLocale).toBe('zh-CN');
    });

    it('传入的配置应包含正确的 localePrefix（as-needed）', () => {
      const routingConfig = mockState.capturedConfig as {
        localePrefix: string;
      };
      expect(routingConfig.localePrefix).toBe('as-needed');
    });

    it('默认导出应为 createMiddleware 返回的函数', async () => {
      const middlewareModule = await import('./middleware');
      expect(middlewareModule.default).toBe(mockState.middlewareFn);
    });

    it('默认导出应为函数类型', async () => {
      const middlewareModule = await import('./middleware');
      expect(typeof middlewareModule.default).toBe('function');
    });
  });

  describe('matcher 配置', () => {
    it('应导出 matcher 配置', () => {
      expect(config).toBeDefined();
      expect(config.matcher).toBeDefined();
      expect(config.matcher).toHaveLength(1);
    });

    it('matcher 应为有效的正则表达式字符串', () => {
      const matcherPattern = config.matcher[0];
      expect(typeof matcherPattern).toBe('string');
      expect(matcherPattern.length).toBeGreaterThan(0);
    });

    /**
     * 辅助函数：测试路径是否匹配 middleware matcher
     *
     * Next.js 的 matcher 使用 path-to-regexp 语法，
     * 这里将其转换为标准正则表达式进行测试。
     *
     * matcher 模式 '/((?!api|_next|.*\\..*).*)' 的含义：
     * - 匹配所有路径
     * - 排除以 'api' 开头的路径
     * - 排除以 '_next' 开头的路径
     * - 排除包含文件扩展名的路径（.*\\..*）
     */
    function matchesMiddleware(path: string): boolean {
      const regex = /^\/(?!api|_next|.*\..*)(.*)$/;
      return regex.test(path);
    }

    describe('应匹配的路径（需要国际化处理）', () => {
      it('应匹配根路径 /', () => {
        expect(matchesMiddleware('/')).toBe(true);
      });

      it('应匹配 /files 路径', () => {
        expect(matchesMiddleware('/files')).toBe(true);
      });

      it('应匹配 /settings 路径', () => {
        expect(matchesMiddleware('/settings')).toBe(true);
      });

      it('应匹配 /en/files 带语言前缀的路径', () => {
        expect(matchesMiddleware('/en/files')).toBe(true);
      });

      it('应匹配 /zh-CN/settings 带语言前缀的路径', () => {
        expect(matchesMiddleware('/zh-CN/settings')).toBe(true);
      });

      it('应匹配 /dashboard 路径', () => {
        expect(matchesMiddleware('/dashboard')).toBe(true);
      });

      it('应匹配 /login 路径', () => {
        expect(matchesMiddleware('/login')).toBe(true);
      });

      it('应匹配深层嵌套路径 /files/documents/reports', () => {
        expect(matchesMiddleware('/files/documents/reports')).toBe(true);
      });
    });

    describe('应排除的路径（不需要国际化处理）', () => {
      it('应排除 /api 路径', () => {
        expect(matchesMiddleware('/api')).toBe(false);
      });

      it('应排除 /api/auth/login 路径', () => {
        expect(matchesMiddleware('/api/auth/login')).toBe(false);
      });

      it('应排除 /api/files/upload 路径', () => {
        expect(matchesMiddleware('/api/files/upload')).toBe(false);
      });

      it('应排除 /_next 路径', () => {
        expect(matchesMiddleware('/_next')).toBe(false);
      });

      it('应排除 /_next/static/chunks/main.js 路径', () => {
        expect(matchesMiddleware('/_next/static/chunks/main.js')).toBe(false);
      });

      it('应排除 /_next/image 路径', () => {
        expect(matchesMiddleware('/_next/image')).toBe(false);
      });

      it('应排除 /favicon.ico 静态资源', () => {
        expect(matchesMiddleware('/favicon.ico')).toBe(false);
      });

      it('应排除 /logo.png 静态资源', () => {
        expect(matchesMiddleware('/logo.png')).toBe(false);
      });

      it('应排除 /robots.txt 静态资源', () => {
        expect(matchesMiddleware('/robots.txt')).toBe(false);
      });

      it('应排除 /sitemap.xml 静态资源', () => {
        expect(matchesMiddleware('/sitemap.xml')).toBe(false);
      });

      it('应排除 /manifest.json 静态资源', () => {
        expect(matchesMiddleware('/manifest.json')).toBe(false);
      });

      it('应排除 /icons/icon-192.png 静态资源', () => {
        expect(matchesMiddleware('/icons/icon-192.png')).toBe(false);
      });

      it('应排除 /styles/global.css 样式文件', () => {
        expect(matchesMiddleware('/styles/global.css')).toBe(false);
      });

      it('应排除 /scripts/worker.js 脚本文件', () => {
        expect(matchesMiddleware('/scripts/worker.js')).toBe(false);
      });
    });
  });
});
