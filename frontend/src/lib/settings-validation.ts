/**
 * 设置验证工具函数模块
 * 
 * 提供系统设置功能所需的核心验证函数，包括：
 * - 数值验证（正数验证）
 * - 范围验证（安全设置范围）
 * - SMTP 端口验证
 * - 邮箱格式验证
 * - 人物合并请求验证
 * 
 * @module settings-validation
 * @see 需求 9.3, 9.4, 10.1, 10.2, 10.3, 11.2, 11.3, 1.5
 */

// ============================================================================
// 类型定义
// ============================================================================

/**
 * 验证结果接口
 */
export interface ValidationResult {
  /** 验证是否通过 */
  valid: boolean;
  /** 验证失败时的错误消息 */
  error?: string;
}

/**
 * 范围验证规则接口
 */
export interface RangeRule {
  /** 最小值（包含） */
  min: number;
  /** 最大值（包含） */
  max: number;
}

/**
 * 安全设置字段类型
 */
export type SecuritySettingField = 'maxLoginAttempts' | 'lockoutDuration' | 'sessionTimeout';

// ============================================================================
// 常量定义
// ============================================================================

/**
 * 安全设置验证规则
 * 
 * - maxLoginAttempts: 最大登录尝试次数，范围 1-20
 * - lockoutDuration: 账户锁定时长（分钟），范围 1-1440（最多 24 小时）
 * - sessionTimeout: 会话超时时间（分钟），范围 5-10080（最多 7 天）
 * 
 * @see 需求 10.1, 10.2, 10.3
 */
export const VALIDATION_RULES: Record<SecuritySettingField, RangeRule> = {
  maxLoginAttempts: { min: 1, max: 20 },
  lockoutDuration: { min: 1, max: 1440 },
  sessionTimeout: { min: 5, max: 10080 },
} as const;

/**
 * SMTP 端口范围
 * 有效端口范围：1-65535
 * 
 * @see 需求 11.2
 */
export const SMTP_PORT_RANGE: RangeRule = {
  min: 1,
  max: 65535,
} as const;

/**
 * 人物合并请求的最小 ID 数量
 * 
 * @see 需求 1.5
 */
export const MIN_MERGE_PERSON_IDS = 2;

// ============================================================================
// 数值验证函数
// ============================================================================

/**
 * 验证输入值是否为有效的正数
 * 
 * 验证规则：
 * 1. 输入必须能解析为有效数字
 * 2. 解析后的数值必须大于 0
 * 3. 不接受 NaN、Infinity 等特殊值
 * 
 * @param value - 要验证的输入值（字符串或数字）
 * @param fieldName - 字段名称，用于生成错误消息（可选）
 * @returns 验证结果
 * 
 * @example
 * validatePositiveNumber('10') // => { valid: true }
 * validatePositiveNumber('0') // => { valid: false, error: '请输入有效的正数' }
 * validatePositiveNumber('-5') // => { valid: false, error: '请输入有效的正数' }
 * validatePositiveNumber('abc') // => { valid: false, error: '请输入有效的正数' }
 * validatePositiveNumber('10.5') // => { valid: true }
 * validatePositiveNumber('10', '存储配额') // => { valid: true }
 * validatePositiveNumber('0', '存储配额') // => { valid: false, error: '请输入有效的存储配额' }
 * 
 * @see 需求 9.3 - 验证默认存储配额输入
 * @see 需求 9.4 - 验证最大文件大小输入
 * @see 属性 7 - 数值输入验证
 */
export function validatePositiveNumber(
  value: string | number,
  fieldName?: string
): ValidationResult {
  // 将输入转换为数字
  const num = typeof value === 'string' ? parseFloat(value) : value;
  
  // 检查是否为有效数字
  if (typeof num !== 'number' || isNaN(num) || !isFinite(num)) {
    return {
      valid: false,
      error: fieldName ? `请输入有效的${fieldName}` : '请输入有效的正数',
    };
  }
  
  // 检查是否为正数（大于 0）
  if (num <= 0) {
    return {
      valid: false,
      error: fieldName ? `请输入有效的${fieldName}` : '请输入有效的正数',
    };
  }
  
  return { valid: true };
}

// ============================================================================
// 范围验证函数
// ============================================================================

/**
 * 验证输入值是否在指定范围内
 * 
 * 验证规则：
 * 1. 输入必须能解析为有效整数
 * 2. 解析后的数值必须在指定范围内（包含边界值）
 * 3. 不接受小数、NaN、Infinity 等特殊值
 * 
 * @param value - 要验证的输入值（字符串或数字）
 * @param rule - 范围规则，包含 min 和 max
 * @returns 验证结果，失败时包含范围信息
 * 
 * @example
 * validateRange('5', { min: 1, max: 20 }) // => { valid: true }
 * validateRange('0', { min: 1, max: 20 }) // => { valid: false, error: '值必须在 1 到 20 之间' }
 * validateRange('25', { min: 1, max: 20 }) // => { valid: false, error: '值必须在 1 到 20 之间' }
 * validateRange('abc', { min: 1, max: 20 }) // => { valid: false, error: '请输入有效的整数' }
 * validateRange('5.5', { min: 1, max: 20 }) // => { valid: false, error: '请输入有效的整数' }
 * 
 * @see 需求 10.1 - 最大登录尝试次数范围验证
 * @see 需求 10.2 - 账户锁定时长范围验证
 * @see 需求 10.3 - 会话超时时间范围验证
 * @see 属性 8 - 范围输入验证
 */
export function validateRange(
  value: string | number,
  rule: RangeRule
): ValidationResult {
  // 将输入转换为数字
  const strValue = typeof value === 'number' ? value.toString() : value;
  const num = parseFloat(strValue);
  
  // 检查是否为有效数字
  if (isNaN(num) || !isFinite(num)) {
    return {
      valid: false,
      error: '请输入有效的整数',
    };
  }
  
  // 检查是否为整数
  if (!Number.isInteger(num)) {
    return {
      valid: false,
      error: '请输入有效的整数',
    };
  }
  
  // 检查是否在范围内
  if (num < rule.min || num > rule.max) {
    return {
      valid: false,
      error: `值必须在 ${rule.min} 到 ${rule.max} 之间`,
    };
  }
  
  return { valid: true };
}

/**
 * 验证安全设置字段值
 * 
 * 根据字段类型自动选择对应的验证规则进行范围验证。
 * 
 * @param field - 安全设置字段名称
 * @param value - 要验证的输入值
 * @returns 验证结果
 * 
 * @example
 * validateSecuritySetting('maxLoginAttempts', '10') // => { valid: true }
 * validateSecuritySetting('lockoutDuration', '1500') // => { valid: false, error: '值必须在 1 到 1440 之间' }
 * validateSecuritySetting('sessionTimeout', '3') // => { valid: false, error: '值必须在 5 到 10080 之间' }
 * 
 * @see 需求 10.1, 10.2, 10.3
 */
export function validateSecuritySetting(
  field: SecuritySettingField,
  value: string | number
): ValidationResult {
  const rule = VALIDATION_RULES[field];
  return validateRange(value, rule);
}

// ============================================================================
// SMTP 端口验证函数
// ============================================================================

/**
 * 验证 SMTP 端口是否有效
 * 
 * 验证规则：
 * 1. 输入必须能解析为有效整数
 * 2. 端口号必须在 1-65535 范围内
 * 
 * 常用 SMTP 端口：
 * - 25: 标准 SMTP
 * - 465: SMTPS (SSL)
 * - 587: SMTP with STARTTLS
 * 
 * @param value - 要验证的端口值（字符串或数字）
 * @returns 验证结果
 * 
 * @example
 * validateSMTPPort('587') // => { valid: true }
 * validateSMTPPort('25') // => { valid: true }
 * validateSMTPPort('0') // => { valid: false, error: 'SMTP 端口必须在 1 到 65535 之间' }
 * validateSMTPPort('70000') // => { valid: false, error: 'SMTP 端口必须在 1 到 65535 之间' }
 * validateSMTPPort('abc') // => { valid: false, error: '请输入有效的端口号' }
 * validateSMTPPort('587.5') // => { valid: false, error: '请输入有效的端口号' }
 * 
 * @see 需求 11.2 - SMTP 端口验证（1-65535）
 * @see 属性 9 - SMTP 端口验证
 */
export function validateSMTPPort(value: string | number): ValidationResult {
  // 将输入转换为数字
  const strValue = typeof value === 'number' ? value.toString() : value;
  const num = parseFloat(strValue);
  
  // 检查是否为有效数字
  if (isNaN(num) || !isFinite(num)) {
    return {
      valid: false,
      error: '请输入有效的端口号',
    };
  }
  
  // 检查是否为整数
  if (!Number.isInteger(num)) {
    return {
      valid: false,
      error: '请输入有效的端口号',
    };
  }
  
  // 检查是否在有效端口范围内
  if (num < SMTP_PORT_RANGE.min || num > SMTP_PORT_RANGE.max) {
    return {
      valid: false,
      error: `SMTP 端口必须在 ${SMTP_PORT_RANGE.min} 到 ${SMTP_PORT_RANGE.max} 之间`,
    };
  }
  
  return { valid: true };
}

// ============================================================================
// 邮箱格式验证函数
// ============================================================================

/**
 * 邮箱格式正则表达式
 * 
 * 基本验证规则：
 * - 必须包含 @ 符号
 * - @ 前面必须有字符（本地部分）
 * - @ 后面必须有字符（域名部分）
 * - 域名部分必须包含至少一个点号
 * - 点号前后必须有字符
 * 
 * 注意：这是一个基本的邮箱格式验证，不是完全符合 RFC 5322 的严格验证。
 * 对于生产环境，建议结合服务端验证或发送验证邮件。
 */
const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

/**
 * 验证邮箱格式是否有效
 * 
 * 验证规则：
 * 1. 必须包含 @ 符号
 * 2. @ 前面必须有字符（本地部分）
 * 3. @ 后面必须有字符（域名部分）
 * 4. 域名部分必须包含至少一个点号
 * 5. 不能包含空格
 * 
 * @param email - 要验证的邮箱地址
 * @returns 验证结果
 * 
 * @example
 * validateEmail('user@example.com') // => { valid: true }
 * validateEmail('user.name@example.co.jp') // => { valid: true }
 * validateEmail('user@example') // => { valid: false, error: '请输入有效的邮箱地址' }
 * validateEmail('userexample.com') // => { valid: false, error: '请输入有效的邮箱地址' }
 * validateEmail('@example.com') // => { valid: false, error: '请输入有效的邮箱地址' }
 * validateEmail('user@.com') // => { valid: false, error: '请输入有效的邮箱地址' }
 * validateEmail('') // => { valid: false, error: '请输入有效的邮箱地址' }
 * 
 * @see 需求 11.3 - 验证发件人邮箱格式
 * @see 属性 10 - 邮箱格式验证
 */
export function validateEmail(email: string): ValidationResult {
  // 空字符串无效
  if (!email || email.trim() === '') {
    return {
      valid: false,
      error: '请输入有效的邮箱地址',
    };
  }
  
  const trimmedEmail = email.trim();
  
  // 使用正则表达式验证邮箱格式
  if (!EMAIL_PATTERN.test(trimmedEmail)) {
    return {
      valid: false,
      error: '请输入有效的邮箱地址',
    };
  }
  
  return { valid: true };
}

// ============================================================================
// 人物合并请求验证函数
// ============================================================================

/**
 * 人物合并请求接口
 */
export interface MergePersonsRequest {
  /** 要合并的人物 ID 数组 */
  personIds: string[];
  /** 合并后的人物名称（可选） */
  name?: string;
}

/**
 * 验证人物合并请求是否有效
 * 
 * 验证规则：
 * 1. personIds 数组必须存在
 * 2. personIds 数组必须包含至少 2 个 ID
 * 3. personIds 数组中的 ID 必须是不同的（去重后仍需至少 2 个）
 * 4. 每个 ID 不能为空字符串
 * 
 * @param request - 人物合并请求
 * @returns 验证结果
 * 
 * @example
 * validateMergeRequest({ personIds: ['id1', 'id2'] }) // => { valid: true }
 * validateMergeRequest({ personIds: ['id1', 'id2', 'id3'], name: '张三' }) // => { valid: true }
 * validateMergeRequest({ personIds: ['id1'] }) // => { valid: false, error: '请至少选择 2 个不同的人物进行合并' }
 * validateMergeRequest({ personIds: [] }) // => { valid: false, error: '请至少选择 2 个不同的人物进行合并' }
 * validateMergeRequest({ personIds: ['id1', 'id1'] }) // => { valid: false, error: '请至少选择 2 个不同的人物进行合并' }
 * validateMergeRequest({ personIds: ['id1', ''] }) // => { valid: false, error: '人物 ID 不能为空' }
 * 
 * @see 需求 1.5 - 用户选择多个人物进行合并
 * @see 属性 11 - 人物合并请求验证
 */
export function validateMergeRequest(request: MergePersonsRequest): ValidationResult {
  // 检查 personIds 是否存在
  if (!request.personIds || !Array.isArray(request.personIds)) {
    return {
      valid: false,
      error: '请至少选择 2 个不同的人物进行合并',
    };
  }
  
  // 检查是否有空字符串 ID
  const hasEmptyId = request.personIds.some(id => !id || id.trim() === '');
  if (hasEmptyId) {
    return {
      valid: false,
      error: '人物 ID 不能为空',
    };
  }
  
  // 去重并检查数量
  const uniqueIds = new Set(request.personIds.map(id => id.trim()));
  
  if (uniqueIds.size < MIN_MERGE_PERSON_IDS) {
    return {
      valid: false,
      error: '请至少选择 2 个不同的人物进行合并',
    };
  }
  
  return { valid: true };
}

// ============================================================================
// 辅助函数
// ============================================================================

/**
 * 获取安全设置字段的验证规则
 * 
 * @param field - 安全设置字段名称
 * @returns 对应的范围规则
 * 
 * @example
 * getSecuritySettingRule('maxLoginAttempts') // => { min: 1, max: 20 }
 */
export function getSecuritySettingRule(field: SecuritySettingField): RangeRule {
  return VALIDATION_RULES[field];
}

/**
 * 获取安全设置字段的中文名称
 * 
 * @param field - 安全设置字段名称
 * @returns 中文名称
 * 
 * @example
 * getSecuritySettingLabel('maxLoginAttempts') // => '最大登录尝试次数'
 */
export function getSecuritySettingLabel(field: SecuritySettingField): string {
  const labels: Record<SecuritySettingField, string> = {
    maxLoginAttempts: '最大登录尝试次数',
    lockoutDuration: '账户锁定时长',
    sessionTimeout: '会话超时时间',
  };
  return labels[field];
}

/**
 * 批量验证多个字段
 * 
 * @param validations - 验证函数数组
 * @returns 第一个失败的验证结果，或成功结果
 * 
 * @example
 * const result = validateAll([
 *   () => validatePositiveNumber('10'),
 *   () => validateEmail('user@example.com'),
 * ]);
 */
export function validateAll(
  validations: Array<() => ValidationResult>
): ValidationResult {
  for (const validate of validations) {
    const result = validate();
    if (!result.valid) {
      return result;
    }
  }
  return { valid: true };
}

/**
 * 验证存储配额输入
 * 
 * @param value - 存储配额值（GB）
 * @returns 验证结果
 * 
 * @see 需求 9.3
 */
export function validateStorageQuota(value: string | number): ValidationResult {
  return validatePositiveNumber(value, '存储配额');
}

/**
 * 验证最大文件大小输入
 * 
 * @param value - 最大文件大小值（GB）
 * @returns 验证结果
 * 
 * @see 需求 9.4
 */
export function validateMaxFileSize(value: string | number): ValidationResult {
  return validatePositiveNumber(value, '文件大小');
}
