/**
 * 安全中心工具函数模块
 * 
 * 提供安全中心功能所需的核心工具函数，包括：
 * - 安全评分到等级映射
 * - 安全事件类型翻译
 * - 安全级别样式获取
 * - 防火墙规则验证
 * - IP 地址验证
 * - CIDR 格式验证
 * 
 * @module security-utils
 * @see 需求 5.1, 6.3, 8.2, 8.3
 */

import type { 
  SecurityLevel, 
  SecurityEventType, 
  CreateFirewallRuleRequest,
  FirewallRuleType 
} from '@/types/security';

// ============================================================================
// 类型定义
// ============================================================================

/**
 * 安全等级信息
 */
export interface SecurityLevelInfo {
  /** 安全等级标签 */
  label: string;
  /** 安全等级英文标识 */
  level: 'safe' | 'good' | 'fair' | 'danger';
  /** 安全等级颜色 */
  color: string;
  /** 安全等级背景色 */
  bgColor: string;
  /** 安全等级边框色 */
  borderColor: string;
}

/**
 * 安全级别样式信息
 */
export interface LevelStyleInfo {
  /** 文本颜色类名 */
  textColor: string;
  /** 背景颜色类名 */
  bgColor: string;
  /** 边框颜色类名 */
  borderColor: string;
  /** 图标名称 */
  icon: string;
}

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
 * 防火墙规则验证结果
 */
export interface FirewallRuleValidationResult {
  /** 验证是否通过 */
  valid: boolean;
  /** 各字段的错误信息 */
  errors: {
    name?: string;
    type?: string;
    ipAddress?: string;
    ipRange?: string;
  };
}

// ============================================================================
// 常量定义
// ============================================================================

/**
 * 安全评分阈值
 * - 80-100: 安全 (Safe)
 * - 60-79: 良好 (Good)
 * - 40-59: 一般 (Fair)
 * - 0-39: 危险 (Danger)
 */
export const SECURITY_SCORE_THRESHOLDS = {
  SAFE: 80,
  GOOD: 60,
  FAIR: 40,
} as const;

/**
 * 安全事件类型中文翻译映射
 */
export const SECURITY_EVENT_TYPE_TRANSLATIONS: Record<SecurityEventType, string> = {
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
} as const;

/**
 * 有效的防火墙规则类型
 */
export const VALID_FIREWALL_RULE_TYPES: readonly FirewallRuleType[] = ['Allow', 'Block'] as const;

// ============================================================================
// 安全评分到等级映射函数
// ============================================================================

/**
 * 将安全评分映射到对应的安全等级
 * 
 * 映射规则：
 * - 80-100: 安全 (Safe) - 绿色
 * - 60-79: 良好 (Good) - 蓝色
 * - 40-59: 一般 (Fair) - 黄色
 * - 0-39: 危险 (Danger) - 红色
 * 
 * @param score - 安全评分（0-100）
 * @returns 安全等级信息对象
 * 
 * @example
 * getSecurityLevel(95) // => { label: '安全', level: 'safe', ... }
 * getSecurityLevel(75) // => { label: '良好', level: 'good', ... }
 * getSecurityLevel(50) // => { label: '一般', level: 'fair', ... }
 * getSecurityLevel(30) // => { label: '危险', level: 'danger', ... }
 * 
 * @see 需求 5.1 - 显示安全评分和对应的安全等级
 * @see 属性 4 - 安全评分到等级映射
 */
export function getSecurityLevel(score: number): SecurityLevelInfo {
  // 确保分数在有效范围内
  const normalizedScore = Math.max(0, Math.min(100, score));
  
  if (normalizedScore >= SECURITY_SCORE_THRESHOLDS.SAFE) {
    return {
      label: '安全',
      level: 'safe',
      color: 'text-green-600',
      bgColor: 'bg-green-100',
      borderColor: 'border-green-500',
    };
  }
  
  if (normalizedScore >= SECURITY_SCORE_THRESHOLDS.GOOD) {
    return {
      label: '良好',
      level: 'good',
      color: 'text-blue-600',
      bgColor: 'bg-blue-100',
      borderColor: 'border-blue-500',
    };
  }
  
  if (normalizedScore >= SECURITY_SCORE_THRESHOLDS.FAIR) {
    return {
      label: '一般',
      level: 'fair',
      color: 'text-yellow-600',
      bgColor: 'bg-yellow-100',
      borderColor: 'border-yellow-500',
    };
  }
  
  return {
    label: '危险',
    level: 'danger',
    color: 'text-red-600',
    bgColor: 'bg-red-100',
    borderColor: 'border-red-500',
  };
}

// ============================================================================
// 安全事件类型翻译函数
// ============================================================================

/**
 * 将安全事件类型翻译为中文
 * 
 * 支持所有定义的安全事件类型：
 * - FailedLogin: 登录失败
 * - SuccessfulLogin: 登录成功
 * - PasswordChanged: 密码修改
 * - TwoFactorEnabled: 两步验证已启用
 * - TwoFactorDisabled: 两步验证已禁用
 * - AccountLocked: 账户已锁定
 * - AccountUnlocked: 账户已解锁
 * - SuspiciousActivity: 可疑活动
 * - IpBlocked: IP 已阻止
 * - SessionTerminated: 会话已终止
 * 
 * @param eventType - 安全事件类型
 * @returns 中文翻译字符串
 * 
 * @example
 * translateEventType('FailedLogin') // => '登录失败'
 * translateEventType('TwoFactorEnabled') // => '两步验证已启用'
 * 
 * @see 需求 8.3 - 支持事件类型的中文显示
 * @see 属性 6 - 安全事件类型翻译完整性
 */
export function translateEventType(eventType: SecurityEventType): string {
  return SECURITY_EVENT_TYPE_TRANSLATIONS[eventType];
}

/**
 * 检查事件类型是否有对应的翻译
 * 
 * @param eventType - 安全事件类型
 * @returns 是否有对应的翻译
 */
export function hasEventTypeTranslation(eventType: string): eventType is SecurityEventType {
  return eventType in SECURITY_EVENT_TYPE_TRANSLATIONS;
}

// ============================================================================
// 安全级别样式获取函数
// ============================================================================

/**
 * 获取安全级别对应的样式信息
 * 
 * 为不同的安全级别提供对应的颜色和图标样式：
 * - Low: 绿色，信息图标
 * - Medium: 黄色，警告图标
 * - High: 橙色，警告图标
 * - Critical: 红色，错误图标
 * 
 * @param level - 安全级别
 * @returns 样式信息对象
 * 
 * @example
 * getLevelStyle('Low') // => { textColor: 'text-green-600', ... }
 * getLevelStyle('Critical') // => { textColor: 'text-red-600', ... }
 * 
 * @see 需求 8.2 - 为不同级别事件显示对应的图标和颜色标识
 */
export function getLevelStyle(level: SecurityLevel): LevelStyleInfo {
  switch (level) {
    case 'Low':
      return {
        textColor: 'text-green-600',
        bgColor: 'bg-green-100',
        borderColor: 'border-green-500',
        icon: 'info',
      };
    case 'Medium':
      return {
        textColor: 'text-yellow-600',
        bgColor: 'bg-yellow-100',
        borderColor: 'border-yellow-500',
        icon: 'warning',
      };
    case 'High':
      return {
        textColor: 'text-orange-600',
        bgColor: 'bg-orange-100',
        borderColor: 'border-orange-500',
        icon: 'warning',
      };
    case 'Critical':
      return {
        textColor: 'text-red-600',
        bgColor: 'bg-red-100',
        borderColor: 'border-red-500',
        icon: 'error',
      };
    default:
      // 默认返回中等级别样式
      return {
        textColor: 'text-gray-600',
        bgColor: 'bg-gray-100',
        borderColor: 'border-gray-500',
        icon: 'info',
      };
  }
}

// ============================================================================
// IP 地址验证函数
// ============================================================================

/**
 * IPv4 地址正则表达式
 * 匹配格式：xxx.xxx.xxx.xxx，每个部分为 0-255
 */
const IPV4_PATTERN = /^(?:(?:25[0-5]|2[0-4][0-9]|[01]?[0-9][0-9]?)\.){3}(?:25[0-5]|2[0-4][0-9]|[01]?[0-9][0-9]?)$/;

/**
 * 验证 IPv4 地址是否有效
 * 
 * 支持以下格式：
 * - 标准 IPv4 地址：如 192.168.1.1
 * - 通配符：* 表示匹配所有 IP
 * 
 * 验证规则：
 * - 必须是 4 个由点分隔的数字
 * - 每个数字必须在 0-255 范围内
 * - 不允许前导零（如 192.168.01.1 是无效的）
 * 
 * @param ip - IP 地址字符串
 * @returns 是否为有效的 IPv4 地址
 * 
 * @example
 * isValidIPAddress('192.168.1.1') // => true
 * isValidIPAddress('*') // => true（通配符）
 * isValidIPAddress('256.1.1.1') // => false（超出范围）
 * isValidIPAddress('192.168.1') // => false（格式不完整）
 * isValidIPAddress('abc.def.ghi.jkl') // => false（非数字）
 * 
 * @see 需求 6.3 - IP 地址必须有效
 * @see 属性 5 - 防火墙规则验证
 */
export function isValidIPAddress(ip: string): boolean {
  // 空字符串无效
  if (!ip || ip.trim() === '') {
    return false;
  }
  
  const trimmedIP = ip.trim();
  
  // 通配符是有效的
  if (trimmedIP === '*') {
    return true;
  }
  
  // 使用正则表达式验证 IPv4 格式
  return IPV4_PATTERN.test(trimmedIP);
}

// ============================================================================
// CIDR 格式验证函数
// ============================================================================

/**
 * CIDR 格式正则表达式
 * 匹配格式：xxx.xxx.xxx.xxx/xx，前缀长度为 0-32
 */
const CIDR_PATTERN = /^(?:(?:25[0-5]|2[0-4][0-9]|[01]?[0-9][0-9]?)\.){3}(?:25[0-5]|2[0-4][0-9]|[01]?[0-9][0-9]?)\/(?:3[0-2]|[12]?[0-9])$/;

/**
 * 验证 CIDR 格式是否有效
 * 
 * CIDR（无类别域间路由）格式用于表示 IP 地址范围。
 * 格式：IP地址/前缀长度，如 192.168.1.0/24
 * 
 * 验证规则：
 * - IP 地址部分必须是有效的 IPv4 地址
 * - 前缀长度必须在 0-32 范围内
 * - 必须包含斜杠分隔符
 * 
 * @param cidr - CIDR 格式字符串
 * @returns 是否为有效的 CIDR 格式
 * 
 * @example
 * isValidCIDR('192.168.1.0/24') // => true
 * isValidCIDR('10.0.0.0/8') // => true
 * isValidCIDR('192.168.1.0/33') // => false（前缀长度超出范围）
 * isValidCIDR('192.168.1.0') // => false（缺少前缀长度）
 * isValidCIDR('256.1.1.0/24') // => false（IP 地址无效）
 * 
 * @see 需求 6.3 - 如果提供 IP 范围，必须是有效的 CIDR 格式
 * @see 属性 5 - 防火墙规则验证
 */
export function isValidCIDR(cidr: string): boolean {
  // 空字符串无效
  if (!cidr || cidr.trim() === '') {
    return false;
  }
  
  const trimmedCIDR = cidr.trim();
  
  // 使用正则表达式验证 CIDR 格式
  return CIDR_PATTERN.test(trimmedCIDR);
}

// ============================================================================
// 防火墙规则验证函数
// ============================================================================

/**
 * 验证防火墙规则创建请求
 * 
 * 验证规则：
 * 1. 规则名称不能为空
 * 2. IP 地址必须是有效的 IPv4 地址或通配符 "*"
 * 3. 如果提供 IP 范围，必须是有效的 CIDR 格式
 * 4. 规则类型必须是 "Allow" 或 "Block"
 * 
 * @param rule - 防火墙规则创建请求
 * @returns 验证结果，包含是否有效和各字段的错误信息
 * 
 * @example
 * // 有效的规则
 * validateFirewallRule({
 *   name: '阻止恶意 IP',
 *   type: 'Block',
 *   ipAddress: '192.168.1.100',
 * })
 * // => { valid: true, errors: {} }
 * 
 * @example
 * // 无效的规则
 * validateFirewallRule({
 *   name: '',
 *   type: 'Invalid' as any,
 *   ipAddress: '256.1.1.1',
 *   ipRange: 'invalid',
 * })
 * // => { valid: false, errors: { name: '规则名称不能为空', ... } }
 * 
 * @see 需求 6.3 - 验证输入并创建规则
 * @see 属性 5 - 防火墙规则验证
 */
export function validateFirewallRule(
  rule: CreateFirewallRuleRequest
): FirewallRuleValidationResult {
  const errors: FirewallRuleValidationResult['errors'] = {};
  
  // 验证规则名称
  if (!rule.name || rule.name.trim() === '') {
    errors.name = '规则名称不能为空';
  }
  
  // 验证规则类型
  if (!VALID_FIREWALL_RULE_TYPES.includes(rule.type)) {
    errors.type = '规则类型必须是 "Allow" 或 "Block"';
  }
  
  // 验证 IP 地址
  if (!isValidIPAddress(rule.ipAddress)) {
    errors.ipAddress = 'IP 地址格式无效，请输入有效的 IPv4 地址或 "*"';
  }
  
  // 验证 IP 范围（如果提供）
  if (rule.ipRange !== undefined && rule.ipRange !== null && rule.ipRange !== '') {
    if (!isValidCIDR(rule.ipRange)) {
      errors.ipRange = 'IP 范围格式无效，请使用 CIDR 格式（如 192.168.1.0/24）';
    }
  }
  
  return {
    valid: Object.keys(errors).length === 0,
    errors,
  };
}

// ============================================================================
// 辅助函数
// ============================================================================

/**
 * 获取安全评分的颜色类名
 * 
 * @param score - 安全评分（0-100）
 * @returns Tailwind CSS 颜色类名
 * 
 * @example
 * getScoreColorClass(95) // => 'text-green-600'
 * getScoreColorClass(30) // => 'text-red-600'
 */
export function getScoreColorClass(score: number): string {
  return getSecurityLevel(score).color;
}

/**
 * 获取安全评分的进度条颜色类名
 * 
 * @param score - 安全评分（0-100）
 * @returns Tailwind CSS 背景颜色类名
 * 
 * @example
 * getScoreProgressColorClass(95) // => 'bg-green-500'
 * getScoreProgressColorClass(30) // => 'bg-red-500'
 */
export function getScoreProgressColorClass(score: number): string {
  const level = getSecurityLevel(score);
  switch (level.level) {
    case 'safe':
      return 'bg-green-500';
    case 'good':
      return 'bg-blue-500';
    case 'fair':
      return 'bg-yellow-500';
    case 'danger':
      return 'bg-red-500';
    default:
      return 'bg-gray-500';
  }
}

/**
 * 格式化安全评分显示
 * 
 * @param score - 安全评分（0-100）
 * @returns 格式化后的评分字符串
 * 
 * @example
 * formatSecurityScore(95.5) // => '96'
 * formatSecurityScore(30) // => '30'
 */
export function formatSecurityScore(score: number): string {
  return Math.round(Math.max(0, Math.min(100, score))).toString();
}

/**
 * 获取所有安全事件类型的翻译列表
 * 
 * @returns 事件类型和翻译的数组
 */
export function getAllEventTypeTranslations(): Array<{ type: SecurityEventType; label: string }> {
  return Object.entries(SECURITY_EVENT_TYPE_TRANSLATIONS).map(([type, label]) => ({
    type: type as SecurityEventType,
    label,
  }));
}

/**
 * 解析 CIDR 格式，提取 IP 地址和前缀长度
 * 
 * @param cidr - CIDR 格式字符串
 * @returns 解析结果，如果格式无效则返回 null
 * 
 * @example
 * parseCIDR('192.168.1.0/24') // => { ip: '192.168.1.0', prefixLength: 24 }
 * parseCIDR('invalid') // => null
 */
export function parseCIDR(cidr: string): { ip: string; prefixLength: number } | null {
  if (!isValidCIDR(cidr)) {
    return null;
  }
  
  const [ip, prefix] = cidr.trim().split('/');
  return {
    ip,
    prefixLength: parseInt(prefix, 10),
  };
}
