/**
 * 安全中心工具函数属性测试
 * 
 * 使用 fast-check 进行属性测试，验证安全中心工具函数的正确性属性。
 * 
 * Feature: page-optimization
 * 
 * 测试的属性：
 * - 属性 4: 安全评分到等级映射
 * - 属性 5: 防火墙规则验证
 * - 属性 6: 安全事件类型翻译完整性
 * 
 * @module security-utils.property.test
 * @see 需求 5.1, 6.3, 8.3
 */

import * as fc from 'fast-check';
import {
  getSecurityLevel,
  translateEventType,
  validateFirewallRule,
  isValidIPAddress,
  isValidCIDR,
  SECURITY_SCORE_THRESHOLDS,
  SECURITY_EVENT_TYPE_TRANSLATIONS,
  VALID_FIREWALL_RULE_TYPES,
} from '@/lib/security-utils';
import type { SecurityEventType, CreateFirewallRuleRequest, FirewallRuleType } from '@/types/security';

// ============================================================================
// 辅助生成器
// ============================================================================

/**
 * 所有安全事件类型枚举值
 */
const ALL_SECURITY_EVENT_TYPES: SecurityEventType[] = [
  'FailedLogin',
  'SuccessfulLogin',
  'PasswordChanged',
  'TwoFactorEnabled',
  'TwoFactorDisabled',
  'AccountLocked',
  'AccountUnlocked',
  'SuspiciousActivity',
  'IpBlocked',
  'SessionTerminated',
];

/**
 * 生成有效的安全评分（0-100）
 */
const validSecurityScoreArb = fc.integer({ min: 0, max: 100 });

/**
 * 生成扩展范围的安全评分（包括边界外的值，用于测试边界处理）
 */
const extendedSecurityScoreArb = fc.integer({ min: -50, max: 150 });

/**
 * 生成安全事件类型
 */
const securityEventTypeArb: fc.Arbitrary<SecurityEventType> = fc.constantFrom(...ALL_SECURITY_EVENT_TYPES);

/**
 * 生成有效的 IPv4 地址
 */
const validIPv4Arb = fc.tuple(
  fc.integer({ min: 0, max: 255 }),
  fc.integer({ min: 0, max: 255 }),
  fc.integer({ min: 0, max: 255 }),
  fc.integer({ min: 0, max: 255 })
).map(([a, b, c, d]) => `${a}.${b}.${c}.${d}`);

/**
 * 生成有效的 IP 地址（包括通配符）
 */
const validIPAddressArb = fc.oneof(
  validIPv4Arb,
  fc.constant('*')
);

/**
 * 生成无效的 IP 地址
 */
const invalidIPAddressArb = fc.oneof(
  // 超出范围的数字
  fc.tuple(
    fc.integer({ min: 256, max: 999 }),
    fc.integer({ min: 0, max: 255 }),
    fc.integer({ min: 0, max: 255 }),
    fc.integer({ min: 0, max: 255 })
  ).map(([a, b, c, d]) => `${a}.${b}.${c}.${d}`),
  // 不完整的 IP
  fc.tuple(
    fc.integer({ min: 0, max: 255 }),
    fc.integer({ min: 0, max: 255 }),
    fc.integer({ min: 0, max: 255 })
  ).map(([a, b, c]) => `${a}.${b}.${c}`),
  // 非数字字符
  fc.constantFrom('abc.def.ghi.jkl', 'not-an-ip', '192.168.1.x', ''),
  // 空字符串
  fc.constant(''),
  // 只有空白
  fc.array(fc.constant(' '), { minLength: 1, maxLength: 5 }).map(arr => arr.join(''))
);

/**
 * 生成有效的 CIDR 格式
 */
const validCIDRArb = fc.tuple(
  validIPv4Arb,
  fc.integer({ min: 0, max: 32 })
).map(([ip, prefix]) => `${ip}/${prefix}`);

/**
 * 生成无效的 CIDR 格式
 */
const invalidCIDRArb = fc.oneof(
  // 前缀长度超出范围
  fc.tuple(validIPv4Arb, fc.integer({ min: 33, max: 99 })).map(([ip, prefix]) => `${ip}/${prefix}`),
  // 缺少前缀长度
  validIPv4Arb,
  // 无效的 IP 部分
  fc.constantFrom('256.1.1.0/24', 'invalid/24', ''),
  // 空字符串
  fc.constant('')
);

/**
 * 生成有效的防火墙规则类型
 */
const validFirewallRuleTypeArb: fc.Arbitrary<FirewallRuleType> = fc.constantFrom('Allow', 'Block');

/**
 * 生成无效的防火墙规则类型
 */
const invalidFirewallRuleTypeArb = fc.constantFrom('allow', 'block', 'ALLOW', 'BLOCK', 'Deny', 'Permit', '', 'Invalid');

/**
 * 生成有效的规则名称
 */
const validRuleNameArb = fc.string({ minLength: 1, maxLength: 50 }).filter(s => s.trim().length > 0);

/**
 * 生成无效的规则名称
 */
const invalidRuleNameArb = fc.oneof(
  fc.constant(''),
  fc.array(fc.constant(' '), { minLength: 1, maxLength: 10 }).map(arr => arr.join('')),
  fc.array(fc.constant('\t'), { minLength: 1, maxLength: 5 }).map(arr => arr.join(''))
);

/**
 * 生成有效的防火墙规则创建请求
 */
const validFirewallRuleRequestArb: fc.Arbitrary<CreateFirewallRuleRequest> = fc.record({
  name: validRuleNameArb,
  type: validFirewallRuleTypeArb,
  ipAddress: validIPAddressArb,
  ipRange: fc.option(validCIDRArb, { nil: undefined }),
  description: fc.option(fc.string({ maxLength: 200 }), { nil: undefined }),
});

/**
 * 生成带有无效名称的防火墙规则请求
 */
const invalidNameFirewallRuleRequestArb: fc.Arbitrary<CreateFirewallRuleRequest> = fc.record({
  name: invalidRuleNameArb,
  type: validFirewallRuleTypeArb,
  ipAddress: validIPAddressArb,
  ipRange: fc.option(validCIDRArb, { nil: undefined }),
  description: fc.option(fc.string({ maxLength: 200 }), { nil: undefined }),
});

/**
 * 生成带有无效 IP 地址的防火墙规则请求
 */
const invalidIPFirewallRuleRequestArb: fc.Arbitrary<CreateFirewallRuleRequest> = fc.record({
  name: validRuleNameArb,
  type: validFirewallRuleTypeArb,
  ipAddress: invalidIPAddressArb,
  ipRange: fc.option(validCIDRArb, { nil: undefined }),
  description: fc.option(fc.string({ maxLength: 200 }), { nil: undefined }),
});

// ============================================================================
// 属性 4：安全评分到等级映射
// Feature: page-optimization, Property 4: 安全评分到等级映射
// ============================================================================

describe('Feature: page-optimization, Property 4: 安全评分到等级映射', () => {
  /**
   * 属性测试：80-100 分应映射到 "安全" (Safe) 等级
   * 
   * 对于任意 80-100 范围内的安全评分，应该映射到 "安全" 等级。
   * 
   * **Validates: Requirements 5.1**
   */
  test('80-100 分应映射到 "安全" (Safe) 等级', () => {
    fc.assert(
      fc.property(fc.integer({ min: 80, max: 100 }), (score) => {
        const result = getSecurityLevel(score);
        return result.level === 'safe' && result.label === '安全';
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：60-79 分应映射到 "良好" (Good) 等级
   * 
   * 对于任意 60-79 范围内的安全评分，应该映射到 "良好" 等级。
   * 
   * **Validates: Requirements 5.1**
   */
  test('60-79 分应映射到 "良好" (Good) 等级', () => {
    fc.assert(
      fc.property(fc.integer({ min: 60, max: 79 }), (score) => {
        const result = getSecurityLevel(score);
        return result.level === 'good' && result.label === '良好';
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：40-59 分应映射到 "一般" (Fair) 等级
   * 
   * 对于任意 40-59 范围内的安全评分，应该映射到 "一般" 等级。
   * 
   * **Validates: Requirements 5.1**
   */
  test('40-59 分应映射到 "一般" (Fair) 等级', () => {
    fc.assert(
      fc.property(fc.integer({ min: 40, max: 59 }), (score) => {
        const result = getSecurityLevel(score);
        return result.level === 'fair' && result.label === '一般';
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：0-39 分应映射到 "危险" (Danger) 等级
   * 
   * 对于任意 0-39 范围内的安全评分，应该映射到 "危险" 等级。
   * 
   * **Validates: Requirements 5.1**
   */
  test('0-39 分应映射到 "危险" (Danger) 等级', () => {
    fc.assert(
      fc.property(fc.integer({ min: 0, max: 39 }), (score) => {
        const result = getSecurityLevel(score);
        return result.level === 'danger' && result.label === '危险';
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：任意有效评分都应返回有效的等级信息
   * 
   * 对于任意 0-100 范围内的安全评分，返回的等级信息应该包含所有必要字段。
   * 
   * **Validates: Requirements 5.1**
   */
  test('任意有效评分都应返回有效的等级信息', () => {
    fc.assert(
      fc.property(validSecurityScoreArb, (score) => {
        const result = getSecurityLevel(score);
        
        // 验证返回对象包含所有必要字段
        return (
          typeof result.label === 'string' &&
          result.label.length > 0 &&
          ['safe', 'good', 'fair', 'danger'].includes(result.level) &&
          typeof result.color === 'string' &&
          typeof result.bgColor === 'string' &&
          typeof result.borderColor === 'string'
        );
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：边界值测试 - 阈值边界
   * 
   * 测试阈值边界处的映射是否正确。
   * 
   * **Validates: Requirements 5.1**
   */
  test('阈值边界处的映射应该正确', () => {
    // 测试 80 分边界（Safe 的下限）
    expect(getSecurityLevel(80).level).toBe('safe');
    expect(getSecurityLevel(79).level).toBe('good');
    
    // 测试 60 分边界（Good 的下限）
    expect(getSecurityLevel(60).level).toBe('good');
    expect(getSecurityLevel(59).level).toBe('fair');
    
    // 测试 40 分边界（Fair 的下限）
    expect(getSecurityLevel(40).level).toBe('fair');
    expect(getSecurityLevel(39).level).toBe('danger');
    
    // 测试极值
    expect(getSecurityLevel(100).level).toBe('safe');
    expect(getSecurityLevel(0).level).toBe('danger');
  });

  /**
   * 属性测试：超出范围的评分应被规范化
   * 
   * 对于超出 0-100 范围的评分，应该被规范化到有效范围内。
   * 
   * **Validates: Requirements 5.1**
   */
  test('超出范围的评分应被规范化', () => {
    fc.assert(
      fc.property(extendedSecurityScoreArb, (score) => {
        const result = getSecurityLevel(score);
        
        // 无论输入什么值，都应该返回有效的等级
        const validLevels = ['safe', 'good', 'fair', 'danger'];
        return validLevels.includes(result.level);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：负数评分应映射到 "危险" 等级
   * 
   * **Validates: Requirements 5.1**
   */
  test('负数评分应映射到 "危险" 等级', () => {
    fc.assert(
      fc.property(fc.integer({ min: -1000, max: -1 }), (score) => {
        const result = getSecurityLevel(score);
        return result.level === 'danger';
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：超过 100 的评分应映射到 "安全" 等级
   * 
   * **Validates: Requirements 5.1**
   */
  test('超过 100 的评分应映射到 "安全" 等级', () => {
    fc.assert(
      fc.property(fc.integer({ min: 101, max: 1000 }), (score) => {
        const result = getSecurityLevel(score);
        return result.level === 'safe';
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：映射函数应该是确定性的
   * 
   * 对于相同的输入，多次调用应该返回相同的结果。
   * 
   * **Validates: Requirements 5.1**
   */
  test('映射函数应该是确定性的', () => {
    fc.assert(
      fc.property(validSecurityScoreArb, (score) => {
        const result1 = getSecurityLevel(score);
        const result2 = getSecurityLevel(score);
        
        return (
          result1.level === result2.level &&
          result1.label === result2.label &&
          result1.color === result2.color
        );
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：评分越高，等级越好
   * 
   * 验证评分和等级之间的单调关系。
   * 
   * **Validates: Requirements 5.1**
   */
  test('评分越高，等级越好（单调性）', () => {
    const levelOrder = { danger: 0, fair: 1, good: 2, safe: 3 };
    
    fc.assert(
      fc.property(
        validSecurityScoreArb,
        validSecurityScoreArb,
        (score1, score2) => {
          const result1 = getSecurityLevel(score1);
          const result2 = getSecurityLevel(score2);
          
          const order1 = levelOrder[result1.level];
          const order2 = levelOrder[result2.level];
          
          // 如果 score1 <= score2，则 order1 <= order2
          if (score1 <= score2) {
            return order1 <= order2;
          } else {
            return order1 >= order2;
          }
        }
      ),
      { numRuns: 100 }
    );
  });
});

// ============================================================================
// 属性 5：防火墙规则验证
// Feature: page-optimization, Property 5: 防火墙规则验证
// ============================================================================

describe('Feature: page-optimization, Property 5: 防火墙规则验证', () => {
  /**
   * 属性测试：有效的防火墙规则应通过验证
   * 
   * 对于任意有效的防火墙规则创建请求，验证应该通过。
   * 
   * **Validates: Requirements 6.3**
   */
  test('有效的防火墙规则应通过验证', () => {
    fc.assert(
      fc.property(validFirewallRuleRequestArb, (rule) => {
        const result = validateFirewallRule(rule);
        return result.valid === true && Object.keys(result.errors).length === 0;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：规则名称不能为空
   * 
   * 如果规则名称为空或只有空白，验证应该失败。
   * 
   * **Validates: Requirements 6.3**
   */
  test('规则名称不能为空', () => {
    fc.assert(
      fc.property(invalidNameFirewallRuleRequestArb, (rule) => {
        const result = validateFirewallRule(rule);
        return result.valid === false && result.errors.name !== undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：IP 地址必须是有效的 IPv4 地址或通配符 "*"
   * 
   * 如果 IP 地址无效，验证应该失败。
   * 
   * **Validates: Requirements 6.3**
   */
  test('无效的 IP 地址应导致验证失败', () => {
    fc.assert(
      fc.property(invalidIPFirewallRuleRequestArb, (rule) => {
        const result = validateFirewallRule(rule);
        return result.valid === false && result.errors.ipAddress !== undefined;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：有效的 IPv4 地址应通过验证
   * 
   * **Validates: Requirements 6.3**
   */
  test('有效的 IPv4 地址应通过验证', () => {
    fc.assert(
      fc.property(validIPv4Arb, (ip) => {
        return isValidIPAddress(ip) === true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：通配符 "*" 应该是有效的 IP 地址
   * 
   * **Validates: Requirements 6.3**
   */
  test('通配符 "*" 应该是有效的 IP 地址', () => {
    expect(isValidIPAddress('*')).toBe(true);
  });

  /**
   * 属性测试：如果提供 IP 范围，必须是有效的 CIDR 格式
   * 
   * **Validates: Requirements 6.3**
   */
  test('有效的 CIDR 格式应通过验证', () => {
    fc.assert(
      fc.property(validCIDRArb, (cidr) => {
        return isValidCIDR(cidr) === true;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：无效的 CIDR 格式应验证失败
   * 
   * **Validates: Requirements 6.3**
   */
  test('无效的 CIDR 格式应验证失败', () => {
    fc.assert(
      fc.property(invalidCIDRArb, (cidr) => {
        return isValidCIDR(cidr) === false;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：规则类型必须是 "Allow" 或 "Block"
   * 
   * **Validates: Requirements 6.3**
   */
  test('有效的规则类型应通过验证', () => {
    fc.assert(
      fc.property(validFirewallRuleTypeArb, (type) => {
        return VALID_FIREWALL_RULE_TYPES.includes(type);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：无效的规则类型应导致验证失败
   * 
   * **Validates: Requirements 6.3**
   */
  test('无效的规则类型应导致验证失败', () => {
    fc.assert(
      fc.property(
        validRuleNameArb,
        invalidFirewallRuleTypeArb,
        validIPAddressArb,
        (name, type, ipAddress) => {
          const rule: CreateFirewallRuleRequest = {
            name,
            type: type as FirewallRuleType, // 强制转换以测试无效类型
            ipAddress,
          };
          
          const result = validateFirewallRule(rule);
          return result.valid === false && result.errors.type !== undefined;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：带有无效 IP 范围的规则应验证失败
   * 
   * **Validates: Requirements 6.3**
   */
  test('带有无效 IP 范围的规则应验证失败', () => {
    fc.assert(
      fc.property(
        validRuleNameArb,
        validFirewallRuleTypeArb,
        validIPAddressArb,
        invalidCIDRArb.filter(cidr => cidr !== '' && cidr !== undefined),
        (name, type, ipAddress, ipRange) => {
          const rule: CreateFirewallRuleRequest = {
            name,
            type,
            ipAddress,
            ipRange,
          };
          
          const result = validateFirewallRule(rule);
          return result.valid === false && result.errors.ipRange !== undefined;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：不提供 IP 范围时不应产生 ipRange 错误
   * 
   * **Validates: Requirements 6.3**
   */
  test('不提供 IP 范围时不应产生 ipRange 错误', () => {
    fc.assert(
      fc.property(
        validRuleNameArb,
        validFirewallRuleTypeArb,
        validIPAddressArb,
        (name, type, ipAddress) => {
          const rule: CreateFirewallRuleRequest = {
            name,
            type,
            ipAddress,
            // 不提供 ipRange
          };
          
          const result = validateFirewallRule(rule);
          return result.errors.ipRange === undefined;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：空字符串 IP 范围不应产生 ipRange 错误
   * 
   * **Validates: Requirements 6.3**
   */
  test('空字符串 IP 范围不应产生 ipRange 错误', () => {
    fc.assert(
      fc.property(
        validRuleNameArb,
        validFirewallRuleTypeArb,
        validIPAddressArb,
        (name, type, ipAddress) => {
          const rule: CreateFirewallRuleRequest = {
            name,
            type,
            ipAddress,
            ipRange: '', // 空字符串
          };
          
          const result = validateFirewallRule(rule);
          return result.errors.ipRange === undefined;
        }
      ),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：验证结果应包含所有错误
   * 
   * 当多个字段无效时，验证结果应包含所有错误。
   * 
   * **Validates: Requirements 6.3**
   */
  test('验证结果应包含所有错误', () => {
    const rule: CreateFirewallRuleRequest = {
      name: '', // 无效
      type: 'Invalid' as FirewallRuleType, // 无效
      ipAddress: 'not-an-ip', // 无效
      ipRange: 'invalid-cidr', // 无效
    };
    
    const result = validateFirewallRule(rule);
    
    expect(result.valid).toBe(false);
    expect(result.errors.name).toBeDefined();
    expect(result.errors.type).toBeDefined();
    expect(result.errors.ipAddress).toBeDefined();
    expect(result.errors.ipRange).toBeDefined();
  });

  /**
   * 属性测试：IPv4 地址各部分必须在 0-255 范围内
   * 
   * **Validates: Requirements 6.3**
   */
  test('IPv4 地址各部分必须在 0-255 范围内', () => {
    // 测试边界值
    expect(isValidIPAddress('0.0.0.0')).toBe(true);
    expect(isValidIPAddress('255.255.255.255')).toBe(true);
    expect(isValidIPAddress('256.0.0.0')).toBe(false);
    expect(isValidIPAddress('0.256.0.0')).toBe(false);
    expect(isValidIPAddress('0.0.256.0')).toBe(false);
    expect(isValidIPAddress('0.0.0.256')).toBe(false);
  });

  /**
   * 属性测试：CIDR 前缀长度必须在 0-32 范围内
   * 
   * **Validates: Requirements 6.3**
   */
  test('CIDR 前缀长度必须在 0-32 范围内', () => {
    // 测试边界值
    expect(isValidCIDR('192.168.1.0/0')).toBe(true);
    expect(isValidCIDR('192.168.1.0/32')).toBe(true);
    expect(isValidCIDR('192.168.1.0/33')).toBe(false);
    expect(isValidCIDR('192.168.1.0/-1')).toBe(false);
  });
});

// ============================================================================
// 属性 6：安全事件类型翻译完整性
// Feature: page-optimization, Property 6: 安全事件类型翻译完整性
// ============================================================================

describe('Feature: page-optimization, Property 6: 安全事件类型翻译完整性', () => {
  /**
   * 属性测试：所有安全事件类型都应有对应的中文翻译
   * 
   * 对于任意安全事件类型枚举值，都应存在对应的中文翻译字符串。
   * 
   * **Validates: Requirements 8.3**
   */
  test('所有安全事件类型都应有对应的中文翻译', () => {
    fc.assert(
      fc.property(securityEventTypeArb, (eventType) => {
        const translation = translateEventType(eventType);
        return translation !== undefined && translation !== null;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：翻译字符串不应为空
   * 
   * 对于任意安全事件类型，翻译字符串不应为空字符串。
   * 
   * **Validates: Requirements 8.3**
   */
  test('翻译字符串不应为空', () => {
    fc.assert(
      fc.property(securityEventTypeArb, (eventType) => {
        const translation = translateEventType(eventType);
        return translation.length > 0;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：翻译映射应覆盖所有事件类型
   * 
   * 验证 SECURITY_EVENT_TYPE_TRANSLATIONS 包含所有定义的事件类型。
   * 
   * **Validates: Requirements 8.3**
   */
  test('翻译映射应覆盖所有事件类型', () => {
    // 验证所有事件类型都在翻译映射中
    for (const eventType of ALL_SECURITY_EVENT_TYPES) {
      expect(SECURITY_EVENT_TYPE_TRANSLATIONS[eventType]).toBeDefined();
      expect(SECURITY_EVENT_TYPE_TRANSLATIONS[eventType].length).toBeGreaterThan(0);
    }
  });

  /**
   * 属性测试：翻译函数应该是确定性的
   * 
   * 对于相同的事件类型，多次调用应该返回相同的翻译。
   * 
   * **Validates: Requirements 8.3**
   */
  test('翻译函数应该是确定性的', () => {
    fc.assert(
      fc.property(securityEventTypeArb, (eventType) => {
        const translation1 = translateEventType(eventType);
        const translation2 = translateEventType(eventType);
        return translation1 === translation2;
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：不同事件类型应有不同的翻译
   * 
   * 验证每个事件类型的翻译是唯一的（避免翻译混淆）。
   * 
   * **Validates: Requirements 8.3**
   */
  test('不同事件类型应有不同的翻译', () => {
    const translations = new Set<string>();
    
    for (const eventType of ALL_SECURITY_EVENT_TYPES) {
      const translation = translateEventType(eventType);
      
      // 验证翻译是唯一的
      expect(translations.has(translation)).toBe(false);
      translations.add(translation);
    }
    
    // 验证翻译数量与事件类型数量相同
    expect(translations.size).toBe(ALL_SECURITY_EVENT_TYPES.length);
  });

  /**
   * 属性测试：翻译应该是中文字符串
   * 
   * 验证翻译字符串包含中文字符。
   * 
   * **Validates: Requirements 8.3**
   */
  test('翻译应该包含中文字符', () => {
    // 中文字符的 Unicode 范围
    const chinesePattern = /[\u4e00-\u9fa5]/;
    
    fc.assert(
      fc.property(securityEventTypeArb, (eventType) => {
        const translation = translateEventType(eventType);
        return chinesePattern.test(translation);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：验证具体的翻译内容
   * 
   * 验证每个事件类型的具体翻译是否正确。
   * 
   * **Validates: Requirements 8.3**
   */
  test('验证具体的翻译内容', () => {
    const expectedTranslations: Record<SecurityEventType, string> = {
      FailedLogin: '登录失败',
      SuccessfulLogin: '登录成功',
      PasswordChanged: '密码修改',
      TwoFactorEnabled: '两步验证已启用',
      TwoFactorDisabled: '两步验证已禁用',
      AccountLocked: '账户已锁定',
      AccountUnlocked: '账户已解锁',
      SuspiciousActivity: '可疑活动',
      IpBlocked: 'IP 已阻止',
      SessionTerminated: '会话已终止',
    };
    
    for (const [eventType, expectedTranslation] of Object.entries(expectedTranslations)) {
      const actualTranslation = translateEventType(eventType as SecurityEventType);
      expect(actualTranslation).toBe(expectedTranslation);
    }
  });

  /**
   * 属性测试：翻译映射的键数量应与事件类型数量一致
   * 
   * **Validates: Requirements 8.3**
   */
  test('翻译映射的键数量应与事件类型数量一致', () => {
    const translationKeys = Object.keys(SECURITY_EVENT_TYPE_TRANSLATIONS);
    expect(translationKeys.length).toBe(ALL_SECURITY_EVENT_TYPES.length);
  });

  /**
   * 属性测试：翻译映射的所有值都应该是非空字符串
   * 
   * **Validates: Requirements 8.3**
   */
  test('翻译映射的所有值都应该是非空字符串', () => {
    for (const [key, value] of Object.entries(SECURITY_EVENT_TYPE_TRANSLATIONS)) {
      expect(typeof value).toBe('string');
      expect(value.length).toBeGreaterThan(0);
      expect(value.trim()).toBe(value); // 不应有前后空白
    }
  });
});
