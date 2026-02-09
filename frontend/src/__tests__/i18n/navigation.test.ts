/**
 * i18n 导航 API 单元测试
 *
 * 验证 navigation.ts 正确导出了本地化的导航工具。
 * Requirements: 1.1, 1.2
 */
import { Link, useRouter, usePathname, getPathname } from '@/i18n/navigation';

describe('i18n navigation 导出', () => {
  it('应导出 Link 组件', () => {
    expect(Link).toBeDefined();
  });

  it('应导出 useRouter Hook', () => {
    expect(useRouter).toBeDefined();
    expect(typeof useRouter).toBe('function');
  });

  it('应导出 usePathname Hook', () => {
    expect(usePathname).toBeDefined();
    expect(typeof usePathname).toBe('function');
  });

  it('应导出 getPathname 函数', () => {
    expect(getPathname).toBeDefined();
    expect(typeof getPathname).toBe('function');
  });
});
