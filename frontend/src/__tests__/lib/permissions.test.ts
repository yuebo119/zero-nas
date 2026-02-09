/**
 * permissions.ts 单元测试
 * 测试权限工具函数的核心逻辑
 * 
 * **Validates: Requirements 8.2**
 */
import {
  hasPermission,
  hasAnyPermission,
  hasAllPermissions,
  roleHasPermission,
  roleHasAnyPermission,
  roleHasAllPermissions,
  hasRoleAtLeast,
  compareRoles,
  getRolePermissions,
  getRolePermissionInfos,
  getPermissionsByCategory,
  permissionValueToList,
  permissionListToValue,
  permissionValueToNames,
  getRoleDisplayName,
  getRoleDescription,
  getAllRoles,
  ROLE_PERMISSIONS,
  ALL_PERMISSIONS,
  CATEGORY_LABELS,
  hasResourcePermission,
  getResourcePermissionName,
} from '@/lib/permissions';
import { FeaturePermission, ResourcePermission, RolePermissions } from '@/types/user';

describe('权限检查函数', () => {
  describe('hasPermission', () => {
    /**
     * 测试：应正确检查单个权限
     */
    it('应正确检查单个权限', () => {
      const permissions = FeaturePermission.FileRead | FeaturePermission.FileWrite;

      expect(hasPermission(permissions, FeaturePermission.FileRead)).toBe(true);
      expect(hasPermission(permissions, FeaturePermission.FileWrite)).toBe(true);
      expect(hasPermission(permissions, FeaturePermission.FileDelete)).toBe(false);
    });

    /**
     * 测试：-1 应表示所有权限
     */
    it('-1 应表示所有权限', () => {
      expect(hasPermission(-1, FeaturePermission.FileRead)).toBe(true);
      expect(hasPermission(-1, FeaturePermission.UserView)).toBe(true);
      expect(hasPermission(-1, FeaturePermission.SettingsEdit)).toBe(true);
    });

    /**
     * 测试：0 应表示无权限
     */
    it('0 应表示无权限', () => {
      expect(hasPermission(0, FeaturePermission.FileRead)).toBe(false);
      expect(hasPermission(0, FeaturePermission.UserView)).toBe(false);
    });
  });

  describe('hasAnyPermission', () => {
    /**
     * 测试：应正确检查任意权限
     */
    it('应正确检查任意权限', () => {
      const permissions = FeaturePermission.FileRead | FeaturePermission.FileWrite;

      // 有其中一个
      expect(
        hasAnyPermission(permissions, [
          FeaturePermission.FileRead,
          FeaturePermission.UserView,
        ])
      ).toBe(true);

      // 都没有
      expect(
        hasAnyPermission(permissions, [
          FeaturePermission.UserView,
          FeaturePermission.SettingsEdit,
        ])
      ).toBe(false);
    });

    /**
     * 测试：-1 应返回 true
     */
    it('-1 应返回 true', () => {
      expect(
        hasAnyPermission(-1, [
          FeaturePermission.UserView,
          FeaturePermission.SettingsEdit,
        ])
      ).toBe(true);
    });
  });

  describe('hasAllPermissions', () => {
    /**
     * 测试：应正确检查所有权限
     */
    it('应正确检查所有权限', () => {
      const permissions = FeaturePermission.FileRead | FeaturePermission.FileWrite;

      // 都有
      expect(
        hasAllPermissions(permissions, [
          FeaturePermission.FileRead,
          FeaturePermission.FileWrite,
        ])
      ).toBe(true);

      // 缺少一个
      expect(
        hasAllPermissions(permissions, [
          FeaturePermission.FileRead,
          FeaturePermission.FileDelete,
        ])
      ).toBe(false);
    });

    /**
     * 测试：-1 应返回 true
     */
    it('-1 应返回 true', () => {
      expect(
        hasAllPermissions(-1, [
          FeaturePermission.UserView,
          FeaturePermission.SettingsEdit,
        ])
      ).toBe(true);
    });
  });
});

describe('角色权限检查函数', () => {
  describe('roleHasPermission', () => {
    /**
     * 测试：管理员应拥有所有权限
     * Validates: Requirements 2.2
     */
    it('管理员应拥有所有权限', () => {
      expect(roleHasPermission('admin', FeaturePermission.FileRead)).toBe(true);
      expect(roleHasPermission('admin', FeaturePermission.UserView)).toBe(true);
      expect(roleHasPermission('admin', FeaturePermission.SettingsEdit)).toBe(true);
      expect(roleHasPermission('admin', FeaturePermission.AuditExport)).toBe(true);
    });

    /**
     * 测试：高级用户应拥有部分权限
     * Validates: Requirements 2.3
     */
    it('高级用户应拥有部分权限', () => {
      // 应该有的权限
      expect(roleHasPermission('power', FeaturePermission.FileRead)).toBe(true);
      expect(roleHasPermission('power', FeaturePermission.FileWrite)).toBe(true);
      expect(roleHasPermission('power', FeaturePermission.AIAlbumManage)).toBe(true);

      // 不应该有的权限
      expect(roleHasPermission('power', FeaturePermission.UserView)).toBe(false);
      expect(roleHasPermission('power', FeaturePermission.SettingsEdit)).toBe(false);
    });

    /**
     * 测试：普通用户应拥有基本权限
     * Validates: Requirements 2.4
     */
    it('普通用户应拥有基本权限', () => {
      // 应该有的权限
      expect(roleHasPermission('user', FeaturePermission.FileRead)).toBe(true);
      expect(roleHasPermission('user', FeaturePermission.FileWrite)).toBe(true);
      expect(roleHasPermission('user', FeaturePermission.AIAlbumView)).toBe(true);

      // 不应该有的权限
      expect(roleHasPermission('user', FeaturePermission.AIAlbumManage)).toBe(false);
      expect(roleHasPermission('user', FeaturePermission.DownloadManage)).toBe(false);
    });

    /**
     * 测试：访客应只有只读权限
     * Validates: Requirements 2.5
     */
    it('访客应只有只读权限', () => {
      // 应该有的权限
      expect(roleHasPermission('guest', FeaturePermission.FileRead)).toBe(true);
      expect(roleHasPermission('guest', FeaturePermission.ShareCreate)).toBe(true);

      // 不应该有的权限
      expect(roleHasPermission('guest', FeaturePermission.FileWrite)).toBe(false);
      expect(roleHasPermission('guest', FeaturePermission.FileDelete)).toBe(false);
    });
  });

  describe('roleHasAnyPermission', () => {
    /**
     * 测试：应正确检查角色的任意权限
     */
    it('应正确检查角色的任意权限', () => {
      // 普通用户有 FileRead
      expect(
        roleHasAnyPermission('user', [
          FeaturePermission.FileRead,
          FeaturePermission.UserView,
        ])
      ).toBe(true);

      // 普通用户没有 UserView 和 SettingsEdit
      expect(
        roleHasAnyPermission('user', [
          FeaturePermission.UserView,
          FeaturePermission.SettingsEdit,
        ])
      ).toBe(false);
    });
  });

  describe('roleHasAllPermissions', () => {
    /**
     * 测试：应正确检查角色的所有权限
     */
    it('应正确检查角色的所有权限', () => {
      // 普通用户有 FileRead 和 FileWrite
      expect(
        roleHasAllPermissions('user', [
          FeaturePermission.FileRead,
          FeaturePermission.FileWrite,
        ])
      ).toBe(true);

      // 普通用户没有 UserView
      expect(
        roleHasAllPermissions('user', [
          FeaturePermission.FileRead,
          FeaturePermission.UserView,
        ])
      ).toBe(false);
    });
  });
});

describe('角色层级函数', () => {
  describe('hasRoleAtLeast', () => {
    /**
     * 测试：管理员应满足所有角色级别
     */
    it('管理员应满足所有角色级别', () => {
      expect(hasRoleAtLeast('admin', 'admin')).toBe(true);
      expect(hasRoleAtLeast('admin', 'power')).toBe(true);
      expect(hasRoleAtLeast('admin', 'user')).toBe(true);
      expect(hasRoleAtLeast('admin', 'guest')).toBe(true);
    });

    /**
     * 测试：高级用户应满足 Power 及以下级别
     */
    it('高级用户应满足 Power 及以下级别', () => {
      expect(hasRoleAtLeast('power', 'admin')).toBe(false);
      expect(hasRoleAtLeast('power', 'power')).toBe(true);
      expect(hasRoleAtLeast('power', 'user')).toBe(true);
      expect(hasRoleAtLeast('power', 'guest')).toBe(true);
    });

    /**
     * 测试：普通用户应满足 User 及以下级别
     */
    it('普通用户应满足 User 及以下级别', () => {
      expect(hasRoleAtLeast('user', 'admin')).toBe(false);
      expect(hasRoleAtLeast('user', 'power')).toBe(false);
      expect(hasRoleAtLeast('user', 'user')).toBe(true);
      expect(hasRoleAtLeast('user', 'guest')).toBe(true);
    });

    /**
     * 测试：访客只满足 Guest 级别
     */
    it('访客只满足 Guest 级别', () => {
      expect(hasRoleAtLeast('guest', 'admin')).toBe(false);
      expect(hasRoleAtLeast('guest', 'power')).toBe(false);
      expect(hasRoleAtLeast('guest', 'user')).toBe(false);
      expect(hasRoleAtLeast('guest', 'guest')).toBe(true);
    });
  });

  describe('compareRoles', () => {
    /**
     * 测试：应正确比较角色优先级
     */
    it('应正确比较角色优先级', () => {
      // Admin 权限最高
      expect(compareRoles('admin', 'power')).toBeLessThan(0);
      expect(compareRoles('admin', 'user')).toBeLessThan(0);
      expect(compareRoles('admin', 'guest')).toBeLessThan(0);

      // 相同角色
      expect(compareRoles('admin', 'admin')).toBe(0);
      expect(compareRoles('user', 'user')).toBe(0);

      // Guest 权限最低
      expect(compareRoles('guest', 'admin')).toBeGreaterThan(0);
      expect(compareRoles('guest', 'power')).toBeGreaterThan(0);
      expect(compareRoles('guest', 'user')).toBeGreaterThan(0);
    });
  });
});

describe('权限获取函数', () => {
  describe('getRolePermissions', () => {
    /**
     * 测试：应返回角色的权限列表
     */
    it('应返回角色的权限列表', () => {
      const adminPermissions = getRolePermissions('admin');
      const userPermissions = getRolePermissions('user');
      const guestPermissions = getRolePermissions('guest');

      // 管理员应有所有权限
      expect(adminPermissions.length).toBe(ALL_PERMISSIONS.length);

      // 普通用户权限少于管理员
      expect(userPermissions.length).toBeLessThan(adminPermissions.length);

      // 访客权限最少
      expect(guestPermissions.length).toBeLessThan(userPermissions.length);
    });
  });

  describe('getRolePermissionInfos', () => {
    /**
     * 测试：应返回角色的权限详情列表
     */
    it('应返回角色的权限详情列表', () => {
      const userPermissions = getRolePermissionInfos('user');

      expect(userPermissions.length).toBeGreaterThan(0);
      expect(userPermissions[0]).toHaveProperty('id');
      expect(userPermissions[0]).toHaveProperty('name');
      expect(userPermissions[0]).toHaveProperty('description');
      expect(userPermissions[0]).toHaveProperty('category');
    });
  });

  describe('getPermissionsByCategory', () => {
    /**
     * 测试：应按分类返回权限
     */
    it('应按分类返回权限', () => {
      const categorized = getPermissionsByCategory();

      expect(categorized).toHaveProperty('file');
      expect(categorized).toHaveProperty('user');
      expect(categorized).toHaveProperty('settings');

      expect(categorized.file.length).toBeGreaterThan(0);
    });

    /**
     * 测试：指定角色时应只返回该角色的权限
     */
    it('指定角色时应只返回该角色的权限', () => {
      const adminCategorized = getPermissionsByCategory('admin');
      const guestCategorized = getPermissionsByCategory('guest');

      // 管理员应有用户管理权限
      expect(adminCategorized.user?.length).toBeGreaterThan(0);

      // 访客不应有用户管理权限
      expect(guestCategorized.user).toBeUndefined();
    });
  });
});

describe('权限转换函数', () => {
  describe('permissionValueToList', () => {
    /**
     * 测试：应将权限值转换为权限列表
     */
    it('应将权限值转换为权限列表', () => {
      const value = FeaturePermission.FileRead | FeaturePermission.FileWrite;
      const list = permissionValueToList(value);

      expect(list).toContain(FeaturePermission.FileRead);
      expect(list).toContain(FeaturePermission.FileWrite);
      expect(list).not.toContain(FeaturePermission.FileDelete);
    });

    /**
     * 测试：-1 应返回所有权限
     */
    it('-1 应返回所有权限', () => {
      const list = permissionValueToList(-1);
      expect(list.length).toBe(ALL_PERMISSIONS.length);
    });
  });

  describe('permissionListToValue', () => {
    /**
     * 测试：应将权限列表转换为权限值
     */
    it('应将权限列表转换为权限值', () => {
      const list = [FeaturePermission.FileRead, FeaturePermission.FileWrite];
      const value = permissionListToValue(list);

      expect(value).toBe(FeaturePermission.FileRead | FeaturePermission.FileWrite);
    });

    /**
     * 测试：空列表应返回 0
     */
    it('空列表应返回 0', () => {
      expect(permissionListToValue([])).toBe(0);
    });
  });

  describe('permissionValueToNames', () => {
    /**
     * 测试：应将权限值转换为权限名称列表
     */
    it('应将权限值转换为权限名称列表', () => {
      const value = FeaturePermission.FileRead | FeaturePermission.FileWrite;
      const names = permissionValueToNames(value);

      expect(names).toContain('读取文件');
      expect(names).toContain('写入文件');
    });
  });
});

describe('资源权限函数', () => {
  describe('hasResourcePermission', () => {
    /**
     * 测试：应正确检查资源权限
     */
    it('应正确检查资源权限', () => {
      const permission = ResourcePermission.Read | ResourcePermission.Write;

      expect(hasResourcePermission(permission, ResourcePermission.Read)).toBe(true);
      expect(hasResourcePermission(permission, ResourcePermission.Write)).toBe(true);
      expect(hasResourcePermission(permission, ResourcePermission.Delete)).toBe(false);
    });
  });

  describe('getResourcePermissionName', () => {
    /**
     * 测试：应返回资源权限名称
     */
    it('应返回资源权限名称', () => {
      expect(getResourcePermissionName(ResourcePermission.Read)).toBe('读取');
      expect(getResourcePermissionName(ResourcePermission.ReadWrite)).toBe('读取、写入');
      expect(getResourcePermissionName(ResourcePermission.Full)).toBe(
        '读取、写入、删除、分享'
      );
      expect(getResourcePermissionName(ResourcePermission.None)).toBe('无权限');
    });
  });
});

describe('角色工具函数', () => {
  describe('getRoleDisplayName', () => {
    /**
     * 测试：应返回角色显示名称
     */
    it('应返回角色显示名称', () => {
      expect(getRoleDisplayName('admin')).toBe('管理员');
      expect(getRoleDisplayName('power')).toBe('高级用户');
      expect(getRoleDisplayName('user')).toBe('普通用户');
      expect(getRoleDisplayName('guest')).toBe('访客');
    });
  });

  describe('getRoleDescription', () => {
    /**
     * 测试：应返回角色描述
     */
    it('应返回角色描述', () => {
      expect(getRoleDescription('admin')).toContain('所有权限');
      expect(getRoleDescription('power')).toContain('500GB');
      expect(getRoleDescription('user')).toContain('100GB');
      expect(getRoleDescription('guest')).toContain('1GB');
    });
  });

  describe('getAllRoles', () => {
    /**
     * 测试：应返回所有角色
     */
    it('应返回所有角色', () => {
      const roles = getAllRoles();

      expect(roles).toContain('admin');
      expect(roles).toContain('power');
      expect(roles).toContain('user');
      expect(roles).toContain('guest');
      expect(roles.length).toBe(4);
    });
  });
});

describe('常量定义', () => {
  describe('ROLE_PERMISSIONS', () => {
    /**
     * 测试：应定义所有角色的权限
     */
    it('应定义所有角色的权限', () => {
      expect(ROLE_PERMISSIONS).toHaveProperty('admin');
      expect(ROLE_PERMISSIONS).toHaveProperty('power');
      expect(ROLE_PERMISSIONS).toHaveProperty('user');
      expect(ROLE_PERMISSIONS).toHaveProperty('guest');

      // 管理员应为 -1（所有权限）
      expect(ROLE_PERMISSIONS.admin).toBe(RolePermissions.AdminAll);
    });
  });

  describe('ALL_PERMISSIONS', () => {
    /**
     * 测试：应定义所有权限
     */
    it('应定义所有权限', () => {
      expect(ALL_PERMISSIONS.length).toBeGreaterThan(0);

      // 每个权限应有必要属性
      ALL_PERMISSIONS.forEach((perm) => {
        expect(perm).toHaveProperty('id');
        expect(perm).toHaveProperty('name');
        expect(perm).toHaveProperty('description');
        expect(perm).toHaveProperty('category');
      });
    });
  });

  describe('CATEGORY_LABELS', () => {
    /**
     * 测试：应定义所有分类标签
     */
    it('应定义所有分类标签', () => {
      expect(CATEGORY_LABELS).toHaveProperty('file');
      expect(CATEGORY_LABELS).toHaveProperty('user');
      expect(CATEGORY_LABELS).toHaveProperty('settings');
      expect(CATEGORY_LABELS).toHaveProperty('backup');
      expect(CATEGORY_LABELS).toHaveProperty('audit');

      expect(CATEGORY_LABELS.file).toBe('文件管理');
      expect(CATEGORY_LABELS.user).toBe('用户管理');
    });
  });
});
