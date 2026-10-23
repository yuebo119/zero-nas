'use client';

// 安全中心 Hook

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { get, post, put, del } from '@/lib/api';
import type {
  SecurityStatus,
  FirewallRule,
  FirewallRulesResponse,
  LoginProtection,
  TwoFactorSettings,
  TwoFactorSetupResponse,
  SecurityEvent,
  SecurityEventsResponse,
  ActiveSession,
  CreateFirewallRuleRequest,
  UpdateFirewallRuleRequest,
  UpdateLoginProtectionRequest,
  EnableTwoFactorRequest,
} from '@/types/security';

// 查询键
const SECURITY_KEYS = {
  status: ['security', 'status'] as const,
  firewall: ['security', 'firewall'] as const,
  loginProtection: ['security', 'login-protection'] as const,
  twoFactor: ['security', '2fa'] as const,
  events: ['security', 'events'] as const,
  sessions: ['security', 'sessions'] as const,
};

// 获取安全状态
export function useSecurityStatus() {
  return useQuery({
    queryKey: SECURITY_KEYS.status,
    queryFn: () => get<SecurityStatus>('/security/status'),
  });
}

// 获取防火墙规则
export function useFirewallRules(page = 1, pageSize = 20) {
  return useQuery({
    queryKey: [...SECURITY_KEYS.firewall, page, pageSize],
    queryFn: () => get<FirewallRulesResponse>('/security/firewall', { page, pageSize }),
  });
}

// 创建防火墙规则
export function useCreateFirewallRule() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: (request: CreateFirewallRuleRequest) => post<FirewallRule>('/security/firewall', request),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.firewall });
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.status });
    },
  });
}

// 更新防火墙规则
export function useUpdateFirewallRule() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: ({ id, request }: { id: string; request: UpdateFirewallRuleRequest }) => put<FirewallRule>(`/security/firewall/${id}`, request),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.firewall });
    },
  });
}

// 删除防火墙规则
export function useDeleteFirewallRule() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: (id: string) => del(`/security/firewall/${id}`),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.firewall });
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.status });
    },
  });
}

// 获取登录保护设置
export function useLoginProtection() {
  return useQuery({
    queryKey: SECURITY_KEYS.loginProtection,
    queryFn: () => get<LoginProtection>('/security/login-protection'),
  });
}

// 更新登录保护设置
export function useUpdateLoginProtection() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: (request: UpdateLoginProtectionRequest) => put<LoginProtection>('/security/login-protection', request),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.loginProtection });
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.status });
    },
  });
}

// 获取两步验证设置
export function useTwoFactorSettings() {
  return useQuery({
    queryKey: SECURITY_KEYS.twoFactor,
    queryFn: () => get<TwoFactorSettings>('/security/2fa'),
  });
}

// 启用两步验证
export function useEnableTwoFactor() {
  return useMutation({
    mutationFn: (request: EnableTwoFactorRequest) => post<TwoFactorSetupResponse>('/security/2fa/enable', request),
  });
}

// 验证两步验证码
export function useVerifyTwoFactor() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: (code: string) => post<object>('/security/2fa/verify', { code }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.twoFactor });
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.status });
    },
  });
}

// 禁用两步验证（敏感操作再认证：需要当前 TOTP 或备份码）
export function useDisableTwoFactor() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: (code: string) => post<object>('/security/2fa/disable', { code }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.twoFactor });
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.status });
    },
  });
}

// 获取安全事件
export function useSecurityEvents(page = 1, pageSize = 50) {
  return useQuery({
    queryKey: [...SECURITY_KEYS.events, page, pageSize],
    queryFn: () => get<SecurityEventsResponse>('/security/events', { page, pageSize }),
  });
}

// 获取活跃会话
export function useActiveSessions() {
  return useQuery({
    queryKey: SECURITY_KEYS.sessions,
    queryFn: () => get<ActiveSession[]>('/security/sessions'),
  });
}

// 终止会话
export function useTerminateSession() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: (sessionId: string) => del(`/security/sessions/${sessionId}`),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.sessions });
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.status });
    },
  });
}

// 终止所有其他会话
export function useTerminateAllSessions() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: () => post<object>('/security/sessions/terminate-all'),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.sessions });
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.status });
    },
  });
}
