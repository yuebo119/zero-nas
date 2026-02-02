'use client';

// 安全中心 Hook

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api';
import type {
  SecurityStatus,
  FirewallRule,
  LoginProtection,
  TwoFactorSettings,
  TwoFactorSetupResponse,
  SecurityEvent,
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
    queryFn: async () => {
      const response = await api.get<{ data: SecurityStatus }>('/security/status');
      return response.data.data;
    },
  });
}

// 获取防火墙规则
export function useFirewallRules() {
  return useQuery({
    queryKey: SECURITY_KEYS.firewall,
    queryFn: async () => {
      const response = await api.get<{ data: FirewallRule[] }>('/security/firewall');
      return response.data.data;
    },
  });
}

// 创建防火墙规则
export function useCreateFirewallRule() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (request: CreateFirewallRuleRequest) => {
      const response = await api.post<{ data: FirewallRule }>('/security/firewall', request);
      return response.data.data;
    },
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
    mutationFn: async ({ id, request }: { id: string; request: UpdateFirewallRuleRequest }) => {
      const response = await api.put<{ data: FirewallRule }>(`/security/firewall/${id}`, request);
      return response.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.firewall });
    },
  });
}

// 删除防火墙规则
export function useDeleteFirewallRule() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/security/firewall/${id}`);
    },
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
    queryFn: async () => {
      const response = await api.get<{ data: LoginProtection }>('/security/login-protection');
      return response.data.data;
    },
  });
}

// 更新登录保护设置
export function useUpdateLoginProtection() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (request: UpdateLoginProtectionRequest) => {
      const response = await api.put<{ data: LoginProtection }>('/security/login-protection', request);
      return response.data.data;
    },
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
    queryFn: async () => {
      const response = await api.get<{ data: TwoFactorSettings }>('/security/2fa');
      return response.data.data;
    },
  });
}

// 启用两步验证
export function useEnableTwoFactor() {
  return useMutation({
    mutationFn: async (request: EnableTwoFactorRequest) => {
      const response = await api.post<{ data: TwoFactorSetupResponse }>('/security/2fa/enable', request);
      return response.data.data;
    },
  });
}

// 验证两步验证码
export function useVerifyTwoFactor() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (code: string) => {
      await api.post('/security/2fa/verify', { code });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.twoFactor });
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.status });
    },
  });
}

// 禁用两步验证
export function useDisableTwoFactor() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async () => {
      await api.post('/security/2fa/disable');
    },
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
    queryFn: async () => {
      const response = await api.get<{ data: SecurityEvent[] }>(`/security/events?page=${page}&pageSize=${pageSize}`);
      return response.data.data;
    },
  });
}

// 获取活跃会话
export function useActiveSessions() {
  return useQuery({
    queryKey: SECURITY_KEYS.sessions,
    queryFn: async () => {
      const response = await api.get<{ data: ActiveSession[] }>('/security/sessions');
      return response.data.data;
    },
  });
}

// 终止会话
export function useTerminateSession() {
  const queryClient = useQueryClient();
  
  return useMutation({
    mutationFn: async (sessionId: string) => {
      await api.delete(`/security/sessions/${sessionId}`);
    },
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
    mutationFn: async () => {
      await api.post('/security/sessions/terminate-all');
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.sessions });
      queryClient.invalidateQueries({ queryKey: SECURITY_KEYS.status });
    },
  });
}
