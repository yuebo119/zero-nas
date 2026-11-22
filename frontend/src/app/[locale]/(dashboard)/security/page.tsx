'use client';

/**
 * 安全中心页面
 * 
 * 提供安全评分、防火墙规则、两步验证、安全事件和会话管理功能。
 * 
 * @see 需求 5.1 - 显示安全评分和对应的安全等级
 * @see 需求 5.2 - 安全评分根据各项安全设置动态计算
 * @see 需求 13.1 - 用户可以查看当前所有活跃会话
 */

import { useState, useMemo, useCallback } from 'react';
import { useTranslations } from 'next-intl';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { AlertCircle, Shield, ShieldCheck, Lock, Activity, Users, Fingerprint, ShieldAlert } from 'lucide-react';
import {
  SecurityScoreCard,
  FirewallRuleList,
  TwoFactorSetup,
  SecurityEventList,
  SessionManager,
  PasskeyPanel,
  LoginProtectionPanel,
} from '@/components/security';
import {
  useSecurityStatus,
  useFirewallRules,
  useTwoFactorSettings,
  useSecurityEvents,
  useCreateFirewallRule,
  useUpdateFirewallRule,
  useDeleteFirewallRule,
} from '@/hooks/useSecurity';
import { getSecurityLevel } from '@/lib/security-utils';
import type { FirewallRule, CreateFirewallRuleRequest } from '@/types/security';
import { NewFirewallRuleDialog } from '@/components/security/NewFirewallRuleDialog';
import { Pagination } from '@/components/common';

/**
 * 标签页配置
 * 包含完整标签和移动端短标签
 * @see 需求 15.2 - 移动端标签页简化显示
 */
const TAB_VALUES = ['overview', 'firewall', '2fa', 'passkeys', 'protection', 'sessions', 'events'] as const;
type TabValue = typeof TAB_VALUES[number];

const TAB_ICONS: Record<TabValue, typeof Shield> = {
  overview: Shield,
  firewall: ShieldCheck,
  '2fa': Lock,
  passkeys: Fingerprint,
  protection: ShieldAlert,
  sessions: Users,
  events: Activity,
};

/**
 * 标签页翻译键映射
 */
const TAB_KEYS: Record<TabValue, string> = {
  overview: 'tabs.overview',
  firewall: 'tabs.firewall',
  '2fa': 'tabs.twoFactor',
  passkeys: 'tabs.passkeys',
  protection: 'tabs.protection',
  sessions: 'tabs.sessions',
  events: 'tabs.events',
};

/**
 * 安全中心页面组件
 */
export default function SecurityPage() {
  const t = useTranslations('security');
  const tRec = useTranslations('security.recommendations');

  // 状态管理
  const [activeTab, setActiveTab] = useState<TabValue>('overview');
  const [newRuleOpen, setNewRuleOpen] = useState(false);
  const [editRule, setEditRule] = useState<FirewallRule | null>(null);

  // 数据查询
  const [eventsPage, setEventsPage] = useState(1);
  const [firewallPage, setFirewallPage] = useState(1);
  const { data: status, isLoading: statusLoading, error: statusError } = useSecurityStatus();
  const { data: firewallData, isLoading: rulesLoading } = useFirewallRules(firewallPage);
  const { data: twoFactorSettings, isLoading: twoFactorLoading } = useTwoFactorSettings();
  const { data: eventsData, isLoading: eventsLoading } = useSecurityEvents(eventsPage);
  const firewallRules = firewallData?.items ?? [];
  const events = eventsData?.items ?? [];

  // 数据操作
  const createRule = useCreateFirewallRule();
  const updateRule = useUpdateFirewallRule();
  const deleteRule = useDeleteFirewallRule();

  // 计算安全等级信息
  const securityLevelInfo = useMemo(() => {
    return getSecurityLevel(status?.securityScore ?? 0);
  }, [status?.securityScore]);

  /**
   * 处理规则提交（创建或更新）
   */
  const handleSubmitRule = useCallback(async (request: CreateFirewallRuleRequest) => {
    if (editRule) {
      await updateRule.mutateAsync({ id: editRule.id, request });
    } else {
      await createRule.mutateAsync(request);
    }
    setEditRule(null);
  }, [editRule, updateRule, createRule]);

  /**
   * 处理规则启用/禁用切换
   */
  const handleToggleRule = useCallback((id: string, enabled: boolean) => {
    updateRule.mutate({ id, request: { isEnabled: enabled } });
  }, [updateRule]);

  /**
   * 处理编辑规则
   */
  const handleEditRule = useCallback((rule: FirewallRule) => {
    setEditRule(rule);
    setNewRuleOpen(true);
  }, []);

  /**
   * 处理删除规则
   */
  const handleDeleteRule = useCallback((id: string) => {
    deleteRule.mutate(id);
  }, [deleteRule]);

  /**
   * 处理添加规则
   */
  const handleAddRule = useCallback(() => {
    setEditRule(null);
    setNewRuleOpen(true);
  }, []);

  /**
   * 处理对话框关闭
   */
  const handleDialogClose = useCallback((open: boolean) => {
    setNewRuleOpen(open);
    if (!open) setEditRule(null);
  }, []);

  return (
    <div className="flex flex-col gap-6">
      {/* 页面标题 */}
      <div className="flex items-center justify-between">
        <div className="flex items-center gap-3">
          <div className={`p-2 rounded-lg ${securityLevelInfo.bgColor}`}>
            <Shield className={`h-6 w-6 ${securityLevelInfo.color}`} />
          </div>
          <div>
            <h1 className="text-2xl font-bold">{t('title')}</h1>
            <p className="text-sm text-muted-foreground">
              {t('currentLevel')}
              <span className={`font-medium ${securityLevelInfo.color}`}>
                {resolveLevelLabel(securityLevelInfo.level, securityLevelInfo.label, t)}
              </span>
            </p>
          </div>
        </div>
      </div>

      {/* 错误提示 */}
      {statusError && (
        <Alert variant="destructive">
          <AlertCircle className="h-4 w-4" />
          <AlertDescription>
            {t('loadFailed')}
          </AlertDescription>
        </Alert>
      )}

      {/* 标签页 - 需求 15.2: 移动端响应式优化 */}
      <Tabs value={activeTab} onValueChange={(v) => setActiveTab(v as TabValue)}>
        <TabsList className="grid w-full grid-cols-4 sm:grid-cols-5 lg:w-auto lg:inline-flex">
          {TAB_VALUES.map((value) => {
            const Icon = TAB_ICONS[value];
            const key = TAB_KEYS[value];
            return (
              <TabsTrigger 
                key={value} 
                value={value}
                className="flex items-center gap-1 sm:gap-2 px-2 sm:px-3"
              >
                <Icon className="h-4 w-4" />
                {/* 移动端显示短标签，桌面端显示完整标签 */}
                <span className="hidden sm:inline">{t(`${key}.label`)}</span>
                <span className="sm:hidden text-xs">{t(`${key}.shortLabel`)}</span>
              </TabsTrigger>
            );
          })}
        </TabsList>

        {/* 概览标签页 - 响应式网格布局 */}
        <TabsContent value="overview" className="space-y-6">
          <div className="grid grid-cols-1 lg:grid-cols-2 gap-4 sm:gap-6">
            <SecurityScoreCard status={status} isLoading={statusLoading} />
            
            <Card>
              <CardHeader>
                <CardTitle className="text-lg">{t('recommendations.title')}</CardTitle>
              </CardHeader>
              <CardContent>
                {statusLoading ? (
                  <div className="space-y-2">
                    {[1, 2, 3].map((i) => (
                      <div key={i} className="h-12 bg-muted animate-pulse rounded-lg" />
                    ))}
                  </div>
                ) : status?.recommendations.length === 0 ? (
                  <div className="text-center py-8">
                    <ShieldCheck className="h-12 w-12 mx-auto mb-4 text-green-500" />
                    <p className="text-muted-foreground">{t('recommendations.noRecommendations')}</p>
                  </div>
                ) : (
                  <div className="space-y-3">
                    {status?.recommendations.map((rec) => (
                      <div
                        key={rec.id}
                        className={`p-3 rounded-lg border ${
                          rec.level === 'High' || rec.level === 'Critical'
                            ? 'border-red-200 bg-red-50 dark:border-red-900 dark:bg-red-950'
                            : 'border-yellow-200 bg-yellow-50 dark:border-yellow-900 dark:bg-yellow-950'
                        }`}
                      >
                        <p className="font-medium">{resolveRecText(rec.id, 'title', rec.title, tRec)}</p>
                        <p className="text-sm text-muted-foreground">{resolveRecText(rec.id, 'desc', rec.description, tRec)}</p>
                      </div>
                    ))}
                  </div>
                )}
              </CardContent>
            </Card>
          </div>

          <Card>
            <CardHeader>
              <CardTitle className="text-lg">{t('recentEvents.title')}</CardTitle>
            </CardHeader>
            <CardContent>
              <SecurityEventList events={events.slice(0, 5)} isLoading={eventsLoading} />
            </CardContent>
          </Card>
        </TabsContent>

        {/* 防火墙标签页 */}
        <TabsContent value="firewall">
          <Card>
            <CardContent className="pt-6">
              <FirewallRuleList
                rules={firewallRules}
                isLoading={rulesLoading}
                onToggle={handleToggleRule}
                onEdit={handleEditRule}
                onDelete={handleDeleteRule}
                onAdd={handleAddRule}
              />
              {firewallData && firewallData.pagination.totalPages > 1 && (
                <Pagination
                  page={firewallData.pagination.page}
                  totalPages={firewallData.pagination.totalPages}
                  total={firewallData.pagination.total}
                  onPageChange={setFirewallPage}
                />
              )}
            </CardContent>
          </Card>
        </TabsContent>

        {/* 两步验证标签页 */}
        <TabsContent value="2fa">
          <TwoFactorSetup settings={twoFactorSettings} isLoading={twoFactorLoading} />
        </TabsContent>

        {/* Passkey 标签页 - FIDO2/WebAuthn 免密登录 */}
        <TabsContent value="passkeys">
          <Card>
            <CardHeader>
              <CardTitle>{t('passkeys.title')}</CardTitle>
            </CardHeader>
            <CardContent>
              <PasskeyPanel />
            </CardContent>
          </Card>
        </TabsContent>

        {/* 登录保护标签页 */}
        <TabsContent value="protection">
          <Card>
            <CardHeader>
              <CardTitle>{t('protection.title')}</CardTitle>
            </CardHeader>
            <CardContent>
              <LoginProtectionPanel />
            </CardContent>
          </Card>
        </TabsContent>

        {/* 会话管理标签页 - 需求 13.1 */}
        <TabsContent value="sessions">
          <SessionManager />
        </TabsContent>

        {/* 安全事件标签页 */}
        <TabsContent value="events">
          <Card>
            <CardHeader>
              <CardTitle>{t('securityEvents.title')}</CardTitle>
            </CardHeader>
            <CardContent>
              <SecurityEventList events={events} isLoading={eventsLoading} />
              {eventsData && eventsData.pagination.totalPages > 1 && (
                <Pagination
                  page={eventsData.pagination.page}
                  totalPages={eventsData.pagination.totalPages}
                  total={eventsData.pagination.total}
                  onPageChange={setEventsPage}
                />
              )}
            </CardContent>
          </Card>
        </TabsContent>
      </Tabs>

      {/* 新建/编辑防火墙规则对话框 */}
      <NewFirewallRuleDialog
        open={newRuleOpen}
        onOpenChange={handleDialogClose}
        onSubmit={handleSubmitRule}
        isSubmitting={createRule.isPending || updateRule.isPending}
        editRule={editRule}
      />
    </div>
  );
}

/**
 * 安全等级标签本地化（按 level 字段，如 safe/good/fair/danger）。
 */
function resolveLevelLabel(
  level: string,
  fallback: string,
  t: ReturnType<typeof useTranslations>
): string {
  const key = `scoreLevels.${level}`;
  const resolved = t(key as Parameters<typeof t>[0]);
  return resolved === key ? fallback : resolved;
}

/**
 * 安全建议文案本地化（按建议 id，如 2fa / login-protection）。
 */
function resolveRecText(
  id: string,
  field: 'title' | 'desc',
  fallback: string,
  t: ReturnType<typeof useTranslations>
): string {
  const key = `${id}.${field}`;
  const resolved = t(key as Parameters<typeof t>[0]);
  return resolved === key ? fallback : resolved;
}
