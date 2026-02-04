/**
 * 表单验证工具函数
 * 
 * 本模块提供用户管理相关的表单验证功能，包括：
 * - 密码强度计算
 * - 用户名验证
 * - 邮箱验证
 * - 密码验证
 * - 存储配额验证
 * - 异步唯一性验证（用户名/邮箱）
 */

// ============================================================================
// 验证结果类型定义
// ============================================================================

/**
 * 验证结果接口
 */
export interface ValidationResult {
  /** 验证是否通过 */
  valid: boolean;
  /** 验证失败时的错误消息 */
  message?: string;
}

// ============================================================================
// 验证常量定义
// ============================================================================

/** 用户名最小长度 */
export const USERNAME_MIN_LENGTH = 3;

/** 用户名最大长度 */
export const USERNAME_MAX_LENGTH = 32;

/** 用户名格式正则表达式（只能包含字母、数字和下划线） */
export const USERNAME_PATTERN = /^[a-zA-Z0-9_]+$/;

/** 邮箱格式正则表达式 */
export const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

/** 密码最小长度 */
export const PASSWORD_MIN_LENGTH = 6;

/** 密码最大长度 */
export const PASSWORD_MAX_LENGTH = 128;

/** 存储配额最小值（GB） */
export const STORAGE_QUOTA_MIN_GB = 1;

/** 存储配额最大值（GB，10 TB = 10240 GB） */
export const STORAGE_QUOTA_MAX_GB = 10240;

// ============================================================================
// 用户名验证
// Requirements: 3.3 - 表单字段输入时，提供实时验证反馈
// Property 5: 表单验证正确性
// ============================================================================

/**
 * 验证用户名
 * 
 * 验证规则：
 * 1. 必填验证 - 用户名不能为空
 * 2. 长度验证 - 3-32 字符
 * 3. 格式验证 - 只能包含字母、数字和下划线
 * 
 * @param username - 用户名字符串
 * @returns 验证结果（valid: boolean, message?: string）
 * 
 * @example
 * validateUsername('') // => { valid: false, message: '请输入用户名' }
 * validateUsername('ab') // => { valid: false, message: '用户名至少 3 个字符' }
 * validateUsername('a'.repeat(33)) // => { valid: false, message: '用户名最多 32 个字符' }
 * validateUsername('user@name') // => { valid: false, message: '用户名只能包含字母、数字和下划线' }
 * validateUsername('valid_user123') // => { valid: true }
 */
export function validateUsername(username: string): ValidationResult {
  // 必填验证
  if (!username || username.trim().length === 0) {
    return {
      valid: false,
      message: '请输入用户名',
    };
  }
  
  const trimmedUsername = username.trim();
  
  // 长度验证 - 最小长度
  if (trimmedUsername.length < USERNAME_MIN_LENGTH) {
    return {
      valid: false,
      message: `用户名至少 ${USERNAME_MIN_LENGTH} 个字符`,
    };
  }
  
  // 长度验证 - 最大长度
  if (trimmedUsername.length > USERNAME_MAX_LENGTH) {
    return {
      valid: false,
      message: `用户名最多 ${USERNAME_MAX_LENGTH} 个字符`,
    };
  }
  
  // 格式验证 - 只能包含字母、数字和下划线
  if (!USERNAME_PATTERN.test(trimmedUsername)) {
    return {
      valid: false,
      message: '用户名只能包含字母、数字和下划线',
    };
  }
  
  return { valid: true };
}

// ============================================================================
// 邮箱验证
// Requirements: 3.3 - 表单字段输入时，提供实时验证反馈
// Property 5: 表单验证正确性
// ============================================================================

/**
 * 验证邮箱地址
 * 
 * 验证规则：
 * 1. 必填验证 - 邮箱不能为空
 * 2. 格式验证 - 必须是有效的邮箱地址格式
 * 
 * @param email - 邮箱地址字符串
 * @returns 验证结果（valid: boolean, message?: string）
 * 
 * @example
 * validateEmail('') // => { valid: false, message: '请输入邮箱' }
 * validateEmail('invalid') // => { valid: false, message: '请输入有效的邮箱地址' }
 * validateEmail('user@example.com') // => { valid: true }
 */
export function validateEmail(email: string): ValidationResult {
  // 必填验证
  if (!email || email.trim().length === 0) {
    return {
      valid: false,
      message: '请输入邮箱',
    };
  }
  
  const trimmedEmail = email.trim();
  
  // 格式验证
  if (!EMAIL_PATTERN.test(trimmedEmail)) {
    return {
      valid: false,
      message: '请输入有效的邮箱地址',
    };
  }
  
  return { valid: true };
}

// ============================================================================
// 密码验证
// Requirements: 3.3 - 表单字段输入时，提供实时验证反馈
// Property 5: 表单验证正确性
// ============================================================================

/**
 * 验证密码
 * 
 * 验证规则：
 * 1. 必填验证 - 密码不能为空
 * 2. 长度验证 - 6-128 字符
 * 
 * @param password - 密码字符串
 * @returns 验证结果（valid: boolean, message?: string）
 * 
 * @example
 * validatePassword('') // => { valid: false, message: '请输入密码' }
 * validatePassword('12345') // => { valid: false, message: '密码至少 6 个字符' }
 * validatePassword('a'.repeat(129)) // => { valid: false, message: '密码最多 128 个字符' }
 * validatePassword('validPassword123') // => { valid: true }
 */
export function validatePassword(password: string): ValidationResult {
  // 必填验证
  if (!password || password.length === 0) {
    return {
      valid: false,
      message: '请输入密码',
    };
  }
  
  // 长度验证 - 最小长度
  if (password.length < PASSWORD_MIN_LENGTH) {
    return {
      valid: false,
      message: `密码至少 ${PASSWORD_MIN_LENGTH} 个字符`,
    };
  }
  
  // 长度验证 - 最大长度
  if (password.length > PASSWORD_MAX_LENGTH) {
    return {
      valid: false,
      message: `密码最多 ${PASSWORD_MAX_LENGTH} 个字符`,
    };
  }
  
  return { valid: true };
}

// ============================================================================
// 存储配额验证
// Requirements: 3.5 - 存储配额设置时，提供滑块和数字输入两种方式
// Property 5: 表单验证正确性
// ============================================================================

/**
 * 验证存储配额
 * 
 * 验证规则：
 * 1. 必填验证 - 配额不能为空或无效
 * 2. 范围验证 - 1 GB - 10 TB（10240 GB）
 * 
 * @param quota - 存储配额（单位：GB）
 * @returns 验证结果（valid: boolean, message?: string）
 * 
 * @example
 * validateStorageQuota(NaN) // => { valid: false, message: '请设置存储配额' }
 * validateStorageQuota(0) // => { valid: false, message: '存储配额至少 1 GB' }
 * validateStorageQuota(0.5) // => { valid: false, message: '存储配额至少 1 GB' }
 * validateStorageQuota(10241) // => { valid: false, message: '存储配额最多 10 TB' }
 * validateStorageQuota(100) // => { valid: true }
 */
export function validateStorageQuota(quota: number): ValidationResult {
  // 必填验证 - 检查是否为有效数字
  if (quota === null || quota === undefined || Number.isNaN(quota)) {
    return {
      valid: false,
      message: '请设置存储配额',
    };
  }
  
  // 范围验证 - 最小值
  if (quota < STORAGE_QUOTA_MIN_GB) {
    return {
      valid: false,
      message: `存储配额至少 ${STORAGE_QUOTA_MIN_GB} GB`,
    };
  }
  
  // 范围验证 - 最大值
  if (quota > STORAGE_QUOTA_MAX_GB) {
    return {
      valid: false,
      message: `存储配额最多 ${STORAGE_QUOTA_MAX_GB / 1024} TB`,
    };
  }
  
  return { valid: true };
}

// ============================================================================
// 异步唯一性验证
// Requirements: 3.3 - 表单字段输入时，提供实时验证反馈，包括用户名唯一性检查
// ============================================================================

/**
 * 异步验证函数类型
 * 用于检查用户名或邮箱的唯一性
 */
export type AsyncValidationFn = (value: string) => Promise<boolean>;

/**
 * 默认的用户名唯一性检查函数
 * 实际使用时应替换为真实的 API 调用
 */
let checkUsernameUniqueFn: AsyncValidationFn = async () => true;

/**
 * 默认的邮箱唯一性检查函数
 * 实际使用时应替换为真实的 API 调用
 */
let checkEmailUniqueFn: AsyncValidationFn = async () => true;

/**
 * 设置用户名唯一性检查函数
 * 
 * @param fn - 异步检查函数，返回 true 表示用户名可用
 */
export function setUsernameUniqueChecker(fn: AsyncValidationFn): void {
  checkUsernameUniqueFn = fn;
}

/**
 * 设置邮箱唯一性检查函数
 * 
 * @param fn - 异步检查函数，返回 true 表示邮箱可用
 */
export function setEmailUniqueChecker(fn: AsyncValidationFn): void {
  checkEmailUniqueFn = fn;
}

/**
 * 异步验证用户名唯一性
 * 
 * 首先执行同步验证，通过后再检查唯一性。
 * 
 * @param username - 用户名字符串
 * @returns Promise<ValidationResult> - 验证结果
 * 
 * @example
 * // 假设 'admin' 已存在
 * await validateUsernameUnique('admin') // => { valid: false, message: '用户名已存在' }
 * await validateUsernameUnique('newuser') // => { valid: true }
 */
export async function validateUsernameUnique(username: string): Promise<ValidationResult> {
  // 首先执行同步验证
  const syncResult = validateUsername(username);
  if (!syncResult.valid) {
    return syncResult;
  }
  
  // 检查唯一性
  try {
    const isUnique = await checkUsernameUniqueFn(username.trim());
    if (!isUnique) {
      return {
        valid: false,
        message: '用户名已存在',
      };
    }
    return { valid: true };
  } catch {
    // 网络错误时返回验证失败
    return {
      valid: false,
      message: '无法验证用户名唯一性，请稍后重试',
    };
  }
}

/**
 * 异步验证邮箱唯一性
 * 
 * 首先执行同步验证，通过后再检查唯一性。
 * 
 * @param email - 邮箱地址字符串
 * @returns Promise<ValidationResult> - 验证结果
 * 
 * @example
 * // 假设 'admin@example.com' 已存在
 * await validateEmailUnique('admin@example.com') // => { valid: false, message: '邮箱已被使用' }
 * await validateEmailUnique('new@example.com') // => { valid: true }
 */
export async function validateEmailUnique(email: string): Promise<ValidationResult> {
  // 首先执行同步验证
  const syncResult = validateEmail(email);
  if (!syncResult.valid) {
    return syncResult;
  }
  
  // 检查唯一性
  try {
    const isUnique = await checkEmailUniqueFn(email.trim());
    if (!isUnique) {
      return {
        valid: false,
        message: '邮箱已被使用',
      };
    }
    return { valid: true };
  } catch {
    // 网络错误时返回验证失败
    return {
      valid: false,
      message: '无法验证邮箱唯一性，请稍后重试',
    };
  }
}

// ============================================================================
// 密码强度计算
// Requirements: 3.4 - 密码字段输入时，展示密码强度指示器和密码要求提示
// Property 6: 密码强度计算正确性
// ============================================================================

/**
 * 密码强度等级类型
 */
export type PasswordStrength = 'weak' | 'medium' | 'strong';

/**
 * 字符类型枚举
 */
type CharacterType = 'lowercase' | 'uppercase' | 'digit' | 'special';

/**
 * 检测密码中包含的字符类型
 * 
 * @param password - 密码字符串
 * @returns 包含的字符类型集合
 */
function detectCharacterTypes(password: string): Set<CharacterType> {
  const types = new Set<CharacterType>();
  
  // 检测小写字母
  if (/[a-z]/.test(password)) {
    types.add('lowercase');
  }
  
  // 检测大写字母
  if (/[A-Z]/.test(password)) {
    types.add('uppercase');
  }
  
  // 检测数字
  if (/[0-9]/.test(password)) {
    types.add('digit');
  }
  
  // 检测特殊字符（非字母数字字符）
  if (/[^a-zA-Z0-9]/.test(password)) {
    types.add('special');
  }
  
  return types;
}

/**
 * 计算密码强度
 * 
 * 根据密码长度和字符类型多样性计算密码强度等级。
 * 
 * 强度计算规则：
 * - **弱 (weak)**：长度 < 6 或只有一种字符类型
 * - **中 (medium)**：长度 >= 6 且有 2-3 种字符类型
 * - **强 (strong)**：长度 >= 8 且有 4 种字符类型，或长度 >= 12 且有 3 种以上字符类型
 * 
 * @param password - 密码字符串
 * @returns 密码强度等级：'weak' | 'medium' | 'strong'
 * 
 * @example
 * calculatePasswordStrength('') // => 'weak'（空密码）
 * calculatePasswordStrength('abc') // => 'weak'（太短）
 * calculatePasswordStrength('abcdef') // => 'weak'（只有一种字符类型）
 * calculatePasswordStrength('Abc123') // => 'medium'（6位，3种字符类型）
 * calculatePasswordStrength('Abc123!@') // => 'strong'（8位，4种字符类型）
 * calculatePasswordStrength('Abcdefghijk1') // => 'strong'（12位，3种字符类型）
 */
export function calculatePasswordStrength(password: string): PasswordStrength {
  // 空密码或空字符串视为弱密码
  if (!password || password.length === 0) {
    return 'weak';
  }
  
  const length = password.length;
  const characterTypes = detectCharacterTypes(password);
  const typeCount = characterTypes.size;
  
  // 规则 1：长度 < 6 为弱密码
  if (length < 6) {
    return 'weak';
  }
  
  // 规则 2：只有一种字符类型为弱密码
  if (typeCount <= 1) {
    return 'weak';
  }
  
  // 规则 3：强密码条件
  // - 长度 >= 8 且有 4 种字符类型
  // - 或长度 >= 12 且有 3 种以上字符类型
  if ((length >= 8 && typeCount === 4) || (length >= 12 && typeCount >= 3)) {
    return 'strong';
  }
  
  // 规则 4：中等密码
  // 长度 >= 6 且有 2-3 种字符类型
  return 'medium';
}

/**
 * 获取密码强度的详细信息
 * 
 * @param password - 密码字符串
 * @returns 密码强度详细信息
 */
export interface PasswordStrengthInfo {
  /** 强度等级 */
  strength: PasswordStrength;
  /** 密码长度 */
  length: number;
  /** 字符类型数量 */
  typeCount: number;
  /** 包含的字符类型 */
  types: {
    hasLowercase: boolean;
    hasUppercase: boolean;
    hasDigit: boolean;
    hasSpecial: boolean;
  };
  /** 改进建议 */
  suggestions: string[];
}

/**
 * 获取密码强度的详细信息
 * 
 * @param password - 密码字符串
 * @returns 密码强度详细信息，包括强度等级、字符类型分析和改进建议
 * 
 * @example
 * getPasswordStrengthInfo('abc123')
 * // => {
 * //   strength: 'medium',
 * //   length: 6,
 * //   typeCount: 2,
 * //   types: { hasLowercase: true, hasUppercase: false, hasDigit: true, hasSpecial: false },
 * //   suggestions: ['添加大写字母', '添加特殊字符']
 * // }
 */
export function getPasswordStrengthInfo(password: string): PasswordStrengthInfo {
  const characterTypes = detectCharacterTypes(password);
  const strength = calculatePasswordStrength(password);
  
  const types = {
    hasLowercase: characterTypes.has('lowercase'),
    hasUppercase: characterTypes.has('uppercase'),
    hasDigit: characterTypes.has('digit'),
    hasSpecial: characterTypes.has('special'),
  };
  
  // 生成改进建议
  const suggestions: string[] = [];
  
  if (password.length < 8) {
    suggestions.push('增加密码长度至少 8 个字符');
  }
  
  if (!types.hasLowercase) {
    suggestions.push('添加小写字母');
  }
  
  if (!types.hasUppercase) {
    suggestions.push('添加大写字母');
  }
  
  if (!types.hasDigit) {
    suggestions.push('添加数字');
  }
  
  if (!types.hasSpecial) {
    suggestions.push('添加特殊字符（如 !@#$%^&*）');
  }
  
  return {
    strength,
    length: password.length,
    typeCount: characterTypes.size,
    types,
    suggestions,
  };
}
