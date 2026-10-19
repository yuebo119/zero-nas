/**
 * usePermissions Hook 单元测试
 * 测试权限 Hook 的核心逻辑
 * 
 * **Validates: Requirements 8.2**
 */
import { renderHook, waitFor } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import React from 'react';
import { usePermissions, useFilePermissions, useUserManagementPermissions, useBatchSetFolderPermissions } from '@/hooks/usePermissions';
import { usePermissionStore } from '@/stores/permissionStore';
import { FeaturePermission, UserPermissionInfo, UserQuota, ResourcePermission } from '@/types/user';

// Mock api 模块
jest.mock('@/lib/api', () => {
  const mockGet = jest.fn();
  const mockPost = jest.fn();

  return {
    api: {
      get: mockGet,
      post: mockPost,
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

describe('usePermissions Hook', () => {
  // 测试配额数据
  const mockQuota: UserQuota = {
    userId: 'user-123',
    storageLimit: 100 * 1024 * 1024 * 1024,
    storageUsed: 10 * 1024 * 1024 * 1024,
    storageAvailable: 90 * 1024 * 1024 * 1024,
    usagePercent: 10,
    singleFileLimit: 2 * 1024 * 1024 * 1024,
    fileCountLimit: null,
    unlimitedStorage: false,
    lastCalculatedAt: '2024-01-15T00:00:00Z',
  };

  // 管理员权限信息
  const adminPermissionInfo: UserPermissionInfo = {
    userId: 'admin-123',
    role: 'admin',
    featurePermissions: -1,
    featurePermissionList: ['FileRead', 'FileWrite', 'UserView', 'SettingsEdit'],
    quota: { ...mockQuota, userId: 'admin-123', unlimitedStorage: true },
  };

  // 普通用户权限信息
  const userPermissionInfo: UserPermissionInfo = {
    userId: 'user-123',
    role: 'user',
    featurePermissions:
      FeaturePermission.FileRead |
      FeaturePermission.FileWrite |
      FeaturePermission.FileDelete |
      FeaturePermission.FileShare |
      FeaturePermission.ShareCreate |
      FeaturePermission.AIAlbumView,
    featurePermissionList: ['FileRead', 'FileWrite', 'FileDelete', 'FileShare'],
    quota: mockQuota,
  };

  beforeEach(() => {
    jest.clearAllMocks();
    usePermissionStore.getState().reset();
  });

  describe('权限加载', () => {
    /**
     * 测试：应成功加载权限信息
     */
    it('应成功加载权限信息', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: userPermissionInfo,
        },
      });

      const { result } = renderHook(() => usePermissions(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      expect(result.current.role).toBe('user');
      expect(result.current.permissions).toBe(userPermissionInfo.featurePermissions);
    });

    /**
     * 测试：加载失败应设置错误
     */
    it('加载失败应设置错误', async () => {
      const mockApi = getMockApi();
      // hook 内部 retry: 1，需要 reject 两次（初始 + 1 次重试）
      mockApi.get.mockRejectedValueOnce(new Error('Network error'));
      mockApi.get.mockRejectedValueOnce(new Error('Network error'));

      const { result } = renderHook(() => usePermissions(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      }, { timeout: 5000 });

      expect(result.current.error).toBeTruthy();
    });
  });

  describe('权限检查方法', () => {
    /**
     * 测试：can 方法应正确检查权限
     */
    it('can 方法应正确检查权限', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: userPermissionInfo,
        },
      });

      const { result } = renderHook(() => usePermissions(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      // 应该有的权限
      expect(result.current.can(FeaturePermission.FileRead)).toBe(true);
      expect(result.current.can(FeaturePermission.FileWrite)).toBe(true);

      // 不应该有的权限
      expect(result.current.can(FeaturePermission.UserView)).toBe(false);
      expect(result.current.can(FeaturePermission.SettingsEdit)).toBe(false);
    });

    /**
     * 测试：canAny 方法应正确检查任意权限
     */
    it('canAny 方法应正确检查任意权限', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: userPermissionInfo,
        },
      });

      const { result } = renderHook(() => usePermissions(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      // 有其中一个
      expect(
        result.current.canAny([FeaturePermission.FileRead, FeaturePermission.UserView])
      ).toBe(true);

      // 都没有
      expect(
        result.current.canAny([FeaturePermission.UserView, FeaturePermission.SettingsEdit])
      ).toBe(false);
    });

    /**
     * 测试：canAll 方法应正确检查所有权限
     */
    it('canAll 方法应正确检查所有权限', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: userPermissionInfo,
        },
      });

      const { result } = renderHook(() => usePermissions(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      // 都有
      expect(
        result.current.canAll([FeaturePermission.FileRead, FeaturePermission.FileWrite])
      ).toBe(true);

      // 缺少一个
      expect(
        result.current.canAll([FeaturePermission.FileRead, FeaturePermission.UserView])
      ).toBe(false);
    });
  });

  describe('角色检查', () => {
    /**
     * 测试：管理员角色检查
     */
    it('应正确识别管理员角色', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: adminPermissionInfo,
        },
      });

      const { result } = renderHook(() => usePermissions(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      expect(result.current.isAdmin).toBe(true);
      expect(result.current.isPower).toBe(false);
      expect(result.current.isUser).toBe(false);
      expect(result.current.isGuest).toBe(false);
    });

    /**
     * 测试：普通用户角色检查
     */
    it('应正确识别普通用户角色', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: userPermissionInfo,
        },
      });

      const { result } = renderHook(() => usePermissions(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      expect(result.current.isAdmin).toBe(false);
      expect(result.current.isPower).toBe(false);
      expect(result.current.isUser).toBe(true);
      expect(result.current.isGuest).toBe(false);
    });

    /**
     * 测试：角色层级检查
     */
    it('hasRoleAtLeast 应正确检查角色层级', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: userPermissionInfo,
        },
      });

      const { result } = renderHook(() => usePermissions(), {
        wrapper: createWrapper(),
      });

      await waitFor(() => {
        expect(result.current.isLoading).toBe(false);
      });

      // User 应该满足 User 及以下级别
      expect(result.current.hasRoleAtLeast('user')).toBe(true);
      expect(result.current.hasRoleAtLeast('guest')).toBe(true);

      // User 不满足 Power 和 Admin 级别
      expect(result.current.hasRoleAtLeast('power')).toBe(false);
      expect(result.current.hasRoleAtLeast('admin')).toBe(false);
    });
  });
});

describe('useFilePermissions Hook', () => {
  const userPermissionInfo: UserPermissionInfo = {
    userId: 'user-123',
    role: 'user',
    featurePermissions:
      FeaturePermission.FileRead |
      FeaturePermission.FileWrite |
      FeaturePermission.FileDelete |
      FeaturePermission.FileShare,
    featurePermissionList: ['FileRead', 'FileWrite', 'FileDelete', 'FileShare'],
    quota: {
      userId: 'user-123',
      storageLimit: 100 * 1024 * 1024 * 1024,
      storageUsed: 10 * 1024 * 1024 * 1024,
      storageAvailable: 90 * 1024 * 1024 * 1024,
      usagePercent: 10,
      singleFileLimit: 2 * 1024 * 1024 * 1024,
      fileCountLimit: null,
      unlimitedStorage: false,
      lastCalculatedAt: '2024-01-15T00:00:00Z',
    },
  };

  beforeEach(() => {
    jest.clearAllMocks();
    usePermissionStore.getState().reset();
  });

  /**
   * 测试：文件权限检查
   */
  it('应正确返回文件权限', async () => {
    const mockApi = getMockApi();
    mockApi.get.mockResolvedValueOnce({
      data: {
        success: true,
        data: userPermissionInfo,
      },
    });

    const { result } = renderHook(() => useFilePermissions(), {
      wrapper: createWrapper(),
    });

    // 等待权限加载
    await waitFor(() => {
      expect(result.current.canRead).toBe(true);
    });

    expect(result.current.canRead).toBe(true);
    expect(result.current.canWrite).toBe(true);
    expect(result.current.canDelete).toBe(true);
    expect(result.current.canShare).toBe(true);
  });
});

describe('useUserManagementPermissions Hook', () => {
  const adminPermissionInfo: UserPermissionInfo = {
    userId: 'admin-123',
    role: 'admin',
    featurePermissions: -1,
    featurePermissionList: ['UserView', 'UserCreate', 'UserEdit', 'UserDelete'],
    quota: {
      userId: 'admin-123',
      storageLimit: -1,
      storageUsed: 0,
      storageAvailable: Number.MAX_SAFE_INTEGER,
      usagePercent: 0,
      singleFileLimit: -1,
      fileCountLimit: null,
      unlimitedStorage: true,
      lastCalculatedAt: null,
    },
  };

  const userPermissionInfo: UserPermissionInfo = {
    userId: 'user-123',
    role: 'user',
    featurePermissions: FeaturePermission.FileRead | FeaturePermission.FileWrite,
    featurePermissionList: ['FileRead', 'FileWrite'],
    quota: {
      userId: 'user-123',
      storageLimit: 100 * 1024 * 1024 * 1024,
      storageUsed: 10 * 1024 * 1024 * 1024,
      storageAvailable: 90 * 1024 * 1024 * 1024,
      usagePercent: 10,
      singleFileLimit: 2 * 1024 * 1024 * 1024,
      fileCountLimit: null,
      unlimitedStorage: false,
      lastCalculatedAt: '2024-01-15T00:00:00Z',
    },
  };

  beforeEach(() => {
    jest.clearAllMocks();
    usePermissionStore.getState().reset();
  });

  /**
   * 测试：管理员应有用户管理权限
   */
  it('管理员应有用户管理权限', async () => {
    const mockApi = getMockApi();
    mockApi.get.mockResolvedValueOnce({
      data: {
        success: true,
        data: adminPermissionInfo,
      },
    });

    const { result } = renderHook(() => useUserManagementPermissions(), {
      wrapper: createWrapper(),
    });

    await waitFor(() => {
      expect(result.current.canView).toBe(true);
    });

    expect(result.current.canView).toBe(true);
    expect(result.current.canCreate).toBe(true);
    expect(result.current.canEdit).toBe(true);
    expect(result.current.canDelete).toBe(true);
  });

  /**
   * 测试：普通用户不应有用户管理权限
   */
  it('普通用户不应有用户管理权限', async () => {
    const mockApi = getMockApi();
    mockApi.get.mockResolvedValueOnce({
      data: {
        success: true,
        data: userPermissionInfo,
      },
    });

    const { result } = renderHook(() => useUserManagementPermissions(), {
      wrapper: createWrapper(),
    });

    await waitFor(() => {
      expect(result.current.canView).toBe(false);
    });

    expect(result.current.canView).toBe(false);
    expect(result.current.canCreate).toBe(false);
    expect(result.current.canEdit).toBe(false);
    expect(result.current.canDelete).toBe(false);
  });
});

describe('useBatchSetFolderPermissions Hook', () => {
  /**
   * 测试：批量授权请求按契约POST到 /permissions/folders/batch
   */
  it('批量授权请求应POST到 /permissions/folders/batch 并携带完整权限列表', async () => {
    const mockApi = getMockApi();
    mockApi.post.mockResolvedValueOnce({
      data: { success: true, data: null },
    });

    const { result } = renderHook(() => useBatchSetFolderPermissions(), {
      wrapper: createWrapper(),
    });

    await result.current.mutateAsync({
      permissions: [
        { folderId: 'folder-1', userId: 'user-1', permission: ResourcePermission.ReadWrite },
        { folderId: 'folder-1', userId: 'user-2', permission: ResourcePermission.ReadWrite },
      ],
    });

    expect(mockApi.post).toHaveBeenCalledWith('/permissions/folders/batch', {
      permissions: [
        { folderId: 'folder-1', userId: 'user-1', permission: ResourcePermission.ReadWrite },
        { folderId: 'folder-1', userId: 'user-2', permission: ResourcePermission.ReadWrite },
      ],
    });
  });

  /**
   * 测试：后端返回 success=false 时应抛出错误（页面走 catch 分支弹 toast）
   * 与既有 setFolderPermission 一致：抛的是 response.data.error 对象本身
   */
  it('后端返回 success=false 时应抛出错误', async () => {
    const mockApi = getMockApi();
    mockApi.post.mockResolvedValueOnce({
      data: { success: false, error: { message: '部分用户不存在' } },
    });

    const { result } = renderHook(() => useBatchSetFolderPermissions(), {
      wrapper: createWrapper(),
    });

    await expect(
      result.current.mutateAsync({
        permissions: [
          { folderId: 'folder-1', userId: 'user-1', permission: ResourcePermission.Read },
        ],
      })
    ).rejects.toEqual({ message: '部分用户不存在' });
  });
});
