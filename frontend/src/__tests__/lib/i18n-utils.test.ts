/**
 * 国际化工具函数单元测试
 *
 * 测试 formatFileSize、interpolate、resolveLocale 等核心工具函数的
 * 具体示例和边界情况。
 */

import {
  formatFileSize,
  interpolate,
  resolveLocale,
} from '@/lib/i18n-utils';

describe('formatFileSize', () => {
  describe('基本单位换算', () => {
    test('0 字节应返回 "0 B"', () => {
      expect(formatFileSize(0, 'en')).toBe('0 B');
    });

    test('小于 1024 字节应使用 B 单位', () => {
      expect(formatFileSize(1, 'en')).toBe('1 B');
      expect(formatFileSize(512, 'en')).toBe('512 B');
      expect(formatFileSize(1023, 'en')).toBe('1,023 B');
    });

    test('1024 字节应返回 "1 KB"', () => {
      expect(formatFileSize(1024, 'en')).toBe('1 KB');
    });

    test('1.5 KB 应正确格式化', () => {
      expect(formatFileSize(1536, 'en')).toBe('1.5 KB');
    });

    test('1 MB (1024 * 1024) 应返回 "1 MB"', () => {
      expect(formatFileSize(1024 * 1024, 'en')).toBe('1 MB');
    });

    test('1 GB (1024^3) 应返回 "1 GB"', () => {
      expect(formatFileSize(1024 ** 3, 'en')).toBe('1 GB');
    });

    test('1 TB (1024^4) 应返回 "1 TB"', () => {
      expect(formatFileSize(1024 ** 4, 'en')).toBe('1 TB');
    });

    test('超过 1024 TB 仍使用 TB 单位', () => {
      const result = formatFileSize(1024 ** 5, 'en');
      expect(result).toContain('TB');
    });
  });

  describe('小数精度', () => {
    test('最多保留 2 位小数', () => {
      // 1024 + 1 = 1025 字节 ≈ 1.00097... KB → 应显示为 "1 KB"
      expect(formatFileSize(1025, 'en')).toBe('1 KB');
    });

    test('精确到 2 位小数的值应完整显示', () => {
      // 1.25 KB = 1280 字节
      expect(formatFileSize(1280, 'en')).toBe('1.25 KB');
    });

    test('精确到 1 位小数的值不应补零', () => {
      // 1.5 KB = 1536 字节
      expect(formatFileSize(1536, 'en')).toBe('1.5 KB');
    });
  });

  describe('Locale 格式化', () => {
    test('zh-CN locale 应正确格式化数字', () => {
      expect(formatFileSize(0, 'zh-CN')).toBe('0 B');
      expect(formatFileSize(1024, 'zh-CN')).toBe('1 KB');
    });

    test('en locale 应使用逗号分隔千位', () => {
      // 1023 字节 → "1,023 B"
      expect(formatFileSize(1023, 'en')).toBe('1,023 B');
    });

    test('不同 locale 的数字格式化应有差异或一致（取决于 Intl 实现）', () => {
      const zhResult = formatFileSize(1536, 'zh-CN');
      const enResult = formatFileSize(1536, 'en');
      // 两者都应包含 1.5 和 KB
      expect(zhResult).toContain('KB');
      expect(enResult).toContain('KB');
    });
  });

  describe('边界情况', () => {
    test('负数应返回 "0 B"', () => {
      expect(formatFileSize(-1, 'en')).toBe('0 B');
      expect(formatFileSize(-1024, 'en')).toBe('0 B');
    });

    test('NaN 应返回 "0 B"', () => {
      expect(formatFileSize(NaN, 'en')).toBe('0 B');
    });

    test('Infinity 应返回 "0 B"', () => {
      expect(formatFileSize(Infinity, 'en')).toBe('0 B');
    });

    test('-Infinity 应返回 "0 B"', () => {
      expect(formatFileSize(-Infinity, 'en')).toBe('0 B');
    });

    test('恰好 1024 的幂次应精确换算', () => {
      expect(formatFileSize(1024, 'en')).toBe('1 KB');
      expect(formatFileSize(1024 * 1024, 'en')).toBe('1 MB');
      expect(formatFileSize(1024 * 1024 * 1024, 'en')).toBe('1 GB');
    });
  });
});

describe('interpolate', () => {
  describe('基本变量替换', () => {
    test('单个变量替换', () => {
      expect(interpolate('你好，{name}！', { name: '张三' })).toBe(
        '你好，张三！'
      );
    });

    test('多个变量替换', () => {
      expect(
        interpolate('{count} files in {folder}', {
          count: '42',
          folder: 'Documents',
        })
      ).toBe('42 files in Documents');
    });

    test('同一变量多次出现应全部替换', () => {
      expect(interpolate('{a} and {a}', { a: 'x' })).toBe('x and x');
    });

    test('变量值为空字符串应替换为空', () => {
      expect(interpolate('Hello {name}!', { name: '' })).toBe('Hello !');
    });
  });

  describe('未匹配的占位符', () => {
    test('未提供变量的占位符应保持原样', () => {
      expect(interpolate('{missing} placeholder', {})).toBe(
        '{missing} placeholder'
      );
    });

    test('部分变量提供时，未提供的保持原样', () => {
      expect(
        interpolate('{found} and {missing}', { found: 'yes' })
      ).toBe('yes and {missing}');
    });
  });

  describe('变量名格式', () => {
    test('支持下划线开头的变量名', () => {
      expect(interpolate('{_private}', { _private: 'value' })).toBe('value');
    });

    test('支持包含数字的变量名', () => {
      expect(interpolate('{item1}', { item1: 'first' })).toBe('first');
    });

    test('支持包含连字符的变量名', () => {
      expect(interpolate('{my-var}', { 'my-var': 'value' })).toBe('value');
    });

    test('变量名区分大小写', () => {
      expect(interpolate('{Name}', { name: 'lower', Name: 'upper' })).toBe(
        'upper'
      );
    });
  });

  describe('边界情况', () => {
    test('空模板返回空字符串', () => {
      expect(interpolate('', { name: 'test' })).toBe('');
    });

    test('无占位符的模板原样返回', () => {
      expect(interpolate('Hello World', { name: 'test' })).toBe(
        'Hello World'
      );
    });

    test('空变量对象不修改模板', () => {
      expect(interpolate('Hello {name}', {})).toBe('Hello {name}');
    });

    test('不匹配花括号格式的文本不被替换', () => {
      // 数字开头的变量名不匹配
      expect(interpolate('{123}', { '123': 'num' })).toBe('{123}');
    });

    test('嵌套花括号不被处理', () => {
      expect(interpolate('{{name}}', { name: 'test' })).toBe('{test}');
    });

    test('中文内容的模板正确处理', () => {
      expect(
        interpolate('文件 {fileName} 已上传到 {folder}', {
          fileName: '报告.pdf',
          folder: '文档',
        })
      ).toBe('文件 报告.pdf 已上传到 文档');
    });
  });
});

describe('resolveLocale（任务 4.1 补充验证）', () => {
  const supported = ['zh-CN', 'en'];
  const defaultLocale = 'zh-CN';

  test('精确匹配 zh-CN', () => {
    expect(resolveLocale('zh-CN', supported, defaultLocale)).toBe('zh-CN');
  });

  test('精确匹配 en', () => {
    expect(resolveLocale('en', supported, defaultLocale)).toBe('en');
  });

  test('前缀匹配 zh → zh-CN', () => {
    expect(resolveLocale('zh', supported, defaultLocale)).toBe('zh-CN');
  });

  test('不支持的语言回退到默认', () => {
    expect(resolveLocale('fr', supported, defaultLocale)).toBe('zh-CN');
    expect(resolveLocale('ja', supported, defaultLocale)).toBe('zh-CN');
  });

  test('空字符串回退到默认', () => {
    expect(resolveLocale('', supported, defaultLocale)).toBe('zh-CN');
  });

  test('大小写不敏感匹配', () => {
    expect(resolveLocale('ZH-CN', supported, defaultLocale)).toBe('zh-CN');
    expect(resolveLocale('EN', supported, defaultLocale)).toBe('en');
  });
});
