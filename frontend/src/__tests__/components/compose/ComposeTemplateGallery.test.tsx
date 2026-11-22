/**
 * ComposeTemplateGallery 组件单元测试
 *
 * 测试模板库画廊组件的渲染、分类筛选、部署回调和状态处理。
 *
 * Requirements: 6.1, 6.2, 6.5
 */

import React from 'react';
import { render, screen, fireEvent, within } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ComposeTemplateGallery } from '@/components/docker/compose/ComposeTemplateGallery';
import type { ComposeTemplate } from '@/types/compose';

// ============================================
// Mock 依赖
// ============================================

// Mock framer-motion，避免动画干扰测试
jest.mock('framer-motion', () => ({
  motion: {
    div: React.forwardRef(
      ({ children, ...props }: React.PropsWithChildren<Record<string, unknown>>, ref: React.Ref<HTMLDivElement>) => {
        // 过滤掉 framer-motion 特有的 props
        const {
          initial: _initial, animate: _animate, exit: _exit, transition: _transition, layout: _layout,
          whileHover: _whileHover, whileTap: _whileTap, variants: _variants, ...domProps
        } = props;
        return <div ref={ref} {...domProps}>{children}</div>;
      },
    ),
  },
  AnimatePresence: ({ children }: React.PropsWithChildren) => <>{children}</>,
}));

// Mock useComposeTemplates hook
const mockUseComposeTemplates = jest.fn();
jest.mock('@/hooks/useComposeTemplates', () => ({
  useComposeTemplates: (...args: unknown[]) => mockUseComposeTemplates(...args),
}));

// ============================================
// 测试数据
// ============================================

/** 模拟模板数据 */
const MOCK_TEMPLATES: ComposeTemplate[] = [
  {
    id: 'tpl-mysql',
    name: 'MySQL',
    description: '流行的开源关系型数据库管理系统',
    category: '数据库',
    icon: 'database',
    composeContent: 'version: "3"\nservices:\n  mysql:\n    image: mysql:8',
    parameters: [
      {
        name: 'MYSQL_ROOT_PASSWORD',
        label: 'Root 密码',
        description: 'MySQL root 用户密码',
        defaultValue: 'root123',
        type: 'password',
      },
      {
        name: 'MYSQL_PORT',
        label: '端口',
        description: 'MySQL 服务端口',
        defaultValue: '3306',
        type: 'port',
      },
    ],
  },
  {
    id: 'tpl-redis',
    name: 'Redis',
    description: '高性能的键值存储数据库',
    category: '数据库',
    icon: 'database',
    composeContent: 'version: "3"\nservices:\n  redis:\n    image: redis:7',
    parameters: [
      {
        name: 'REDIS_PORT',
        label: '端口',
        description: 'Redis 服务端口',
        defaultValue: '6379',
        type: 'port',
      },
    ],
  },
  {
    id: 'tpl-nginx',
    name: 'Nginx',
    description: '高性能的 HTTP 和反向代理服务器',
    category: 'Web 服务器',
    icon: 'globe',
    composeContent: 'version: "3"\nservices:\n  nginx:\n    image: nginx:latest',
    parameters: [
      {
        name: 'NGINX_PORT',
        label: '端口',
        description: 'Nginx 监听端口',
        defaultValue: '80',
        type: 'port',
      },
    ],
  },
  {
    id: 'tpl-gitea',
    name: 'Gitea',
    description: '轻量级的自托管 Git 服务',
    category: '开发工具',
    icon: 'wrench',
    composeContent: 'version: "3"\nservices:\n  gitea:\n    image: gitea/gitea:latest',
    parameters: [],
  },
  {
    id: 'tpl-wordpress',
    name: 'WordPress',
    description: '全球最流行的内容管理系统',
    category: '应用平台',
    icon: 'layout-grid',
    composeContent: 'version: "3"\nservices:\n  wordpress:\n    image: wordpress:latest',
    parameters: [
      {
        name: 'WP_PORT',
        label: '端口',
        description: 'WordPress 访问端口',
        defaultValue: '8080',
        type: 'port',
      },
    ],
  },
];

// ============================================
// 测试辅助函数
// ============================================

/** 创建 QueryClient 包装器 */
function createWrapper() {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: { retry: false },
    },
  });
  return function Wrapper({ children }: { children: React.ReactNode }) {
    return (
      <QueryClientProvider client={queryClient}>
        {children}
      </QueryClientProvider>
    );
  };
}

/** 设置 mock 返回成功数据 */
function mockSuccess(templates: ComposeTemplate[] = MOCK_TEMPLATES) {
  mockUseComposeTemplates.mockReturnValue({
    data: {
      items: templates,
      pagination: { page: 1, pageSize: 20, total: templates.length, totalPages: 1 },
    },
    isLoading: false,
    isError: false,
    error: null,
  });
}

/** 设置 mock 返回加载状态 */
function mockLoading() {
  mockUseComposeTemplates.mockReturnValue({
    data: undefined,
    isLoading: true,
    isError: false,
    error: null,
  });
}

/** 设置 mock 返回错误状态 */
function mockError(message = '网络错误') {
  mockUseComposeTemplates.mockReturnValue({
    data: undefined,
    isLoading: false,
    isError: true,
    error: new Error(message),
  });
}

/** 设置 mock 返回空数据 */
function mockEmpty() {
  mockUseComposeTemplates.mockReturnValue({
    data: {
      items: [],
      pagination: { page: 1, pageSize: 20, total: 0, totalPages: 0 },
    },
    isLoading: false,
    isError: false,
    error: null,
  });
}

// ============================================
// 测试用例
// ============================================

describe('ComposeTemplateGallery', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  // ---- 正常渲染测试 ----

  describe('正常渲染', () => {
    it('应该渲染所有模板卡片', () => {
      mockSuccess();
      render(<ComposeTemplateGallery />, { wrapper: createWrapper() });

      // 验证所有模板名称都显示
      expect(screen.getByText('MySQL')).toBeInTheDocument();
      expect(screen.getByText('Redis')).toBeInTheDocument();
      expect(screen.getByText('Nginx')).toBeInTheDocument();
      expect(screen.getByText('Gitea')).toBeInTheDocument();
      expect(screen.getByText('WordPress')).toBeInTheDocument();
    });

    it('应该显示模板描述', () => {
      mockSuccess();
      render(<ComposeTemplateGallery />, { wrapper: createWrapper() });

      expect(screen.getByText('流行的开源关系型数据库管理系统')).toBeInTheDocument();
      expect(screen.getByText('高性能的键值存储数据库')).toBeInTheDocument();
      expect(screen.getByText('高性能的 HTTP 和反向代理服务器')).toBeInTheDocument();
    });

    it('应该显示分类标签', () => {
      mockSuccess();
      render(<ComposeTemplateGallery />, { wrapper: createWrapper() });

      // 分类标签应该出现在卡片中（筛选栏也有，所以可能有多个）
      const dbBadges = screen.getAllByText('数据库');
      expect(dbBadges.length).toBeGreaterThanOrEqual(1);

      const webBadges = screen.getAllByText('Web 服务器');
      expect(webBadges.length).toBeGreaterThanOrEqual(1);
    });

    it('应该显示参数数量提示', () => {
      mockSuccess();
      render(<ComposeTemplateGallery />, { wrapper: createWrapper() });

      // MySQL 有 2 个参数
      expect(screen.getByText('2 个可配置参数')).toBeInTheDocument();
      // Redis、Nginx、WordPress 各有 1 个参数，应该有 3 个 "1 个可配置参数"
      const oneParamTexts = screen.getAllByText('1 个可配置参数');
      expect(oneParamTexts.length).toBe(3);
    });

    it('应该为每个模板显示部署按钮', () => {
      mockSuccess();
      render(<ComposeTemplateGallery />, { wrapper: createWrapper() });

      const deployButtons = screen.getAllByRole('button', { name: /部署/ });
      // 5 个模板卡片各有一个部署按钮
      expect(deployButtons.length).toBe(MOCK_TEMPLATES.length);
    });
  });

  // ---- 分类筛选栏测试 ----

  describe('分类筛选栏', () => {
    it('应该渲染"全部"按钮和所有分类按钮', () => {
      mockSuccess();
      render(<ComposeTemplateGallery />, { wrapper: createWrapper() });

      expect(screen.getByRole('button', { name: /全部/ })).toBeInTheDocument();
      // 分类按钮（筛选栏中的）
      expect(screen.getByRole('button', { name: /^数据库$/ })).toBeInTheDocument();
      expect(screen.getByRole('button', { name: /^Web 服务器$/ })).toBeInTheDocument();
      expect(screen.getByRole('button', { name: /^开发工具$/ })).toBeInTheDocument();
      expect(screen.getByRole('button', { name: /^应用平台$/ })).toBeInTheDocument();
    });

    it('点击分类按钮应该调用 useComposeTemplates 并传入分类参数', () => {
      mockSuccess();
      render(<ComposeTemplateGallery />, { wrapper: createWrapper() });

      // 初始调用应该传入 undefined（全部）与默认页码
      expect(mockUseComposeTemplates).toHaveBeenCalledWith(undefined, 1);

      // 点击"数据库"分类
      fireEvent.click(screen.getByRole('button', { name: /^数据库$/ }));

      // 应该用 '数据库' 参数重新调用（分类切换重置回第一页）
      expect(mockUseComposeTemplates).toHaveBeenCalledWith('数据库', 1);
    });

    it('点击"全部"按钮应该清除分类筛选', () => {
      mockSuccess();
      render(<ComposeTemplateGallery />, { wrapper: createWrapper() });

      // 先点击一个分类
      fireEvent.click(screen.getByRole('button', { name: /^Web 服务器$/ }));
      expect(mockUseComposeTemplates).toHaveBeenCalledWith('Web 服务器', 1);

      // 再点击"全部"
      fireEvent.click(screen.getByRole('button', { name: /全部/ }));
      expect(mockUseComposeTemplates).toHaveBeenCalledWith(undefined, 1);
    });

    it('切换不同分类应该正确传递参数', () => {
      mockSuccess();
      render(<ComposeTemplateGallery />, { wrapper: createWrapper() });

      // 点击"开发工具"
      fireEvent.click(screen.getByRole('button', { name: /^开发工具$/ }));
      expect(mockUseComposeTemplates).toHaveBeenCalledWith('开发工具', 1);

      // 切换到"应用平台"
      fireEvent.click(screen.getByRole('button', { name: /^应用平台$/ }));
      expect(mockUseComposeTemplates).toHaveBeenCalledWith('应用平台', 1);
    });
  });

  // ---- 部署回调测试 ----

  describe('部署回调', () => {
    it('点击部署按钮应该触发 onDeploy 回调并传入模板数据', () => {
      mockSuccess();
      const onDeploy = jest.fn();
      render(<ComposeTemplateGallery onDeploy={onDeploy} />, { wrapper: createWrapper() });

      // 获取所有部署按钮
      const deployButtons = screen.getAllByRole('button', { name: /部署/ });

      // 点击第一个部署按钮（MySQL）
      fireEvent.click(deployButtons[0]);

      expect(onDeploy).toHaveBeenCalledTimes(1);
      expect(onDeploy).toHaveBeenCalledWith(MOCK_TEMPLATES[0]);
    });

    it('不传 onDeploy 时点击部署按钮不应报错', () => {
      mockSuccess();
      render(<ComposeTemplateGallery />, { wrapper: createWrapper() });

      const deployButtons = screen.getAllByRole('button', { name: /部署/ });

      // 不应抛出异常
      expect(() => fireEvent.click(deployButtons[0])).not.toThrow();
    });
  });

  // ---- 加载状态测试 ----

  describe('加载状态', () => {
    it('加载中应该显示骨架屏', () => {
      mockLoading();
      const { container } = render(<ComposeTemplateGallery />, { wrapper: createWrapper() });

      // 骨架屏应该存在（Skeleton 组件渲染为 div）
      // 不应该显示任何模板名称
      expect(screen.queryByText('MySQL')).not.toBeInTheDocument();
      expect(screen.queryByText('Redis')).not.toBeInTheDocument();

      // 应该有骨架屏元素（通过 class 判断）
      const skeletons = container.querySelectorAll('[class*="animate-pulse"], [data-slot="skeleton"]');
      expect(skeletons.length).toBeGreaterThan(0);
    });
  });

  // ---- 错误状态测试 ----

  describe('错误状态', () => {
    it('错误时应该显示错误信息', () => {
      mockError('获取模板列表失败');
      render(<ComposeTemplateGallery />, { wrapper: createWrapper() });

      expect(screen.getByText('加载失败')).toBeInTheDocument();
      expect(screen.getByText('获取模板列表失败')).toBeInTheDocument();
    });

    it('错误时仍应显示分类筛选栏', () => {
      mockError();
      render(<ComposeTemplateGallery />, { wrapper: createWrapper() });

      // 筛选栏应该仍然可见
      expect(screen.getByRole('button', { name: /全部/ })).toBeInTheDocument();
    });
  });

  // ---- 空状态测试 ----

  describe('空状态', () => {
    it('无模板时应该显示空状态提示', () => {
      mockEmpty();
      render(<ComposeTemplateGallery />, { wrapper: createWrapper() });

      expect(screen.getByText('暂无模板')).toBeInTheDocument();
      expect(
        screen.getByText(/当前分类下没有可用的应用模板/),
      ).toBeInTheDocument();
    });

    it('空状态时不应显示部署按钮', () => {
      mockEmpty();
      render(<ComposeTemplateGallery />, { wrapper: createWrapper() });

      const deployButtons = screen.queryAllByRole('button', { name: /部署/ });
      expect(deployButtons.length).toBe(0);
    });
  });

  // ---- 无参数模板测试 ----

  describe('无参数模板', () => {
    it('无参数的模板不应显示参数数量提示', () => {
      // Gitea 模板没有参数
      mockSuccess([MOCK_TEMPLATES[3]]); // 只有 Gitea
      render(<ComposeTemplateGallery />, { wrapper: createWrapper() });

      expect(screen.getByText('Gitea')).toBeInTheDocument();
      expect(screen.queryByText(/个可配置参数/)).not.toBeInTheDocument();
    });
  });
});
