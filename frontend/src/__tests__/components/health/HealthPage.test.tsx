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
  const { api } = require('@/lib/api');
  return api;
}

function createWrapper() {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false, gcTime: 0 } } });
  return ({ children }: { children: React.ReactNode }) =>
    React.createElement(QueryClientProvider, { client: qc }, children);
}

function renderPage() {
  const W = createWrapper();
  return render(React.createElement(W, null, React.createElement(HealthPage)));
}
