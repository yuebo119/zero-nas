/**
 * 密码强度计算属性测试
 * 
 * 使用 fast-check 进行属性测试，验证 calculatePasswordStrength() 函数的正确性属性。
 * 
 * Feature: user-management-redesign
 * Property 6: 密码强度计算正确性
 * Validates: Requirements 3.4
 */

import * as fc from 'fast-check';
import { calculatePasswordStrength, type PasswordStrength } from '@/lib/validation';

describe('Property 6: 密码强度计算正确性', () => {
  // ============================================================================
  // 辅助函数：生成特定类型的字符
  // ============================================================================
  
  /** 小写字母生成器 */
  const lowercaseChar = fc.constantFrom(...'abcdefghijklmnopqrstuvwxyz'.split(''));
  
  /** 大写字母生成器 */
  const uppercaseChar = fc.constantFrom(...'ABCDEFGHIJKLMNOPQRSTUVWXYZ'.split(''));
  
  /** 数字字符生成器 */
  const digitChar = fc.constantFrom(...'0123456789'.split(''));
  
  /** 特殊字符生成器 */
  const specialChar = fc.constantFrom(...'!@#$%^&*()_+-=[]{}|;:,.<>?'.split(''));
  
  /** 生成只包含指定字符类型的字符串 */
  const stringOfChars = (charGen: fc.Arbitrary<string>, minLength: number, maxLength: number) =>
    fc.array(charGen, { minLength, maxLength }).map(chars => chars.join(''));
  
  /** 生成包含多种字符类型的字符串 */
  const mixedString = (
    charGens: fc.Arbitrary<string>[],
    minLength: number,
    maxLength: number
  ) => {
    const anyChar = fc.oneof(...charGens);
    return fc.tuple(
      // 确保每种类型至少有一个字符
      ...charGens.map(gen => gen),
      // 剩余字符随机选择
      fc.array(anyChar, { minLength: Math.max(0, minLength - charGens.length), maxLength: Math.max(0, maxLength - charGens.length) })
    ).map(([...required]) => {
      const rest = required.pop() as string[];
      const allChars = [...required, ...rest];
      // 随机打乱顺序
      return allChars.sort(() => Math.random() - 0.5).join('');
    });
  };

  // ============================================================================
  // 属性 1：空密码或长度 < 6 的密码应该返回 'weak'
  // ============================================================================
  
  /**
   * 属性测试：空密码或短密码返回 weak
   * 
   * 对于任意长度小于 6 的密码字符串，无论包含什么字符类型，都应该返回 'weak'。
   * 
   * **Validates: Requirements 3.4**
   */
  test('空密码或长度 < 6 的密码应该返回 weak', () => {
    // 生成长度 0-5 的任意字符串
    const shortPassword = fc.string({ minLength: 0, maxLength: 5 });
    
    fc.assert(
      fc.property(shortPassword, (password) => {
        const strength = calculatePasswordStrength(password);
        return strength === 'weak';
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 2：只有一种字符类型的密码应该返回 'weak'
  // ============================================================================
  
  /**
   * 属性测试：只有小写字母的密码返回 weak
   * 
   * **Validates: Requirements 3.4**
   */
  test('只有小写字母的密码应该返回 weak', () => {
    const lowercaseOnly = stringOfChars(lowercaseChar, 6, 20);
    
    fc.assert(
      fc.property(lowercaseOnly, (password) => {
        const strength = calculatePasswordStrength(password);
        return strength === 'weak';
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：只有大写字母的密码返回 weak
   * 
   * **Validates: Requirements 3.4**
   */
  test('只有大写字母的密码应该返回 weak', () => {
    const uppercaseOnly = stringOfChars(uppercaseChar, 6, 20);
    
    fc.assert(
      fc.property(uppercaseOnly, (password) => {
        const strength = calculatePasswordStrength(password);
        return strength === 'weak';
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：只有数字的密码返回 weak
   * 
   * **Validates: Requirements 3.4**
   */
  test('只有数字的密码应该返回 weak', () => {
    const digitsOnly = stringOfChars(digitChar, 6, 20);
    
    fc.assert(
      fc.property(digitsOnly, (password) => {
        const strength = calculatePasswordStrength(password);
        return strength === 'weak';
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：只有特殊字符的密码返回 weak
   * 
   * **Validates: Requirements 3.4**
   */
  test('只有特殊字符的密码应该返回 weak', () => {
    const specialOnly = stringOfChars(specialChar, 6, 20);
    
    fc.assert(
      fc.property(specialOnly, (password) => {
        const strength = calculatePasswordStrength(password);
        return strength === 'weak';
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 3：长度 >= 6 且有 2-3 种字符类型的密码应该返回 'medium' 或更高
  // ============================================================================
  
  /**
   * 属性测试：长度 >= 6 且有 2 种字符类型的密码返回 medium 或更高
   * 
   * **Validates: Requirements 3.4**
   */
  test('长度 >= 6 且有 2 种字符类型的密码应该返回 medium 或更高', () => {
    // 生成包含 2 种字符类型的密码
    const twoTypePassword = fc.tuple(
      // 选择两种字符类型
      fc.constantFrom(
        [lowercaseChar, uppercaseChar],
        [lowercaseChar, digitChar],
        [lowercaseChar, specialChar],
        [uppercaseChar, digitChar],
        [uppercaseChar, specialChar],
        [digitChar, specialChar]
      ),
      fc.integer({ min: 6, max: 11 }) // 长度 6-11（不到 12）
    ).chain(([charGens, length]) => {
      // 确保每种类型至少有一个字符
      return fc.tuple(
        charGens[0],
        charGens[1],
        fc.array(fc.oneof(...charGens), { minLength: length - 2, maxLength: length - 2 })
      ).map(([char1, char2, rest]) => {
        const allChars = [char1, char2, ...rest];
        // 随机打乱顺序
        return allChars.sort(() => Math.random() - 0.5).join('');
      });
    });
    
    fc.assert(
      fc.property(twoTypePassword, (password) => {
        const strength = calculatePasswordStrength(password);
        // 应该返回 medium 或 strong
        return strength === 'medium' || strength === 'strong';
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：长度 >= 6 且有 3 种字符类型的密码返回 medium 或更高
   * 
   * **Validates: Requirements 3.4**
   */
  test('长度 >= 6 且有 3 种字符类型的密码应该返回 medium 或更高', () => {
    // 生成包含 3 种字符类型的密码
    const threeTypePassword = fc.tuple(
      // 选择三种字符类型
      fc.constantFrom(
        [lowercaseChar, uppercaseChar, digitChar],
        [lowercaseChar, uppercaseChar, specialChar],
        [lowercaseChar, digitChar, specialChar],
        [uppercaseChar, digitChar, specialChar]
      ),
      fc.integer({ min: 6, max: 20 })
    ).chain(([charGens, length]) => {
      // 确保每种类型至少有一个字符
      return fc.tuple(
        charGens[0],
        charGens[1],
        charGens[2],
        fc.array(fc.oneof(...charGens), { minLength: Math.max(0, length - 3), maxLength: Math.max(0, length - 3) })
      ).map(([char1, char2, char3, rest]) => {
        const allChars = [char1, char2, char3, ...rest];
        // 随机打乱顺序
        return allChars.sort(() => Math.random() - 0.5).join('');
      });
    });
    
    fc.assert(
      fc.property(threeTypePassword, (password) => {
        const strength = calculatePasswordStrength(password);
        // 应该返回 medium 或 strong
        return strength === 'medium' || strength === 'strong';
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 4：长度 >= 8 且有 4 种字符类型的密码应该返回 'strong'
  // ============================================================================
  
  /**
   * 属性测试：长度 >= 8 且有 4 种字符类型的密码返回 strong
   * 
   * **Validates: Requirements 3.4**
   */
  test('长度 >= 8 且有 4 种字符类型的密码应该返回 strong', () => {
    // 生成包含 4 种字符类型且长度 >= 8 的密码
    const fourTypePassword = fc.integer({ min: 8, max: 20 }).chain((length) => {
      return fc.tuple(
        lowercaseChar,
        uppercaseChar,
        digitChar,
        specialChar,
        fc.array(
          fc.oneof(lowercaseChar, uppercaseChar, digitChar, specialChar),
          { minLength: length - 4, maxLength: length - 4 }
        )
      ).map(([lower, upper, digit, special, rest]) => {
        const allChars = [lower, upper, digit, special, ...rest];
        // 随机打乱顺序
        return allChars.sort(() => Math.random() - 0.5).join('');
      });
    });
    
    fc.assert(
      fc.property(fourTypePassword, (password) => {
        const strength = calculatePasswordStrength(password);
        return strength === 'strong';
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 5：长度 >= 12 且有 3 种以上字符类型的密码应该返回 'strong'
  // ============================================================================
  
  /**
   * 属性测试：长度 >= 12 且有 3 种字符类型的密码返回 strong
   * 
   * **Validates: Requirements 3.4**
   */
  test('长度 >= 12 且有 3 种字符类型的密码应该返回 strong', () => {
    // 生成包含 3 种字符类型且长度 >= 12 的密码
    const longThreeTypePassword = fc.tuple(
      // 选择三种字符类型
      fc.constantFrom(
        [lowercaseChar, uppercaseChar, digitChar],
        [lowercaseChar, uppercaseChar, specialChar],
        [lowercaseChar, digitChar, specialChar],
        [uppercaseChar, digitChar, specialChar]
      ),
      fc.integer({ min: 12, max: 20 })
    ).chain(([charGens, length]) => {
      return fc.tuple(
        charGens[0],
        charGens[1],
        charGens[2],
        fc.array(fc.oneof(...charGens), { minLength: length - 3, maxLength: length - 3 })
      ).map(([char1, char2, char3, rest]) => {
        const allChars = [char1, char2, char3, ...rest];
        // 随机打乱顺序
        return allChars.sort(() => Math.random() - 0.5).join('');
      });
    });
    
    fc.assert(
      fc.property(longThreeTypePassword, (password) => {
        const strength = calculatePasswordStrength(password);
        return strength === 'strong';
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：长度 >= 12 且有 4 种字符类型的密码返回 strong
   * 
   * **Validates: Requirements 3.4**
   */
  test('长度 >= 12 且有 4 种字符类型的密码应该返回 strong', () => {
    // 生成包含 4 种字符类型且长度 >= 12 的密码
    const longFourTypePassword = fc.integer({ min: 12, max: 20 }).chain((length) => {
      return fc.tuple(
        lowercaseChar,
        uppercaseChar,
        digitChar,
        specialChar,
        fc.array(
          fc.oneof(lowercaseChar, uppercaseChar, digitChar, specialChar),
          { minLength: length - 4, maxLength: length - 4 }
        )
      ).map(([lower, upper, digit, special, rest]) => {
        const allChars = [lower, upper, digit, special, ...rest];
        // 随机打乱顺序
        return allChars.sort(() => Math.random() - 0.5).join('');
      });
    });
    
    fc.assert(
      fc.property(longFourTypePassword, (password) => {
        const strength = calculatePasswordStrength(password);
        return strength === 'strong';
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 属性 6：函数应该对任意字符串输入返回有效的强度等级
  // ============================================================================
  
  /**
   * 属性测试：函数对任意字符串输入返回有效的强度等级
   * 
   * 对于任意字符串输入，函数应该返回 'weak'、'medium' 或 'strong' 之一，
   * 不会抛出异常或返回无效值。
   * 
   * **Validates: Requirements 3.4**
   */
  test('函数应该对任意字符串输入返回有效的强度等级', () => {
    const validStrengths: PasswordStrength[] = ['weak', 'medium', 'strong'];
    
    fc.assert(
      fc.property(fc.string(), (password) => {
        const strength = calculatePasswordStrength(password);
        return validStrengths.includes(strength);
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：函数对包含 Unicode 字符的字符串返回有效的强度等级
   * 
   * **Validates: Requirements 3.4**
   */
  test('函数应该对包含 Unicode 字符的字符串返回有效的强度等级', () => {
    const validStrengths: PasswordStrength[] = ['weak', 'medium', 'strong'];
    
    // 生成包含 Unicode 字符的字符串（使用自定义字符生成器）
    // 包括中文字符、日文字符、表情符号等
    const unicodeChars = fc.constantFrom(
      '中', '文', '日', '本', '한', '국', 'α', 'β', 'γ', 'δ',
      '你', '好', '世', '界', 'こ', 'ん', 'に', 'ち', 'は',
      '①', '②', '③', '④', '⑤', '★', '☆', '♠', '♣', '♥', '♦',
      '→', '←', '↑', '↓', '∞', '≠', '≤', '≥', '±', '×', '÷'
    );
    
    const unicodeString = fc.array(
      fc.oneof(
        lowercaseChar,
        uppercaseChar,
        digitChar,
        specialChar,
        unicodeChars
      ),
      { minLength: 0, maxLength: 30 }
    ).map(chars => chars.join(''));
    
    fc.assert(
      fc.property(unicodeString, (password) => {
        const strength = calculatePasswordStrength(password);
        return validStrengths.includes(strength);
      }),
      { numRuns: 100 }
    );
  });

  // ============================================================================
  // 额外属性：强度等级的单调性
  // ============================================================================
  
  /**
   * 属性测试：增加字符类型不会降低密码强度
   * 
   * 对于任意密码，在保持长度不变的情况下，增加字符类型多样性不应该降低密码强度。
   * 
   * **Validates: Requirements 3.4**
   */
  test('增加字符类型不会降低密码强度', () => {
    const strengthOrder: Record<PasswordStrength, number> = {
      'weak': 0,
      'medium': 1,
      'strong': 2
    };
    
    // 生成一个基础密码（只有小写字母，长度 >= 6）
    const basePassword = stringOfChars(lowercaseChar, 6, 12);
    
    fc.assert(
      fc.property(basePassword, (password) => {
        const baseStrength = calculatePasswordStrength(password);
        
        // 添加一个大写字母
        const withUppercase = password.slice(0, -1) + 'A';
        const strengthWithUppercase = calculatePasswordStrength(withUppercase);
        
        // 添加一个数字
        const withDigit = withUppercase.slice(0, -1) + '1';
        const strengthWithDigit = calculatePasswordStrength(withDigit);
        
        // 添加一个特殊字符
        const withSpecial = withDigit.slice(0, -1) + '!';
        const strengthWithSpecial = calculatePasswordStrength(withSpecial);
        
        // 验证强度不会降低
        return (
          strengthOrder[strengthWithUppercase] >= strengthOrder[baseStrength] &&
          strengthOrder[strengthWithDigit] >= strengthOrder[strengthWithUppercase] &&
          strengthOrder[strengthWithSpecial] >= strengthOrder[strengthWithDigit]
        );
      }),
      { numRuns: 100 }
    );
  });

  /**
   * 属性测试：增加密码长度不会降低密码强度
   * 
   * 对于任意密码，在保持字符类型不变的情况下，增加长度不应该降低密码强度。
   * 
   * **Validates: Requirements 3.4**
   */
  test('增加密码长度不会降低密码强度', () => {
    const strengthOrder: Record<PasswordStrength, number> = {
      'weak': 0,
      'medium': 1,
      'strong': 2
    };
    
    // 生成一个包含多种字符类型的短密码
    const shortPassword = fc.tuple(
      lowercaseChar,
      uppercaseChar,
      digitChar
    ).map(([l, u, d]) => l + u + d);
    
    fc.assert(
      fc.property(shortPassword, fc.integer({ min: 1, max: 15 }), (password, extraLength) => {
        const baseStrength = calculatePasswordStrength(password);
        
        // 通过重复字符来增加长度
        const longerPassword = password + password.repeat(Math.ceil(extraLength / password.length)).slice(0, extraLength);
        const longerStrength = calculatePasswordStrength(longerPassword);
        
        // 验证强度不会降低
        return strengthOrder[longerStrength] >= strengthOrder[baseStrength];
      }),
      { numRuns: 100 }
    );
  });
});


// ============================================================================
// Property 5: 表单验证正确性
// Feature: user-management-redesign
// Validates: Requirements 3.3
// ============================================================================

describe('Property 5: 表单验证正确性', () => {
  // ============================================================================
  // 导入验证函数和常量
  // ============================================================================
  
  const {
    validateUsername,
    validateEmail,
    validatePassword,
    validateStorageQuota,
    USERNAME_MIN_LENGTH,
    USERNAME_MAX_LENGTH,
    PASSWORD_MIN_LENGTH,
    PASSWORD_MAX_LENGTH,
    STORAGE_QUOTA_MIN_GB,
    STORAGE_QUOTA_MAX_GB,
  } = require('@/lib/validation');

  // ============================================================================
  // 辅助生成器
  // ============================================================================
  
  /** 有效用户名字符生成器（字母、数字、下划线） */
  const validUsernameChar = fc.constantFrom(
    ...'abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_'.split('')
  );
  
  /** 无效用户名字符生成器（特殊字符、空格、中文等） */
  const invalidUsernameChar = fc.constantFrom(
    ...'!@#$%^&*()-+=[]{}|;:,.<>?/\\ 中文日本한국'.split('')
  );
  
  /** 生成有效用户名（3-32 字符，只包含字母、数字、下划线） */
  const validUsername = fc.array(validUsernameChar, { 
    minLength: USERNAME_MIN_LENGTH, 
    maxLength: USERNAME_MAX_LENGTH 
  }).map(chars => chars.join(''));
  
  /** 生成太短的用户名（1-2 字符） */
  const tooShortUsername = fc.array(validUsernameChar, { 
    minLength: 1, 
    maxLength: USERNAME_MIN_LENGTH - 1 
  }).map(chars => chars.join(''));
  
  /** 生成太长的用户名（33+ 字符） */
  const tooLongUsername = fc.array(validUsernameChar, { 
    minLength: USERNAME_MAX_LENGTH + 1, 
    maxLength: USERNAME_MAX_LENGTH + 20 
  }).map(chars => chars.join(''));
  
  /** 生成包含无效字符的用户名 */
  const usernameWithInvalidChars = fc.tuple(
    fc.array(validUsernameChar, { minLength: 1, maxLength: 10 }),
    invalidUsernameChar,
    fc.array(validUsernameChar, { minLength: 1, maxLength: 10 })
  ).map(([prefix, invalid, suffix]) => [...prefix, invalid, ...suffix].join(''));

  // ============================================================================
  // 5.1 用户名验证属性测试
  // ============================================================================
  
  describe('用户名验证', () => {
    /**
     * 属性测试：有效用户名应该返回 valid: true
     * 
     * 对于任意有效用户名（3-32 字符，只包含字母、数字、下划线），
     * validateUsername 应该返回 { valid: true }。
     * 
     * **Validates: Requirements 3.3**
     */
    test('有效用户名应该返回 valid: true', () => {
      fc.assert(
        fc.property(validUsername, (username) => {
          const result = validateUsername(username);
          return result.valid === true && result.message === undefined;
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：空用户名应该返回 valid: false 和错误信息
     * 
     * **Validates: Requirements 3.3**
     */
    test('空用户名应该返回 valid: false 和错误信息', () => {
      // 生成空字符串或只有空格的字符串
      const emptyOrWhitespace = fc.oneof(
        fc.constant(''),
        fc.array(fc.constant(' '), { minLength: 1, maxLength: 10 }).map(arr => arr.join(''))
      );
      
      fc.assert(
        fc.property(emptyOrWhitespace, (username) => {
          const result = validateUsername(username);
          return result.valid === false && 
                 typeof result.message === 'string' && 
                 result.message.length > 0;
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：太短的用户名应该返回 valid: false 和错误信息
     * 
     * **Validates: Requirements 3.3**
     */
    test('太短的用户名应该返回 valid: false 和错误信息', () => {
      fc.assert(
        fc.property(tooShortUsername, (username) => {
          const result = validateUsername(username);
          return result.valid === false && 
                 typeof result.message === 'string' && 
                 result.message.includes('至少');
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：太长的用户名应该返回 valid: false 和错误信息
     * 
     * **Validates: Requirements 3.3**
     */
    test('太长的用户名应该返回 valid: false 和错误信息', () => {
      fc.assert(
        fc.property(tooLongUsername, (username) => {
          const result = validateUsername(username);
          return result.valid === false && 
                 typeof result.message === 'string' && 
                 result.message.includes('最多');
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：包含无效字符的用户名应该返回 valid: false 和错误信息
     * 
     * **Validates: Requirements 3.3**
     */
    test('包含无效字符的用户名应该返回 valid: false 和错误信息', () => {
      fc.assert(
        fc.property(usernameWithInvalidChars, (username) => {
          const result = validateUsername(username);
          return result.valid === false && 
                 typeof result.message === 'string' && 
                 result.message.includes('只能包含');
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：验证结果的一致性
     * 
     * 对于任意用户名，多次调用 validateUsername 应该返回相同的结果。
     * 
     * **Validates: Requirements 3.3**
     */
    test('验证结果应该是确定性的', () => {
      fc.assert(
        fc.property(fc.string(), (username) => {
          const result1 = validateUsername(username);
          const result2 = validateUsername(username);
          return result1.valid === result2.valid && 
                 result1.message === result2.message;
        }),
        { numRuns: 100 }
      );
    });
  });

  // ============================================================================
  // 5.2 邮箱验证属性测试
  // ============================================================================
  
  describe('邮箱验证', () => {
    /** 生成有效的邮箱地址 */
    const validEmail = fc.tuple(
      // 用户名部分（字母、数字、点、加号、下划线）
      fc.array(
        fc.constantFrom(...'abcdefghijklmnopqrstuvwxyz0123456789._+'.split('')),
        { minLength: 1, maxLength: 20 }
      ).map(chars => chars.join('')),
      // 域名部分
      fc.array(
        fc.constantFrom(...'abcdefghijklmnopqrstuvwxyz0123456789'.split('')),
        { minLength: 1, maxLength: 10 }
      ).map(chars => chars.join('')),
      // 顶级域名
      fc.constantFrom('com', 'org', 'net', 'io', 'cn', 'co.uk', 'edu')
    ).map(([user, domain, tld]) => `${user}@${domain}.${tld}`);
    
    /** 生成缺少 @ 符号的邮箱 */
    const emailWithoutAt = fc.tuple(
      fc.array(fc.constantFrom(...'abcdefghijklmnopqrstuvwxyz0123456789'.split('')), { minLength: 1, maxLength: 10 }).map(arr => arr.join('')),
      fc.array(fc.constantFrom(...'abcdefghijklmnopqrstuvwxyz0123456789'.split('')), { minLength: 1, maxLength: 10 }).map(arr => arr.join('')),
      fc.constantFrom('com', 'org', 'net')
    ).map(([user, domain, tld]) => `${user}${domain}.${tld}`);
    
    /** 生成缺少域名的邮箱 */
    const emailWithoutDomain = fc.array(
      fc.constantFrom(...'abcdefghijklmnopqrstuvwxyz0123456789'.split('')),
      { minLength: 1, maxLength: 10 }
    ).map(arr => `${arr.join('')}@`);
    
    /** 生成缺少用户名的邮箱 */
    const emailWithoutUser = fc.tuple(
      fc.array(fc.constantFrom(...'abcdefghijklmnopqrstuvwxyz0123456789'.split('')), { minLength: 1, maxLength: 10 }).map(arr => arr.join('')),
      fc.constantFrom('com', 'org', 'net')
    ).map(([domain, tld]) => `@${domain}.${tld}`);

    /**
     * 属性测试：有效邮箱应该返回 valid: true
     * 
     * **Validates: Requirements 3.3**
     */
    test('有效邮箱应该返回 valid: true', () => {
      fc.assert(
        fc.property(validEmail, (email) => {
          const result = validateEmail(email);
          return result.valid === true && result.message === undefined;
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：空邮箱应该返回 valid: false 和错误信息
     * 
     * **Validates: Requirements 3.3**
     */
    test('空邮箱应该返回 valid: false 和错误信息', () => {
      const emptyOrWhitespace = fc.oneof(
        fc.constant(''),
        fc.array(fc.constant(' '), { minLength: 1, maxLength: 10 }).map(arr => arr.join(''))
      );
      
      fc.assert(
        fc.property(emptyOrWhitespace, (email) => {
          const result = validateEmail(email);
          return result.valid === false && 
                 typeof result.message === 'string' && 
                 result.message.length > 0;
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：缺少 @ 符号的邮箱应该返回 valid: false
     * 
     * **Validates: Requirements 3.3**
     */
    test('缺少 @ 符号的邮箱应该返回 valid: false', () => {
      fc.assert(
        fc.property(emailWithoutAt, (email) => {
          const result = validateEmail(email);
          return result.valid === false && 
                 typeof result.message === 'string';
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：缺少域名的邮箱应该返回 valid: false
     * 
     * **Validates: Requirements 3.3**
     */
    test('缺少域名的邮箱应该返回 valid: false', () => {
      fc.assert(
        fc.property(emailWithoutDomain, (email) => {
          const result = validateEmail(email);
          return result.valid === false && 
                 typeof result.message === 'string';
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：缺少用户名的邮箱应该返回 valid: false
     * 
     * **Validates: Requirements 3.3**
     */
    test('缺少用户名的邮箱应该返回 valid: false', () => {
      fc.assert(
        fc.property(emailWithoutUser, (email) => {
          const result = validateEmail(email);
          return result.valid === false && 
                 typeof result.message === 'string';
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：验证结果应该是确定性的
     * 
     * **Validates: Requirements 3.3**
     */
    test('验证结果应该是确定性的', () => {
      fc.assert(
        fc.property(fc.string(), (email) => {
          const result1 = validateEmail(email);
          const result2 = validateEmail(email);
          return result1.valid === result2.valid && 
                 result1.message === result2.message;
        }),
        { numRuns: 100 }
      );
    });
  });

  // ============================================================================
  // 5.3 密码验证属性测试
  // ============================================================================
  
  describe('密码验证', () => {
    /** 生成有效密码（6-128 字符） */
    const validPassword = fc.string({ 
      minLength: PASSWORD_MIN_LENGTH, 
      maxLength: PASSWORD_MAX_LENGTH 
    });
    
    /** 生成太短的密码（1-5 字符） */
    const tooShortPassword = fc.string({ 
      minLength: 1, 
      maxLength: PASSWORD_MIN_LENGTH - 1 
    });
    
    /** 生成太长的密码（129+ 字符） */
    const tooLongPassword = fc.string({ 
      minLength: PASSWORD_MAX_LENGTH + 1, 
      maxLength: PASSWORD_MAX_LENGTH + 50 
    });

    /**
     * 属性测试：有效密码应该返回 valid: true
     * 
     * **Validates: Requirements 3.3**
     */
    test('有效密码应该返回 valid: true', () => {
      fc.assert(
        fc.property(validPassword, (password) => {
          const result = validatePassword(password);
          return result.valid === true && result.message === undefined;
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：空密码应该返回 valid: false 和错误信息
     * 
     * **Validates: Requirements 3.3**
     */
    test('空密码应该返回 valid: false 和错误信息', () => {
      const result = validatePassword('');
      expect(result.valid).toBe(false);
      expect(typeof result.message).toBe('string');
      expect(result.message!.length).toBeGreaterThan(0);
    });

    /**
     * 属性测试：太短的密码应该返回 valid: false 和错误信息
     * 
     * **Validates: Requirements 3.3**
     */
    test('太短的密码应该返回 valid: false 和错误信息', () => {
      fc.assert(
        fc.property(tooShortPassword, (password) => {
          const result = validatePassword(password);
          return result.valid === false && 
                 typeof result.message === 'string' && 
                 result.message.includes('至少');
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：太长的密码应该返回 valid: false 和错误信息
     * 
     * **Validates: Requirements 3.3**
     */
    test('太长的密码应该返回 valid: false 和错误信息', () => {
      fc.assert(
        fc.property(tooLongPassword, (password) => {
          const result = validatePassword(password);
          return result.valid === false && 
                 typeof result.message === 'string' && 
                 result.message.includes('最多');
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：密码验证不应该 trim 空格
     * 
     * 空格是密码的有效字符，不应该被去除。
     * 
     * **Validates: Requirements 3.3**
     */
    test('密码验证不应该 trim 空格', () => {
      // 生成只包含空格的有效长度密码
      const spacesOnlyPassword = fc.array(
        fc.constant(' '),
        { minLength: PASSWORD_MIN_LENGTH, maxLength: 20 }
      ).map(arr => arr.join(''));
      
      fc.assert(
        fc.property(spacesOnlyPassword, (password) => {
          const result = validatePassword(password);
          return result.valid === true;
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：验证结果应该是确定性的
     * 
     * **Validates: Requirements 3.3**
     */
    test('验证结果应该是确定性的', () => {
      fc.assert(
        fc.property(fc.string(), (password) => {
          const result1 = validatePassword(password);
          const result2 = validatePassword(password);
          return result1.valid === result2.valid && 
                 result1.message === result2.message;
        }),
        { numRuns: 100 }
      );
    });
  });

  // ============================================================================
  // 5.4 存储配额验证属性测试
  // ============================================================================
  
  describe('存储配额验证', () => {
    /** 生成有效的存储配额（1-10240 GB） */
    const validQuota = fc.double({ 
      min: STORAGE_QUOTA_MIN_GB, 
      max: STORAGE_QUOTA_MAX_GB,
      noNaN: true
    });
    
    /** 生成太小的存储配额（< 1 GB） */
    const tooSmallQuota = fc.double({ 
      min: -1000, 
      max: STORAGE_QUOTA_MIN_GB - 0.001,
      noNaN: true
    });
    
    /** 生成太大的存储配额（> 10240 GB） */
    const tooLargeQuota = fc.double({ 
      min: STORAGE_QUOTA_MAX_GB + 0.001, 
      max: STORAGE_QUOTA_MAX_GB * 2,
      noNaN: true
    });

    /**
     * 属性测试：有效存储配额应该返回 valid: true
     * 
     * **Validates: Requirements 3.3**
     */
    test('有效存储配额应该返回 valid: true', () => {
      fc.assert(
        fc.property(validQuota, (quota) => {
          const result = validateStorageQuota(quota);
          return result.valid === true && result.message === undefined;
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：NaN 应该返回 valid: false 和错误信息
     * 
     * **Validates: Requirements 3.3**
     */
    test('NaN 应该返回 valid: false 和错误信息', () => {
      const result = validateStorageQuota(NaN);
      expect(result.valid).toBe(false);
      expect(typeof result.message).toBe('string');
      expect(result.message!.length).toBeGreaterThan(0);
    });

    /**
     * 属性测试：太小的存储配额应该返回 valid: false 和错误信息
     * 
     * **Validates: Requirements 3.3**
     */
    test('太小的存储配额应该返回 valid: false 和错误信息', () => {
      fc.assert(
        fc.property(tooSmallQuota, (quota) => {
          const result = validateStorageQuota(quota);
          return result.valid === false && 
                 typeof result.message === 'string' && 
                 result.message.includes('至少');
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：太大的存储配额应该返回 valid: false 和错误信息
     * 
     * **Validates: Requirements 3.3**
     */
    test('太大的存储配额应该返回 valid: false 和错误信息', () => {
      fc.assert(
        fc.property(tooLargeQuota, (quota) => {
          const result = validateStorageQuota(quota);
          return result.valid === false && 
                 typeof result.message === 'string' && 
                 result.message.includes('最多');
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：边界值应该正确处理
     * 
     * **Validates: Requirements 3.3**
     */
    test('边界值应该正确处理', () => {
      // 最小值应该有效
      expect(validateStorageQuota(STORAGE_QUOTA_MIN_GB).valid).toBe(true);
      // 最大值应该有效
      expect(validateStorageQuota(STORAGE_QUOTA_MAX_GB).valid).toBe(true);
      // 略小于最小值应该无效
      expect(validateStorageQuota(STORAGE_QUOTA_MIN_GB - 0.001).valid).toBe(false);
      // 略大于最大值应该无效
      expect(validateStorageQuota(STORAGE_QUOTA_MAX_GB + 0.001).valid).toBe(false);
    });

    /**
     * 属性测试：整数配额应该返回 valid: true（在有效范围内）
     * 
     * **Validates: Requirements 3.3**
     */
    test('整数配额应该返回 valid: true（在有效范围内）', () => {
      const validIntQuota = fc.integer({ 
        min: STORAGE_QUOTA_MIN_GB, 
        max: STORAGE_QUOTA_MAX_GB 
      });
      
      fc.assert(
        fc.property(validIntQuota, (quota) => {
          const result = validateStorageQuota(quota);
          return result.valid === true;
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：验证结果应该是确定性的
     * 
     * **Validates: Requirements 3.3**
     */
    test('验证结果应该是确定性的', () => {
      fc.assert(
        fc.property(fc.double({ noNaN: true }), (quota) => {
          const result1 = validateStorageQuota(quota);
          const result2 = validateStorageQuota(quota);
          return result1.valid === result2.valid && 
                 result1.message === result2.message;
        }),
        { numRuns: 100 }
      );
    });
  });

  // ============================================================================
  // 5.5 综合属性测试
  // ============================================================================
  
  describe('综合属性', () => {
    /**
     * 属性测试：所有验证函数对任意输入都应该返回有效的 ValidationResult
     * 
     * 验证函数不应该抛出异常，应该总是返回 { valid: boolean, message?: string }。
     * 
     * **Validates: Requirements 3.3**
     */
    test('所有验证函数对任意输入都应该返回有效的 ValidationResult', () => {
      fc.assert(
        fc.property(fc.string(), (input) => {
          const usernameResult = validateUsername(input);
          const emailResult = validateEmail(input);
          const passwordResult = validatePassword(input);
          
          // 验证返回值结构
          const isValidResult = (result: { valid: boolean; message?: string }) => {
            return typeof result.valid === 'boolean' &&
                   (result.message === undefined || typeof result.message === 'string');
          };
          
          return isValidResult(usernameResult) && 
                 isValidResult(emailResult) && 
                 isValidResult(passwordResult);
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：存储配额验证对任意数字输入都应该返回有效的 ValidationResult
     * 
     * **Validates: Requirements 3.3**
     */
    test('存储配额验证对任意数字输入都应该返回有效的 ValidationResult', () => {
      fc.assert(
        fc.property(fc.double(), (quota) => {
          const result = validateStorageQuota(quota);
          return typeof result.valid === 'boolean' &&
                 (result.message === undefined || typeof result.message === 'string');
        }),
        { numRuns: 100 }
      );
    });

    /**
     * 属性测试：无效输入的错误信息应该非空
     * 
     * 当验证失败时，错误信息应该是非空字符串，提供有意义的反馈。
     * 
     * **Validates: Requirements 3.3**
     */
    test('无效输入的错误信息应该非空', () => {
      // 生成一定会失败的输入
      const invalidInputs = fc.oneof(
        fc.constant(''),  // 空字符串
        fc.constant('ab'), // 太短的用户名
        fc.constant('a'.repeat(USERNAME_MAX_LENGTH + 1)), // 太长的用户名
        fc.constant('user@name'), // 包含无效字符的用户名
      );
      
      fc.assert(
        fc.property(invalidInputs, (input) => {
          const result = validateUsername(input);
          if (!result.valid) {
            return typeof result.message === 'string' && result.message.length > 0;
          }
          return true;
        }),
        { numRuns: 100 }
      );
    });
  });
});
