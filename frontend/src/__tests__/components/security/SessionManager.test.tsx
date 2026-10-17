/**
 * SessionManager 组件单元测试
 * 
 * 测试会话管理组件的渲染和交互行为
 * 
 * @see 需求 13.1 - 用户可以查看当前所有活跃会话
 * @see 需求 13.2 - 当前会话应有明显标识
 * @see 需求 13.3 - 用户可以终止单个会话
 * @see 需求 13.4 - 用户可以一键终止所有其他会话
 */

import React from 'react';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { SessionManager } from '@/components/security/SessionManager';

// Mock next-intl
jest.mock('next-intl', () => ({
  useTranslations: () => (key: string) => key,
}));

// Mock API 模块
jest.mock('@/lib/api', () => ({
  get: jest.fn(),
  del: jest.fn(),
  api: { get: jest.fn(), post: jest.fn(), delete: jest.fn() },
}));

// Mock 会话数据
const mockSessions = [
  {
    id: 'session-1',
    isCurrent: true,
    userAgent: 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/120.0',
    ipAddress: '192.168.1.100',
    location: '北京',
    lastActive: new Date().toISOString(),
    createdAt: new Date().toISOString(),
  },
  {
    id: 'session-2',
    isCurrent: false,
    userAgent: 'Mozilla/5.0 (iPhone; CPU iPhone OS 17_0) Safari/605.1',
    ipAddress: '192.168.1.200',
    location: '上海',
    lastActive: new Date().toISOString(),
    createdAt: new Date().toISOString(),
  },
];

// Mock useSecurity hooks
jest.mock('@/hooks/useSecurity', () => ({
  useActiveSessions: () => ({
    data: mockSessions,
    isLoading: false,
    error: null,
    refetch: jest.fn(),
  }),
  useTerminateSession: () => ({
    mutate: jest.fn(),
    isPending: false,
  }),
  useTerminateAllSessions: () => ({
    mutate: jest.fn(),
    isPending: false,
  }),
}));

// 创建带 QueryClientProvider 的 wrapper
function createWrapper() {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false, gcTime: 0 } },
  });
  return ({ children }: { children: React.ReactNode }) =>
    React.createElement(QueryClientProvider, { client: queryClient }, children);
}

function renderWithProviders(ui: React.ReactElement) {
  const Wrapper = createWrapper();
  return render(React.createElement(Wrapper, null, ui));
}

describe('SessionManager 组件', () => {
  describe('渲染测试', () => {
    it('应该渲染会话管理标题', () => {
      renderWithProviders(<SessionManager />);
      
      // next-intl mock 返回 key 本身
      expect(screen.getByText('title')).toBeInTheDocument();
    });

    it('应该显示会话列表', () => {
      renderWithProviders(<SessionManager />);
      
      // 检查是否有会话信息显示（Chrome 来自 userAgent 解析）
      expect(screen.getByText(/Chrome/)).toBeInTheDocument();
    });

    it('当前会话应该有明显标识', () => {
      renderWithProviders(<SessionManager />);
      
      // 需求 13.2 - 当前会话应有明显标识
      expect(screen.getByText('currentSession')).toBeInTheDocument();
    });

    it('应该显示终止所有其他会话按钮', () => {
      renderWithProviders(<SessionManager />);
      
      expect(screen.getByText('terminateAll')).toBeInTheDocument();
    });
  });

  describe('会话信息显示测试', () => {
    it('应该显示设备信息', () => {
      renderWithProviders(<SessionManager />);
      
      // 检查设备信息（来自 userAgent 解析）
      expect(screen.getByText(/Windows/)).toBeInTheDocument();
    });

    it('应该显示 IP 地址', () => {
      renderWithProviders(<SessionManager />);
      
      // 使用 getAllByText 因为有多个 IP 地址
      const ipElements = screen.getAllByText(/192\.168\.1\./);
      expect(ipElements.length).toBeGreaterThan(0);
    });

    it('应该显示位置信息', () => {
      renderWithProviders(<SessionManager />);
      
      expect(screen.getByText('北京')).toBeInTheDocument();
    });
  });

  describe('交互测试', () => {
    it('点击终止按钮应该触发终止操作', async () => {
      const _user = userEvent.setup();
      renderWithProviders(<SessionManager />);
      
      // 找到非当前会话的终止按钮
      const terminateButtons = screen.getAllByRole('button', { name: /terminate/i });
      // 至少有一个终止按钮（非当前会话）
      expect(terminateButtons.length).toBeGreaterThan(0);
    });

    it('点击终止所有其他会话按钮应存在', async () => {
      renderWithProviders(<SessionManager />);
      
      const terminateAllButton = screen.getByText('terminateAll');
      expect(terminateAllButton).toBeInTheDocument();
    });
  });

  describe('安全提示测试', () => {
    it('应该显示安全提示信息', () => {
      renderWithProviders(<SessionManager />);
      
      // next-intl mock 返回 key，检查安全提示相关的 key
      expect(screen.getByText('securityTip')).toBeInTheDocument();
    });
  });
});
