/**
 * AuthGuard 组件测试
 *
 * 回归锁定：未登录时认证检查不能形成自持循环。
 * 修复前 effect 依赖 isLoading，checkAuth 内部切换 isLoading 会重跑
 * effect，一分钟打出两万多次 /users/me 请求（后端日志实测
 * 26286 次 /users/me / 分钟，把 50 次/秒的全局限流打爆）。
 */
import React from 'react';
import { render, screen, waitFor, act } from '@testing-library/react';

const mockReplace = jest.fn();

jest.mock('@/i18n/navigation', () => ({
  useRouter: () => ({
    push: jest.fn(),
    replace: mockReplace,
    back: jest.fn(),
  }),
  usePathname: () => '/dashboard',
}));

jest.mock('next-intl', () => ({
  useTranslations: () => (key: string) => key,
}));

// Mock @/lib/api（工厂内创建 mock，经 require 取出；
// 直接在工厂里引用外部 const 会因 jest.mock 提升而报未初始化）
jest.mock('@/lib/api', () => {
  const mockPost = jest.fn();
  const mockGet = jest.fn();

  return {
    api: {
      get: mockGet,
      post: mockPost,
    },
    saveTokens: jest.fn(),
    clearTokens: jest.fn(),
    refreshAuthTokens: jest.fn(),
  };
});

const getMockApi = () => {
  // eslint-disable-next-line @typescript-eslint/no-require-imports
  const { api } = require('@/lib/api');
  return api as { get: jest.Mock; post: jest.Mock };
};

import { AuthGuard } from '@/components/auth/AuthGuard';
import { useAuthStore } from '@/stores/authStore';

describe('AuthGuard', () => {
  let mockGet: jest.Mock;
  let mockPost: jest.Mock;
  let mockRefresh: jest.Mock;

  beforeEach(() => {
    jest.clearAllMocks();
    mockGet = getMockApi().get;
    mockPost = getMockApi().post;
    // eslint-disable-next-line @typescript-eslint/no-require-imports
    mockRefresh = require('@/lib/api').refreshAuthTokens;
    act(() => {
      useAuthStore.getState().reset();
    });
    // 未登录：/users/me 与 /auth/refresh 均失败
    mockGet.mockRejectedValue(new Error('Unauthorized'));
    mockRefresh.mockRejectedValue(new Error('Refresh failed'));
  });

  it('未登录时应只做一次认证检查并重定向到登录页（不自持循环）', async () => {
    render(
      <AuthGuard>
        <div>Protected Content</div>
      </AuthGuard>
    );

    await waitFor(() => {
      expect(mockReplace).toHaveBeenCalledWith('/login?redirect=%2Fdashboard');
    });

    // 给潜在的自持循环留出发作时间：若 effect 依赖 isLoading，
    // checkAuth 的 setLoading 翻转会持续触发重复检查
    await act(async () => {
      await new Promise((resolve) => setTimeout(resolve, 100));
    });

    // 一次检查 = 一次 /users/me + 一次 /auth/refresh，多出来的都是循环
    expect(mockGet).toHaveBeenCalledTimes(1);
    expect(mockGet).toHaveBeenCalledWith('/users/me');
    expect(mockRefresh).toHaveBeenCalledTimes(1);
  });

  it('认证请求超过三秒时应显示重试状态而不是跳转登录页', async () => {
    jest.useFakeTimers();
    mockGet.mockReturnValue(new Promise(() => {}));
    try {
      render(<AuthGuard><div>Protected Content</div></AuthGuard>);
      await act(async () => {
        jest.advanceTimersByTime(3001);
      });

      expect(screen.getByRole('alert')).toHaveTextContent('requestTimeout');
      expect(mockReplace).not.toHaveBeenCalled();
    } finally {
      jest.useRealTimers();
    }
  });

  it('已认证且加载完成时应直接放行，不发任何请求', async () => {
    act(() => {
      useAuthStore.setState({
        isAuthenticated: true,
        isLoading: false,
      });
    });

    render(
      <AuthGuard>
        <div>Protected Content</div>
      </AuthGuard>
    );

    await waitFor(() => {
      expect(screen.getByText('Protected Content')).toBeInTheDocument();
    });

    expect(mockGet).not.toHaveBeenCalled();
    expect(mockPost).not.toHaveBeenCalled();
    expect(mockReplace).not.toHaveBeenCalled();
  });
});
