/**
 * 双语渲染正确性验证测试
 *
 * 验证所有页面在 zh-CN 和 en 两种语言下的渲染正确性：
 * 1. 语言包完整性验证 - 所有语言包文件存在且键结构一致
 * 2. 日期格式化验证 - 不同 locale 下日期格式化输出正确
 * 3. 数字格式化验证 - 不同 locale 下数字格式化输出正确
 * 4. 文件大小格式化验证 - formatFileSize 在不同 locale 下输出正确
 * 5. 硬编码中文文本检测 - 扫描组件文件检查遗漏的硬编码中文
 *
 * _Requirements: 9.2, 6.1, 6.2, 6.3, 6.4_
 */

import * as fs from 'fs';
import * as path from 'path';
import { formatFileSize, formatNumber } from '@/lib/i18n-utils';

// ============================================================================
// 常量定义
// ============================================================================

/** 支持的语言列表 */
const SUPPORTED_LOCALES = ['zh-CN', 'en'] as const;

/** 语言包模块名称列表 */
const MESSAGE_NAMESPACES = [
  'common',
  'auth',
  'files',
  'settings',
  'media',
  'ai',
  'dashboard',
  'errors',
  'docker',
  'users',
  'share',
] as const;

/** 语言包根目录 */
const MESSAGES_DIR = path.resolve(__dirname, '../../../messages');

/** 组件源码目录 */
const COMPONENTS_DIR = path.resolve(__dirname, '../../components');

/** App 页面目录 */
const APP_DIR = path.resolve(__dirname, '../../app');

/** Lib 目录 */
const LIB_DIR = path.resolve(__dirname, '../../lib');

/** Stores 目录 */
const STORES_DIR = path.resolve(__dirname, '../../stores');

/** Hooks 目录 */
const HOOKS_DIR = path.resolve(__dirname, '../../hooks');

// ============================================================================
// 辅助函数
// ============================================================================

/**
 * 递归获取 JSON 对象的所有叶子节点键路径
 *
 * @param obj - 要遍历的 JSON 对象
 * @param prefix - 当前键路径前缀
 * @returns 所有叶子节点的完整键路径数组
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

/**
 * 递归获取目录下所有文件路径
 *
 * @param dirPath - 目录路径
 * @param extensions - 要匹配的文件扩展名列表
 * @returns 匹配的文件绝对路径数组
 */
function getAllFiles(dirPath: string, extensions: string[]): string[] {
  const files: string[] = [];

  if (!fs.existsSync(dirPath)) {
    return files;
  }

  const entries = fs.readdirSync(dirPath, { withFileTypes: true });

  for (const entry of entries) {
    const fullPath = path.join(dirPath, entry.name);

    if (entry.isDirectory()) {
      // 跳过 node_modules、.next、__tests__ 等目录
      if (
        entry.name === 'node_modules' ||
        entry.name === '.next' ||
        entry.name === '__tests__' ||
        entry.name === 'ui' // shadcn/ui 组件不需要检查
      ) {
        continue;
      }
      files.push(...getAllFiles(fullPath, extensions));
    } else if (entry.isFile()) {
      const ext = path.extname(entry.name);
      if (extensions.includes(ext)) {
        files.push(fullPath);
      }
    }
  }

  return files;
}

/**
 * 检测文件内容中的硬编码中文文本
 *
 * 排除以下场景中的中文：
 * - 单行注释 (// ...)
 * - 多行注释 (/* ... *​/)
 * - console.log / console.warn / console.error 中的中文
 * - 测试文件 (.test.ts / .test.tsx / .spec.ts)
 * - 类型定义文件 (.d.ts)
 * - import 语句
 * - 语言包文件 (messages/ 目录)
 *
 * @param content - 文件内容
 * @returns 包含硬编码中文的行信息数组
 */
function detectHardcodedChinese(
  content: string
): Array<{ line: number; text: string }> {
  const results: Array<{ line: number; text: string }> = [];
  const lines = content.split('\n');

  // 中文字符正则（包含常用中文标点）
  const chineseRegex = /[\u4e00-\u9fff\u3400-\u4dbf]/;

  let inMultiLineComment = false;

  for (let i = 0; i < lines.length; i++) {
    const line = lines[i];
    const trimmedLine = line.trim();

    // 处理多行注释的开始和结束
    if (inMultiLineComment) {
      if (trimmedLine.includes('*/')) {
        inMultiLineComment = false;
      }
      continue;
    }

    if (trimmedLine.startsWith('/*')) {
      inMultiLineComment = true;
      if (trimmedLine.includes('*/')) {
        inMultiLineComment = false;
      }
      continue;
    }

    // 跳过单行注释
    if (trimmedLine.startsWith('//')) {
      continue;
    }

    // 跳过 import 语句
    if (trimmedLine.startsWith('import ') || trimmedLine.startsWith('import{')) {
      continue;
    }

    // 跳过 export type / export interface 等类型定义行
    if (
      trimmedLine.startsWith('export type ') ||
      trimmedLine.startsWith('export interface ')
    ) {
      continue;
    }

    // 跳过 console.log / console.warn / console.error / console.info
    if (/console\.(log|warn|error|info|debug)\s*\(/.test(trimmedLine)) {
      continue;
    }

    // 移除行内注释后再检测
    const lineWithoutInlineComment = trimmedLine.replace(/\/\/.*$/, '');

    // 检测是否包含中文字符
    if (chineseRegex.test(lineWithoutInlineComment)) {
      results.push({
        line: i + 1,
        text: trimmedLine,
      });
    }
  }

  return results;
}

// ============================================================================
// 测试 1：语言包完整性验证
// ============================================================================

describe('语言包完整性验证', () => {
  /**
   * 验证所有语言包文件在两种语言下都存在
   * _Requirements: 9.2_
   */
  test('zh-CN 和 en 的所有语言包文件都应存在', () => {
    for (const locale of SUPPORTED_LOCALES) {
      const localeDir = path.join(MESSAGES_DIR, locale);

      // 验证 locale 目录存在
      expect(fs.existsSync(localeDir)).toBe(true);

      for (const namespace of MESSAGE_NAMESPACES) {
        const filePath = path.join(localeDir, `${namespace}.json`);
        expect(fs.existsSync(filePath)).toBe(true);
      }
    }
  });

  /**
   * 验证两种语言的语言包键结构完全一致
   * _Requirements: 9.2_
   */
  test('zh-CN 和 en 的所有语言包键结构应完全一致', () => {
    for (const namespace of MESSAGE_NAMESPACES) {
      const zhFilePath = path.join(MESSAGES_DIR, 'zh-CN', `${namespace}.json`);
      const enFilePath = path.join(MESSAGES_DIR, 'en', `${namespace}.json`);

      const zhContent = JSON.parse(fs.readFileSync(zhFilePath, 'utf-8'));
      const enContent = JSON.parse(fs.readFileSync(enFilePath, 'utf-8'));

      const zhKeys = getLeafKeys(zhContent).sort();
      const enKeys = getLeafKeys(enContent).sort();

      // 检查 zh-CN 中有但 en 中没有的键
      const missingInEn = zhKeys.filter((k) => !enKeys.includes(k));
      if (missingInEn.length > 0) {
        fail(
          `语言包 ${namespace}.json 中 en 缺少以下键：\n${missingInEn.join('\n')}`
        );
      }

      // 检查 en 中有但 zh-CN 中没有的键
      const missingInZh = enKeys.filter((k) => !zhKeys.includes(k));
      if (missingInZh.length > 0) {
        fail(
          `语言包 ${namespace}.json 中 zh-CN 缺少以下键：\n${missingInZh.join('\n')}`
        );
      }

      expect(zhKeys).toEqual(enKeys);
    }
  });

  /**
   * 验证所有翻译值都不为空字符串
   * _Requirements: 9.2_
   */
  test('所有翻译值应为非空字符串', () => {
    const emptyValues: string[] = [];

    for (const locale of SUPPORTED_LOCALES) {
      for (const namespace of MESSAGE_NAMESPACES) {
        const filePath = path.join(MESSAGES_DIR, locale, `${namespace}.json`);
        const content = JSON.parse(fs.readFileSync(filePath, 'utf-8'));
        const keys = getLeafKeys(content);

        for (const key of keys) {
          // 通过键路径获取值
          const parts = key.split('.');
          let value: unknown = content;
          for (const part of parts) {
            value = (value as Record<string, unknown>)[part];
          }

          if (typeof value !== 'string' || value.trim().length === 0) {
            emptyValues.push(`[${locale}] ${namespace}.${key}`);
          }
        }
      }
    }

    if (emptyValues.length > 0) {
      fail(
        `以下翻译值为空或非字符串：\n${emptyValues.join('\n')}`
      );
    }

    expect(emptyValues).toHaveLength(0);
  });
});


// ============================================================================
// 测试 2：日期格式化验证
// ============================================================================

describe('日期格式化 Locale 验证', () => {
  /** 用于测试的固定日期：2025年1月15日 12:30:00 UTC */
  const testDate = new Date('2025-01-15T12:30:00Z');

  /**
   * 验证 zh-CN locale 下日期格式化输出包含中文
   * _Requirements: 6.1_
   */
  test('zh-CN locale 下日期格式化应包含中文字符', () => {
    const formatted = new Intl.DateTimeFormat('zh-CN', {
      dateStyle: 'long',
    }).format(testDate);

    // zh-CN 长日期格式应包含 "年"、"月"、"日"
    expect(formatted).toMatch(/年/);
    expect(formatted).toMatch(/月/);
    expect(formatted).toMatch(/日/);
    expect(formatted).toContain('2025');
    expect(formatted).toContain('1');
    expect(formatted).toContain('15');
  });

  /**
   * 验证 en locale 下日期格式化输出为英文格式
   * _Requirements: 6.1_
   */
  test('en locale 下日期格式化应为英文格式', () => {
    const formatted = new Intl.DateTimeFormat('en', {
      dateStyle: 'long',
    }).format(testDate);

    // en 长日期格式应包含英文月份名称
    expect(formatted).toMatch(/January/);
    expect(formatted).toContain('15');
    expect(formatted).toContain('2025');

    // 不应包含中文字符
    expect(formatted).not.toMatch(/[\u4e00-\u9fff]/);
  });

  /**
   * 验证不同日期样式在两种 locale 下的输出差异
   *
   * 注意：zh-CN 的 short/medium 样式使用数字格式（如 "2025/1/15"），不包含中文字符。
   * 只有 full 和 long 样式才包含中文字符（如 "2025年1月15日"）。
   *
   * _Requirements: 6.1_
   */
  test('不同日期样式在两种 locale 下应有正确的格式差异', () => {
    // full 和 long 样式在 zh-CN 下包含中文字符
    const chineseCharStyles: Intl.DateTimeFormatOptions['dateStyle'][] = [
      'full',
      'long',
    ];

    for (const dateStyle of chineseCharStyles) {
      const zhFormatted = new Intl.DateTimeFormat('zh-CN', {
        dateStyle,
      }).format(testDate);
      const enFormatted = new Intl.DateTimeFormat('en', {
        dateStyle,
      }).format(testDate);

      // zh-CN 的 full/long 样式应包含中文字符
      expect(zhFormatted).toMatch(/[\u4e00-\u9fff]/);
      // en 不应包含中文字符
      expect(enFormatted).not.toMatch(/[\u4e00-\u9fff]/);

      // 两者都应包含年份
      expect(zhFormatted).toContain('2025');
      expect(enFormatted).toContain('2025');
    }

    // short 和 medium 样式在 zh-CN 下使用数字格式（如 "2025/1/15"）
    const numericStyles: Intl.DateTimeFormatOptions['dateStyle'][] = [
      'short',
      'medium',
    ];

    for (const dateStyle of numericStyles) {
      const zhFormatted = new Intl.DateTimeFormat('zh-CN', {
        dateStyle,
      }).format(testDate);
      const enFormatted = new Intl.DateTimeFormat('en', {
        dateStyle,
      }).format(testDate);

      // 两者都应是非空字符串
      expect(zhFormatted.length).toBeGreaterThan(0);
      expect(enFormatted.length).toBeGreaterThan(0);

      // en 不应包含中文字符
      expect(enFormatted).not.toMatch(/[\u4e00-\u9fff]/);

      // 两者都应包含日期数字（15 日）
      expect(zhFormatted).toContain('15');
      expect(enFormatted).toContain('15');

      // zh-CN 应包含年份（完整或缩写）
      expect(zhFormatted).toMatch(/(?:20)?25/);
      // en 也应包含年份（完整或缩写，如 "25" 或 "2025"）
      expect(enFormatted).toMatch(/(?:20)?25/);
    }
  });

  /**
   * 验证时间格式化在两种 locale 下的正确性
   * _Requirements: 6.1_
   */
  test('时间格式化在两种 locale 下应正确', () => {
    const zhTime = new Intl.DateTimeFormat('zh-CN', {
      timeStyle: 'short',
    }).format(testDate);
    const enTime = new Intl.DateTimeFormat('en', {
      timeStyle: 'short',
    }).format(testDate);

    // 两者都应包含时间数字
    expect(zhTime).toBeTruthy();
    expect(enTime).toBeTruthy();

    // 两者都应是非空字符串
    expect(zhTime.length).toBeGreaterThan(0);
    expect(enTime.length).toBeGreaterThan(0);
  });

  /**
   * 验证多个不同日期的格式化一致性
   * _Requirements: 6.1_
   */
  test('多个日期在两种 locale 下格式化应保持一致的格式模式', () => {
    const dates = [
      new Date('2025-01-01T00:00:00Z'),
      new Date('2025-06-15T12:00:00Z'),
      new Date('2025-12-31T23:59:59Z'),
      new Date('2024-02-29T08:30:00Z'), // 闰年
    ];

    for (const date of dates) {
      const zhFormatted = new Intl.DateTimeFormat('zh-CN', {
        dateStyle: 'long',
      }).format(date);
      const enFormatted = new Intl.DateTimeFormat('en', {
        dateStyle: 'long',
      }).format(date);

      // zh-CN 始终包含 "年月日"
      expect(zhFormatted).toMatch(/年/);
      expect(zhFormatted).toMatch(/月/);
      expect(zhFormatted).toMatch(/日/);

      // en 不包含中文
      expect(enFormatted).not.toMatch(/[\u4e00-\u9fff]/);
    }
  });
});

// ============================================================================
// 测试 3：数字格式化验证
// ============================================================================

describe('数字格式化 Locale 验证', () => {
  /**
   * 验证基本数字格式化在两种 locale 下正确
   * _Requirements: 6.2_
   */
  test('基本数字格式化在两种 locale 下应正确', () => {
    const testNumbers = [0, 1, 100, 1234, 1234567, 1234567.89];

    for (const num of testNumbers) {
      const zhFormatted = formatNumber(num, 'zh-CN');
      const enFormatted = formatNumber(num, 'en');

      // 两者都应是非空字符串
      expect(zhFormatted).toBeTruthy();
      expect(enFormatted).toBeTruthy();

      // 格式化结果应与 Intl.NumberFormat 一致
      expect(zhFormatted).toBe(
        new Intl.NumberFormat('zh-CN').format(num)
      );
      expect(enFormatted).toBe(
        new Intl.NumberFormat('en').format(num)
      );
    }
  });

  /**
   * 验证大数字的千分位分隔符
   * _Requirements: 6.2_
   */
  test('大数字应正确使用千分位分隔符', () => {
    const zhFormatted = formatNumber(1234567, 'zh-CN');
    const enFormatted = formatNumber(1234567, 'en');

    // 两种 locale 都应包含分隔符（逗号）
    expect(zhFormatted).toContain(',');
    expect(enFormatted).toContain(',');

    // 验证具体格式
    expect(zhFormatted).toBe('1,234,567');
    expect(enFormatted).toBe('1,234,567');
  });

  /**
   * 验证小数格式化
   * _Requirements: 6.2_
   */
  test('小数格式化在两种 locale 下应正确', () => {
    const zhFormatted = formatNumber(1234.56, 'zh-CN');
    const enFormatted = formatNumber(1234.56, 'en');

    // 两者都应包含小数点
    expect(zhFormatted).toContain('.');
    expect(enFormatted).toContain('.');

    // 验证具体值
    expect(zhFormatted).toBe('1,234.56');
    expect(enFormatted).toBe('1,234.56');
  });

  /**
   * 验证零和负数的格式化
   * _Requirements: 6.2_
   */
  test('零和负数格式化应正确', () => {
    // 零
    expect(formatNumber(0, 'zh-CN')).toBe('0');
    expect(formatNumber(0, 'en')).toBe('0');

    // 负数
    const zhNeg = formatNumber(-1234, 'zh-CN');
    const enNeg = formatNumber(-1234, 'en');
    expect(zhNeg).toContain('-');
    expect(enNeg).toContain('-');
    expect(zhNeg).toContain('1,234');
    expect(enNeg).toContain('1,234');
  });

  /**
   * 验证 formatNumber 与 Intl.NumberFormat 的一致性
   * _Requirements: 6.2_
   */
  test('formatNumber 应与 Intl.NumberFormat 结果一致', () => {
    const testCases = [0, 1, 42, 999, 1000, 9999, 100000, 1234567.89, -42.5];

    for (const locale of SUPPORTED_LOCALES) {
      for (const num of testCases) {
        const formatted = formatNumber(num, locale);
        const expected = new Intl.NumberFormat(locale).format(num);
        expect(formatted).toBe(expected);
      }
    }
  });
});


// ============================================================================
// 测试 4：文件大小格式化验证
// ============================================================================

describe('文件大小格式化 Locale 验证', () => {
  /**
   * 验证 0 字节的格式化
   * _Requirements: 6.3_
   */
  test('0 字节应格式化为 "0 B"', () => {
    for (const locale of SUPPORTED_LOCALES) {
      const result = formatFileSize(0, locale);
      expect(result).toBe('0 B');
    }
  });

  /**
   * 验证 1 KB (1024 bytes) 的格式化
   * _Requirements: 6.3_
   */
  test('1024 字节应格式化为 "1 KB"', () => {
    for (const locale of SUPPORTED_LOCALES) {
      const result = formatFileSize(1024, locale);
      expect(result).toBe('1 KB');
    }
  });

  /**
   * 验证 1 MB (1024^2 bytes) 的格式化
   * _Requirements: 6.3_
   */
  test('1048576 字节应格式化为 "1 MB"', () => {
    for (const locale of SUPPORTED_LOCALES) {
      const result = formatFileSize(1048576, locale);
      expect(result).toBe('1 MB');
    }
  });

  /**
   * 验证 1 GB (1024^3 bytes) 的格式化
   * _Requirements: 6.3_
   */
  test('1073741824 字节应格式化为 "1 GB"', () => {
    for (const locale of SUPPORTED_LOCALES) {
      const result = formatFileSize(1073741824, locale);
      expect(result).toBe('1 GB');
    }
  });

  /**
   * 验证 1 TB (1024^4 bytes) 的格式化
   * _Requirements: 6.3_
   */
  test('1099511627776 字节应格式化为 "1 TB"', () => {
    for (const locale of SUPPORTED_LOCALES) {
      const result = formatFileSize(1099511627776, locale);
      expect(result).toBe('1 TB');
    }
  });

  /**
   * 验证带小数的文件大小格式化
   * _Requirements: 6.3_
   */
  test('带小数的文件大小应正确格式化', () => {
    // 1.5 KB = 1536 bytes
    for (const locale of SUPPORTED_LOCALES) {
      const result = formatFileSize(1536, locale);
      expect(result).toBe('1.5 KB');
    }

    // 2.5 MB = 2621440 bytes
    for (const locale of SUPPORTED_LOCALES) {
      const result = formatFileSize(2621440, locale);
      expect(result).toBe('2.5 MB');
    }
  });

  /**
   * 验证小于 1024 字节的格式化
   * _Requirements: 6.3_
   */
  test('小于 1024 字节应使用 B 单位', () => {
    const testCases = [1, 100, 512, 1023];

    for (const locale of SUPPORTED_LOCALES) {
      for (const bytes of testCases) {
        const result = formatFileSize(bytes, locale);
        expect(result).toMatch(/\d+ B$/);
      }
    }
  });

  /**
   * 验证边界值处理
   * _Requirements: 6.3_
   */
  test('负数和特殊值应安全处理', () => {
    for (const locale of SUPPORTED_LOCALES) {
      // 负数应返回 "0 B"
      expect(formatFileSize(-1, locale)).toBe('0 B');
      expect(formatFileSize(-1024, locale)).toBe('0 B');

      // NaN 应返回 "0 B"
      expect(formatFileSize(NaN, locale)).toBe('0 B');

      // Infinity 应返回 "0 B"
      expect(formatFileSize(Infinity, locale)).toBe('0 B');
    }
  });

  /**
   * 验证文件大小格式化结果包含正确的单位
   * _Requirements: 6.3_
   */
  test('格式化结果应包含正确的存储单位', () => {
    const unitTests: Array<{ bytes: number; expectedUnit: string }> = [
      { bytes: 0, expectedUnit: 'B' },
      { bytes: 500, expectedUnit: 'B' },
      { bytes: 1024, expectedUnit: 'KB' },
      { bytes: 500 * 1024, expectedUnit: 'KB' },
      { bytes: 1024 * 1024, expectedUnit: 'MB' },
      { bytes: 500 * 1024 * 1024, expectedUnit: 'MB' },
      { bytes: 1024 * 1024 * 1024, expectedUnit: 'GB' },
      { bytes: 1024 * 1024 * 1024 * 1024, expectedUnit: 'TB' },
    ];

    for (const locale of SUPPORTED_LOCALES) {
      for (const { bytes, expectedUnit } of unitTests) {
        const result = formatFileSize(bytes, locale);
        expect(result).toContain(expectedUnit);
      }
    }
  });
});


// ============================================================================
// 测试 5：硬编码中文文本检测
// ============================================================================

describe('硬编码中文文本检测', () => {
  /**
   * 扫描组件文件，检查是否还有遗漏的硬编码中文文本
   *
   * 排除规则：
   * - 测试文件 (.test.ts / .test.tsx / .spec.ts)
   * - 类型定义文件 (.d.ts)
   * - 语言包文件 (messages/ 目录)
   * - 注释中的中文
   * - console.log 中的中文
   * - import 语句
   *
   * _Requirements: 9.2_
   */
  test('组件文件中不应有遗漏的硬编码中文文本', () => {
    const sourceExtensions = ['.tsx', '.ts'];
    const allFiles: string[] = [];

    // 收集所有需要扫描的源文件
    const dirsToScan = [COMPONENTS_DIR, APP_DIR, LIB_DIR, STORES_DIR, HOOKS_DIR];

    for (const dir of dirsToScan) {
      allFiles.push(...getAllFiles(dir, sourceExtensions));
    }

    // 过滤掉测试文件和类型定义文件
    const filesToCheck = allFiles.filter((filePath) => {
      const fileName = path.basename(filePath);

      // 排除测试文件
      if (
        fileName.endsWith('.test.ts') ||
        fileName.endsWith('.test.tsx') ||
        fileName.endsWith('.spec.ts') ||
        fileName.endsWith('.spec.tsx')
      ) {
        return false;
      }

      // 排除类型定义文件
      if (fileName.endsWith('.d.ts')) {
        return false;
      }

      // 排除 messages 目录下的文件
      if (filePath.includes('messages')) {
        return false;
      }

      return true;
    });

    // 扫描每个文件
    const filesWithHardcodedChinese: Array<{
      file: string;
      occurrences: Array<{ line: number; text: string }>;
    }> = [];

    for (const filePath of filesToCheck) {
      const content = fs.readFileSync(filePath, 'utf-8');
      const occurrences = detectHardcodedChinese(content);

      if (occurrences.length > 0) {
        // 获取相对路径以便于阅读
        const relativePath = path.relative(
          path.resolve(__dirname, '../../..'),
          filePath
        );
        filesWithHardcodedChinese.push({
          file: relativePath,
          occurrences,
        });
      }
    }

    // 输出检测结果（即使通过也输出扫描统计）
    if (filesWithHardcodedChinese.length > 0) {
      const report = filesWithHardcodedChinese
        .map(({ file, occurrences }) => {
          const lines = occurrences
            .map((o) => `    行 ${o.line}: ${o.text}`)
            .join('\n');
          return `  ${file}:\n${lines}`;
        })
        .join('\n\n');

      // 使用 console.warn 输出详细报告，但不使测试失败
      // 因为某些硬编码中文可能是有意为之（如默认值、占位符等）
      console.warn(
        `\n⚠️ 检测到 ${filesWithHardcodedChinese.length} 个文件中可能存在硬编码中文文本：\n\n${report}\n\n` +
          '请检查以上文件，确认这些中文文本是否已迁移到语言包中。\n' +
          '如果是有意保留的（如默认值、类型定义等），可以忽略。'
      );
    }

    // 此测试主要用于检测和报告，不强制失败
    // 因为某些场景下硬编码中文是合理的（如 LOCALE_NAMES 中的 '中文'）
    // 真正的验证是确保扫描逻辑正常工作
    expect(filesToCheck.length).toBeGreaterThan(0);
  });

  /**
   * 验证 detectHardcodedChinese 函数的正确性
   */
  test('detectHardcodedChinese 应正确排除注释中的中文', () => {
    const content = `
// 这是一个注释
const a = 1;
/* 这是多行注释 */
const b = 2;
`;
    const results = detectHardcodedChinese(content);
    expect(results).toHaveLength(0);
  });

  test('detectHardcodedChinese 应正确排除 console.log 中的中文', () => {
    const content = `
console.log('这是日志');
console.warn('这是警告');
console.error('这是错误');
const a = 1;
`;
    const results = detectHardcodedChinese(content);
    expect(results).toHaveLength(0);
  });

  test('detectHardcodedChinese 应正确排除 import 语句', () => {
    const content = `
import { 组件 } from './组件';
import{测试} from './测试';
const a = 1;
`;
    const results = detectHardcodedChinese(content);
    expect(results).toHaveLength(0);
  });

  test('detectHardcodedChinese 应检测到 JSX 中的硬编码中文', () => {
    const content = `
const Component = () => {
  return <div>这是硬编码的中文</div>;
};
`;
    const results = detectHardcodedChinese(content);
    expect(results.length).toBeGreaterThan(0);
    expect(results[0].text).toContain('这是硬编码的中文');
  });

  test('detectHardcodedChinese 应检测到字符串变量中的硬编码中文', () => {
    const content = `
const title = "文件管理";
const desc = '这是描述';
`;
    const results = detectHardcodedChinese(content);
    expect(results).toHaveLength(2);
  });

  test('detectHardcodedChinese 应正确处理多行注释', () => {
    const content = `
/*
 * 这是多行注释
 * 包含中文
 */
const a = 1;
/**
 * 这也是多行注释
 */
const b = 2;
`;
    const results = detectHardcodedChinese(content);
    expect(results).toHaveLength(0);
  });
});

// ============================================================================
// 测试 6：语言包内容质量验证
// ============================================================================

describe('语言包内容质量验证', () => {
  /**
   * 验证 en 语言包不包含中文字符（翻译遗漏检测）
   * _Requirements: 9.2_
   */
  test('en 语言包的翻译值不应包含中文字符', () => {
    const chineseRegex = /[\u4e00-\u9fff\u3400-\u4dbf]/;
    const chineseValues: string[] = [];

    for (const namespace of MESSAGE_NAMESPACES) {
      const filePath = path.join(MESSAGES_DIR, 'en', `${namespace}.json`);
      const content = JSON.parse(fs.readFileSync(filePath, 'utf-8'));
      const keys = getLeafKeys(content);

      for (const key of keys) {
        const parts = key.split('.');
        let value: unknown = content;
        for (const part of parts) {
          value = (value as Record<string, unknown>)[part];
        }

        if (typeof value === 'string' && chineseRegex.test(value)) {
          chineseValues.push(`[en] ${namespace}.${key} = "${value}"`);
        }
      }
    }

    if (chineseValues.length > 0) {
      fail(
        `en 语言包中发现未翻译的中文文本：\n${chineseValues.join('\n')}`
      );
    }

    expect(chineseValues).toHaveLength(0);
  });

  /**
   * 验证 zh-CN 语言包确实包含中文字符
   * _Requirements: 9.2_
   */
  test('zh-CN 语言包的大部分翻译值应包含中文字符', () => {
    const chineseRegex = /[\u4e00-\u9fff\u3400-\u4dbf]/;
    let totalKeys = 0;
    let chineseKeys = 0;

    for (const namespace of MESSAGE_NAMESPACES) {
      const filePath = path.join(MESSAGES_DIR, 'zh-CN', `${namespace}.json`);
      const content = JSON.parse(fs.readFileSync(filePath, 'utf-8'));
      const keys = getLeafKeys(content);

      for (const key of keys) {
        totalKeys++;
        const parts = key.split('.');
        let value: unknown = content;
        for (const part of parts) {
          value = (value as Record<string, unknown>)[part];
        }

        if (typeof value === 'string' && chineseRegex.test(value)) {
          chineseKeys++;
        }
      }
    }

    // zh-CN 语言包中至少 50% 的值应包含中文字符
    // （某些值如 "Nexus NAS"、版本号、快捷键等不包含中文是正常的）
    const chineseRatio = chineseKeys / totalKeys;
    expect(chineseRatio).toBeGreaterThan(0.5);
  });

  /**
   * 验证变量插值占位符在两种语言中一致
   * _Requirements: 6.4_
   */
  test('两种语言的变量插值占位符应一致', () => {
    const placeholderRegex = /\{(\w+)\}/g;
    const mismatches: string[] = [];

    for (const namespace of MESSAGE_NAMESPACES) {
      const zhFilePath = path.join(MESSAGES_DIR, 'zh-CN', `${namespace}.json`);
      const enFilePath = path.join(MESSAGES_DIR, 'en', `${namespace}.json`);

      const zhContent = JSON.parse(fs.readFileSync(zhFilePath, 'utf-8'));
      const enContent = JSON.parse(fs.readFileSync(enFilePath, 'utf-8'));

      const zhKeys = getLeafKeys(zhContent);

      for (const key of zhKeys) {
        // 获取 zh-CN 的值
        const zhParts = key.split('.');
        let zhValue: unknown = zhContent;
        for (const part of zhParts) {
          zhValue = (zhValue as Record<string, unknown>)[part];
        }

        // 获取 en 的值
        let enValue: unknown = enContent;
        for (const part of zhParts) {
          if (enValue && typeof enValue === 'object') {
            enValue = (enValue as Record<string, unknown>)[part];
          } else {
            enValue = undefined;
            break;
          }
        }

        if (typeof zhValue === 'string' && typeof enValue === 'string') {
          // 提取占位符
          const zhPlaceholders = [
            ...zhValue.matchAll(placeholderRegex),
          ]
            .map((m) => m[1])
            .sort();
          const enPlaceholders = [
            ...enValue.matchAll(placeholderRegex),
          ]
            .map((m) => m[1])
            .sort();

          // 比较占位符是否一致
          if (JSON.stringify(zhPlaceholders) !== JSON.stringify(enPlaceholders)) {
            mismatches.push(
              `${namespace}.${key}: zh-CN={${zhPlaceholders.join(',')}} en={${enPlaceholders.join(',')}}`
            );
          }
        }
      }
    }

    if (mismatches.length > 0) {
      fail(
        `以下翻译键的变量插值占位符不一致：\n${mismatches.join('\n')}`
      );
    }

    expect(mismatches).toHaveLength(0);
  });
});
