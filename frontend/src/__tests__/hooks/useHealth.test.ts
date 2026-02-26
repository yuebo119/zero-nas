/**
 * useHealth Hook 单元测试
 * 测试健康检查 Hook 的核心逻辑、工具函数和 API 调用
 *
 * **Validates: Requirements 5.1, 5.2, 5.3**
 */
import { renderHook, waitFor } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import React from 'react';
import {
  useHealth,
  getStatusColor,
  detectStatusChanges,
} from '@/hooks/useHealth';
import type {
  HealthCheckData,
  HealthStatus,
  StatusChange,
} from '@/types/health';

// Mock api 模块
jest.mock('@/lib/api', () => {
  const mockGet = jest.fn();
  return {
    api: {
      get: mockGet,
    },
  };
});

// 获取 mock 函数引用
const getMockApi = () => {
  // eslint-disable-next-line @typescript-eslint/no-require-imports
  const { api } = require('@/lib/api');
  return api;
};

// 创建测试用的 QueryClient wrapper
const createWrapper = () => {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: {
        retry: false,
        gcTime: 0,
      },
    },
  });

  return ({ children }: { children: React.ReactNode }) =>
    React.createElement(QueryClientProvider, { client: queryClient }, children);
};

// ============================================================
// 测试数据
// ============================================================

/** 全部健康的检查数据 */
const healthyData: HealthCheckData = {
  status: 'Healthy',
  totalDuration: '00:00:00.0500000',
  entries: {
    sqlite: {
      status: 'Healthy',
      description: 'SQLite 数据库连接正常',
      duration: '00:00:00.0012345',
      data: {},
      tags: ['ready', 'startup'],
    },
    hangfire: {
      status: 'Healthy',
      description: 'Hangfire 后台任务服务正常',
      duration: '00:00:00.0005678',
      data: {},
      tags: ['ready'],
    },
    signalr: {
      status: 'Healthy',
      description: 'SignalR 连接正常',
      duration: '00:00:00.0003456',
      data: {},
      tags: ['ready'],
    },
    disk_space: {
      status: 'Healthy',
      description: '磁盘空间充足',
      duration: '00:00:00.0001234',
      data: { availableMB: 50000, totalMB: 100000, usagePercent: 50 },
      tags: ['ready'],
    },
    ai_model: {
      status: 'Healthy',
      description: 'AI 模型已加载',
      duration: '00:00:00.0020000',
      data: {},
      tags: ['startup'],
    },
  },
};

/** 部分降级的检查数据 */
const degradedData: HealthCheckData = {
  status: 'Degraded',
  totalDuration: '00:00:00.1000000',
  entries: {
    ...healthyData.entries,
    hangfire: {
      status: 'Degraded',
      description: 'Hangfire 服务响应缓慢',
      duration: '00:00:00.0500000',
      data: {},
      tags: ['ready'],
    },
  },
};

/** 包含 Unhealthy 组件的检查数据 */
const unhealthyData: HealthCheckData = {
  status: 'Unhealthy',
  totalDuration: '00:00:05.0000000',
  entries: {
    ...healthyData.entries,
    sqlite: {
      status: 'Unhealthy',
      description: 'SQLite 数据库连接失败',
      duration: '00:00:05.0000000',
      data: {},
      tags: ['ready', 'startup'],
    },
  },
};

// ============================================================
// getStatusColor 测试
// ============================================================

describe('getStatusColor', () => {
  /**
   * 测试：Healthy 状态应返回绿色
   * Validates: Requirements 5.1
   */
  it('Healthy 状态应返回 green', () => {
    expect(getStatusColor('Healthy')).toBe('green');
  });

  /**
   * 测试：Degraded 状态应返回黄色
   * Validates: Requirements 5.1
   */
  it('Degraded 状态应返回 yellow', () => {
    expect(getStatusColor('Degraded')).toBe('yellow');
  });

  /**
   * 测试：Unhealthy 状态应返回红色
   * Validates: Requirements 5.1
   */
  it('Unhealthy 状态应返回 red', () => {
    expect(getStatusColor('Unhealthy')).toBe('red');
  });

  /**
   * 测试：未知状态应返回灰色（防御性编程）
   */
  it('未知状态应返回 gray', () => {
    expect(getStatusColor('Unknown' as HealthStatus)).toBe('gray');
  });
});

// ============================================================
// detectStatusChanges 测试
// ============================================================

describe('detectStatusChanges', () => {
  /**
   * 测试：prev 为 undefined 时应返回空数组
   * Validates: Requirements 5.3
   */
  it('prev 为 undefined 时应返回空数组', () => {
    expect(detectStatusChanges(undefined, healthyData)).toEqual([]);
  });

  /**
   * 测试：current 为 undefined 时应返回空数组
   * Validates: Requirements 5.3
   */
  it('current 为 undefined 时应返回空数组', () => {
    expect(detectStatusChanges(healthyData, undefined)).toEqual([]);
  });

  /**
   * 测试：两者都为 undefined 时应返回空数组
   */
  it('两者都为 undefined 时应返回空数组', () => {
    expect(detectStatusChanges(undefined, undefined)).toEqual([]);
  });

  /**
   * 测试：状态未变化时应返回空数组
   * Validates: Requirements 5.3
   */
  it('状态未变化时应返回空数组', () => {
    expect(detectStatusChanges(healthyData, healthyData)).toEqual([]);
  });

  /**
   * 测试：检测 Healthy → Degraded 的恶化
   * Validates: Requirements 5.3
   */
  it('应检测到 Healthy → Degraded 的恶化', () => {
    const changes = detectStatusChanges(healthyData, degradedData);
    expect(changes).toHaveLength(1);
    expect(changes[0]).toEqual({
      component: 'hangfire',
      previousStatus: 'Healthy',
      currentStatus: 'Degraded',
    });
  });

  /**
   * 测试：检测 Healthy → Unhealthy 的恶化
   * Validates: Requirements 5.3
   */
  it('应检测到 Healthy → Unhealthy 的恶化', () => {
    const changes = detectStatusChanges(healthyData, unhealthyData);
    expect(changes).toHaveLength(1);
    expect(changes[0]).toEqual({
      component: 'sqlite',
      previousStatus: 'Healthy',
      currentStatus: 'Unhealthy',
    });
  });

  /**
   * 测试：状态恢复（Degraded → Healthy）不应被检测为变更
   * Validates: Requirements 5.3
   */
  it('状态恢复不应被检测为变更', () => {
    const changes = detectStatusChanges(degradedData, healthyData);
    expect(changes).toEqual([]);
  });

  /**
   * 测试：检测 Degraded → Unhealthy 的恶化
   * Validates: Requirements 5.3
   */
  it('应检测到 Degraded → Unhealthy 的恶化', () => {
    const prevDegraded: HealthCheckData = {
      ...healthyData,
      status: 'Degraded',
      entries: {
        ...healthyData.entries,
        sqlite: {
          ...healthyData.entries.sqlite,
          status: 'Degraded',
        },
      },
    };
    const changes = detectStatusChanges(prevDegraded, unhealthyData);
    expect(changes).toHaveLength(1);
    expect(changes[0]).toEqual({
      component: 'sqlite',
      previousStatus: 'Degraded',
      currentStatus: 'Unhealthy',
    });
  });

  /**
   * 测试：新增组件不应被检测为变更
   */
  it('新增组件不应被检测为变更', () => {
    const prevWithoutAi: HealthCheckData = {
      ...healthyData,
      entries: { ...healthyData.entries },
    };
    delete prevWithoutAi.entries.ai_model;

    const changes = detectStatusChanges(prevWithoutAi, healthyData);
    expect(changes).toEqual([]);
  });

  /**
   * 测试：多个组件同时恶化应全部检测到
   * Validates: Requirements 5.3
   */
  it('多个组件同时恶化应全部检测到', () => {
    const multiDegraded: HealthCheckData = {
      status: 'Unhealthy',
      totalDuration: '00:00:05.0000000',
      entries: {
        ...healthyData.entries,
        sqlite: {
          ...healthyData.entries.sqlite,
          status: 'Unhealthy',
        },
        hangfire: {
          ...healthyData.entries.hangfire,
          status: 'Degraded',
        },
      },
    };
    const changes = detectStatusChanges(healthyData, multiDegraded);
    expect(changes).toHaveLength(2);
    expect(changes).toContainEqual({
      component: 'sqlite',
      previousStatus: 'Healthy',
      currentStatus: 'Unhealthy',
    });
    expect(changes).toContainEqual({
      component: 'hangfire',
      previousStatus: 'Healthy',
      currentStatus: 'Degraded',
    });
  });
});


// ============================================================
// useHealth Hook 测试
// ============================================================

describe('useHealth Hook', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  /**
   * 测试：应成功获取健康检查数据
   * Validates: Requirements 5.1
   */
  it('应成功获取健康检查数据', async () => {
    const mockApi = getMockApi();
    mockApi.get.mockResolvedValueOnce({ data: healthyData });

    const { result } = renderHook(() => useHealth(), {
      wrapper: createWrapper(),
    });

    await waitFor(() => {
      expect(result.current.isLoading).toBe(false);
    });

    expect(result.current.data).toEqual(healthyData);
    expect(result.current.data?.status).toBe('Healthy');
    expect(Object.keys(result.current.data?.entries ?? {})).toHaveLength(5);
  });

  /**
   * 测试：应使用正确的 API 路径
   * Validates: Requirements 5.2
   */
  it('应调用 /health 端点', async () => {
    const mockApi = getMockApi();
    mockApi.get.mockResolvedValueOnce({ data: healthyData });

    const { result } = renderHook(() => useHealth(), {
      wrapper: createWrapper(),
    });

    await waitFor(() => {
      expect(result.current.isLoading).toBe(false);
    });

    // 健康检查端点使用绝对 URL 绕过 api 实例的 baseURL（/health 不在 /api/v1 下）
    expect(mockApi.get).toHaveBeenCalledWith('http://localhost:5000/health');
  });

  /**
   * 测试：API 失败时应设置错误状态
   */
  it('API 失败时应设置错误状态', async () => {
    const mockApi = getMockApi();
    mockApi.get.mockRejectedValueOnce(new Error('Network error'));

    const { result } = renderHook(() => useHealth(), {
      wrapper: createWrapper(),
    });

    await waitFor(
      () => {
        expect(result.current.isLoading).toBe(false);
      },
      { timeout: 5000 },
    );

    expect(result.current.error).toBeTruthy();
  });

  /**
   * 测试：初始状态下 statusChanges 应为空数组
   * Validates: Requirements 5.3
   */
  it('初始状态下 statusChanges 应为空数组', async () => {
    const mockApi = getMockApi();
    mockApi.get.mockResolvedValueOnce({ data: healthyData });

    const { result } = renderHook(() => useHealth(), {
      wrapper: createWrapper(),
    });

    await waitFor(() => {
      expect(result.current.isLoading).toBe(false);
    });

    // 首次加载没有前一次数据，statusChanges 应为空
    expect(result.current.statusChanges).toEqual([]);
  });

  /**
   * 测试：支持自定义刷新间隔
   * Validates: Requirements 5.2
   */
  it('应接受自定义 interval 参数', async () => {
    const mockApi = getMockApi();
    mockApi.get.mockResolvedValueOnce({ data: healthyData });

    const { result } = renderHook(() => useHealth({ interval: 60000 }), {
      wrapper: createWrapper(),
    });

    await waitFor(() => {
      expect(result.current.isLoading).toBe(false);
    });

    expect(result.current.data).toEqual(healthyData);
  });

  /**
   * 测试：refetch 函数应存在且可调用
   */
  it('应提供 refetch 函数', async () => {
    const mockApi = getMockApi();
    mockApi.get.mockResolvedValueOnce({ data: healthyData });

    const { result } = renderHook(() => useHealth(), {
      wrapper: createWrapper(),
    });

    await waitFor(() => {
      expect(result.current.isLoading).toBe(false);
    });

    expect(typeof result.current.refetch).toBe('function');
  });
});
