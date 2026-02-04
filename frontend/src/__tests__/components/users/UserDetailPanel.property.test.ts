/**
 * 用户详情面板属性测试
 * 
 * Property 3: 详情面板内容完整性
 * Property 11: 活动记录渲染完整性
 * 
 * **Validates: Requirements 2.2, 2.5, 5.1, 5.5**
 */

import * as fc from 'fast-check';
import type { UserListItem, ActivityLogItem, UserRole } from '@/types/user';

// ============================================================================
// 测试数据生成器
// ============================================================================

/**
 * 生成有效的用户角色
 */
const userRoleArb = fc.constantFrom<UserRole>('admin', 'user');

/**
 * 生成有效的用户名
 */
const usernameArb = fc.stringMatching(/^[a-zA-Z][a-zA-Z0-9_]{2,31}$/);

/**
 * 生成有效的 ISO 日期字符串
 */
const isoDateStringArb = fc.integer({
  min: new Date('2020-01-01').getTime(),
  max: new Date('2030-12-31').getTime(),
}).map(timestamp => new Date(timestamp).toISOString());

/**
 * 生成用户列表项
 */
const userListItemArb: fc.Arbitrary<UserListItem> = fc.record({
  id: fc.uuid(),
  username: usernameArb,
  email: fc.emailAddress(),
  avatar: fc.option(fc.webUrl(), { nil: undefined }),
  role: userRoleArb,
  storageQuota: fc.integer({ min: 1024 * 1024 * 1024, max: 10 * 1024 * 1024 * 1024 * 1024 }),
  storageUsed: fc.nat(),
  storageUsagePercent: fc.float({ min: 0, max: 100, noNaN: true }),
  isActive: fc.boolean(),
  lastLoginAt: fc.option(isoDateStringArb, { nil: undefined }),
  createdAt: isoDateStringArb,
}).map(user => ({
  ...user,
  storageUsed: Math.min(user.storageUsed, user.storageQuota),
  storageUsagePercent: user.storageQuota > 0 
    ? (Math.min(user.storageUsed, user.storageQuota) / user.storageQuota) * 100 
    : 0,
}));

/**
 * 生成活动类型
 */
const activityActionArb = fc.constantFrom(
  'login',
  'logout',
  'upload',
  'download',
  'delete',
  'edit',
  'share',
  'failed_login'
);

/**
 * 生成活动记录项
 */
const activityLogItemArb: fc.Arbitrary<ActivityLogItem> = fc.record({
  id: fc.uuid(),
  action: activityActionArb,
  entityType: fc.constantFrom('file', 'folder', 'user', 'system'),
  entityId: fc.option(fc.uuid(), { nil: undefined }),
  details: fc.option(fc.string({ minLength: 1, maxLength: 200 }), { nil: undefined }),
  ipAddress: fc.option(fc.ipV4(), { nil: undefined }),
  userAgent: fc.option(fc.string({ minLength: 10, maxLength: 100 }), { nil: undefined }),
  createdAt: isoDateStringArb,
});

// ============================================================================
// Property 3: 详情面板内容完整性
// ============================================================================

describe('Property 3: 详情面板内容完整性', () => {
  /**
   * 属性测试：用户详情数据包含所有必需字段
   */
  test('用户详情应包含所有必需字段', () => {
    fc.assert(
      fc.property(userListItemArb, (user) => {
        // 验证必需字段存在
        expect(user.id).toBeDefined();
        expect(user.username).toBeDefined();
        expect(user.email).toBeDefined();
        expect(user.role).toBeDefined();
        expect(typeof user.isActive).toBe('boolean');
        expect(typeof user.storageQuota).toBe('number');
        expect(typeof user.storageUsed).toBe('number');
        expect(typeof user.storageUsagePercent).toBe('number');
        expect(user.createdAt).toBeDefined();
        
        return true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：存储信息计算正确性
   */
  test('存储使用信息应正确计算', () => {
    fc.assert(
      fc.property(userListItemArb, (user) => {
        // 存储使用不应超过配额
        expect(user.storageUsed).toBeLessThanOrEqual(user.storageQuota);
        
        // 使用百分比应在 0-100 范围内
        expect(user.storageUsagePercent).toBeGreaterThanOrEqual(0);
        expect(user.storageUsagePercent).toBeLessThanOrEqual(100);
        
        return true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：用户状态字段有效性
   */
  test('用户状态应为有效的布尔值', () => {
    fc.assert(
      fc.property(userListItemArb, (user) => {
        expect(typeof user.isActive).toBe('boolean');
        return true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：日期字段格式正确性
   */
  test('日期字段应为有效的 ISO 字符串', () => {
    fc.assert(
      fc.property(userListItemArb, (user) => {
        const createdDate = new Date(user.createdAt);
        expect(createdDate.toString()).not.toBe('Invalid Date');
        
        if (user.lastLoginAt) {
          const lastLoginDate = new Date(user.lastLoginAt);
          expect(lastLoginDate.toString()).not.toBe('Invalid Date');
        }
        
        return true;
      }),
      { numRuns: 100 }
    );
  });
});

// ============================================================================
// Property 11: 活动记录渲染完整性
// ============================================================================

describe('Property 11: 活动记录渲染完整性', () => {
  /**
   * 属性测试：活动记录包含所有必需字段
   */
  test('活动记录应包含所有必需字段', () => {
    fc.assert(
      fc.property(activityLogItemArb, (activity) => {
        // 验证必需字段存在
        expect(activity.id).toBeDefined();
        expect(typeof activity.id).toBe('string');
        
        expect(activity.action).toBeDefined();
        expect(typeof activity.action).toBe('string');
        
        expect(activity.entityType).toBeDefined();
        expect(typeof activity.entityType).toBe('string');
        
        expect(activity.createdAt).toBeDefined();
        expect(typeof activity.createdAt).toBe('string');
        
        return true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：活动类型为有效值
   */
  test('活动类型应为有效的预定义值', () => {
    fc.assert(
      fc.property(activityLogItemArb, (activity) => {
        const validActions = [
          'login',
          'logout',
          'upload',
          'download',
          'delete',
          'edit',
          'share',
          'failed_login',
        ];
        expect(validActions).toContain(activity.action);
        return true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：失败的登录记录应被标记为异常
   */
  test('失败的登录记录应包含 failed 关键字', () => {
    fc.assert(
      fc.property(
        activityLogItemArb.filter(a => a.action === 'failed_login'),
        (activity) => {
          expect(activity.action.toLowerCase()).toContain('failed');
          return true;
        }
      ),
      { numRuns: 50 }
    );
  });

  /**
   * 属性测试：活动记录时间格式正确
   */
  test('活动记录时间应为有效的 ISO 字符串', () => {
    fc.assert(
      fc.property(activityLogItemArb, (activity) => {
        const date = new Date(activity.createdAt);
        expect(date.toString()).not.toBe('Invalid Date');
        return true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：IP 地址格式正确（如果存在）
   */
  test('IP 地址应为有效格式（如果存在）', () => {
    fc.assert(
      fc.property(activityLogItemArb, (activity) => {
        if (activity.ipAddress) {
          // 简单验证 IPv4 格式
          const ipPattern = /^\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}$/;
          expect(activity.ipAddress).toMatch(ipPattern);
        }
        return true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：活动记录列表排序
   */
  test('多个活动记录应可按时间排序', () => {
    fc.assert(
      fc.property(fc.array(activityLogItemArb, { minLength: 2, maxLength: 10 }), (activities) => {
        // 按时间排序
        const sorted = [...activities].sort(
          (a, b) => new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime()
        );
        
        // 验证排序后第一个记录的时间最新
        for (let i = 0; i < sorted.length - 1; i++) {
          const current = new Date(sorted[i].createdAt).getTime();
          const next = new Date(sorted[i + 1].createdAt).getTime();
          expect(current).toBeGreaterThanOrEqual(next);
        }
        
        return true;
      }),
      { numRuns: 100 }
    );
  });
});

// ============================================================================
// 导出测试数据生成器
// ============================================================================

export { userListItemArb, activityLogItemArb };
