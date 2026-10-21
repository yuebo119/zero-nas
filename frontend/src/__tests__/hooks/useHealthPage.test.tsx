/**
 * 健康检查仪表盘页面测试
 * Validates: Requirements 5.1, 5.2, 5.3
 */
import React from 'react';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import type { HealthCheckData } from '@/types/health';

jest.mock('@/lib/api', () => {
  const mockGet = jest.fn();
  return { api: { get: mockGet } };
});

jest.mock('sonner', () => ({
  toast: { error: jest.fn(), warning: jest.fn(), success: jest.fn(), info: jest.fn() },
}));

jest.mock('recharts', () => {
  // jest.mock 工厂被提升到 import 之前，无法引用模块作用域的绑定，require 是此处唯一正确写法
  // eslint-disable-next-line @typescript-eslint/no-require-imports
  const R = require('react');
  return {
    ResponsiveContainer: ({ children }: { children: React.ReactNode }) =>
      R.createElement('div', { 'data-testid': 'chart-container' }, children),
    AreaChart: ({ children }: { children: React.ReactNode }) =>
      R.createElement('div', { 'data-testid': 'area-chart' }, children),
    Area: () => R.createElement('div', null),
    CartesianGrid: () => null,
    XAxis: () => null,
    YAxis: () => null,
    Tooltip: () => null,
  };
});

import HealthPage from '@/app/[locale]/(dashboard)/health/page';

function getMockApi() {
  // 经 require 取 jest.mock 的 mock 实例（any 类型，测试需要 mockReturnValue 等方法）；
  // 顶层 import 会带入真实 axios 方法类型导致 TS2339
  // eslint-disable-next-line @typescript-eslint/no-require-imports
  const { api } = require('@/lib/api');
  return api;
}

function createWrapper() {
  const qc = new QueryClient({
    defaultOptions: { queries: { retry: false, gcTime: 0 } },
  });
  return ({ children }: { children: React.ReactNode }) =>
    React.createElement(QueryClientProvider, { client: qc }, children);
}

function renderPage() {
  const W = createWrapper();
  return render(React.createElement(W, null, React.createElement(HealthPage)));
}


const healthyData: HealthCheckData = {
  status: 'Healthy',
  totalDuration: '00:00:00.0500000',
  entries: {
    sqlite: {
      status: 'Healthy', description: 'SQLite 数据库连接正常',
      duration: '00:00:00.0012345', data: {}, tags: ['ready', 'startup'],
    },
    hangfire: {
      status: 'Healthy', description: 'Hangfire 后台任务服务正常',
      duration: '00:00:00.0005678', data: {}, tags: ['ready'],
    },
    signalr: {
      status: 'Healthy', description: 'SignalR 连接正常',
      duration: '00:00:00.0003456', data: {}, tags: ['ready'],
    },
    disk_space: {
      status: 'Healthy', description: '磁盘空间充足',
      duration: '00:00:00.0001234',
      data: { availableMB: 50000, totalMB: 100000, usagePercent: 50 },
      tags: ['ready'],
    },
    ai_model: {
      status: 'Healthy', description: 'AI 模型已加载',
      duration: '00:00:00.0020000', data: {}, tags: ['startup'],
    },
  },
};

const degradedData: HealthCheckData = {
  status: 'Degraded',
  totalDuration: '00:00:00.1000000',
  entries: {
    ...healthyData.entries,
    hangfire: {
      status: 'Degraded', description: 'Hangfire 服务响应缓慢',
      duration: '00:00:00.0500000', data: {}, tags: ['ready'],
    },
  },
};

const unhealthyData: HealthCheckData = {
  status: 'Unhealthy',
  totalDuration: '00:00:05.0000000',
  entries: {
    ...healthyData.entries,
    sqlite: {
      status: 'Unhealthy', description: 'SQLite 数据库连接失败',
      duration: '00:00:05.0000000', data: {}, tags: ['ready', 'startup'],
    },
  },
};


describe('HealthPage 健康检查仪表盘页面', () => {
  beforeEach(() => { jest.clearAllMocks(); });

  describe('加载状态', () => {
    it('数据加载中应显示加载状态', () => {
      getMockApi().get.mockReturnValue(new Promise(() => {}));
      renderPage();
      expect(screen.getByText('健康检查')).toBeInTheDocument();
      expect(screen.getByText('加载健康状态中...')).toBeInTheDocument();
    });
  });

  describe('错误状态', () => {
    it('API 请求失败应显示错误信息和重试按钮', async () => {
      // useHealth 配置了 retry: 2，需要让所有重试都失败
      const mockApi = getMockApi();
      mockApi.get
        .mockRejectedValueOnce(new Error('Network error'))
        .mockRejectedValueOnce(new Error('Network error'))
        .mockRejectedValueOnce(new Error('Network error'));
      renderPage();
      await waitFor(() => {
        expect(screen.getByText(/加载健康状态失败/)).toBeInTheDocument();
      }, { timeout: 10000 });
      expect(screen.getByText('重试')).toBeInTheDocument();
    });
  });

  describe('正常渲染', () => {
    it('应显示页面标题和描述', async () => {
      getMockApi().get.mockResolvedValueOnce({ data: healthyData });
      renderPage();
      await waitFor(() => {
        expect(screen.getByText('组件状态')).toBeInTheDocument();
      });
      expect(screen.getByText('健康检查')).toBeInTheDocument();
      expect(screen.getByText('系统组件健康状态与关键性能指标监控')).toBeInTheDocument();
    });

    it('应显示整体状态概览和总耗时', async () => {
      getMockApi().get.mockResolvedValueOnce({ data: healthyData });
      renderPage();
      await waitFor(() => {
        expect(screen.getByText('整体状态')).toBeInTheDocument();
      });
      const healthyTexts = screen.getAllByText('健康');
      expect(healthyTexts.length).toBeGreaterThanOrEqual(1);
      expect(screen.getByText(healthyData.totalDuration)).toBeInTheDocument();
    });

    it('应显示所有 5 个组件的健康状态卡片', async () => {
      getMockApi().get.mockResolvedValueOnce({ data: healthyData });
      renderPage();
      await waitFor(() => {
        expect(screen.getByText('组件状态')).toBeInTheDocument();
      });
      expect(screen.getByText('SQLite 数据库')).toBeInTheDocument();
      expect(screen.getByText('Hangfire 后台任务')).toBeInTheDocument();
      expect(screen.getByText('SignalR 实时通信')).toBeInTheDocument();
      expect(screen.getByText('磁盘存储空间')).toBeInTheDocument();
      expect(screen.getByText('AI 模型服务')).toBeInTheDocument();
    });

    it('应显示组件的描述信息', async () => {
      getMockApi().get.mockResolvedValueOnce({ data: healthyData });
      renderPage();
      // 组件描述走 i18n（health.componentDescriptions），按组件 key 解析，
      // 不再直接透传后端返回的中文描述
      await waitFor(() => {
        expect(screen.getByText('SQLite 数据库连接正常')).toBeInTheDocument();
      });
      expect(screen.getByText('Hangfire 后台任务服务运行正常')).toBeInTheDocument();
    });

    it('Degraded 状态应正确显示', async () => {
      getMockApi().get.mockResolvedValueOnce({ data: degradedData });
      renderPage();
      await waitFor(() => {
        expect(screen.getByText('组件状态')).toBeInTheDocument();
      });
      const degradedTexts = screen.getAllByText('降级');
      expect(degradedTexts.length).toBeGreaterThanOrEqual(2);
    });

    it('Unhealthy 状态应正确显示', async () => {
      getMockApi().get.mockResolvedValueOnce({ data: unhealthyData });
      renderPage();
      await waitFor(() => {
        expect(screen.getByText('组件状态')).toBeInTheDocument();
      });
      const unhealthyTexts = screen.getAllByText('异常');
      expect(unhealthyTexts.length).toBeGreaterThanOrEqual(2);
    });

    it('应显示性能指标趋势图', async () => {
      getMockApi().get.mockResolvedValueOnce({ data: healthyData });
      renderPage();
      await waitFor(() => {
        expect(screen.getByText('性能指标趋势')).toBeInTheDocument();
      });
    });
  });

  describe('交互', () => {
    it('点击刷新按钮应触发数据重新获取', async () => {
      const user = userEvent.setup();
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValue({ data: healthyData });
      renderPage();
      await waitFor(() => {
        expect(screen.getByText('组件状态')).toBeInTheDocument();
      });
      await user.click(screen.getByText('刷新'));
      await waitFor(() => {
        expect(mockApi.get.mock.calls.length).toBeGreaterThanOrEqual(2);
      });
    });

    it('应显示自动刷新提示', async () => {
      getMockApi().get.mockResolvedValueOnce({ data: healthyData });
      renderPage();
      await waitFor(() => {
        expect(screen.getByText('每 30 秒自动刷新')).toBeInTheDocument();
      });
    });
  });

  describe('附加数据展示', () => {
    it('磁盘空间组件应显示附加数据', async () => {
      getMockApi().get.mockResolvedValueOnce({ data: healthyData });
      renderPage();
      await waitFor(() => {
        expect(screen.getByText('磁盘存储空间')).toBeInTheDocument();
      });
      expect(screen.getByText(/availableMB: 50000/)).toBeInTheDocument();
    });
  });
});
