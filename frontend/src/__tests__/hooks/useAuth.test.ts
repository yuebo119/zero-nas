/**
 * useAuth Hook 单元测试
 * 测试认证 Hook 的核心逻辑
 * 
 * **Validates: Requirements 1.1, 1.6**
 */
import { renderHook, act } from '@testing-library/react';
import { useAuth } from '@/hooks/useAuth';
import { useAuthStore } from '@/stores/authStore';
import type { User, TokenInfo, AuthResult } from '@/types/user';

// Mock api 模块
jest.mock('@/lib/api', () => {
  const mockPost = jest.fn();
  const mockGet = jest.fn();
  
  return {
    api: {
      post: mockPost,
      get: mockGet,
    },
    ApiResponse: {},
    getRefreshToken: jest.fn(() => 'mock-refresh-token'),
    saveTokens: jest.fn(),
    clearTokens: jest.fn(),
  };
});

// 获取 mock 函数引用
const getMockApi = () => {
  // eslint-disable-next-line @typescript-eslint/no-require-imports
  const { api } = require('@/lib/api');
  return api;
};

// Mock @/i18n/navigation（本地化路由导航）
const mockRouter = {
  push: jest.fn(),
  replace: jest.fn(),
};

jest.mock('@/i18n/navigation', () => ({
  useRouter: () => mockRouter,
}));

describe('useAuth Hook', () => {
  // 测试用户数据
  const mockUser: User = {
    id: 'user-123',
    username: 'testuser',
    email: 'test@example.com',
    role: 'user',
    avatar: undefined,
    storageUsed: 1024 * 1024 * 100,
    storageQuota: 1024 * 1024 * 1024 * 10,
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

  // 测试认证结果
  const mockAuthResult: AuthResult = {
    user: mockUser,
    tokens: mockTokens,
  };

  // 每个测试前重置
  beforeEach(() => {
    jest.clearAllMocks();
    act(() => {
      useAuthStore.getState().reset();
    });
  });

  describe('login 方法', () => {
    /**
     * 测试：登录成功应返回认证结果
     * Validates: Requirements 1.1
     */
    it('登录成功应返回认证结果', async () => {
      const mockApi = getMockApi();
      mockApi.post.mockResolvedValueOnce({
        data: {
          success: true,
          data: mockAuthResult,
        },
      });

      const { result } = renderHook(() => useAuth());

      let loginResult: AuthResult | undefined;
      
      await act(async () => {
        loginResult = await result.current.login({
          username: 'testuser',
          password: 'ValidPass123',
          rememberMe: false,
        });
      });

      expect(loginResult).toEqual(mockAuthResult);
      expect(mockApi.post).toHaveBeenCalledWith('/auth/login', {
        username: 'testuser',
        password: 'ValidPass123',
        rememberMe: false,
      });
    });

    /**
     * 测试：登录成功应更新 store 状态
     * Validates: Requirements 1.1
     */
    it('登录成功应更新 store 状态', async () => {
      const mockApi = getMockApi();
      mockApi.post.mockResolvedValueOnce({
        data: {
          success: true,
          data: mockAuthResult,
        },
      });

      const { result } = renderHook(() => useAuth());

      await act(async () => {
        await result.current.login({
          username: 'testuser',
          password: 'ValidPass123',
          rememberMe: false,
        });
      });

      const state = useAuthStore.getState();
      expect(state.isAuthenticated).toBe(true);
      expect(state.user).toEqual(mockUser);
    });

    /**
     * 测试：登录失败应抛出错误
     */
    it('登录失败应抛出错误', async () => {
      const mockApi = getMockApi();
      const mockError = { code: 'AUTH_INVALID_CREDENTIALS', message: '用户名或密码错误' };
      
      mockApi.post.mockResolvedValueOnce({
        data: {
          success: false,
          error: mockError,
        },
      });

      const { result } = renderHook(() => useAuth());

      await expect(
        act(async () => {
          await result.current.login({
            username: 'testuser',
            password: 'wrongpassword',
            rememberMe: false,
          });
        })
      ).rejects.toEqual(mockError);
    });
  });

  describe('register 方法', () => {
    /**
     * 测试：注册成功应返回认证结果
     */
    it('注册成功应返回认证结果', async () => {
      const mockApi = getMockApi();
      mockApi.post.mockResolvedValueOnce({
        data: {
          success: true,
          data: mockAuthResult,
        },
      });

      const { result } = renderHook(() => useAuth());

      let registerResult: AuthResult | undefined;
      
      await act(async () => {
        registerResult = await result.current.register({
          username: 'newuser',
          email: 'new@example.com',
          password: 'ValidPass123',
        });
      });

      expect(registerResult).toEqual(mockAuthResult);
      expect(mockApi.post).toHaveBeenCalledWith('/auth/register', {
        username: 'newuser',
        email: 'new@example.com',
        password: 'ValidPass123',
      });
    });

    /**
     * 测试：注册成功应更新 store 状态
     */
    it('注册成功应更新 store 状态', async () => {
      const mockApi = getMockApi();
      mockApi.post.mockResolvedValueOnce({
        data: {
          success: true,
          data: mockAuthResult,
        },
      });

      const { result } = renderHook(() => useAuth());

      await act(async () => {
        await result.current.register({
          username: 'newuser',
          email: 'new@example.com',
          password: 'ValidPass123',
        });
      });

      const state = useAuthStore.getState();
      expect(state.isAuthenticated).toBe(true);
      expect(state.user).toEqual(mockUser);
    });
  });

  describe('logout 方法', () => {
    /**
     * 测试：登出应清除认证状态
     */
    it('登出应清除认证状态', async () => {
      const mockApi = getMockApi();
      
      // 先登录
      mockApi.post.mockResolvedValueOnce({
        data: {
          success: true,
          data: mockAuthResult,
        },
      });

      const { result } = renderHook(() => useAuth());

      await act(async () => {
        await result.current.login({
          username: 'testuser',
          password: 'ValidPass123',
          rememberMe: false,
        });
      });

      // 然后登出
      mockApi.post.mockResolvedValueOnce({
        data: { success: true },
      });

      await act(async () => {
        await result.current.logout();
      });

      const state = useAuthStore.getState();
      expect(state.isAuthenticated).toBe(false);
      expect(state.user).toBeNull();
    });

    /**
     * 测试：登出应跳转到登录页
     */
    it('登出应跳转到登录页', async () => {
      const mockApi = getMockApi();
      mockApi.post.mockResolvedValueOnce({
        data: { success: true },
      });

      const { result } = renderHook(() => useAuth());

      await act(async () => {
        await result.current.logout();
      });

      expect(mockRouter.push).toHaveBeenCalledWith('/login');
    });

    /**
     * 测试：登出 API 失败仍应清除本地状态
     */
    it('登出 API 失败仍应清除本地状态', async () => {
      const mockApi = getMockApi();
      
      // 先登录
      mockApi.post.mockResolvedValueOnce({
        data: {
          success: true,
          data: mockAuthResult,
        },
      });

      const { result } = renderHook(() => useAuth());

      await act(async () => {
        await result.current.login({
          username: 'testuser',
          password: 'ValidPass123',
          rememberMe: false,
        });
      });

      // 登出 API 失败
      mockApi.post.mockRejectedValueOnce(new Error('Network error'));

      await act(async () => {
        await result.current.logout();
      });

      const state = useAuthStore.getState();
      expect(state.isAuthenticated).toBe(false);
      expect(state.user).toBeNull();
    });
  });

  describe('refreshToken 方法', () => {
    /**
     * 测试：Token 刷新成功应返回新 Token
     * Validates: Requirements 1.6
     */
    it('Token 刷新成功应返回新 Token', async () => {
      const mockApi = getMockApi();
      const newTokens: TokenInfo = {
        accessToken: 'new-access-token',
        refreshToken: 'new-refresh-token',
        expiresIn: 3600,
      };

      mockApi.post.mockResolvedValueOnce({
        data: {
          success: true,
          data: newTokens,
        },
      });

      const { result } = renderHook(() => useAuth());

      let refreshResult: TokenInfo | null = null;
      
      await act(async () => {
        refreshResult = await result.current.refreshToken();
      });

      expect(refreshResult).toEqual(newTokens);
      // Cookie 模式：Refresh Token 由 httpOnly Cookie 自动发送，body 为空对象
      expect(mockApi.post).toHaveBeenCalledWith('/auth/refresh', {});
    });

    /**
     * 测试：Token 刷新失败应返回 null
     * Validates: Requirements 1.6
     */
    it('Token 刷新失败应返回 null 并清除认证状态', async () => {
      const mockApi = getMockApi();
      mockApi.post.mockRejectedValueOnce(new Error('Token expired'));

      const { result } = renderHook(() => useAuth());

      let refreshResult: TokenInfo | null = null;
      
      await act(async () => {
        refreshResult = await result.current.refreshToken();
      });

      expect(refreshResult).toBeNull();
      
      const state = useAuthStore.getState();
      expect(state.isAuthenticated).toBe(false);
    });
  });

  describe('fetchCurrentUser 方法', () => {
    /**
     * 测试：获取当前用户成功应更新 store
     */
    it('获取当前用户成功应更新 store', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockResolvedValueOnce({
        data: {
          success: true,
          data: mockUser,
        },
      });

      const { result } = renderHook(() => useAuth());

      let user: User | null = null;
      
      await act(async () => {
        user = await result.current.fetchCurrentUser();
      });

      expect(user).toEqual(mockUser);
      expect(mockApi.get).toHaveBeenCalledWith('/users/me');
      
      const state = useAuthStore.getState();
      expect(state.user).toEqual(mockUser);
    });

    /**
     * 测试：获取当前用户失败应返回 null
     */
    it('获取当前用户失败应返回 null', async () => {
      const mockApi = getMockApi();
      mockApi.get.mockRejectedValueOnce(new Error('Unauthorized'));

      const { result } = renderHook(() => useAuth());

      let user: User | null = null;
      
      await act(async () => {
        user = await result.current.fetchCurrentUser();
      });

      expect(user).toBeNull();
    });
  });

  describe('状态属性', () => {
    /**
     * 测试：应正确返回认证状态
     */
    it('应正确返回认证状态', async () => {
      const mockApi = getMockApi();
      const { result } = renderHook(() => useAuth());

      // 初始状态
      expect(result.current.isAuthenticated).toBe(false);
      expect(result.current.user).toBeNull();

      // 登录后
      mockApi.post.mockResolvedValueOnce({
        data: {
          success: true,
          data: mockAuthResult,
        },
      });

      await act(async () => {
        await result.current.login({
          username: 'testuser',
          password: 'ValidPass123',
          rememberMe: false,
        });
      });

      expect(result.current.isAuthenticated).toBe(true);
      expect(result.current.user).toEqual(mockUser);
    });
  });
});
