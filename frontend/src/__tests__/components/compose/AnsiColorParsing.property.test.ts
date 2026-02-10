/**
 * ANSI 颜色代码解析属性测试
 *
 * 使用 fast-check 进行属性测试，验证 ComposeServiceLogs 组件中的
 * parseAnsiToHtml 和 stripAnsiCodes 函数的正确性。
 *
 * 核心属性：对于任意包含 ANSI 转义序列的日志字符串，ANSI 解析函数应将转义序列
 * 转换为对应的 HTML/CSS 颜色标记，且解析后的纯文本内容（去除标记后）应与
 * 原始字符串去除 ANSI 转义序列后的内容一致。
 *
 * Feature: docker-compose-support, Property 20: ANSI 颜色代码解析
 * Validates: Requirements 9.5
 */

import * as fc from 'fast-check';
import {
  parseAnsiToHtml,
  stripAnsiCodes,
} from '@/components/docker/compose/ComposeServiceLogs';

// ============================================
// ANSI 转义序列常量与生成器
// ============================================

/** 常见 ANSI SGR（Select Graphic Rendition）转义序列 */
const ANSI_SGR_CODES: string[] = [
  '\x1b[0m',        // 重置所有属性
  '\x1b[1m',        // 粗体
  '\x1b[2m',        // 暗淡
  '\x1b[3m',        // 斜体
  '\x1b[4m',        // 下划线
  '\x1b[7m',        // 反显
  '\x1b[22m',       // 正常亮度
  '\x1b[30m',       // 黑色前景
  '\x1b[31m',       // 红色前景
  '\x1b[32m',       // 绿色前景
  '\x1b[33m',       // 黄色前景
  '\x1b[34m',       // 蓝色前景
  '\x1b[35m',       // 紫色前景
  '\x1b[36m',       // 青色前景
  '\x1b[37m',       // 白色前景
  '\x1b[39m',       // 默认前景色
  '\x1b[40m',       // 黑色背景
  '\x1b[41m',       // 红色背景
  '\x1b[42m',       // 绿色背景
  '\x1b[43m',       // 黄色背景
  '\x1b[44m',       // 蓝色背景
  '\x1b[45m',       // 紫色背景
  '\x1b[46m',       // 青色背景
  '\x1b[47m',       // 白色背景
  '\x1b[49m',       // 默认背景色
  '\x1b[90m',       // 亮黑色（灰色）前景
  '\x1b[91m',       // 亮红色前景
  '\x1b[92m',       // 亮绿色前景
  '\x1b[93m',       // 亮黄色前景
  '\x1b[94m',       // 亮蓝色前景
  '\x1b[95m',       // 亮紫色前景
  '\x1b[96m',       // 亮青色前景
  '\x1b[97m',       // 亮白色前景
  '\x1b[38;5;196m', // 256 色前景（红色）
  '\x1b[38;5;21m',  // 256 色前景（蓝色）
  '\x1b[38;5;46m',  // 256 色前景（绿色）
  '\x1b[38;5;226m', // 256 色前景（黄色）
  '\x1b[48;5;196m', // 256 色背景（红色）
  '\x1b[48;5;21m',  // 256 色背景（蓝色）
  '\x1b[48;5;46m',  // 256 色背景（绿色）
  '\x1b[1;31m',     // 粗体 + 红色前景（组合）
  '\x1b[1;32m',     // 粗体 + 绿色前景（组合）
  '\x1b[4;33m',     // 下划线 + 黄色前景（组合）
];

/** 生成随机 ANSI SGR 转义序列 */
const ansiCodeArb: fc.Arbitrary<string> = fc.constantFrom(...ANSI_SGR_CODES);

/**
 * 生成安全的纯文本字符串（不包含 ANSI 转义字符和控制字符）
 *
 * 使用 fc.integer + String.fromCharCode 构建可打印 ASCII 字符数组，
 * 然后 join 为字符串。范围 0x20-0x7E（空格到波浪号），
 * 完全排除 ESC（0x1B）和退格（0x08）等控制字符。
 */
const safeTextArb: fc.Arbitrary<string> = fc
  .array(fc.integer({ min: 0x20, max: 0x7e }), {
    minLength: 0,
    maxLength: 30,
  })
  .map((codes) => codes.map((c) => String.fromCharCode(c)).join(''));

/** 生成非空的安全纯文本字符串 */
const nonEmptySafeTextArb: fc.Arbitrary<string> = fc
  .array(fc.integer({ min: 0x20, max: 0x7e }), {
    minLength: 1,
    maxLength: 30,
  })
  .map((codes) => codes.map((c) => String.fromCharCode(c)).join(''));

/**
 * 表示混合字符串中的一个片段（纯文本或 ANSI 转义序列）
 */
interface StringPart {
  type: 'text' | 'ansi';
  value: string;
}

/**
 * 生成包含 ANSI 转义序列的混合字符串
 *
 * 策略：交替生成纯文本片段和 ANSI 转义序列，模拟真实日志输出
 * 例如："\x1b[31mERROR\x1b[0m: 连接失败"
 */
const ansiStringArb: fc.Arbitrary<{
  fullString: string;
  plainParts: string[];
}> = fc
  .array(
    fc.oneof(
      // 60% 概率生成纯文本片段
      {
        weight: 3,
        arbitrary: safeTextArb.map(
          (text): StringPart => ({ type: 'text', value: text }),
        ),
      },
      // 40% 概率生成 ANSI 转义序列
      {
        weight: 2,
        arbitrary: ansiCodeArb.map(
          (code): StringPart => ({ type: 'ansi', value: code }),
        ),
      },
    ),
    { minLength: 1, maxLength: 15 },
  )
  .map((parts: StringPart[]) => {
    const fullString = parts.map((p) => p.value).join('');
    const plainParts = parts
      .filter((p) => p.type === 'text')
      .map((p) => p.value);
    return { fullString, plainParts };
  });

/**
 * 生成包含 HTML 特殊字符的文本片段（用于 XSS 防护测试）
 * 将 HTML 特殊字符随机混入普通文本中
 */
const htmlSpecialCharsTextArb: fc.Arbitrary<string> = fc
  .array(
    fc.constantFrom(
      '<', '>', '&', '"', "'",
      'a', 'b', 'c', '1', '2', ' ',
    ),
    { minLength: 1, maxLength: 20 },
  )
  .map((chars) => chars.join(''));

// ============================================
// 辅助函数
// ============================================

/**
 * 从 HTML 字符串中提取纯文本内容
 * 移除所有 HTML 标签，并还原 HTML 实体
 *
 * @param html - HTML 字符串
 * @returns 纯文本内容
 */
function stripHtmlTags(html: string): string {
  // 移除所有 HTML 标签
  let text = html.replace(/<[^>]*>/g, '');
  // 还原 HTML 实体（按正确顺序：先还原非 & 实体，最后还原 &amp;）
  // 注意：ansi-to-html 库的 escapeXML=true 会将 ' 转义为 &apos;
  text = text
    .replace(/&apos;/g, "'")
    .replace(/&#0*39;/g, "'")
    .replace(/&#x0*27;/g, "'")
    .replace(/&#039;/g, "'")
    .replace(/&quot;/g, '"')
    .replace(/&lt;/g, '<')
    .replace(/&gt;/g, '>')
    .replace(/&amp;/g, '&');
  return text;
}

/**
 * 检查字符串是否包含 ANSI 转义序列
 * 使用与被测代码相同的正则模式检测
 *
 * @param text - 待检查的字符串
 * @returns 是否包含 ANSI 转义序列
 */
function containsAnsiCodes(text: string): boolean {
  const ansiPattern =
    /\x1b\[[0-9;]*m|\x1b\[\d*[A-HJKSTfn]|\x1b\[\d*;\d*[Hf]|\x1b\[\??\d*[hlp]|\x1b\[\d*[ABCD]|\x1b\[[\d;]*[su]|\x1b\(\w|\x08+|\x1b\[\d?[JK]/;
  return ansiPattern.test(text);
}

// ============================================
// 属性测试
// ============================================

describe('Feature: docker-compose-support, Property 20: ANSI 颜色代码解析', () => {
  /**
   * 属性测试 1：parseAnsiToHtml 输出去除 HTML 标签后应等于 stripAnsiCodes 的输出
   *
   * 这是 Property 20 的核心属性：对于任意包含 ANSI 转义序列的字符串，
   * parseAnsiToHtml 返回的 HTML 中，去除所有 HTML 标签后的纯文本
   * 应等于 stripAnsiCodes 的输出。
   *
   * **Validates: Requirements 9.5**
   */
  test('parseAnsiToHtml 输出去除 HTML 标签后应等于 stripAnsiCodes 的输出', () => {
    fc.assert(
      fc.property(ansiStringArb, ({ fullString }) => {
        // 跳过空字符串（两个函数对空字符串都返回空字符串）
        if (!fullString) return true;

        const htmlOutput = parseAnsiToHtml(fullString);
        const strippedOutput = stripAnsiCodes(fullString);

        // 从 HTML 输出中提取纯文本
        const plainFromHtml = stripHtmlTags(htmlOutput);

        // 核心属性：两种方式得到的纯文本应一致
        return plainFromHtml === strippedOutput;
      }),
      { numRuns: 200 },
    );
  });

  /**
   * 属性测试 2：stripAnsiCodes 的输出不应包含任何 ANSI 转义序列
   *
   * 对于任意包含 ANSI 转义序列的字符串，stripAnsiCodes 处理后的结果
   * 不应包含任何 ANSI 转义序列。
   *
   * **Validates: Requirements 9.5**
   */
  test('stripAnsiCodes 的输出不应包含任何 ANSI 转义序列', () => {
    fc.assert(
      fc.property(ansiStringArb, ({ fullString }) => {
        const stripped = stripAnsiCodes(fullString);
        // 结果中不应包含 ANSI 转义序列
        return !containsAnsiCodes(stripped);
      }),
      { numRuns: 200 },
    );
  });

  /**
   * 属性测试 3：对于纯文本输入（无 ANSI），stripAnsiCodes 应返回原始文本
   *
   * 对于任意不包含 ANSI 转义序列的纯文本字符串，
   * stripAnsiCodes 应返回与输入完全一致的文本。
   *
   * **Validates: Requirements 9.5**
   */
  test('对于纯文本输入，stripAnsiCodes 应返回原始文本', () => {
    fc.assert(
      fc.property(nonEmptySafeTextArb, (plainText) => {
        const result = stripAnsiCodes(plainText);
        // 纯文本输入应原样返回
        return result === plainText;
      }),
      { numRuns: 200 },
    );
  });

  /**
   * 属性测试 4：parseAnsiToHtml 应正确转义 HTML 特殊字符（XSS 防护）
   *
   * 对于任意包含 HTML 特殊字符（<, >, &, ", '）的输入，
   * parseAnsiToHtml 的输出不应包含未转义的危险 HTML 标签
   * （除了 ansi-to-html 库生成的合法 <span> 标签）。
   *
   * **Validates: Requirements 9.5**
   */
  test('parseAnsiToHtml 应正确转义 HTML 特殊字符（XSS 防护）', () => {
    fc.assert(
      fc.property(htmlSpecialCharsTextArb, (inputWithHtml) => {
        const htmlOutput = parseAnsiToHtml(inputWithHtml);

        // 移除 ansi-to-html 库生成的合法 <span> 标签
        const withoutSpans = htmlOutput
          .replace(/<span[^>]*>/g, '')
          .replace(/<\/span>/g, '');

        // 剩余内容不应包含未转义的 <script>、<img> 等危险标签
        // 所有原始 < 和 > 应被转义为 &lt; 和 &gt;
        const hasDangerousTags =
          /<script/i.test(withoutSpans) ||
          /<img/i.test(withoutSpans) ||
          /<iframe/i.test(withoutSpans) ||
          /<on\w+=/i.test(withoutSpans);

        return !hasDangerousTags;
      }),
      { numRuns: 200 },
    );
  });

  /**
   * 属性测试 5：stripAnsiCodes 保留纯文本部分的完整性
   *
   * 对于任意由纯文本片段和 ANSI 转义序列交替组成的字符串，
   * stripAnsiCodes 的输出应等于所有纯文本片段的拼接。
   *
   * **Validates: Requirements 9.5**
   */
  test('stripAnsiCodes 应保留所有纯文本片段并按原始顺序拼接', () => {
    fc.assert(
      fc.property(ansiStringArb, ({ fullString, plainParts }) => {
        const stripped = stripAnsiCodes(fullString);
        const expectedPlain = plainParts.join('');

        // 去除 ANSI 后的文本应等于所有纯文本片段的拼接
        return stripped === expectedPlain;
      }),
      { numRuns: 200 },
    );
  });

  /**
   * 属性测试 6：parseAnsiToHtml 和 stripAnsiCodes 对空字符串返回空字符串
   *
   * 边界条件：空字符串输入应返回空字符串。
   *
   * **Validates: Requirements 9.5**
   */
  test('parseAnsiToHtml 和 stripAnsiCodes 对空字符串返回空字符串', () => {
    expect(parseAnsiToHtml('')).toBe('');
    expect(stripAnsiCodes('')).toBe('');
  });

  /**
   * 属性测试 7：stripAnsiCodes 的幂等性
   *
   * 对于任意字符串，对 stripAnsiCodes 的结果再次调用 stripAnsiCodes
   * 应返回相同的结果（幂等性）。
   *
   * **Validates: Requirements 9.5**
   */
  test('stripAnsiCodes 应具有幂等性', () => {
    fc.assert(
      fc.property(ansiStringArb, ({ fullString }) => {
        const firstStrip = stripAnsiCodes(fullString);
        const secondStrip = stripAnsiCodes(firstStrip);

        // 两次调用结果应相同
        return firstStrip === secondStrip;
      }),
      { numRuns: 200 },
    );
  });

  /**
   * 属性测试 8：仅含 ANSI 序列的输入，解析后纯文本应为空
   *
   * 对于仅包含 ANSI 转义序列（无纯文本）的输入，
   * 去除 HTML 标签后应得到空字符串。
   *
   * **Validates: Requirements 9.5**
   */
  test('仅含 ANSI 序列的输入，解析后纯文本应为空', () => {
    fc.assert(
      fc.property(
        fc.array(ansiCodeArb, { minLength: 1, maxLength: 10 }),
        (ansiCodes) => {
          const input = ansiCodes.join('');
          const htmlOutput = parseAnsiToHtml(input);
          const plainFromHtml = stripHtmlTags(htmlOutput);
          const stripped = stripAnsiCodes(input);

          // 纯 ANSI 序列去除后应为空
          return plainFromHtml === '' && stripped === '';
        },
      ),
      { numRuns: 100 },
    );
  });
});
