/**
 * authStore 单元测试
 * 测试认证状态管理的核心逻辑
 * 
 * **Validates: Requirements 1.1, 1.6**
 */
import { act } from '@testing-library/react';
import { useAuthStore } from '@/stores/authStore';
import type { User, TokenInfo } from '@/types/user';

// Mock api 模块
jest.mock('@/lib/api', () => ({
  saveTokens: jest.fn(),
  clearTokens: jest.fn(),
  getRefreshToken: jest.fn(),
}));

describe('authStore', () => {
  // 测试用户数据
  const mockUser: User = {
    id: 'user-123',
    username: 'testuser',
    email: 'test@example.com',
    role: 'user',
    avatar: undefined,
    storageUsed: 1024 * 1024 * 100, // 100MB
    storageQuota: 1024 * 1024 * 1024 * 10, // 10GB
    storageUsagePercent: 1,
    preferences: {
      theme: 'spaceos',
      colorMode: 'system',
      language: 'zh-CN',
      notifications: true,
    },
    isActive: true,
    createdAt: '2024-01-01T00:00:00Z',
    updatedAt: '2024-01-15T00:00:00Z',
  };

  // 测试 Token 数据
  const mockTokens: TokenInfo = {
    accessToken: 'mock-access-token',
    refreshToken: 'mock-refresh-token',
    expiresIn: 3600,
  };

  // 每个测试前重置 store
  beforeEach(() => {
    act(() => {
      useAuthStore.getState().reset();
    });
  });

  describe('初始状态', () => {
    /**
     * 测试：初始状态应为未认证
     */
    it('初始状态应为未认证', () => {
      const state = useAuthStore.getState();
      
      expect(state.user).toBeNull();
      expect(state.isAuthenticated).toBe(false);
      expect(state.lastLoginAt).toBeNull();
    });
  });

  describe('login 操作', () => {
    /**
     * 测试：登录应设置用户信息和认证状态
     * Validates: Requirements 1.1
     */
    it('登录应设置用户信息和认证状态', () => {
      act(() => {
        useAuthStore.getState().login(mockUser, mockTokens);
      });

      const state = useAuthStore.getState();
      
      expect(state.user).toEqual(mockUser);
      expect(state.isAuthenticated).toBe(true);
      expect(state.isLoading).toBe(false);
      expect(state.lastLoginAt).not.toBeNull();
    });

    /**
     * 测试：登录应保存 Token
     * Validates: Requirements 1.1
     */
    it('登录应调用 saveTokens 保存 Token', () => {
      // eslint-disable-next-line @typescript-eslint/no-require-imports
      const { saveTokens } = require('@/lib/api');
      
      act(() => {
        useAuthStore.getState().login(mockUser, mockTokens);
      });

      expect(saveTokens).toHaveBeenCalledWith(
        mockTokens.accessToken,
        mockTokens.refreshToken
      );
    });
  });

  describe('logout 操作', () => {
    /**
     * 测试：登出应清除用户信息和认证状态
     */
    it('登出应清除用户信息和认证状态', () => {
      // 先登录
      act(() => {
        useAuthStore.getState().login(mockUser, mockTokens);
      });

      // 然后登出
      act(() => {
        useAuthStore.getState().logout();
      });

      const state = useAuthStore.getState();
      
      expect(state.user).toBeNull();
      expect(state.isAuthenticated).toBe(false);
      expect(state.lastLoginAt).toBeNull();
    });

    /**
     * 测试：登出应清除 Token
     */
    it('登出应调用 clearTokens 清除 Token', () => {
      // eslint-disable-next-line @typescript-eslint/no-require-imports
      const { clearTokens } = require('@/lib/api');
      
      act(() => {
        useAuthStore.getState().login(mockUser, mockTokens);
      });

      act(() => {
        useAuthStore.getState().logout();
      });

      expect(clearTokens).toHaveBeenCalled();
    });
  });

  describe('updateUser 操作', () => {
    /**
     * 测试：更新用户信息应保留其他字段
     */
    it('更新用户信息应保留其他字段', () => {
      act(() => {
        useAuthStore.getState().login(mockUser, mockTokens);
      });

      act(() => {
        useAuthStore.getState().updateUser({ username: 'newusername' });
      });

      const state = useAuthStore.getState();
      
      expect(state.user?.username).toBe('newusername');
      expect(state.user?.email).toBe(mockUser.email);
      expect(state.user?.id).toBe(mockUser.id);
    });

    /**
     * 测试：更新存储使用量应重新计算百分比
     */
    it('更新存储使用量应重新计算百分比', () => {
      act(() => {
        useAuthStore.getState().login(mockUser, mockTokens);
      });

      const newStorageUsed = 1024 * 1024 * 1024 * 5; // 5GB
      
      act(() => {
        useAuthStore.getState().updateUser({ storageUsed: newStorageUsed });
      });

      const state = useAuthStore.getState();
      
      expect(state.user?.storageUsed).toBe(newStorageUsed);
      expect(state.user?.storageUsagePercent).toBe(50); // 5GB / 10GB = 50%
    });

    /**
     * 测试：未登录时更新用户信息应无效
     */
    it('未登录时更新用户信息应无效', () => {
      act(() => {
        useAuthStore.getState().updateUser({ username: 'newusername' });
      });

      const state = useAuthStore.getState();
      
      expect(state.user).toBeNull();
    });
  });

  describe('setLoading 操作', () => {
    /**
     * 测试：设置加载状态
     */
    it('应正确设置加载状态', () => {
      act(() => {
        useAuthStore.getState().setLoading(true);
      });

      expect(useAuthStore.getState().isLoading).toBe(true);

      act(() => {
        useAuthStore.getState().setLoading(false);
      });

      expect(useAuthStore.getState().isLoading).toBe(false);
    });
  });

  describe('setUser 操作', () => {
    /**
     * 测试：设置用户信息应更新认证状态
     */
    it('设置用户信息应更新认证状态', () => {
      act(() => {
        useAuthStore.getState().setUser(mockUser);
      });

      const state = useAuthStore.getState();
      
      expect(state.user).toEqual(mockUser);
      expect(state.isAuthenticated).toBe(true);
      expect(state.isLoading).toBe(false);
    });

    /**
     * 测试：设置 null 应清除认证状态
     */
    it('设置 null 应清除认证状态', () => {
      act(() => {
        useAuthStore.getState().setUser(mockUser);
      });

      act(() => {
        useAuthStore.getState().setUser(null);
      });

      const state = useAuthStore.getState();
      
      expect(state.user).toBeNull();
      expect(state.isAuthenticated).toBe(false);
    });
  });

  describe('updateStorageUsed 操作', () => {
    /**
     * 测试：更新存储使用量
     */
    it('应正确更新存储使用量和百分比', () => {
      act(() => {
        useAuthStore.getState().login(mockUser, mockTokens);
      });

      const newStorageUsed = 1024 * 1024 * 1024 * 7; // 7GB
      
      act(() => {
        useAuthStore.getState().updateStorageUsed(newStorageUsed);
      });

      const state = useAuthStore.getState();
      
      expect(state.user?.storageUsed).toBe(newStorageUsed);
      expect(state.user?.storageUsagePercent).toBe(70); // 7GB / 10GB = 70%
    });
  });

  describe('isAdmin 操作', () => {
    /**
     * 测试：普通用户应返回 false
     */
    it('普通用户应返回 false', () => {
      act(() => {
        useAuthStore.getState().login(mockUser, mockTokens);
      });

      expect(useAuthStore.getState().isAdmin()).toBe(false);
    });

    /**
     * 测试：管理员应返回 true
     */
    it('管理员应返回 true', () => {
      const adminUser: User = { ...mockUser, role: 'admin' };
      
      act(() => {
        useAuthStore.getState().login(adminUser, mockTokens);
      });

      expect(useAuthStore.getState().isAdmin()).toBe(true);
    });

    /**
     * 测试：未登录应返回 false
     */
    it('未登录应返回 false', () => {
      expect(useAuthStore.getState().isAdmin()).toBe(false);
    });
  });

  describe('reset 操作', () => {
    /**
     * 测试：重置应恢复初始状态
     */
    it('重置应恢复初始状态', () => {
      act(() => {
        useAuthStore.getState().login(mockUser, mockTokens);
      });

      act(() => {
        useAuthStore.getState().reset();
      });

      const state = useAuthStore.getState();
      
      expect(state.user).toBeNull();
      expect(state.isAuthenticated).toBe(false);
      expect(state.lastLoginAt).toBeNull();
    });
  });
});
