/**
 * i18n 路由配置单元测试
 *
 * 验证 next-intl 路由配置的正确性，包括：
 * - 支持的语言列表（locales）
 * - 默认语言（defaultLocale）
 * - URL 前缀策略（localePrefix）
 * - 类型导出（SupportedLocale）
 *
 * _Requirements: 1.1, 8.1_
 */
import { routing, type SupportedLocale } from './routing';

describe('i18n 路由配置 (routing)', () => {
  describe('locales 配置', () => {
    it('应包含简体中文（zh-CN）', () => {
      expect(routing.locales).toContain('zh-CN');
    });

    it('应包含英文（en）', () => {
      expect(routing.locales).toContain('en');
    });

    it('应仅包含 zh-CN 和 en 两种语言', () => {
      expect(routing.locales).toHaveLength(2);
      expect([...routing.locales].sort()).toEqual(['en', 'zh-CN']);
    });
  });

  describe('defaultLocale 配置', () => {
    it('默认语言应为 zh-CN', () => {
      expect(routing.defaultLocale).toBe('zh-CN');
    });

    it('默认语言应在支持的语言列表中', () => {
      expect(routing.locales).toContain(routing.defaultLocale);
    });
  });

  describe('localePrefix 配置', () => {
    it('URL 前缀策略应为 as-needed', () => {
      expect(routing.localePrefix).toBe('as-needed');
    });
  });

  describe('SupportedLocale 类型', () => {
    it('应能正确赋值 zh-CN', () => {
      const locale: SupportedLocale = 'zh-CN';
      expect(locale).toBe('zh-CN');
    });

    it('应能正确赋值 en', () => {
      const locale: SupportedLocale = 'en';
      expect(locale).toBe('en');
    });
  });
});
