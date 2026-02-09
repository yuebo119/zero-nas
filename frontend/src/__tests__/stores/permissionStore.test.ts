/**
 * permissionStore 单元测试
 * 测试权限状态管理的核心逻辑
 * 
 * **Validates: Requirements 8.2**
 */
import { act } from '@testing-library/react';
import { usePermissionStore } from '@/stores/permissionStore';
import { FeaturePermission, UserPermissionInfo, UserQuota } from '@/types/user';

describe('permissionStore', () => {
  // 测试配额数据
  const mockQuota: UserQuota = {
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

  // 管理员权限信息
  const adminPermissionInfo: UserPermissionInfo = {
    userId: 'admin-123',
    role: 'admin',
    featurePermissions: -1, // 所有权限
    featurePermissionList: ['FileRead', 'FileWrite', 'FileDelete', 'UserView', 'UserCreate'],
    quota: { ...mockQuota, userId: 'admin-123', unlimitedStorage: true },
  };

  // 高级用户权限信息
  const powerPermissionInfo: UserPermissionInfo = {
    userId: 'power-123',
    role: 'power',
    featurePermissions:
      FeaturePermission.FileRead |
      FeaturePermission.FileWrite |
      FeaturePermission.FileDelete |
      FeaturePermission.FileShare |
      FeaturePermission.ShareCreate |
      FeaturePermission.ShareManage |
      FeaturePermission.DownloadView |
      FeaturePermission.DownloadCreate |
      FeaturePermission.DownloadManage |
      FeaturePermission.AIAlbumView |
      FeaturePermission.AIAlbumManage,
    featurePermissionList: ['FileRead', 'FileWrite', 'FileDelete', 'FileShare'],
    quota: { ...mockQuota, userId: 'power-123' },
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

  // 访客权限信息
  const guestPermissionInfo: UserPermissionInfo = {
    userId: 'guest-123',
    role: 'guest',
    featurePermissions: FeaturePermission.FileRead | FeaturePermission.ShareCreate,
    featurePermissionList: ['FileRead', 'ShareCreate'],
    quota: { ...mockQuota, userId: 'guest-123', storageLimit: 1024 * 1024 * 1024 }, // 1GB
  };

  // 每个测试前重置 store
  beforeEach(() => {
    act(() => {
      usePermissionStore.getState().reset();
    });
  });

  describe('初始状态', () => {
    /**
     * 测试：初始状态应为空权限
     */
    it('初始状态应为空权限', () => {
      const state = usePermissionStore.getState();

      expect(state.featurePermissions).toBe(0);
      expect(state.featurePermissionList).toEqual([]);
      expect(state.role).toBeNull();
      expect(state.isLoading).toBe(false);
      expect(state.error).toBeNull();
    });
  });

  describe('setPermissions 操作', () => {
    /**
     * 测试：设置管理员权限
     */
    it('应正确设置管理员权限', () => {
      act(() => {
        usePermissionStore.getState().setPermissions(adminPermissionInfo);
      });

      const state = usePermissionStore.getState();

      expect(state.role).toBe('admin');
      expect(state.featurePermissions).toBe(-1);
      expect(state.isLoading).toBe(false);
      expect(state.error).toBeNull();
      expect(state.lastUpdatedAt).not.toBeNull();
    });

    /**
     * 测试：设置普通用户权限
     */
    it('应正确设置普通用户权限', () => {
      act(() => {
        usePermissionStore.getState().setPermissions(userPermissionInfo);
      });

      const state = usePermissionStore.getState();

      expect(state.role).toBe('user');
      expect(state.featurePermissions).toBe(userPermissionInfo.featurePermissions);
    });
  });

  describe('hasFeaturePermission 操作', () => {
    /**
     * 测试：管理员应拥有所有权限
     * Validates: Requirements 2.2
     */
    it('管理员应拥有所有权限', () => {
      act(() => {
        usePermissionStore.getState().setPermissions(adminPermissionInfo);
      });

      const { hasFeaturePermission } = usePermissionStore.getState();

      expect(hasFeaturePermission(FeaturePermission.FileRead)).toBe(true);
      expect(hasFeaturePermission(FeaturePermission.UserView)).toBe(true);
      expect(hasFeaturePermission(FeaturePermission.SettingsEdit)).toBe(true);
      expect(hasFeaturePermission(FeaturePermission.AuditExport)).toBe(true);
    });

    /**
     * 测试：高级用户应拥有部分权限
     * Validates: Requirements 2.3
     */
    it('高级用户应拥有部分权限', () => {
      act(() => {
        usePermissionStore.getState().setPermissions(powerPermissionInfo);
      });

      const { hasFeaturePermission } = usePermissionStore.getState();

      // 应该有的权限
      expect(hasFeaturePermission(FeaturePermission.FileRead)).toBe(true);
      expect(hasFeaturePermission(FeaturePermission.FileWrite)).toBe(true);
      expect(hasFeaturePermission(FeaturePermission.AIAlbumManage)).toBe(true);

      // 不应该有的权限
      expect(hasFeaturePermission(FeaturePermission.UserView)).toBe(false);
      expect(hasFeaturePermission(FeaturePermission.SettingsEdit)).toBe(false);
    });

    /**
     * 测试：普通用户应拥有基本权限
     * Validates: Requirements 2.4
     */
    it('普通用户应拥有基本权限', () => {
      act(() => {
        usePermissionStore.getState().setPermissions(userPermissionInfo);
      });

      const { hasFeaturePermission } = usePermissionStore.getState();

      // 应该有的权限
      expect(hasFeaturePermission(FeaturePermission.FileRead)).toBe(true);
      expect(hasFeaturePermission(FeaturePermission.FileWrite)).toBe(true);
      expect(hasFeaturePermission(FeaturePermission.AIAlbumView)).toBe(true);

      // 不应该有的权限
      expect(hasFeaturePermission(FeaturePermission.AIAlbumManage)).toBe(false);
      expect(hasFeaturePermission(FeaturePermission.DownloadManage)).toBe(false);
    });

    /**
     * 测试：访客应只有只读权限
     * Validates: Requirements 2.5
     */
    it('访客应只有只读权限', () => {
      act(() => {
        usePermissionStore.getState().setPermissions(guestPermissionInfo);
      });

      const { hasFeaturePermission } = usePermissionStore.getState();

      // 应该有的权限
      expect(hasFeaturePermission(FeaturePermission.FileRead)).toBe(true);
      expect(hasFeaturePermission(FeaturePermission.ShareCreate)).toBe(true);

      // 不应该有的权限
      expect(hasFeaturePermission(FeaturePermission.FileWrite)).toBe(false);
      expect(hasFeaturePermission(FeaturePermission.FileDelete)).toBe(false);
    });
  });

  describe('hasAnyPermission 操作', () => {
    /**
     * 测试：检查是否拥有任意一个权限
     */
    it('应正确检查是否拥有任意一个权限', () => {
      act(() => {
        usePermissionStore.getState().setPermissions(userPermissionInfo);
      });

      const { hasAnyPermission } = usePermissionStore.getState();

      // 有其中一个权限
      expect(
        hasAnyPermission([FeaturePermission.FileRead, FeaturePermission.UserView])
      ).toBe(true);

      // 都没有
      expect(
        hasAnyPermission([FeaturePermission.UserView, FeaturePermission.SettingsEdit])
      ).toBe(false);
    });
  });

  describe('hasAllPermissions 操作', () => {
    /**
     * 测试：检查是否拥有所有权限
     */
    it('应正确检查是否拥有所有权限', () => {
      act(() => {
        usePermissionStore.getState().setPermissions(userPermissionInfo);
      });

      const { hasAllPermissions } = usePermissionStore.getState();

      // 都有
      expect(
        hasAllPermissions([FeaturePermission.FileRead, FeaturePermission.FileWrite])
      ).toBe(true);

      // 缺少一个
      expect(
        hasAllPermissions([FeaturePermission.FileRead, FeaturePermission.UserView])
      ).toBe(false);
    });
  });

  describe('角色检查操作', () => {
    /**
     * 测试：isAdmin 应正确识别管理员
     */
    it('isAdmin 应正确识别管理员', () => {
      act(() => {
        usePermissionStore.getState().setPermissions(adminPermissionInfo);
      });

      expect(usePermissionStore.getState().isAdmin()).toBe(true);
      expect(usePermissionStore.getState().isPower()).toBe(false);
    });

    /**
     * 测试：isPower 应正确识别高级用户
     */
    it('isPower 应正确识别高级用户', () => {
      act(() => {
        usePermissionStore.getState().setPermissions(powerPermissionInfo);
      });

      expect(usePermissionStore.getState().isPower()).toBe(true);
      expect(usePermissionStore.getState().isAdmin()).toBe(false);
    });

    /**
     * 测试：isUser 应正确识别普通用户
     */
    it('isUser 应正确识别普通用户', () => {
      act(() => {
        usePermissionStore.getState().setPermissions(userPermissionInfo);
      });

      expect(usePermissionStore.getState().isUser()).toBe(true);
      expect(usePermissionStore.getState().isPower()).toBe(false);
    });

    /**
     * 测试：isGuest 应正确识别访客
     */
    it('isGuest 应正确识别访客', () => {
      act(() => {
        usePermissionStore.getState().setPermissions(guestPermissionInfo);
      });

      expect(usePermissionStore.getState().isGuest()).toBe(true);
      expect(usePermissionStore.getState().isUser()).toBe(false);
    });
  });

  describe('hasRoleAtLeast 操作', () => {
    /**
     * 测试：角色层级检查
     */
    it('应正确检查角色层级', () => {
      act(() => {
        usePermissionStore.getState().setPermissions(powerPermissionInfo);
      });

      const { hasRoleAtLeast } = usePermissionStore.getState();

      // Power 用户应该满足 Power 及以下级别
      expect(hasRoleAtLeast('power')).toBe(true);
      expect(hasRoleAtLeast('user')).toBe(true);
      expect(hasRoleAtLeast('guest')).toBe(true);

      // Power 用户不满足 Admin 级别
      expect(hasRoleAtLeast('admin')).toBe(false);
    });

    /**
     * 测试：管理员应满足所有角色级别
     */
    it('管理员应满足所有角色级别', () => {
      act(() => {
        usePermissionStore.getState().setPermissions(adminPermissionInfo);
      });

      const { hasRoleAtLeast } = usePermissionStore.getState();

      expect(hasRoleAtLeast('admin')).toBe(true);
      expect(hasRoleAtLeast('power')).toBe(true);
      expect(hasRoleAtLeast('user')).toBe(true);
      expect(hasRoleAtLeast('guest')).toBe(true);
    });
  });

  describe('clearPermissions 操作', () => {
    /**
     * 测试：清除权限应重置状态
     */
    it('清除权限应重置状态', () => {
      act(() => {
        usePermissionStore.getState().setPermissions(adminPermissionInfo);
      });

      act(() => {
        usePermissionStore.getState().clearPermissions();
      });

      const state = usePermissionStore.getState();

      expect(state.featurePermissions).toBe(0);
      expect(state.featurePermissionList).toEqual([]);
      expect(state.role).toBeNull();
    });
  });

  describe('错误处理', () => {
    /**
     * 测试：设置错误信息
     */
    it('应正确设置错误信息', () => {
      act(() => {
        usePermissionStore.getState().setError('权限加载失败');
      });

      const state = usePermissionStore.getState();

      expect(state.error).toBe('权限加载失败');
      expect(state.isLoading).toBe(false);
    });

    /**
     * 测试：设置加载状态
     */
    it('应正确设置加载状态', () => {
      act(() => {
        usePermissionStore.getState().setLoading(true);
      });

      expect(usePermissionStore.getState().isLoading).toBe(true);

      act(() => {
        usePermissionStore.getState().setLoading(false);
      });

      expect(usePermissionStore.getState().isLoading).toBe(false);
    });
  });
});
