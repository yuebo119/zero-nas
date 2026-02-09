/**
 * PermissionGuard 组件测试
 * 
 * Requirements: 8.4
 */

import React from 'react';
import { render, screen, waitFor } from '@testing-library/react';
import {
  PermissionGuard,
  AdminGuard,
  PowerUserGuard,
  UserGuard,
  usePermissionGuard,
} from '@/components/auth/PermissionGuard';
import { FeaturePermission, UserRole } from '@/types/user';

// Mock @/i18n/navigation（本地化路由导航）
const mockPush = jest.fn();
const mockReplace = jest.fn();
const mockBack = jest.fn();

jest.mock('@/i18n/navigation', () => ({
  useRouter: () => ({
    push: mockPush,
    replace: mockReplace,
    back: mockBack,
  }),
}));

// Mock stores
const mockAuthStore = {
  user: null as { role: UserRole; username: string } | null,
  isAuthenticated: false,
  isLoading: false,
};

const mockPermissionStore = {
  hasFeaturePermission: jest.fn(),
  hasAnyPermission: jest.fn(),
  hasAllPermissions: jest.fn(),
  isLoading: false,
};

jest.mock('@/stores/authStore', () => ({
  useAuthStore: () => mockAuthStore,
}));

jest.mock('@/stores/permissionStore', () => ({
  usePermissionStore: () => mockPermissionStore,
}));

describe('PermissionGuard', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    mockAuthStore.user = null;
    mockAuthStore.isAuthenticated = false;
    mockAuthStore.isLoading = false;
    mockPermissionStore.hasFeaturePermission.mockReturnValue(false);
    mockPermissionStore.hasAnyPermission.mockReturnValue(false);
    mockPermissionStore.hasAllPermissions.mockReturnValue(false);
    mockPermissionStore.isLoading = false;
  });

  describe('未登录状态', () => {
    it('未登录时应该重定向到 access-denied', async () => {
      render(
        <PermissionGuard>
          <div>Protected Content</div>
        </PermissionGuard>
      );

      await waitFor(() => {
        expect(mockReplace).toHaveBeenCalledWith('/access-denied');
      });
    });

    it('未登录时使用 fallback 应该显示 fallback 内容', () => {
      render(
        <PermissionGuard fallback={<div>No Access</div>}>
          <div>Protected Content</div>
        </PermissionGuard>
      );

      expect(screen.getByText('No Access')).toBeInTheDocument();
      expect(screen.queryByText('Protected Content')).not.toBeInTheDocument();
    });
  });

  describe('管理员权限', () => {
    beforeEach(() => {
      mockAuthStore.user = { role: 'admin', username: 'admin' };
      mockAuthStore.isAuthenticated = true;
    });

    it('管理员应该可以访问所有内容', () => {
      render(
        <PermissionGuard permissions={[FeaturePermission.UserView]}>
          <div>Protected Content</div>
        </PermissionGuard>
      );

      expect(screen.getByText('Protected Content')).toBeInTheDocument();
    });

    it('管理员应该可以访问需要特定角色的内容', () => {
      render(
        <PermissionGuard roles={['power']}>
          <div>Protected Content</div>
        </PermissionGuard>
      );

      expect(screen.getByText('Protected Content')).toBeInTheDocument();
    });
  });

  describe('角色检查', () => {
    it('角色匹配时应该显示内容', () => {
      mockAuthStore.user = { role: 'power', username: 'power' };
      mockAuthStore.isAuthenticated = true;

      render(
        <PermissionGuard roles={['power', 'admin']}>
          <div>Protected Content</div>
        </PermissionGuard>
      );

      expect(screen.getByText('Protected Content')).toBeInTheDocument();
    });

    it('角色不匹配时应该重定向', async () => {
      mockAuthStore.user = { role: 'guest', username: 'guest' };
      mockAuthStore.isAuthenticated = true;

      render(
        <PermissionGuard roles={['admin']}>
          <div>Protected Content</div>
        </PermissionGuard>
      );

      await waitFor(() => {
        expect(mockReplace).toHaveBeenCalledWith('/access-denied');
      });
    });
  });

  describe('最低角色级别检查', () => {
    it('角色级别足够时应该显示内容', () => {
      mockAuthStore.user = { role: 'power', username: 'power' };
      mockAuthStore.isAuthenticated = true;

      render(
        <PermissionGuard minRole="user">
          <div>Protected Content</div>
        </PermissionGuard>
      );

      expect(screen.getByText('Protected Content')).toBeInTheDocument();
    });

    it('角色级别不足时应该重定向', async () => {
      mockAuthStore.user = { role: 'guest', username: 'guest' };
      mockAuthStore.isAuthenticated = true;

      render(
        <PermissionGuard minRole="user">
          <div>Protected Content</div>
        </PermissionGuard>
      );

      await waitFor(() => {
        expect(mockReplace).toHaveBeenCalledWith('/access-denied');
      });
    });
  });

  describe('权限检查', () => {
    beforeEach(() => {
      mockAuthStore.user = { role: 'user', username: 'user' };
      mockAuthStore.isAuthenticated = true;
    });

    it('有任一权限时应该显示内容', () => {
      mockPermissionStore.hasAnyPermission.mockReturnValue(true);

      render(
        <PermissionGuard permissions={[FeaturePermission.UserView, FeaturePermission.UserEdit]}>
          <div>Protected Content</div>
        </PermissionGuard>
      );

      expect(screen.getByText('Protected Content')).toBeInTheDocument();
    });

    it('没有任何权限时应该重定向', async () => {
      mockPermissionStore.hasAnyPermission.mockReturnValue(false);

      render(
        <PermissionGuard permissions={[FeaturePermission.UserView]}>
          <div>Protected Content</div>
        </PermissionGuard>
      );

      await waitFor(() => {
        expect(mockReplace).toHaveBeenCalledWith('/access-denied');
      });
    });

    it('有所有权限时应该显示内容', () => {
      mockPermissionStore.hasAllPermissions.mockReturnValue(true);

      render(
        <PermissionGuard allPermissions={[FeaturePermission.UserView, FeaturePermission.UserEdit]}>
          <div>Protected Content</div>
        </PermissionGuard>
      );

      expect(screen.getByText('Protected Content')).toBeInTheDocument();
    });

    it('缺少部分权限时应该重定向', async () => {
      mockPermissionStore.hasAllPermissions.mockReturnValue(false);

      render(
        <PermissionGuard allPermissions={[FeaturePermission.UserView, FeaturePermission.UserEdit]}>
          <div>Protected Content</div>
        </PermissionGuard>
      );

      await waitFor(() => {
        expect(mockReplace).toHaveBeenCalledWith('/access-denied');
      });
    });
  });

  describe('加载状态', () => {
    it('加载中应该显示加载组件', () => {
      mockAuthStore.isLoading = true;

      render(
        <PermissionGuard showLoading>
          <div>Protected Content</div>
        </PermissionGuard>
      );

      // 应该显示加载动画
      expect(screen.queryByText('Protected Content')).not.toBeInTheDocument();
    });

    it('自定义加载组件应该正确显示', () => {
      mockAuthStore.isLoading = true;

      render(
        <PermissionGuard loadingComponent={<div>Custom Loading</div>}>
          <div>Protected Content</div>
        </PermissionGuard>
      );

      expect(screen.getByText('Custom Loading')).toBeInTheDocument();
    });
  });

  describe('自定义重定向路径', () => {
    it('应该重定向到自定义路径', async () => {
      render(
        <PermissionGuard redirectTo="/custom-denied">
          <div>Protected Content</div>
        </PermissionGuard>
      );

      await waitFor(() => {
        expect(mockReplace).toHaveBeenCalledWith('/custom-denied');
      });
    });
  });
});

describe('AdminGuard', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  it('管理员应该可以访问', () => {
    mockAuthStore.user = { role: 'admin', username: 'admin' };
    mockAuthStore.isAuthenticated = true;

    render(
      <AdminGuard>
        <div>Admin Content</div>
      </AdminGuard>
    );

    expect(screen.getByText('Admin Content')).toBeInTheDocument();
  });

  it('非管理员应该被拒绝', async () => {
    mockAuthStore.user = { role: 'user', username: 'user' };
    mockAuthStore.isAuthenticated = true;

    render(
      <AdminGuard>
        <div>Admin Content</div>
      </AdminGuard>
    );

    await waitFor(() => {
      expect(mockReplace).toHaveBeenCalledWith('/access-denied');
    });
  });
});

describe('PowerUserGuard', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  it('高级用户应该可以访问', () => {
    mockAuthStore.user = { role: 'power', username: 'power' };
    mockAuthStore.isAuthenticated = true;

    render(
      <PowerUserGuard>
        <div>Power User Content</div>
      </PowerUserGuard>
    );

    expect(screen.getByText('Power User Content')).toBeInTheDocument();
  });

  it('普通用户应该被拒绝', async () => {
    mockAuthStore.user = { role: 'user', username: 'user' };
    mockAuthStore.isAuthenticated = true;

    render(
      <PowerUserGuard>
        <div>Power User Content</div>
      </PowerUserGuard>
    );

    await waitFor(() => {
      expect(mockReplace).toHaveBeenCalledWith('/access-denied');
    });
  });
});

describe('UserGuard', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  it('普通用户应该可以访问', () => {
    mockAuthStore.user = { role: 'user', username: 'user' };
    mockAuthStore.isAuthenticated = true;

    render(
      <UserGuard>
        <div>User Content</div>
      </UserGuard>
    );

    expect(screen.getByText('User Content')).toBeInTheDocument();
  });

  it('访客应该被拒绝', async () => {
    mockAuthStore.user = { role: 'guest', username: 'guest' };
    mockAuthStore.isAuthenticated = true;

    render(
      <UserGuard>
        <div>User Content</div>
      </UserGuard>
    );

    await waitFor(() => {
      expect(mockReplace).toHaveBeenCalledWith('/access-denied');
    });
  });
});
