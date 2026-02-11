/**
 * useQuota Hook 单元测试
 * 测试配额 Hook 的核心逻辑
 * 
 * **Validates: Requirements 6.1, 6.2, 6.3**
 */
import { renderHook, waitFor, act } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import React from 'react';
import {
  useQuota,
  formatStorageSize,
  parseStorageSize,
  getQuotaStatusColor,
  getQuotaStatusLabel,
} from '@/hooks/useQuota';
import { useQuotaStore, QUOTA_WARNING_THRESHOLD, QUOTA_CRITICAL_THRESHOLD } from '@/stores/quotaStore';
import { UserQuota } from '@/types/user';

// Mock api 模块
jest.mock('@/lib/api', () => {
  const mockGet = jest.fn();
  const mockPost = jest.fn();
  const mockPut = jest.fn();

  return {
    api: {
      get: mockGet,
      post: mockPost,
      put: mockPut,
    },
    ApiResponse: {},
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

describe('useQuota Hook', () => {
  // 普通用户配额
  const normalQuota: UserQuota = {
    userId: 'user-123',
    storageLimit: 100 * 1024 * 1024 * 1024, // 100GB
    storageUsed: 10 * 1024 * 1024 * 1024, // 10GB
    storageAvailable: 90 * 1024 * 1024 * 1024, // 90GB
    usagePercent: 10,
    singleFileLimit: 2 * 1024 * 1024 * 1024, // 2GB
    fileCountLimit: null,
    unlimitedStorage: false,
    lastCalculatedAt: '2024-01-15T00:00:00Z',
  };

  // 接近限制的配额
  const nearLimitQuota: UserQuota = {
    ...normalQuota,
    storageUsed: 85 * 1024 * 1024 * 1024,
    storageAvailable: 15 * 1024 * 1024 * 1024,
    usagePercent: 85,
  };

  // 达到限制的配额
  const atLimitQuota: UserQuota = {
    ...normalQuota,
    storageUsed: 96 * 1024 * 1024 * 1024,
    storageAvailable: 4 * 1024 * 1024 * 1024,
    usagePercent: 96,
  };

  // 无限存储配额
  const unlimitedQuota: UserQuota = {
    ...normalQuota,
    storageLimit: -1,
    storageAvailable: Number.MAX_SAFE_INTEGER,
    usagePercent: 0,
    singleFileLimit: -1,
    unlimitedStorage: true,
  };

  beforeEach(() => {
    jest.clearAllMocks();
    useQuotaStore.getState().reset();
  });

  describe('配额加载', () => {
    /**
     * 测试：应成功加载配额信息
     */
    it('应成功加载配额信息', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: normalQuota,
        },
      });

      const { result } = renderHook(() => useQuota(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      expect(result.current.quota).toEqual(normalQuota);
      expect(result.current.storageLimit).toBe(normalQuota.storageLimit);
      expect(result.current.storageUsed).toBe(normalQuota.storageUsed);
      expect(result.current.usagePercent).toBe(normalQuota.usagePercent);
    });

    /**
     * 测试：加载失败应设置错误
     */
    it('加载失败应设置错误', async () => {
      const mockApi = getMockApi();
      // hook 内部 retry: 1，需要 reject 两次（初始 + 1 次重试）
      mockApi.get.mockRejectedValueOnce(new Error('Network error'));
      mockApi.get.mockRejectedValueOnce(new Error('Network error'));

      const { result } = renderHook(() => useQuota(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      }, { timeout: 5000 });

      expect(result.current.error).toBeTruthy();
    });
  });

  describe('配额状态检查', () => {
    /**
     * 测试：正常使用量不应触发警告
     */
    it('正常使用量不应触发警告', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: normalQuota,
        },
      });

      const { result } = renderHook(() => useQuota(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      expect(result.current.isNearLimit).toBe(false);
      expect(result.current.isAtLimit).toBe(false);
    });

    /**
     * 测试：接近限制应触发警告
     * Validates: Requirements 5.7
     */
    it('接近限制应触发警告', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: nearLimitQuota,
        },
      });

      const { result } = renderHook(() => useQuota(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      expect(result.current.isNearLimit).toBe(true);
      expect(result.current.isAtLimit).toBe(false);
    });

    /**
     * 测试：达到限制应触发紧急警告
     * Validates: Requirements 5.8
     */
    it('达到限制应触发紧急警告', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: atLimitQuota,
        },
      });

      const { result } = renderHook(() => useQuota(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      expect(result.current.isNearLimit).toBe(true);
      expect(result.current.isAtLimit).toBe(true);
    });

    /**
     * 测试：无限存储不应触发警告
     */
    it('无限存储不应触发警告', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: unlimitedQuota,
        },
      });

      const { result } = renderHook(() => useQuota(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      expect(result.current.isUnlimited).toBe(true);
      expect(result.current.isNearLimit).toBe(false);
      expect(result.current.isAtLimit).toBe(false);
    });
  });

  describe('canUpload 方法', () => {
    /**
     * 测试：配额充足时应允许上传
     * Validates: Requirements 5.1
     */
    it('配额充足时应允许上传', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: normalQuota,
        },
      });

      const { result } = renderHook(() => useQuota(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      const checkResult = result.current.canUpload(1 * 1024 * 1024 * 1024); // 1GB
      expect(checkResult.isAllowed).toBe(true);
    });

    /**
     * 测试：存储配额不足时应拒绝上传
     * Validates: Requirements 5.1
     */
    it('存储配额不足时应拒绝上传', async () => {
      // 使用可用空间很小的配额，确保文件大小超过可用空间但不超过单文件限制
      const lowSpaceQuota: UserQuota = {
        ...normalQuota,
        storageUsed: 99.5 * 1024 * 1024 * 1024, // 99.5GB
        storageAvailable: 0.5 * 1024 * 1024 * 1024, // 0.5GB
        usagePercent: 99.5,
      };

      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: lowSpaceQuota,
        },
      });

      const { result } = renderHook(() => useQuota(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      // 1GB 文件：小于 2GB 单文件限制，但大于 0.5GB 可用空间
      const checkResult = result.current.canUpload(1 * 1024 * 1024 * 1024); // 1GB
      expect(checkResult.isAllowed).toBe(false);
      expect(checkResult.errorCode).toBe('QUOTA_001');
    });

    /**
     * 测试：单文件超过限制时应拒绝上传
     * Validates: Requirements 5.2
     */
    it('单文件超过限制时应拒绝上传', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: normalQuota,
        },
      });

      const { result } = renderHook(() => useQuota(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      const checkResult = result.current.canUpload(5 * 1024 * 1024 * 1024); // 5GB > 2GB 限制
      expect(checkResult.isAllowed).toBe(false);
      expect(checkResult.errorCode).toBe('QUOTA_002');
    });

    /**
     * 测试：无限存储用户应始终允许上传
     * Validates: Requirements 4.7
     */
    it('无限存储用户应始终允许上传', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: unlimitedQuota,
        },
      });

      const { result } = renderHook(() => useQuota(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      const checkResult = result.current.canUpload(1000 * 1024 * 1024 * 1024); // 1TB
      expect(checkResult.isAllowed).toBe(true);
    });
  });

  describe('存储操作', () => {
    /**
     * 测试：consumeStorage 应增加使用量
     */
    it('consumeStorage 应增加使用量', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: normalQuota,
        },
      });

      const { result } = renderHook(() => useQuota(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      const initialUsed = result.current.storageUsed;

      act(() => {
        result.current.consumeStorage(1 * 1024 * 1024 * 1024); // 1GB
      });

      // Store 应该立即更新
      const storeState = useQuotaStore.getState();
      expect(storeState.quota?.storageUsed).toBe(initialUsed + 1 * 1024 * 1024 * 1024);
    });

    /**
     * 测试：releaseStorage 应减少使用量
     */
    it('releaseStorage 应减少使用量', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: normalQuota,
        },
      });

      const { result } = renderHook(() => useQuota(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      const initialUsed = result.current.storageUsed;

      act(() => {
        result.current.releaseStorage(1 * 1024 * 1024 * 1024); // 1GB
      });

      // Store 应该立即更新
      const storeState = useQuotaStore.getState();
      expect(storeState.quota?.storageUsed).toBe(initialUsed - 1 * 1024 * 1024 * 1024);
    });
  });
});

describe('配额工具函数', () => {
  describe('formatStorageSize', () => {
    /**
     * 测试：格式化字节
     */
    it('应正确格式化字节', () => {
      expect(formatStorageSize(0)).toBe('0 B');
      expect(formatStorageSize(512)).toBe('512 B');
    });

    /**
     * 测试：格式化 KB
     */
    it('应正确格式化 KB', () => {
      expect(formatStorageSize(1024)).toBe('1 KB');
      expect(formatStorageSize(1536)).toBe('1.5 KB');
    });

    /**
     * 测试：格式化 MB
     */
    it('应正确格式化 MB', () => {
      expect(formatStorageSize(1024 * 1024)).toBe('1 MB');
      expect(formatStorageSize(1024 * 1024 * 100)).toBe('100 MB');
    });

    /**
     * 测试：格式化 GB
     */
    it('应正确格式化 GB', () => {
      expect(formatStorageSize(1024 * 1024 * 1024)).toBe('1 GB');
      expect(formatStorageSize(1024 * 1024 * 1024 * 10)).toBe('10 GB');
    });

    /**
     * 测试：格式化 TB
     */
    it('应正确格式化 TB', () => {
      expect(formatStorageSize(1024 * 1024 * 1024 * 1024)).toBe('1 TB');
    });

    /**
     * 测试：无限存储
     */
    it('负数应返回无限', () => {
      expect(formatStorageSize(-1)).toBe('无限');
    });
  });

  describe('parseStorageSize', () => {
    /**
     * 测试：解析字节
     */
    it('应正确解析字节', () => {
      expect(parseStorageSize('512 B')).toBe(512);
      expect(parseStorageSize('512B')).toBe(512);
    });

    /**
     * 测试：解析 KB
     */
    it('应正确解析 KB', () => {
      expect(parseStorageSize('1 KB')).toBe(1024);
      expect(parseStorageSize('1.5KB')).toBe(1536);
    });

    /**
     * 测试：解析 MB
     */
    it('应正确解析 MB', () => {
      expect(parseStorageSize('1 MB')).toBe(1024 * 1024);
      expect(parseStorageSize('100MB')).toBe(1024 * 1024 * 100);
    });

    /**
     * 测试：解析 GB
     */
    it('应正确解析 GB', () => {
      expect(parseStorageSize('1 GB')).toBe(1024 * 1024 * 1024);
      expect(parseStorageSize('10GB')).toBe(1024 * 1024 * 1024 * 10);
    });

    /**
     * 测试：无效输入
     */
    it('无效输入应返回 0', () => {
      expect(parseStorageSize('invalid')).toBe(0);
      expect(parseStorageSize('')).toBe(0);
    });
  });

  describe('getQuotaStatusColor', () => {
    /**
     * 测试：正常状态颜色
     */
    it('正常状态应返回绿色', () => {
      expect(getQuotaStatusColor(50, false)).toBe('text-green-500');
    });

    /**
     * 测试：警告状态颜色
     */
    it('警告状态应返回黄色', () => {
      expect(getQuotaStatusColor(85, false)).toBe('text-yellow-500');
    });

    /**
     * 测试：紧急状态颜色
     */
    it('紧急状态应返回红色', () => {
      expect(getQuotaStatusColor(96, false)).toBe('text-red-500');
    });

    /**
     * 测试：无限存储颜色
     */
    it('无限存储应返回绿色', () => {
      expect(getQuotaStatusColor(100, true)).toBe('text-green-500');
    });
  });

  describe('getQuotaStatusLabel', () => {
    /**
     * 测试：正常状态标签
     */
    it('正常状态应返回充足', () => {
      expect(getQuotaStatusLabel(50, false)).toBe('存储空间充足');
    });

    /**
     * 测试：警告状态标签
     */
    it('警告状态应返回不足', () => {
      expect(getQuotaStatusLabel(85, false)).toBe('存储空间不足');
    });

    /**
     * 测试：紧急状态标签
     */
    it('紧急状态应返回紧张', () => {
      expect(getQuotaStatusLabel(96, false)).toBe('存储空间紧张');
    });

    /**
     * 测试：无限存储标签
     */
    it('无限存储应返回无限存储', () => {
      expect(getQuotaStatusLabel(0, true)).toBe('无限存储');
    });
  });
});
