/**
 * 语言包文件结构验证测试
 *
 * 验证 zh-CN 和 en 的 common.json 语言包文件结构一致且内容完整。
 * Requirements: 1.1, 2.1, 2.3
 */
import zhCNCommon from '../../../messages/zh-CN/common.json';
import enCommon from '../../../messages/en/common.json';

describe('语言包文件结构验证', () => {
  describe('zh-CN/common.json', () => {
    it('应包含 app 命名空间', () => {
      expect(zhCNCommon.app).toBeDefined();
      expect(zhCNCommon.app.name).toBe('Nexus NAS');
      expect(zhCNCommon.app.description).toBeTruthy();
    });

    it('应包含 nav 命名空间', () => {
      expect(zhCNCommon.nav).toBeDefined();
      expect(zhCNCommon.nav.dashboard).toBeTruthy();
      expect(zhCNCommon.nav.files).toBeTruthy();
      expect(zhCNCommon.nav.media).toBeTruthy();
      expect(zhCNCommon.nav.settings).toBeTruthy();
    });

    it('应包含 actions 命名空间', () => {
      expect(zhCNCommon.actions).toBeDefined();
      expect(zhCNCommon.actions.save).toBeTruthy();
      expect(zhCNCommon.actions.cancel).toBeTruthy();
      expect(zhCNCommon.actions.delete).toBeTruthy();
      expect(zhCNCommon.actions.confirm).toBeTruthy();
    });

    it('应包含 status 命名空间', () => {
      expect(zhCNCommon.status).toBeDefined();
      expect(zhCNCommon.status.loading).toBeTruthy();
      expect(zhCNCommon.status.success).toBeTruthy();
      expect(zhCNCommon.status.error).toBeTruthy();
    });
  });

  describe('en/common.json', () => {
    it('应包含 app 命名空间', () => {
      expect(enCommon.app).toBeDefined();
      expect(enCommon.app.name).toBe('Nexus NAS');
      expect(enCommon.app.description).toBeTruthy();
    });

    it('应包含 nav 命名空间', () => {
      expect(enCommon.nav).toBeDefined();
      expect(enCommon.nav.dashboard).toBeTruthy();
      expect(enCommon.nav.files).toBeTruthy();
      expect(enCommon.nav.media).toBeTruthy();
      expect(enCommon.nav.settings).toBeTruthy();
    });

    it('应包含 actions 命名空间', () => {
      expect(enCommon.actions).toBeDefined();
      expect(enCommon.actions.save).toBeTruthy();
      expect(enCommon.actions.cancel).toBeTruthy();
      expect(enCommon.actions.delete).toBeTruthy();
      expect(enCommon.actions.confirm).toBeTruthy();
    });

    it('应包含 status 命名空间', () => {
      expect(enCommon.status).toBeDefined();
      expect(enCommon.status.loading).toBeTruthy();
      expect(enCommon.status.success).toBeTruthy();
      expect(enCommon.status.error).toBeTruthy();
    });
  });

  describe('语言包键结构一致性', () => {
    /**
     * 递归获取 JSON 对象的所有叶子节点键路径
     */
    function getLeafKeys(obj: Record<string, unknown>, prefix = ''): string[] {
      const keys: string[] = [];
      for (const key of Object.keys(obj)) {
        const fullKey = prefix ? `${prefix}.${key}` : key;
        const value = obj[key];
        if (typeof value === 'object' && value !== null && !Array.isArray(value)) {
          keys.push(...getLeafKeys(value as Record<string, unknown>, fullKey));
        } else {
          keys.push(fullKey);
        }
      }
      return keys;
    }

    it('zh-CN 和 en 的 common.json 应具有相同的键结构', () => {
      const zhKeys = getLeafKeys(zhCNCommon as unknown as Record<string, unknown>).sort();
      const enKeys = getLeafKeys(enCommon as unknown as Record<string, unknown>).sort();
      expect(zhKeys).toEqual(enKeys);
    });

    it('所有翻译值应为非空字符串', () => {
      const checkValues = (obj: Record<string, unknown>, locale: string, prefix = '') => {
        for (const key of Object.keys(obj)) {
          const fullKey = prefix ? `${prefix}.${key}` : key;
          const value = obj[key];
          if (typeof value === 'object' && value !== null && !Array.isArray(value)) {
            checkValues(value as Record<string, unknown>, locale, fullKey);
          } else {
            expect(typeof value).toBe('string');
            expect((value as string).trim().length).toBeGreaterThan(0);
          }
        }
      };

      checkValues(zhCNCommon as unknown as Record<string, unknown>, 'zh-CN');
      checkValues(enCommon as unknown as Record<string, unknown>, 'en');
    });
  });
});
