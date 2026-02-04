/**
 * 表单验证工具函数单元测试
 * 
 * 测试以下函数：
 * - calculatePasswordStrength() 和 getPasswordStrengthInfo()
 * - validateUsername()
 * - validateEmail()
 * - validatePassword()
 * - validateStorageQuota()
 * - validateUsernameUnique() 和 validateEmailUnique()
 * 
 * Requirements: 3.3 - 表单字段输入时，提供实时验证反馈，包括用户名唯一性检查
 * Requirements: 3.4 - 密码字段输入时，展示密码强度指示器和密码要求提示
 */

import { 
  calculatePasswordStrength, 
  getPasswordStrengthInfo,
  validateUsername,
  validateEmail,
  validatePassword,
  validateStorageQuota,
  validateUsernameUnique,
  validateEmailUnique,
  setUsernameUniqueChecker,
  setEmailUniqueChecker,
  USERNAME_MIN_LENGTH,
  USERNAME_MAX_LENGTH,
  PASSWORD_MIN_LENGTH,
  PASSWORD_MAX_LENGTH,
  STORAGE_QUOTA_MIN_GB,
  STORAGE_QUOTA_MAX_GB,
  type PasswordStrength,
  type ValidationResult,
} from '@/lib/validation';

describe('calculatePasswordStrength', () => {
  describe('弱密码 (weak)', () => {
    it('空密码应该返回 weak', () => {
      expect(calculatePasswordStrength('')).toBe('weak');
    });

    it('长度小于 6 的密码应该返回 weak', () => {
      expect(calculatePasswordStrength('a')).toBe('weak');
      expect(calculatePasswordStrength('ab')).toBe('weak');
      expect(calculatePasswordStrength('abc')).toBe('weak');
      expect(calculatePasswordStrength('abcd')).toBe('weak');
      expect(calculatePasswordStrength('abcde')).toBe('weak');
    });

    it('只有一种字符类型的密码应该返回 weak（即使长度足够）', () => {
      // 只有小写字母
      expect(calculatePasswordStrength('abcdefgh')).toBe('weak');
      // 只有大写字母
      expect(calculatePasswordStrength('ABCDEFGH')).toBe('weak');
      // 只有数字
      expect(calculatePasswordStrength('12345678')).toBe('weak');
      // 只有特殊字符
      expect(calculatePasswordStrength('!@#$%^&*')).toBe('weak');
    });

    it('短密码即使有多种字符类型也应该返回 weak', () => {
      expect(calculatePasswordStrength('Aa1!')).toBe('weak');
      expect(calculatePasswordStrength('Ab1@')).toBe('weak');
    });
  });

  describe('中等密码 (medium)', () => {
    it('长度 >= 6 且有 2 种字符类型应该返回 medium', () => {
      // 小写 + 大写
      expect(calculatePasswordStrength('Abcdef')).toBe('medium');
      // 小写 + 数字
      expect(calculatePasswordStrength('abc123')).toBe('medium');
      // 大写 + 数字
      expect(calculatePasswordStrength('ABC123')).toBe('medium');
      // 小写 + 特殊字符
      expect(calculatePasswordStrength('abc!!!')).toBe('medium');
    });

    it('长度 >= 6 且有 3 种字符类型（长度 < 12）应该返回 medium', () => {
      // 小写 + 大写 + 数字
      expect(calculatePasswordStrength('Abc123')).toBe('medium');
      expect(calculatePasswordStrength('Abc12345')).toBe('medium');
      // 小写 + 大写 + 特殊字符
      expect(calculatePasswordStrength('Abc!!!')).toBe('medium');
      // 小写 + 数字 + 特殊字符
      expect(calculatePasswordStrength('abc1!!')).toBe('medium');
    });

    it('长度 >= 8 但只有 2-3 种字符类型应该返回 medium', () => {
      expect(calculatePasswordStrength('abcd1234')).toBe('medium');
      expect(calculatePasswordStrength('ABCD1234')).toBe('medium');
      expect(calculatePasswordStrength('Abcd1234')).toBe('medium');
    });
  });

  describe('强密码 (strong)', () => {
    it('长度 >= 8 且有 4 种字符类型应该返回 strong', () => {
      expect(calculatePasswordStrength('Abc123!@')).toBe('strong');
      expect(calculatePasswordStrength('Pa$$w0rd')).toBe('strong');
      expect(calculatePasswordStrength('Test1234!')).toBe('strong');
    });

    it('长度 >= 12 且有 3 种以上字符类型应该返回 strong', () => {
      // 12 位，3 种字符类型
      expect(calculatePasswordStrength('Abcdefghijk1')).toBe('strong');
      expect(calculatePasswordStrength('abcdefghij1!')).toBe('strong');
      expect(calculatePasswordStrength('ABCDEFGHIJ1!')).toBe('strong');
      // 12 位，4 种字符类型
      expect(calculatePasswordStrength('Abcdefghi1!@')).toBe('strong');
    });

    it('非常长的密码应该返回 strong', () => {
      expect(calculatePasswordStrength('Abcdefghijklmnop1!')).toBe('strong');
      expect(calculatePasswordStrength('MyVeryLongPassword123!')).toBe('strong');
    });
  });

  describe('边界情况', () => {
    it('恰好 6 位的密码边界测试', () => {
      // 6 位，1 种类型 -> weak
      expect(calculatePasswordStrength('aaaaaa')).toBe('weak');
      // 6 位，2 种类型 -> medium
      expect(calculatePasswordStrength('aaaaa1')).toBe('medium');
    });

    it('恰好 8 位的密码边界测试', () => {
      // 8 位，3 种类型 -> medium
      expect(calculatePasswordStrength('Aaaaaaa1')).toBe('medium');
      // 8 位，4 种类型 -> strong
      expect(calculatePasswordStrength('Aaaaaa1!')).toBe('strong');
    });

    it('恰好 12 位的密码边界测试', () => {
      // 12 位，2 种类型 -> medium
      expect(calculatePasswordStrength('aaaaaaaaaaaa')).toBe('weak');
      expect(calculatePasswordStrength('aaaaaaaaaaa1')).toBe('medium');
      // 12 位，3 种类型 -> strong
      expect(calculatePasswordStrength('Aaaaaaaaaaa1')).toBe('strong');
    });

    it('包含 Unicode 字符的密码', () => {
      // Unicode 字符被视为特殊字符
      expect(calculatePasswordStrength('abc123中文')).toBe('medium');
      expect(calculatePasswordStrength('Abc123中文')).toBe('strong');
    });

    it('包含空格的密码', () => {
      // 空格被视为特殊字符
      expect(calculatePasswordStrength('abc 123')).toBe('medium');
      expect(calculatePasswordStrength('Abc 1234')).toBe('strong');
    });
  });
});

describe('getPasswordStrengthInfo', () => {
  describe('字符类型检测', () => {
    it('应该正确检测小写字母', () => {
      const info = getPasswordStrengthInfo('abc');
      expect(info.types.hasLowercase).toBe(true);
      expect(info.types.hasUppercase).toBe(false);
      expect(info.types.hasDigit).toBe(false);
      expect(info.types.hasSpecial).toBe(false);
    });

    it('应该正确检测大写字母', () => {
      const info = getPasswordStrengthInfo('ABC');
      expect(info.types.hasLowercase).toBe(false);
      expect(info.types.hasUppercase).toBe(true);
      expect(info.types.hasDigit).toBe(false);
      expect(info.types.hasSpecial).toBe(false);
    });

    it('应该正确检测数字', () => {
      const info = getPasswordStrengthInfo('123');
      expect(info.types.hasLowercase).toBe(false);
      expect(info.types.hasUppercase).toBe(false);
      expect(info.types.hasDigit).toBe(true);
      expect(info.types.hasSpecial).toBe(false);
    });

    it('应该正确检测特殊字符', () => {
      const info = getPasswordStrengthInfo('!@#');
      expect(info.types.hasLowercase).toBe(false);
      expect(info.types.hasUppercase).toBe(false);
      expect(info.types.hasDigit).toBe(false);
      expect(info.types.hasSpecial).toBe(true);
    });

    it('应该正确检测混合字符类型', () => {
      const info = getPasswordStrengthInfo('Abc123!@');
      expect(info.types.hasLowercase).toBe(true);
      expect(info.types.hasUppercase).toBe(true);
      expect(info.types.hasDigit).toBe(true);
      expect(info.types.hasSpecial).toBe(true);
      expect(info.typeCount).toBe(4);
    });
  });

  describe('改进建议', () => {
    it('弱密码应该提供多个改进建议', () => {
      const info = getPasswordStrengthInfo('abc');
      expect(info.strength).toBe('weak');
      expect(info.suggestions.length).toBeGreaterThan(0);
      expect(info.suggestions).toContain('增加密码长度至少 8 个字符');
      expect(info.suggestions).toContain('添加大写字母');
      expect(info.suggestions).toContain('添加数字');
      expect(info.suggestions).toContain('添加特殊字符（如 !@#$%^&*）');
    });

    it('中等密码应该提供部分改进建议', () => {
      const info = getPasswordStrengthInfo('Abc12345');
      expect(info.strength).toBe('medium');
      expect(info.suggestions).toContain('添加特殊字符（如 !@#$%^&*）');
      expect(info.suggestions).not.toContain('添加小写字母');
      expect(info.suggestions).not.toContain('添加大写字母');
      expect(info.suggestions).not.toContain('添加数字');
    });

    it('强密码应该提供较少或没有改进建议', () => {
      const info = getPasswordStrengthInfo('Abc123!@#$');
      expect(info.strength).toBe('strong');
      // 强密码可能仍有建议（如增加长度），但不应该有字符类型建议
      expect(info.suggestions).not.toContain('添加小写字母');
      expect(info.suggestions).not.toContain('添加大写字母');
      expect(info.suggestions).not.toContain('添加数字');
      expect(info.suggestions).not.toContain('添加特殊字符（如 !@#$%^&*）');
    });
  });

  describe('长度和类型计数', () => {
    it('应该正确返回密码长度', () => {
      expect(getPasswordStrengthInfo('').length).toBe(0);
      expect(getPasswordStrengthInfo('abc').length).toBe(3);
      expect(getPasswordStrengthInfo('Abc123!@').length).toBe(8);
    });

    it('应该正确返回字符类型数量', () => {
      expect(getPasswordStrengthInfo('abc').typeCount).toBe(1);
      expect(getPasswordStrengthInfo('Abc').typeCount).toBe(2);
      expect(getPasswordStrengthInfo('Abc1').typeCount).toBe(3);
      expect(getPasswordStrengthInfo('Abc1!').typeCount).toBe(4);
    });
  });
});

// ============================================================================
// validateUsername 测试
// Requirements: 3.3 - 表单字段输入时，提供实时验证反馈
// ============================================================================

describe('validateUsername', () => {
  describe('必填验证', () => {
    it('空字符串应该返回验证失败', () => {
      const result = validateUsername('');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('请输入用户名');
    });

    it('只有空格的字符串应该返回验证失败', () => {
      const result = validateUsername('   ');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('请输入用户名');
    });
  });

  describe('长度验证', () => {
    it(`长度小于 ${USERNAME_MIN_LENGTH} 的用户名应该返回验证失败`, () => {
      const result = validateUsername('ab');
      expect(result.valid).toBe(false);
      expect(result.message).toBe(`用户名至少 ${USERNAME_MIN_LENGTH} 个字符`);
    });

    it(`长度等于 ${USERNAME_MIN_LENGTH} 的用户名应该返回验证成功`, () => {
      const result = validateUsername('abc');
      expect(result.valid).toBe(true);
      expect(result.message).toBeUndefined();
    });

    it(`长度等于 ${USERNAME_MAX_LENGTH} 的用户名应该返回验证成功`, () => {
      const result = validateUsername('a'.repeat(USERNAME_MAX_LENGTH));
      expect(result.valid).toBe(true);
      expect(result.message).toBeUndefined();
    });

    it(`长度大于 ${USERNAME_MAX_LENGTH} 的用户名应该返回验证失败`, () => {
      const result = validateUsername('a'.repeat(USERNAME_MAX_LENGTH + 1));
      expect(result.valid).toBe(false);
      expect(result.message).toBe(`用户名最多 ${USERNAME_MAX_LENGTH} 个字符`);
    });
  });

  describe('格式验证', () => {
    it('只包含字母的用户名应该返回验证成功', () => {
      expect(validateUsername('abcdef').valid).toBe(true);
      expect(validateUsername('ABCDEF').valid).toBe(true);
      expect(validateUsername('AbCdEf').valid).toBe(true);
    });

    it('只包含数字的用户名应该返回验证成功', () => {
      expect(validateUsername('123456').valid).toBe(true);
    });

    it('只包含下划线的用户名应该返回验证成功', () => {
      expect(validateUsername('___').valid).toBe(true);
    });

    it('包含字母、数字和下划线的用户名应该返回验证成功', () => {
      expect(validateUsername('user_123').valid).toBe(true);
      expect(validateUsername('User_Name_123').valid).toBe(true);
      expect(validateUsername('_user123_').valid).toBe(true);
    });

    it('包含特殊字符的用户名应该返回验证失败', () => {
      const result = validateUsername('user@name');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('用户名只能包含字母、数字和下划线');
    });

    it('包含空格的用户名应该返回验证失败', () => {
      const result = validateUsername('user name');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('用户名只能包含字母、数字和下划线');
    });

    it('包含中文的用户名应该返回验证失败', () => {
      const result = validateUsername('用户名');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('用户名只能包含字母、数字和下划线');
    });

    it('包含连字符的用户名应该返回验证失败', () => {
      const result = validateUsername('user-name');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('用户名只能包含字母、数字和下划线');
    });
  });

  describe('边界情况', () => {
    it('前后有空格的用户名应该被 trim 后验证', () => {
      const result = validateUsername('  abc  ');
      expect(result.valid).toBe(true);
    });
  });
});

// ============================================================================
// validateEmail 测试
// Requirements: 3.3 - 表单字段输入时，提供实时验证反馈
// ============================================================================

describe('validateEmail', () => {
  describe('必填验证', () => {
    it('空字符串应该返回验证失败', () => {
      const result = validateEmail('');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('请输入邮箱');
    });

    it('只有空格的字符串应该返回验证失败', () => {
      const result = validateEmail('   ');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('请输入邮箱');
    });
  });

  describe('格式验证', () => {
    it('有效的邮箱地址应该返回验证成功', () => {
      expect(validateEmail('user@example.com').valid).toBe(true);
      expect(validateEmail('user.name@example.com').valid).toBe(true);
      expect(validateEmail('user+tag@example.com').valid).toBe(true);
      expect(validateEmail('user@subdomain.example.com').valid).toBe(true);
      expect(validateEmail('user123@example123.com').valid).toBe(true);
    });

    it('缺少 @ 符号的邮箱应该返回验证失败', () => {
      const result = validateEmail('userexample.com');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('请输入有效的邮箱地址');
    });

    it('缺少域名的邮箱应该返回验证失败', () => {
      const result = validateEmail('user@');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('请输入有效的邮箱地址');
    });

    it('缺少用户名的邮箱应该返回验证失败', () => {
      const result = validateEmail('@example.com');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('请输入有效的邮箱地址');
    });

    it('缺少顶级域名的邮箱应该返回验证失败', () => {
      const result = validateEmail('user@example');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('请输入有效的邮箱地址');
    });

    it('包含空格的邮箱应该返回验证失败', () => {
      const result = validateEmail('user @example.com');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('请输入有效的邮箱地址');
    });

    it('多个 @ 符号的邮箱应该返回验证失败', () => {
      const result = validateEmail('user@@example.com');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('请输入有效的邮箱地址');
    });
  });

  describe('边界情况', () => {
    it('前后有空格的邮箱应该被 trim 后验证', () => {
      const result = validateEmail('  user@example.com  ');
      expect(result.valid).toBe(true);
    });
  });
});

// ============================================================================
// validatePassword 测试
// Requirements: 3.3 - 表单字段输入时，提供实时验证反馈
// ============================================================================

describe('validatePassword', () => {
  describe('必填验证', () => {
    it('空字符串应该返回验证失败', () => {
      const result = validatePassword('');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('请输入密码');
    });
  });

  describe('长度验证', () => {
    it(`长度小于 ${PASSWORD_MIN_LENGTH} 的密码应该返回验证失败`, () => {
      const result = validatePassword('12345');
      expect(result.valid).toBe(false);
      expect(result.message).toBe(`密码至少 ${PASSWORD_MIN_LENGTH} 个字符`);
    });

    it(`长度等于 ${PASSWORD_MIN_LENGTH} 的密码应该返回验证成功`, () => {
      const result = validatePassword('123456');
      expect(result.valid).toBe(true);
      expect(result.message).toBeUndefined();
    });

    it(`长度等于 ${PASSWORD_MAX_LENGTH} 的密码应该返回验证成功`, () => {
      const result = validatePassword('a'.repeat(PASSWORD_MAX_LENGTH));
      expect(result.valid).toBe(true);
      expect(result.message).toBeUndefined();
    });

    it(`长度大于 ${PASSWORD_MAX_LENGTH} 的密码应该返回验证失败`, () => {
      const result = validatePassword('a'.repeat(PASSWORD_MAX_LENGTH + 1));
      expect(result.valid).toBe(false);
      expect(result.message).toBe(`密码最多 ${PASSWORD_MAX_LENGTH} 个字符`);
    });
  });

  describe('边界情况', () => {
    it('密码不应该被 trim（空格是有效字符）', () => {
      // 6 个空格是有效密码
      const result = validatePassword('      ');
      expect(result.valid).toBe(true);
    });

    it('包含特殊字符的密码应该返回验证成功', () => {
      expect(validatePassword('!@#$%^').valid).toBe(true);
      expect(validatePassword('密码123456').valid).toBe(true);
    });
  });
});

// ============================================================================
// validateStorageQuota 测试
// Requirements: 3.5 - 存储配额设置时，提供滑块和数字输入两种方式
// ============================================================================

describe('validateStorageQuota', () => {
  describe('必填验证', () => {
    it('NaN 应该返回验证失败', () => {
      const result = validateStorageQuota(NaN);
      expect(result.valid).toBe(false);
      expect(result.message).toBe('请设置存储配额');
    });
  });

  describe('范围验证', () => {
    it(`小于 ${STORAGE_QUOTA_MIN_GB} GB 的配额应该返回验证失败`, () => {
      const result = validateStorageQuota(0);
      expect(result.valid).toBe(false);
      expect(result.message).toBe(`存储配额至少 ${STORAGE_QUOTA_MIN_GB} GB`);
    });

    it(`小于 ${STORAGE_QUOTA_MIN_GB} GB 的小数配额应该返回验证失败`, () => {
      const result = validateStorageQuota(0.5);
      expect(result.valid).toBe(false);
      expect(result.message).toBe(`存储配额至少 ${STORAGE_QUOTA_MIN_GB} GB`);
    });

    it(`等于 ${STORAGE_QUOTA_MIN_GB} GB 的配额应该返回验证成功`, () => {
      const result = validateStorageQuota(STORAGE_QUOTA_MIN_GB);
      expect(result.valid).toBe(true);
      expect(result.message).toBeUndefined();
    });

    it(`等于 ${STORAGE_QUOTA_MAX_GB} GB (10 TB) 的配额应该返回验证成功`, () => {
      const result = validateStorageQuota(STORAGE_QUOTA_MAX_GB);
      expect(result.valid).toBe(true);
      expect(result.message).toBeUndefined();
    });

    it(`大于 ${STORAGE_QUOTA_MAX_GB} GB 的配额应该返回验证失败`, () => {
      const result = validateStorageQuota(STORAGE_QUOTA_MAX_GB + 1);
      expect(result.valid).toBe(false);
      expect(result.message).toBe(`存储配额最多 ${STORAGE_QUOTA_MAX_GB / 1024} TB`);
    });
  });

  describe('边界情况', () => {
    it('小数配额应该返回验证成功（在有效范围内）', () => {
      expect(validateStorageQuota(1.5).valid).toBe(true);
      expect(validateStorageQuota(100.5).valid).toBe(true);
    });

    it('负数配额应该返回验证失败', () => {
      const result = validateStorageQuota(-1);
      expect(result.valid).toBe(false);
      expect(result.message).toBe(`存储配额至少 ${STORAGE_QUOTA_MIN_GB} GB`);
    });
  });
});

// ============================================================================
// validateUsernameUnique 测试
// Requirements: 3.3 - 表单字段输入时，提供实时验证反馈，包括用户名唯一性检查
// ============================================================================

describe('validateUsernameUnique', () => {
  // 每个测试后重置检查函数
  afterEach(() => {
    setUsernameUniqueChecker(async () => true);
  });

  describe('同步验证', () => {
    it('空用户名应该返回同步验证失败', async () => {
      const result = await validateUsernameUnique('');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('请输入用户名');
    });

    it('格式无效的用户名应该返回同步验证失败', async () => {
      const result = await validateUsernameUnique('user@name');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('用户名只能包含字母、数字和下划线');
    });
  });

  describe('唯一性验证', () => {
    it('唯一的用户名应该返回验证成功', async () => {
      setUsernameUniqueChecker(async () => true);
      const result = await validateUsernameUnique('newuser');
      expect(result.valid).toBe(true);
      expect(result.message).toBeUndefined();
    });

    it('已存在的用户名应该返回验证失败', async () => {
      setUsernameUniqueChecker(async () => false);
      const result = await validateUsernameUnique('existinguser');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('用户名已存在');
    });

    it('网络错误时应该返回验证失败', async () => {
      setUsernameUniqueChecker(async () => {
        throw new Error('Network error');
      });
      const result = await validateUsernameUnique('testuser');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('无法验证用户名唯一性，请稍后重试');
    });
  });
});

// ============================================================================
// validateEmailUnique 测试
// Requirements: 3.3 - 表单字段输入时，提供实时验证反馈
// ============================================================================

describe('validateEmailUnique', () => {
  // 每个测试后重置检查函数
  afterEach(() => {
    setEmailUniqueChecker(async () => true);
  });

  describe('同步验证', () => {
    it('空邮箱应该返回同步验证失败', async () => {
      const result = await validateEmailUnique('');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('请输入邮箱');
    });

    it('格式无效的邮箱应该返回同步验证失败', async () => {
      const result = await validateEmailUnique('invalid');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('请输入有效的邮箱地址');
    });
  });

  describe('唯一性验证', () => {
    it('唯一的邮箱应该返回验证成功', async () => {
      setEmailUniqueChecker(async () => true);
      const result = await validateEmailUnique('new@example.com');
      expect(result.valid).toBe(true);
      expect(result.message).toBeUndefined();
    });

    it('已存在的邮箱应该返回验证失败', async () => {
      setEmailUniqueChecker(async () => false);
      const result = await validateEmailUnique('existing@example.com');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('邮箱已被使用');
    });

    it('网络错误时应该返回验证失败', async () => {
      setEmailUniqueChecker(async () => {
        throw new Error('Network error');
      });
      const result = await validateEmailUnique('test@example.com');
      expect(result.valid).toBe(false);
      expect(result.message).toBe('无法验证邮箱唯一性，请稍后重试');
    });
  });
});

// ============================================================================
// 类型导出测试
// ============================================================================

describe('类型导出', () => {
  it('ValidationResult 类型应该正确定义', () => {
    const validResult: ValidationResult = { valid: true };
    const invalidResult: ValidationResult = { valid: false, message: '错误' };
    
    expect(validResult.valid).toBe(true);
    expect(invalidResult.valid).toBe(false);
    expect(invalidResult.message).toBe('错误');
  });

  it('PasswordStrength 类型应该正确定义', () => {
    const weak: PasswordStrength = 'weak';
    const medium: PasswordStrength = 'medium';
    const strong: PasswordStrength = 'strong';
    
    expect(weak).toBe('weak');
    expect(medium).toBe('medium');
    expect(strong).toBe('strong');
  });
});
