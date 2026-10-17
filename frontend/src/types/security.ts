// 安全中心类型定义

import type { Pagination } from './file';

export type SecurityLevel = 'Low' | 'Medium' | 'High' | 'Critical';
export type FirewallRuleType = 'Allow' | 'Block';
export type TwoFactorMethod = 'Authenticator' | 'Email' | 'SMS';
export type SecurityEventType =
  | 'FailedLogin'
  | 'SuccessfulLogin'
  | 'PasswordChanged'
  | 'TwoFactorEnabled'
  | 'TwoFactorDisabled'
  | 'AccountLocked'
  | 'AccountUnlocked'
  | 'SuspiciousActivity'
  | 'IpBlocked'
  | 'SessionTerminated';

export interface SecurityStatus {
  securityScore: number;
  twoFactorEnabled: boolean;
  firewallEnabled: boolean;
  activeSessions: number;
  blockedIPs: number;
  failedLoginAttempts: number;
  lastSecurityScan: string | null;
  recommendations: SecurityRecommendation[];
}

export interface SecurityRecommendation {
  id: string;
  title: string;
  description: string;
  level: SecurityLevel;
  isResolved: boolean;
}

export interface FirewallRule {
  id: string;
  name: string;
  type: FirewallRuleType;
  ipAddress: string;
  ipRange: string | null;
  isEnabled: boolean;
  description: string | null;
  createdAt: string;
  hitCount: number;
}

export interface CreateFirewallRuleRequest {
  name: string;
  type: FirewallRuleType;
  ipAddress: string;
  ipRange?: string;
  description?: string;
}

export interface UpdateFirewallRuleRequest {
  name?: string;
  type?: FirewallRuleType;
  ipAddress?: string;
  ipRange?: string;
  isEnabled?: boolean;
  description?: string;
}

export interface LoginProtection {
  isEnabled: boolean;
  maxFailedAttempts: number;
  lockoutDurationMinutes: number;
  ipWhitelistEnabled: boolean;
  ipWhitelist: string[];
  captchaEnabled: boolean;
  captchaThreshold: number;
}

export interface UpdateLoginProtectionRequest {
  isEnabled?: boolean;
  maxFailedAttempts?: number;
  lockoutDurationMinutes?: number;
  ipWhitelistEnabled?: boolean;
  ipWhitelist?: string[];
  captchaEnabled?: boolean;
  captchaThreshold?: number;
}

export interface TwoFactorSettings {
  isEnabled: boolean;
  method: TwoFactorMethod;
  email: string | null;
  phoneNumber: string | null;
  enabledAt: string | null;
}

export interface EnableTwoFactorRequest {
  method: TwoFactorMethod;
  email?: string;
  phoneNumber?: string;
}

export interface TwoFactorSetupResponse {
  secret: string;
  qrCodeUrl: string;
  backupCodes: string[];
}

export interface SecurityEvent {
  id: string;
  type: SecurityEventType;
  description: string;
  ipAddress: string | null;
  userId: string | null;
  username: string | null;
  level: SecurityLevel;
  occurredAt: string;
  isResolved: boolean;
}

/**
 * 安全事件分页响应（后端 GET /security/events 返回 PagedResult）
 */
export interface SecurityEventsResponse {
  items: SecurityEvent[];
  pagination: Pagination;
}

/**
 * 防火墙规则分页响应（后端 GET /security/firewall 返回 PagedResult）
 */
export interface FirewallRulesResponse {
  items: FirewallRule[];
  pagination: Pagination;
}

export interface ActiveSession {
  id: string;
  userId: string;
  username: string;
  ipAddress: string;
  userAgent: string;
  location: string | null;
  loginTime: string;
  lastActivityTime: string;
  isCurrent: boolean;
}
