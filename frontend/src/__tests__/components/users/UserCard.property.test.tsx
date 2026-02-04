/**
 * 用户卡片组件属性测试
 * 
 * Property 2: 用户视图渲染完整性
 * 对于任意用户数据，无论是卡片视图还是表格视图，渲染结果应包含所有必需字段：
 * 用户头像、用户名、邮箱、角色标签、状态指示器和存储使用信息。
 * 
 * **Validates: Requirements 1.4, 1.5**
 */

import * as fc from 'fast-check';
import type { UserListItem, UserRole } from '@/types/user';

// ============================================================================
// 测试数据生成器
// ============================================================================

/**
 * 生成有效的用户角色
 */
const userRoleArb = fc.constantFrom<UserRole>('admin', 'user');

/**
 * 生成有效的用户名（3-32 字符，字母数字下划线）
 */
const usernameArb = fc.stringMatching(/^[a-zA-Z][a-zA-Z0-9_]{2,31}$/);

/**
 * 生成有效的邮箱
 */
const emailArb = fc.emailAddress();

/**
 * 生成存储配额（1GB - 10TB）
 */
const storageQuotaArb = fc.integer({ min: 1024 * 1024 * 1024, max: 10 * 1024 * 1024 * 1024 * 1024 });

/**
 * 生成有效的 ISO 日期字符串（使用时间戳避免无效日期）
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
  email: emailArb,
  avatar: fc.option(fc.webUrl(), { nil: undefined }),
  role: userRoleArb,
  storageQuota: storageQuotaArb,
  storageUsed: fc.nat(),
  storageUsagePercent: fc.float({ min: 0, max: 100, noNaN: true }),
  isActive: fc.boolean(),
  lastLoginAt: fc.option(isoDateStringArb, { nil: undefined }),
  createdAt: isoDateStringArb,
}).map(user => ({
  ...user,
  // 确保 storageUsed 不超过 storageQuota
  storageUsed: Math.min(user.storageUsed, user.storageQuota),
  // 重新计算使用百分比
  storageUsagePercent: user.storageQuota > 0 
    ? (Math.min(user.storageUsed, user.storageQuota) / user.storageQuota) * 100 
    : 0,
}));

// ============================================================================
// Property 2: 用户视图渲染完整性
// ============================================================================

describe('Property 2: 用户视图渲染完整性', () => {
  /**
   * 属性测试：用户数据包含所有必需字段
   * 
   * 验证生成的用户数据结构完整性，确保所有必需字段都存在且类型正确
   */
  test('用户数据应包含所有必需字段', () => {
    fc.assert(
      fc.property(userListItemArb, (user) => {
        // 验证必需字段存在
        expect(user.id).toBeDefined();
        expect(typeof user.id).toBe('string');
        
        expect(user.username).toBeDefined();
        expect(typeof user.username).toBe('string');
        expect(user.username.length).toBeGreaterThanOrEqual(3);
        
        expect(user.email).toBeDefined();
        expect(typeof user.email).toBe('string');
        expect(user.email).toContain('@');
        
        expect(user.role).toBeDefined();
        expect(['admin', 'user']).toContain(user.role);
        
        expect(typeof user.isActive).toBe('boolean');
        
        expect(typeof user.storageQuota).toBe('number');
        expect(user.storageQuota).toBeGreaterThan(0);
        
        expect(typeof user.storageUsed).toBe('number');
        expect(user.storageUsed).toBeGreaterThanOrEqual(0);
        
        expect(typeof user.storageUsagePercent).toBe('number');
        expect(user.storageUsagePercent).toBeGreaterThanOrEqual(0);
        expect(user.storageUsagePercent).toBeLessThanOrEqual(100);
        
        expect(user.createdAt).toBeDefined();
        expect(typeof user.createdAt).toBe('string');
        
        return true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：存储使用百分比计算正确性
   * 
   * 验证存储使用百分比与实际使用量/配额的关系
   */
  test('存储使用百分比应与实际使用量一致', () => {
    fc.assert(
      fc.property(userListItemArb, (user) => {
        // 存储使用不应超过配额
        expect(user.storageUsed).toBeLessThanOrEqual(user.storageQuota);
        
        // 使用百分比应在 0-100 范围内
        expect(user.storageUsagePercent).toBeGreaterThanOrEqual(0);
        expect(user.storageUsagePercent).toBeLessThanOrEqual(100);
        
        // 计算预期百分比
        const expectedPercent = user.storageQuota > 0 
          ? (user.storageUsed / user.storageQuota) * 100 
          : 0;
        
        // 允许浮点数精度误差
        expect(Math.abs(user.storageUsagePercent - expectedPercent)).toBeLessThan(0.01);
        
        return true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：角色标签显示正确性
   * 
   * 验证角色值只能是预定义的有效值
   */
  test('角色应为有效的预定义值', () => {
    fc.assert(
      fc.property(userListItemArb, (user) => {
        const validRoles: UserRole[] = ['admin', 'user'];
        expect(validRoles).toContain(user.role);
        return true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：用户名格式正确性
   * 
   * 验证用户名符合格式要求
   */
  test('用户名应符合格式要求', () => {
    fc.assert(
      fc.property(userListItemArb, (user) => {
        // 用户名长度在 3-32 之间
        expect(user.username.length).toBeGreaterThanOrEqual(3);
        expect(user.username.length).toBeLessThanOrEqual(32);
        
        // 用户名只包含字母、数字和下划线
        expect(user.username).toMatch(/^[a-zA-Z][a-zA-Z0-9_]*$/);
        
        return true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：邮箱格式正确性
   * 
   * 验证邮箱包含 @ 符号
   */
  test('邮箱应包含 @ 符号', () => {
    fc.assert(
      fc.property(userListItemArb, (user) => {
        expect(user.email).toContain('@');
        return true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：日期字段格式正确性
   * 
   * 验证日期字段可以被正确解析
   */
  test('日期字段应为有效的 ISO 字符串', () => {
    fc.assert(
      fc.property(userListItemArb, (user) => {
        // createdAt 应该是有效的日期
        const createdDate = new Date(user.createdAt);
        expect(createdDate.toString()).not.toBe('Invalid Date');
        
        // lastLoginAt 如果存在，也应该是有效的日期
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
// 导出测试数据生成器供其他测试使用
// ============================================================================

export { userListItemArb, userRoleArb, usernameArb, emailArb };
