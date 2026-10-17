/**
 * 设置验证工具函数属性测试
 * 
 * 使用 fast-check 进行属性测试，验证设置验证工具函数的正确性属性。
 * 
 * Feature: page-optimization
 * 
 * 测试的属性：
 * - 属性 7: 数值输入验证
 * - 属性 8: 范围输入验证
 * - 属性 9: SMTP 端口验证
 * - 属性 10: 邮箱格式验证
 * - 属性 11: 人物合并请求验证
 * 
 * @module settings-validation.property.test
 * @see 需求 9.3, 9.4, 10.1, 10.2, 10.3, 11.2, 11.3, 1.5
 */

import * as fc from 'fast-check';
import {
  validatePositiveNumber,
  validateRange,
  validateSMTPPort,
  validateEmail,
  validateMergeRequest,
  VALIDATION_RULES,
  SMTP_PORT_RANGE,
  MIN_MERGE_PERSON_IDS,
  type RangeRule,
  type MergePersonsRequest,
} from '@/lib/settings-validation';

// ============================================================================
// 辅助生成器
// ============================================================================

/**
 * 生成有效的正数（整数或小数）
 */
const validPositiveNumberArb = fc.oneof(
  // 正整数
  fc.integer({ min: 1, max: 1000000 }),
  // 正小数
  fc.double({ min: 0.001, max: 1000000, noNaN: true, noDefaultInfinity: true }).filter(n => n > 0)
);

/**
 * 生成有效的正数字符串
 */
const validPositiveNumberStringArb = validPositiveNumberArb.map(n => n.toString());

/**
 * 生成无效的数值输入（非正数）
 * 
 * 注意：parseFloat 会解析字符串开头的数字部分，如 "100%" 会被解析为 100
 * 因此我们只包含真正无法解析为有效正数的输入
 */
const invalidPositiveNumberArb = fc.oneof(
  // 零
  fc.constant(0),
  // 负数
  fc.integer({ min: -1000000, max: -1 }),
  fc.double({ min: -1000000, max: -0.001, noNaN: true, noDefaultInfinity: true }),
  // NaN 字符串（parseFloat 返回 NaN）
  fc.constantFrom('NaN', 'nan', 'NAN'),
  // 非数字字符串（parseFloat 返回 NaN）
  fc.constantFrom('abc', 'not-a-number', '', 'hello world'),
  // 空白字符串
  fc.array(fc.constant(' '), { minLength: 1, maxLength: 5 }).map(arr => arr.join('')),
  // 以非数字开头的字符串
  fc.constantFrom('$100', 'GB100', '#123', '@456')
);

/**
 * 生成有效的整数（用于范围验证）
 */
const validIntegerArb = fc.integer({ min: 1, max: 100000 });

/**
 * 生成有效的整数字符串
 */
const _validIntegerStringArb = validIntegerArb.map(n => n.toString());

/**
 * 生成无效的整数输入（非整数）
 */
const invalidIntegerArb = fc.oneof(
  // 小数
  fc.double({ min: 0.1, max: 100, noNaN: true, noDefaultInfinity: true }).filter(n => !Number.isInteger(n)).map(n => n.toString()),
  // 非数字字符串
  fc.constantFrom('abc', 'not-a-number', '', '1.5', '2.7', '3.14159'),
  // 空白字符串
  fc.array(fc.constant(' '), { minLength: 1, maxLength: 5 }).map(arr => arr.join(''))
);

/**
 * 生成有效的 SMTP 端口（1-65535）
 */
const validSMTPPortArb = fc.integer({ min: 1, max: 65535 });

/**
 * 生成有效的 SMTP 端口字符串
 */
const validSMTPPortStringArb = validSMTPPortArb.map(n => n.toString());

/**
 * 生成无效的 SMTP 端口
 */
const invalidSMTPPortArb = fc.oneof(
  // 超出范围
  fc.integer({ min: 65536, max: 100000 }),
  fc.integer({ min: -1000, max: 0 }),
  // 非整数
  fc.constantFrom('587.5', '25.1', '1.5'),
  // 非数字
  fc.constantFrom('abc', 'port', '', 'smtp')
);

/**
 * 生成有效的邮箱地址
 */
const validEmailArb = fc.tuple(
  // 本地部分（@ 前面）
  fc.string({ minLength: 1, maxLength: 20 }).filter(s => s.trim().length > 0 && !s.includes('@') && !s.includes(' ')),
  // 域名部分（@ 后面，点号前）
  fc.string({ minLength: 1, maxLength: 15 }).filter(s => s.trim().length > 0 && !s.includes('@') && !s.includes('.') && !s.includes(' ')),
  // 顶级域名
  fc.constantFrom('com', 'org', 'net', 'cn', 'co.jp', 'io', 'dev')
).map(([local, domain, tld]) => `${local}@${domain}.${tld}`);

/**
 * 生成常见的有效邮箱地址
 */
const commonValidEmailArb = fc.constantFrom(
  'user@example.com',
  'test.user@example.org',
  'admin@company.co.jp',
  'support@service.io',
  'info@domain.net',
  'user123@test.cn',
  'a@b.co'
);

/**
 * 生成无效的邮箱地址
 * 
 * 注意：基本的邮箱正则 /^[^\s@]+@[^\s@]+\.[^\s@]+$/ 会接受一些边缘情况
 * 如 "user.@example.com"，因为它符合基本格式要求
 */
const invalidEmailArb = fc.oneof(
  // 缺少 @
  fc.constantFrom('userexample.com', 'testuser', 'nodomain'),
  // 缺少域名部分
  fc.constantFrom('user@', '@example.com', '@'),
  // 缺少点号
  fc.constantFrom('user@examplecom', 'user@domain'),
  // 空字符串
  fc.constant(''),
  // 只有空白
  fc.array(fc.constant(' '), { minLength: 1, maxLength: 5 }).map(arr => arr.join('')),
  // 多个 @
  fc.constantFrom('user@@example.com', 'user@domain@com'),
  // 点号后没有字符
  fc.constantFrom('user@example.', 'user@domain.')
);

/**
 * 生成有效的人物 ID
 */
const validPersonIdArb = fc.uuid();

/**
 * 生成有效的人物合并请求（至少 2 个不同的 ID）
 */
const validMergeRequestArb: fc.Arbitrary<MergePersonsRequest> = fc.tuple(
  fc.array(validPersonIdArb, { minLength: 2, maxLength: 10 }),
  fc.option(fc.string({ minLength: 1, maxLength: 50 }), { nil: undefined })
).map(([personIds, name]) => ({
  personIds: [...new Set(personIds)].slice(0, Math.max(2, personIds.length)), // 确保至少 2 个不同的 ID
  name,
})).filter(req => new Set(req.personIds).size >= 2);

/**
 * 生成无效的人物合并请求（少于 2 个不同的 ID）
 */
const invalidMergeRequestArb: fc.Arbitrary<MergePersonsRequest> = fc.oneof(
  // 空数组
  fc.constant({ personIds: [] as string[] }),
  // 只有一个 ID
  fc.tuple(validPersonIdArb).map(([id]) => ({ personIds: [id] })),
  // 重复的 ID（实际只有一个不同的 ID）
  fc.tuple(validPersonIdArb, fc.integer({ min: 2, max: 5 })).map(([id, count]) => ({
    personIds: Array(count).fill(id) as string[],
  }))
);

// ============================================================================
// 属性 7：数值输入验证
// Feature: page-optimization, Property 7: 数值输入验证
// ============================================================================

describe('Feature: page-optimization, Property 7: 数值输入验证', () => {
  /**
   * 属性测试：有效的正数应通过验证
   * 
   * 对于任意有效的正数输入，验证应该通过。
   * 
   * **Validates: Requirements 9.3, 9.4**
   */
  test('有效的正数应通过验证', () => {
    fc.assert(
      fc.property(validPositiveNumberArb, (value) => {
        const result = validatePositiveNumber(value);
        return result.valid === true && result.error === undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：有效的正数字符串应通过验证
   * 
   * 对于任意有效的正数字符串输入，验证应该通过。
   * 
   * **Validates: Requirements 9.3, 9.4**
   */
  test('有效的正数字符串应通过验证', () => {
    fc.assert(
      fc.property(validPositiveNumberStringArb, (value) => {
        const result = validatePositiveNumber(value);
        return result.valid === true && result.error === undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：零和负数应验证失败
   * 
   * 对于零或负数输入，验证应该失败。
   * 
   * **Validates: Requirements 9.3, 9.4**
   */
  test('零和负数应验证失败', () => {
    fc.assert(
      fc.property(
        fc.oneof(
          fc.constant(0),
          fc.integer({ min: -1000000, max: -1 }),
          fc.double({ min: -1000000, max: -0.001, noNaN: true, noDefaultInfinity: true })
        ),
        (value) => {
          const result = validatePositiveNumber(value);
          return result.valid === false && result.error !== undefined;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：无效输入应返回验证失败结果
   * 
   * 对于无效的输入（非数字字符串、NaN、Infinity 等），验证应该失败。
   * 
   * **Validates: Requirements 9.3, 9.4**
   */
  test('无效输入应返回验证失败结果', () => {
    fc.assert(
      fc.property(invalidPositiveNumberArb, (value) => {
        const result = validatePositiveNumber(value);
        return result.valid === false && result.error !== undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：带有字段名称的验证应在错误消息中包含字段名称
   * 
   * **Validates: Requirements 9.3, 9.4**
   */
  test('带有字段名称的验证应在错误消息中包含字段名称', () => {
    const fieldNames = ['存储配额', '文件大小', '配额限制'];
    
    fc.assert(
      fc.property(
        fc.constantFrom(...fieldNames),
        invalidPositiveNumberArb,
        (fieldName, value) => {
          const result = validatePositiveNumber(value, fieldName);
          return result.valid === false && result.error !== undefined && result.error.includes(fieldName);
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：验证函数应该是确定性的
   * 
   * 对于相同的输入，多次调用应该返回相同的结果。
   * 
   * **Validates: Requirements 9.3, 9.4**
   */
  test('验证函数应该是确定性的', () => {
    fc.assert(
      fc.property(
        fc.oneof(validPositiveNumberArb, validPositiveNumberStringArb),
        (value) => {
          const result1 = validatePositiveNumber(value);
          const result2 = validatePositiveNumber(value);
          return result1.valid === result2.valid && result1.error === result2.error;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：边界值测试
   * 
   * **Validates: Requirements 9.3, 9.4**
   */
  test('边界值应正确处理', () => {
    // 最小正数
    expect(validatePositiveNumber(0.001).valid).toBe(true);
    expect(validatePositiveNumber('0.001').valid).toBe(true);
    
    // 零
    expect(validatePositiveNumber(0).valid).toBe(false);
    expect(validatePositiveNumber('0').valid).toBe(false);
    
    // 负数边界
    expect(validatePositiveNumber(-0.001).valid).toBe(false);
    expect(validatePositiveNumber('-0.001').valid).toBe(false);
    
    // 大数
    expect(validatePositiveNumber(1000000).valid).toBe(true);
    expect(validatePositiveNumber('1000000').valid).toBe(true);
  });

  /**
   * 属性测试：数字类型和字符串类型输入应产生相同的验证结果
   * 
   * **Validates: Requirements 9.3, 9.4**
   */
  test('数字类型和字符串类型输入应产生相同的验证结果', () => {
    fc.assert(
      fc.property(validPositiveNumberArb, (value) => {
        const resultNumber = validatePositiveNumber(value);
        const resultString = validatePositiveNumber(value.toString());
        return resultNumber.valid === resultString.valid;
      }),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// 属性 8：范围输入验证
// Feature: page-optimization, Property 8: 范围输入验证
// ============================================================================

describe('Feature: page-optimization, Property 8: 范围输入验证', () => {
  /**
   * 属性测试：在范围内的有效整数应通过验证
   * 
   * 对于任意在指定范围内的有效整数，验证应该通过。
   * 
   * **Validates: Requirements 10.1, 10.2, 10.3**
   */
  test('在范围内的有效整数应通过验证', () => {
    // 测试 maxLoginAttempts 范围 (1-20)
    fc.assert(
      fc.property(fc.integer({ min: 1, max: 20 }), (value) => {
        const result = validateRange(value, VALIDATION_RULES.maxLoginAttempts);
        return result.valid === true && result.error === undefined;
      }),
      { numRuns: 100 }
    );

    // 测试 lockoutDuration 范围 (1-1440)
    fc.assert(
      fc.property(fc.integer({ min: 1, max: 1440 }), (value) => {
        const result = validateRange(value, VALIDATION_RULES.lockoutDuration);
        return result.valid === true && result.error === undefined;
      }),
      { numRuns: 100 }
    );

    // 测试 sessionTimeout 范围 (5-10080)
    fc.assert(
      fc.property(fc.integer({ min: 5, max: 10080 }), (value) => {
        const result = validateRange(value, VALIDATION_RULES.sessionTimeout);
        return result.valid === true && result.error === undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：在范围内的有效整数字符串应通过验证
   * 
   * **Validates: Requirements 10.1, 10.2, 10.3**
   */
  test('在范围内的有效整数字符串应通过验证', () => {
    fc.assert(
      fc.property(fc.integer({ min: 1, max: 20 }), (value) => {
        const result = validateRange(value.toString(), VALIDATION_RULES.maxLoginAttempts);
        return result.valid === true && result.error === undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：超出范围的输入应返回包含范围信息的验证失败结果
   * 
   * 对于超出指定范围的输入，验证应该失败并返回包含范围信息的错误消息。
   * 
   * **Validates: Requirements 10.1, 10.2, 10.3**
   */
  test('超出范围的输入应返回包含范围信息的验证失败结果', () => {
    // 测试超出 maxLoginAttempts 范围
    fc.assert(
      fc.property(
        fc.oneof(
          fc.integer({ min: -100, max: 0 }),  // 低于下限
          fc.integer({ min: 21, max: 1000 })  // 高于上限
        ),
        (value) => {
          const result = validateRange(value, VALIDATION_RULES.maxLoginAttempts);
          return (
            result.valid === false &&
            result.error !== undefined &&
            result.error.includes('1') &&
            result.error.includes('20')
          );
        }
      ),
      { numRuns: 100 }
    );

    // 测试超出 lockoutDuration 范围
    fc.assert(
      fc.property(
        fc.oneof(
          fc.integer({ min: -100, max: 0 }),    // 低于下限
          fc.integer({ min: 1441, max: 10000 }) // 高于上限
        ),
        (value) => {
          const result = validateRange(value, VALIDATION_RULES.lockoutDuration);
          return (
            result.valid === false &&
            result.error !== undefined &&
            result.error.includes('1') &&
            result.error.includes('1440')
          );
        }
      ),
      { numRuns: 100 }
    );

    // 测试超出 sessionTimeout 范围
    fc.assert(
      fc.property(
        fc.oneof(
          fc.integer({ min: -100, max: 4 }),      // 低于下限
          fc.integer({ min: 10081, max: 100000 }) // 高于上限
        ),
        (value) => {
          const result = validateRange(value, VALIDATION_RULES.sessionTimeout);
          return (
            result.valid === false &&
            result.error !== undefined &&
            result.error.includes('5') &&
            result.error.includes('10080')
          );
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：非整数输入应验证失败
   * 
   * 对于小数或非数字输入，验证应该失败。
   * 
   * **Validates: Requirements 10.1, 10.2, 10.3**
   */
  test('非整数输入应验证失败', () => {
    fc.assert(
      fc.property(invalidIntegerArb, (value) => {
        const result = validateRange(value, VALIDATION_RULES.maxLoginAttempts);
        return result.valid === false && result.error !== undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：小数应验证失败
   * 
   * **Validates: Requirements 10.1, 10.2, 10.3**
   */
  test('小数应验证失败', () => {
    fc.assert(
      fc.property(
        fc.double({ min: 1.1, max: 19.9, noNaN: true, noDefaultInfinity: true }).filter(n => !Number.isInteger(n)),
        (value) => {
          const result = validateRange(value, VALIDATION_RULES.maxLoginAttempts);
          return result.valid === false && result.error !== undefined && result.error.includes('整数');
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：边界值测试 - 各安全设置字段
   * 
   * **Validates: Requirements 10.1, 10.2, 10.3**
   */
  test('边界值应正确处理', () => {
    // maxLoginAttempts 边界 (1-20)
    expect(validateRange(1, VALIDATION_RULES.maxLoginAttempts).valid).toBe(true);
    expect(validateRange(20, VALIDATION_RULES.maxLoginAttempts).valid).toBe(true);
    expect(validateRange(0, VALIDATION_RULES.maxLoginAttempts).valid).toBe(false);
    expect(validateRange(21, VALIDATION_RULES.maxLoginAttempts).valid).toBe(false);

    // lockoutDuration 边界 (1-1440)
    expect(validateRange(1, VALIDATION_RULES.lockoutDuration).valid).toBe(true);
    expect(validateRange(1440, VALIDATION_RULES.lockoutDuration).valid).toBe(true);
    expect(validateRange(0, VALIDATION_RULES.lockoutDuration).valid).toBe(false);
    expect(validateRange(1441, VALIDATION_RULES.lockoutDuration).valid).toBe(false);

    // sessionTimeout 边界 (5-10080)
    expect(validateRange(5, VALIDATION_RULES.sessionTimeout).valid).toBe(true);
    expect(validateRange(10080, VALIDATION_RULES.sessionTimeout).valid).toBe(true);
    expect(validateRange(4, VALIDATION_RULES.sessionTimeout).valid).toBe(false);
    expect(validateRange(10081, VALIDATION_RULES.sessionTimeout).valid).toBe(false);
  });

  /**
   * 属性测试：验证函数应该是确定性的
   * 
   * **Validates: Requirements 10.1, 10.2, 10.3**
   */
  test('验证函数应该是确定性的', () => {
    fc.assert(
      fc.property(validIntegerArb, (value) => {
        const rule = VALIDATION_RULES.maxLoginAttempts;
        const result1 = validateRange(value, rule);
        const result2 = validateRange(value, rule);
        return result1.valid === result2.valid && result1.error === result2.error;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：数字类型和字符串类型输入应产生相同的验证结果
   * 
   * **Validates: Requirements 10.1, 10.2, 10.3**
   */
  test('数字类型和字符串类型输入应产生相同的验证结果', () => {
    fc.assert(
      fc.property(fc.integer({ min: -100, max: 100 }), (value) => {
        const rule = VALIDATION_RULES.maxLoginAttempts;
        const resultNumber = validateRange(value, rule);
        const resultString = validateRange(value.toString(), rule);
        return resultNumber.valid === resultString.valid;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：任意有效范围规则应正确验证
   * 
   * **Validates: Requirements 10.1, 10.2, 10.3**
   */
  test('任意有效范围规则应正确验证', () => {
    fc.assert(
      fc.property(
        fc.integer({ min: 0, max: 100 }),  // min
        fc.integer({ min: 0, max: 100 }),  // max
        fc.integer({ min: -50, max: 150 }), // value
        (min, max, value) => {
          // 确保 min <= max
          const rule: RangeRule = { min: Math.min(min, max), max: Math.max(min, max) };
          const result = validateRange(value, rule);
          
          const isInRange = value >= rule.min && value <= rule.max;
          return result.valid === isInRange;
        }
      ),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// 属性 9：SMTP 端口验证
// Feature: page-optimization, Property 9: SMTP 端口验证
// ============================================================================

describe('Feature: page-optimization, Property 9: SMTP 端口验证', () => {
  /**
   * 属性测试：有效的 SMTP 端口（1-65535）应通过验证
   * 
   * 对于任意 1-65535 范围内的有效整数，验证应该通过。
   * 
   * **Validates: Requirements 11.2**
   */
  test('有效的 SMTP 端口（1-65535）应通过验证', () => {
    fc.assert(
      fc.property(validSMTPPortArb, (port) => {
        const result = validateSMTPPort(port);
        return result.valid === true && result.error === undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：有效的 SMTP 端口字符串应通过验证
   * 
   * **Validates: Requirements 11.2**
   */
  test('有效的 SMTP 端口字符串应通过验证', () => {
    fc.assert(
      fc.property(validSMTPPortStringArb, (port) => {
        const result = validateSMTPPort(port);
        return result.valid === true && result.error === undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：超出范围的端口应验证失败
   * 
   * 对于超出 1-65535 范围的端口，验证应该失败。
   * 
   * **Validates: Requirements 11.2**
   */
  test('超出范围的端口应验证失败', () => {
    fc.assert(
      fc.property(
        fc.oneof(
          fc.integer({ min: -1000, max: 0 }),      // 低于下限
          fc.integer({ min: 65536, max: 100000 })  // 高于上限
        ),
        (port) => {
          const result = validateSMTPPort(port);
          return (
            result.valid === false &&
            result.error !== undefined &&
            result.error.includes('1') &&
            result.error.includes('65535')
          );
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：非整数端口应验证失败
   * 
   * **Validates: Requirements 11.2**
   */
  test('非整数端口应验证失败', () => {
    fc.assert(
      fc.property(
        fc.double({ min: 1.1, max: 65534.9, noNaN: true, noDefaultInfinity: true }).filter(n => !Number.isInteger(n)),
        (port) => {
          const result = validateSMTPPort(port);
          return result.valid === false && result.error !== undefined;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：无效的端口输入应验证失败
   * 
   * **Validates: Requirements 11.2**
   */
  test('无效的端口输入应验证失败', () => {
    fc.assert(
      fc.property(invalidSMTPPortArb, (port) => {
        const result = validateSMTPPort(port);
        return result.valid === false && result.error !== undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：边界值测试
   * 
   * **Validates: Requirements 11.2**
   */
  test('边界值应正确处理', () => {
    // 最小有效端口
    expect(validateSMTPPort(1).valid).toBe(true);
    expect(validateSMTPPort('1').valid).toBe(true);
    
    // 最大有效端口
    expect(validateSMTPPort(65535).valid).toBe(true);
    expect(validateSMTPPort('65535').valid).toBe(true);
    
    // 边界外
    expect(validateSMTPPort(0).valid).toBe(false);
    expect(validateSMTPPort(65536).valid).toBe(false);
    expect(validateSMTPPort(-1).valid).toBe(false);
  });

  /**
   * 属性测试：常用 SMTP 端口应通过验证
   * 
   * **Validates: Requirements 11.2**
   */
  test('常用 SMTP 端口应通过验证', () => {
    const commonPorts = [25, 465, 587, 2525];
    
    for (const port of commonPorts) {
      expect(validateSMTPPort(port).valid).toBe(true);
      expect(validateSMTPPort(port.toString()).valid).toBe(true);
    }
  });

  /**
   * 属性测试：验证函数应该是确定性的
   * 
   * **Validates: Requirements 11.2**
   */
  test('验证函数应该是确定性的', () => {
    fc.assert(
      fc.property(validSMTPPortArb, (port) => {
        const result1 = validateSMTPPort(port);
        const result2 = validateSMTPPort(port);
        return result1.valid === result2.valid && result1.error === result2.error;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：数字类型和字符串类型输入应产生相同的验证结果
   * 
   * **Validates: Requirements 11.2**
   */
  test('数字类型和字符串类型输入应产生相同的验证结果', () => {
    fc.assert(
      fc.property(fc.integer({ min: -1000, max: 70000 }), (port) => {
        const resultNumber = validateSMTPPort(port);
        const resultString = validateSMTPPort(port.toString());
        return resultNumber.valid === resultString.valid;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：SMTP_PORT_RANGE 常量应正确定义
   * 
   * **Validates: Requirements 11.2**
   */
  test('SMTP_PORT_RANGE 常量应正确定义', () => {
    expect(SMTP_PORT_RANGE.min).toBe(1);
    expect(SMTP_PORT_RANGE.max).toBe(65535);
  });
});


// ============================================================================
// 属性 10：邮箱格式验证
// Feature: page-optimization, Property 10: 邮箱格式验证
// ============================================================================

describe('Feature: page-optimization, Property 10: 邮箱格式验证', () => {
  /**
   * 属性测试：有效的邮箱地址应通过验证
   * 
   * 对于任意符合基本邮箱格式规则的邮箱地址，验证应该通过。
   * 
   * **Validates: Requirements 11.3**
   */
  test('有效的邮箱地址应通过验证', () => {
    fc.assert(
      fc.property(commonValidEmailArb, (email) => {
        const result = validateEmail(email);
        return result.valid === true && result.error === undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：生成的有效邮箱地址应通过验证
   * 
   * **Validates: Requirements 11.3**
   */
  test('生成的有效邮箱地址应通过验证', () => {
    fc.assert(
      fc.property(validEmailArb, (email) => {
        const result = validateEmail(email);
        return result.valid === true && result.error === undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：无效的邮箱地址应验证失败
   * 
   * 对于不符合基本邮箱格式规则的邮箱地址，验证应该失败。
   * 
   * **Validates: Requirements 11.3**
   */
  test('无效的邮箱地址应验证失败', () => {
    fc.assert(
      fc.property(invalidEmailArb, (email) => {
        const result = validateEmail(email);
        return result.valid === false && result.error !== undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：邮箱必须包含 @ 符号
   * 
   * **Validates: Requirements 11.3**
   */
  test('邮箱必须包含 @ 符号', () => {
    fc.assert(
      fc.property(
        fc.string({ minLength: 1, maxLength: 50 }).filter(s => !s.includes('@')),
        (email) => {
          const result = validateEmail(email);
          return result.valid === false;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：@ 前后都必须有字符
   * 
   * **Validates: Requirements 11.3**
   */
  test('@ 前后都必须有字符', () => {
    // @ 前面没有字符
    expect(validateEmail('@example.com').valid).toBe(false);
    
    // @ 后面没有字符
    expect(validateEmail('user@').valid).toBe(false);
    
    // 只有 @
    expect(validateEmail('@').valid).toBe(false);
  });

  /**
   * 属性测试：域名部分必须包含点号
   * 
   * **Validates: Requirements 11.3**
   */
  test('域名部分必须包含点号', () => {
    fc.assert(
      fc.property(
        fc.tuple(
          fc.string({ minLength: 1, maxLength: 20 }).filter(s => s.trim().length > 0 && !s.includes('@') && !s.includes(' ')),
          fc.string({ minLength: 1, maxLength: 20 }).filter(s => s.trim().length > 0 && !s.includes('@') && !s.includes('.') && !s.includes(' '))
        ),
        ([local, domain]) => {
          const email = `${local}@${domain}`; // 没有点号
          const result = validateEmail(email);
          return result.valid === false;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：空字符串应验证失败
   * 
   * **Validates: Requirements 11.3**
   */
  test('空字符串应验证失败', () => {
    expect(validateEmail('').valid).toBe(false);
    expect(validateEmail('   ').valid).toBe(false);
    expect(validateEmail('\t').valid).toBe(false);
    expect(validateEmail('\n').valid).toBe(false);
  });

  /**
   * 属性测试：验证函数应该是确定性的
   * 
   * **Validates: Requirements 11.3**
   */
  test('验证函数应该是确定性的', () => {
    fc.assert(
      fc.property(commonValidEmailArb, (email) => {
        const result1 = validateEmail(email);
        const result2 = validateEmail(email);
        return result1.valid === result2.valid && result1.error === result2.error;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：邮箱前后的空白应被处理
   * 
   * **Validates: Requirements 11.3**
   */
  test('邮箱前后的空白应被处理', () => {
    fc.assert(
      fc.property(
        commonValidEmailArb,
        fc.array(fc.constant(' '), { minLength: 0, maxLength: 3 }),
        fc.array(fc.constant(' '), { minLength: 0, maxLength: 3 }),
        (email, prefixSpaces, suffixSpaces) => {
          const emailWithSpaces = prefixSpaces.join('') + email + suffixSpaces.join('');
          const result = validateEmail(emailWithSpaces);
          // 有效邮箱加上前后空白仍应通过验证
          return result.valid === true;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：常见有效邮箱格式测试
   * 
   * **Validates: Requirements 11.3**
   */
  test('常见有效邮箱格式应通过验证', () => {
    const validEmails = [
      'user@example.com',
      'user.name@example.com',
      'user+tag@example.com',
      'user123@example.org',
      'admin@company.co.jp',
      'support@service.io',
      'a@b.co',
      'test_user@domain.net',
    ];

    for (const email of validEmails) {
      expect(validateEmail(email).valid).toBe(true);
    }
  });

  /**
   * 属性测试：常见无效邮箱格式测试
   * 
   * **Validates: Requirements 11.3**
   */
  test('常见无效邮箱格式应验证失败', () => {
    const invalidEmails = [
      'userexample.com',     // 缺少 @
      'user@',               // 缺少域名
      '@example.com',        // 缺少本地部分
      'user@example',        // 缺少顶级域名
      'user@@example.com',   // 多个 @
      '',                    // 空字符串
      '   ',                 // 只有空白
    ];

    for (const email of invalidEmails) {
      expect(validateEmail(email).valid).toBe(false);
    }
  });
});


// ============================================================================
// 属性 11：人物合并请求验证
// Feature: page-optimization, Property 11: 人物合并请求验证
// ============================================================================

describe('Feature: page-optimization, Property 11: 人物合并请求验证', () => {
  /**
   * 属性测试：包含至少 2 个不同 ID 的请求应通过验证
   * 
   * 对于任意包含至少 2 个不同 ID 的人物合并请求，验证应该通过。
   * 
   * **Validates: Requirements 1.5**
   */
  test('包含至少 2 个不同 ID 的请求应通过验证', () => {
    fc.assert(
      fc.property(validMergeRequestArb, (request) => {
        const result = validateMergeRequest(request);
        return result.valid === true && result.error === undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：少于 2 个不同 ID 的请求应验证失败
   * 
   * 对于包含少于 2 个不同 ID 的人物合并请求，验证应该失败。
   * 
   * **Validates: Requirements 1.5**
   */
  test('少于 2 个不同 ID 的请求应验证失败', () => {
    fc.assert(
      fc.property(invalidMergeRequestArb, (request) => {
        const result = validateMergeRequest(request);
        return result.valid === false && result.error !== undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：空数组应验证失败
   * 
   * **Validates: Requirements 1.5**
   */
  test('空数组应验证失败', () => {
    const request: MergePersonsRequest = { personIds: [] };
    const result = validateMergeRequest(request);
    
    expect(result.valid).toBe(false);
    expect(result.error).toBeDefined();
  });

  /**
   * 属性测试：只有一个 ID 应验证失败
   * 
   * **Validates: Requirements 1.5**
   */
  test('只有一个 ID 应验证失败', () => {
    fc.assert(
      fc.property(validPersonIdArb, (id) => {
        const request: MergePersonsRequest = { personIds: [id] };
        const result = validateMergeRequest(request);
        return result.valid === false && result.error !== undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：重复的 ID 应被视为一个（去重后少于 2 个应失败）
   * 
   * **Validates: Requirements 1.5**
   */
  test('重复的 ID 应被视为一个', () => {
    fc.assert(
      fc.property(
        validPersonIdArb,
        fc.integer({ min: 2, max: 10 }),
        (id, count) => {
          const request: MergePersonsRequest = { personIds: Array(count).fill(id) };
          const result = validateMergeRequest(request);
          // 所有 ID 相同，去重后只有 1 个，应该失败
          return result.valid === false;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：包含空字符串 ID 应验证失败
   * 
   * **Validates: Requirements 1.5**
   */
  test('包含空字符串 ID 应验证失败', () => {
    fc.assert(
      fc.property(validPersonIdArb, (validId) => {
        const request: MergePersonsRequest = { personIds: [validId, ''] };
        const result = validateMergeRequest(request);
        return result.valid === false && result.error !== undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：包含只有空白的 ID 应验证失败
   * 
   * **Validates: Requirements 1.5**
   */
  test('包含只有空白的 ID 应验证失败', () => {
    fc.assert(
      fc.property(validPersonIdArb, (validId) => {
        const request: MergePersonsRequest = { personIds: [validId, '   '] };
        const result = validateMergeRequest(request);
        return result.valid === false && result.error !== undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：恰好 2 个不同 ID 应通过验证
   * 
   * **Validates: Requirements 1.5**
   */
  test('恰好 2 个不同 ID 应通过验证', () => {
    fc.assert(
      fc.property(
        validPersonIdArb,
        validPersonIdArb,
        (id1, id2) => {
          // 确保两个 ID 不同
          if (id1 === id2) {
            return true; // 跳过相同 ID 的情况
          }
          
          const request: MergePersonsRequest = { personIds: [id1, id2] };
          const result = validateMergeRequest(request);
          return result.valid === true;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：多于 2 个不同 ID 应通过验证
   * 
   * **Validates: Requirements 1.5**
   */
  test('多于 2 个不同 ID 应通过验证', () => {
    fc.assert(
      fc.property(
        fc.array(validPersonIdArb, { minLength: 3, maxLength: 10 }),
        (ids) => {
          // 确保至少有 2 个不同的 ID
          const uniqueIds = [...new Set(ids)];
          if (uniqueIds.length < 2) {
            return true; // 跳过不满足条件的情况
          }
          
          const request: MergePersonsRequest = { personIds: uniqueIds };
          const result = validateMergeRequest(request);
          return result.valid === true;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：验证函数应该是确定性的
   * 
   * **Validates: Requirements 1.5**
   */
  test('验证函数应该是确定性的', () => {
    fc.assert(
      fc.property(validMergeRequestArb, (request) => {
        const result1 = validateMergeRequest(request);
        const result2 = validateMergeRequest(request);
        return result1.valid === result2.valid && result1.error === result2.error;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：MIN_MERGE_PERSON_IDS 常量应正确定义
   * 
   * **Validates: Requirements 1.5**
   */
  test('MIN_MERGE_PERSON_IDS 常量应正确定义', () => {
    expect(MIN_MERGE_PERSON_IDS).toBe(2);
  });

  /**
   * 属性测试：带有名称的有效请求应通过验证
   * 
   * **Validates: Requirements 1.5**
   */
  test('带有名称的有效请求应通过验证', () => {
    fc.assert(
      fc.property(
        fc.array(validPersonIdArb, { minLength: 2, maxLength: 5 }),
        fc.string({ minLength: 1, maxLength: 50 }),
        (ids, name) => {
          const uniqueIds = [...new Set(ids)];
          if (uniqueIds.length < 2) {
            return true; // 跳过不满足条件的情况
          }
          
          const request: MergePersonsRequest = { personIds: uniqueIds, name };
          const result = validateMergeRequest(request);
          return result.valid === true;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：边界情况测试
   * 
   * **Validates: Requirements 1.5**
   */
  test('边界情况应正确处理', () => {
    // 恰好 2 个不同 ID
    expect(validateMergeRequest({ personIds: ['id1', 'id2'] }).valid).toBe(true);
    
    // 恰好 1 个 ID
    expect(validateMergeRequest({ personIds: ['id1'] }).valid).toBe(false);
    
    // 空数组
    expect(validateMergeRequest({ personIds: [] }).valid).toBe(false);
    
    // 2 个相同 ID
    expect(validateMergeRequest({ personIds: ['id1', 'id1'] }).valid).toBe(false);
    
    // 3 个 ID，其中 2 个相同
    expect(validateMergeRequest({ personIds: ['id1', 'id1', 'id2'] }).valid).toBe(true);
  });
});
