/**
 * 国际化变量插值正确性属性测试
 *
 * 使用 fast-check 进行属性测试，验证 interpolate 函数的变量插值正确性。
 *
 * Feature: internationalization, Property 3: 变量插值正确性
 * **Validates: Requirements 1.5**
 *
 * Property 3 定义：
 * *For any* 包含占位符的翻译模板和任意变量值，插值后的结果应包含所有提供的变量值，
 * 且不包含未替换的占位符标记。
 *
 * 测试策略：
 * - 使用 fast-check 生成包含 1-5 个占位符的模板字符串
 * - 生成对应的变量值映射（确保所有占位符都有对应变量）
 * - 验证插值后的结果包含所有变量值
 * - 验证当所有占位符都有对应变量时，结果不包含未替换的 {variableName} 标记
 * - 验证插值不改变模板中非占位符部分的文本
 *
 * 生成器设计：
 * - 变量名符合 interpolate 函数的正则规则：[a-zA-Z_][\w-]*
 * - 变量值为任意非空字符串（不包含花括号以避免干扰检测）
 * - 模板由静态文本片段和占位符交替组成
 */

import * as fc from 'fast-check';
import { interpolate } from '@/lib/i18n-utils';

// ============================================================
// 自定义 Arbitrary 生成器
// ============================================================

/**
 * 生成合法的变量名
 *
 * 变量名规则（与 interpolate 函数的正则一致）：
 * - 以字母或下划线开头：[a-zA-Z_]
 * - 后续字符可以是字母、数字、下划线或连字符：[\w-]*
 * - 长度 1-15 个字符
 */
const variableNameArb = fc.stringMatching(/^[a-zA-Z_][\w-]{0,14}$/);

/**
 * 生成变量值
 *
 * 变量值为非空字符串，不包含花括号 {} 以避免干扰占位符检测。
 * 使用字母、数字、空格、常见标点等安全字符。
 */
const variableValueArb = fc
  .stringMatching(/^[a-zA-Z0-9 _.,:;!?@#%&=+\-/\\~\u4e00-\u9fff]{1,30}$/)
  .filter((s) => s.trim().length > 0);

/**
 * 生成静态文本片段（模板中非占位符的部分）
 *
 * 静态文本不包含花括号，以避免被误识别为占位符。
 * 可以为空字符串（占位符之间可以紧邻）。
 */
const staticTextArb = fc.constantFrom(
  '',
  ' ',
  '你好 ',
  ' 有 ',
  ' 个文件',
  'Hello ',
  ' files in ',
  ' - ',
  ', ',
  ': ',
  '已上传到 ',
  ' 已完成',
  'The ',
  ' is ready',
  '文件 ',
  ' 下载完成',
);

/**
 * 生成模板和变量映射的组合
 *
 * 策略：
 * 1. 生成 1-5 个唯一的变量名
 * 2. 为每个变量名生成一个变量值
 * 3. 生成 N+1 个静态文本片段（N 为变量数量）
 * 4. 将静态文本和占位符交替拼接成模板字符串
 *
 * 例如：变量名 [name, count]，静态文本 ["你好 ", " 有 ", " 个文件"]
 * → 模板 "你好 {name} 有 {count} 个文件"
 */
interface TemplateWithVariables {
  /** 包含占位符的模板字符串 */
  template: string;
  /** 变量名到变量值的映射 */
  variables: Record<string, string>;
  /** 变量名列表（有序） */
  variableNames: string[];
  /** 静态文本片段列表 */
  staticParts: string[];
}

const templateWithVariablesArb: fc.Arbitrary<TemplateWithVariables> = fc
  .integer({ min: 1, max: 5 })
  .chain((numVars) =>
    fc.tuple(
      // 生成 numVars 个唯一的变量名
      fc.uniqueArray(variableNameArb, {
        minLength: numVars,
        maxLength: numVars,
      }),
      // 生成 numVars 个变量值
      fc.array(variableValueArb, {
        minLength: numVars,
        maxLength: numVars,
      }),
      // 生成 numVars + 1 个静态文本片段
      fc.array(staticTextArb, {
        minLength: numVars + 1,
        maxLength: numVars + 1,
      })
    )
  )
  .map(([names, values, statics]) => {
    // 构建变量映射
    const variables: Record<string, string> = {};
    for (let i = 0; i < names.length; i++) {
      variables[names[i]] = values[i];
    }

    // 交替拼接静态文本和占位符
    let template = '';
    for (let i = 0; i < names.length; i++) {
      template += statics[i] + `{${names[i]}}`;
    }
    template += statics[statics.length - 1];

    return {
      template,
      variables,
      variableNames: names,
      staticParts: statics,
    };
  });

// ============================================================
// 占位符正则（与 interpolate 函数使用的正则一致）
// ============================================================

/** 匹配 {variableName} 格式的占位符 */
const PLACEHOLDER_REGEX = /\{([a-zA-Z_][\w-]*)\}/g;

// ============================================================
// 属性测试
// ============================================================

describe('Property 3: 变量插值正确性', () => {
  /**
   * 属性测试 3.1：插值后的结果应包含所有提供的变量值
   *
   * 对于任意包含占位符的模板和对应的变量值映射，
   * interpolate 函数的结果应包含每个变量值作为子字符串。
   *
   * 这是 Property 3 的核心验证之一，确保所有变量值都被正确插入到结果中。
   *
   * Feature: internationalization, Property 3: 变量插值正确性
   * **Validates: Requirements 1.5**
   */
  test('插值后的结果应包含所有提供的变量值', () => {
    fc.assert(
      fc.property(templateWithVariablesArb, ({ template, variables }) => {
        const result = interpolate(template, variables);

        // 验证结果包含每个变量值
        for (const [name, value] of Object.entries(variables)) {
          expect(result).toContain(value);
        }
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 3.2：当所有占位符都有对应变量时，结果不应包含未替换的占位符标记
   *
   * 对于任意包含占位符的模板，当所有占位符都有对应的变量值时，
   * interpolate 函数的结果中不应存在任何 {variableName} 格式的占位符标记。
   *
   * 这验证了 interpolate 函数能完整替换所有已提供变量的占位符。
   *
   * Feature: internationalization, Property 3: 变量插值正确性
   * **Validates: Requirements 1.5**
   */
  test('当所有占位符都有对应变量时，结果不应包含未替换的占位符标记', () => {
    fc.assert(
      fc.property(templateWithVariablesArb, ({ template, variables }) => {
        const result = interpolate(template, variables);

        // 检查结果中是否还有未替换的占位符
        const remainingPlaceholders = result.match(PLACEHOLDER_REGEX);

        // 如果有剩余占位符，它们不应该是已提供变量的占位符
        if (remainingPlaceholders) {
          for (const placeholder of remainingPlaceholders) {
            const varName = placeholder.slice(1, -1); // 去掉 { 和 }
            // 剩余的占位符不应该在变量映射中存在
            expect(variables).not.toHaveProperty(varName);
          }
        }
      }),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 3.3：插值不应改变模板中非占位符部分的文本
   *
   * 对于任意模板，插值后的结果应保留所有静态文本片段，
   * 且静态文本的相对顺序不变。
   *
   * 这验证了 interpolate 函数只替换占位符，不会修改或删除模板中的其他文本。
   *
   * Feature: internationalization, Property 3: 变量插值正确性
   * **Validates: Requirements 1.5**
   */
  test('插值不应改变模板中非占位符部分的文本', () => {
    fc.assert(
      fc.property(
        templateWithVariablesArb,
        ({ template, variables, variableNames, staticParts }) => {
          const result = interpolate(template, variables);

          // 手动构建期望的结果：静态文本 + 变量值交替拼接
          let expected = '';
          for (let i = 0; i < variableNames.length; i++) {
            expected += staticParts[i] + variables[variableNames[i]];
          }
          expected += staticParts[staticParts.length - 1];

          // 插值结果应与手动构建的期望结果完全一致
          expect(result).toBe(expected);
        }
      ),
      { numRuns: 200 }
    );
  });

  /**
   * 属性测试 3.4：同一变量在模板中出现多次时应全部替换
   *
   * 对于任意变量名和变量值，当模板中同一占位符出现多次时，
   * interpolate 函数应将所有出现的占位符都替换为对应的变量值。
   *
   * Feature: internationalization, Property 3: 变量插值正确性
   * **Validates: Requirements 1.5**
   */
  test('同一变量在模板中出现多次时应全部替换', () => {
    fc.assert(
      fc.property(
        variableNameArb,
        variableValueArb,
        fc.integer({ min: 2, max: 5 }),
        staticTextArb,
        (varName, varValue, repeatCount, separator) => {
          // 构建包含重复占位符的模板
          const placeholder = `{${varName}}`;
          const parts = Array(repeatCount).fill(placeholder);
          const template = parts.join(separator);

          const result = interpolate(template, { [varName]: varValue });

          // 验证结果中不包含未替换的占位符
          expect(result).not.toContain(placeholder);

          // 验证结果中变量值出现了正确的次数
          const expectedResult = Array(repeatCount).fill(varValue).join(separator);
          expect(result).toBe(expectedResult);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 3.5：空变量映射不应修改模板中的任何文本
   *
   * 对于任意包含占位符的模板，当变量映射为空对象时，
   * interpolate 函数应返回原始模板（所有占位符保持原样）。
   *
   * 这验证了 interpolate 函数在没有变量提供时的安全行为。
   *
   * Feature: internationalization, Property 3: 变量插值正确性
   * **Validates: Requirements 1.5**
   */
  test('空变量映射不应修改模板中的任何文本', () => {
    fc.assert(
      fc.property(templateWithVariablesArb, ({ template }) => {
        const result = interpolate(template, {});

        // 空变量映射时，模板应保持不变
        expect(result).toBe(template);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试 3.6：变量值中包含特殊字符时应正确插值
   *
   * 对于任意模板和包含特殊字符（如正则元字符 $、\、. 等）的变量值，
   * interpolate 函数应将变量值原样插入，不进行任何转义或特殊处理。
   *
   * Feature: internationalization, Property 3: 变量插值正确性
   * **Validates: Requirements 1.5**
   */
  test('变量值中包含特殊字符时应正确插值', () => {
    // 生成包含正则特殊字符的变量值
    const specialCharValueArb = fc.constantFrom(
      '$100',
      'path\\to\\file',
      'hello.world',
      'a+b=c',
      'test*value',
      'item(1)',
      'data[0]',
      'a^b',
      'x|y',
      'end$',
      '$1$2',
      '$$replace$$',
    );

    fc.assert(
      fc.property(
        variableNameArb,
        specialCharValueArb,
        staticTextArb,
        staticTextArb,
        (varName, specialValue, prefix, suffix) => {
          const template = `${prefix}{${varName}}${suffix}`;
          const result = interpolate(template, { [varName]: specialValue });

          // 结果应包含特殊字符变量值
          expect(result).toContain(specialValue);

          // 结果应等于 prefix + specialValue + suffix
          expect(result).toBe(`${prefix}${specialValue}${suffix}`);
        }
      ),
      { numRuns: 100 }
    );
  });
});
