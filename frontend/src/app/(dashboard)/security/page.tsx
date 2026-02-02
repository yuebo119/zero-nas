'use client';

/**
 * 安全中心页面
 * 提供安全评分、防火墙规则、两步验证和安全事件管理
 */

import { useState } from 'react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import {
  SecurityScoreCard,
  FirewallRuleList,
  TwoFactorSetup,
  SecurityEventList,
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
import type { FirewallRule, CreateFirewallRuleRequest } from '@/types/security';
import { NewFirewallRuleDialog } from '@/components/security/NewFirewallRuleDialog';

export default function SecurityPage() {
  const [activeTab, setActiveTab] = useState('overview');
  const [newRuleOpen, setNewRuleOpen] = useState(false);
  const [editRule, setEditRule] = useState<FirewallRule | null>(null);

  // 查询
  const { data: status, isLoading: statusLoading } = useSecurityStatus();
  const { data: firewallRules = [], isLoading: rulesLoading } = useFirewallRules();
  const { data: twoFactorSettings, isLoading: twoFactorLoading } = useTwoFactorSettings();
  const { data: events = [], isLoading: eventsLoading } = useSecurityEvents();

  // 操作
  const createRule = useCreateFirewallRule();
  const updateRule = useUpdateFirewallRule();
  const deleteRule = useDeleteFirewallRule();

  const handleSubmitRule = async (request: CreateFirewallRuleRequest) => {
    if (editRule) {
      await updateRule.mutateAsync({ id: editRule.id, request });
    } else {
      await createRule.mutateAsync(request);
    }
    setEditRule(null);
  };

  const handleToggleRule = (id: string, enabled: boolean) => {
    updateRule.mutate({ id, request: { isEnabled: enabled } });
  };

  return (
    <div className="flex flex-col gap-6">
      {/* 页面标题 */}
      <div className="flex items-center justify-between">
        <h1 className="text-2xl font-bold">安全中心</h1>
      </div>

      {/* 标签页 */}
      <Tabs value={activeTab} onValueChange={setActiveTab}>
        <TabsList>
          <TabsTrigger value="overview">概览</TabsTrigger>
          <TabsTrigger value="firewall">防火墙</TabsTrigger>
          <TabsTrigger value="2fa">两步验证</TabsTrigger>
          <TabsTrigger value="events">安全事件</TabsTrigger>
        </TabsList>

        <TabsContent value="overview" className="space-y-6">
          <div className="grid grid-cols-1 md:grid-cols-2 gap-6">
            <SecurityScoreCard status={status} isLoading={statusLoading} />
            
            <Card>
              <CardHeader>
                <CardTitle className="text-lg">安全建议</CardTitle>
              </CardHeader>
              <CardContent>
                {statusLoading ? (
                  <div className="space-y-2">
                    {[1, 2, 3].map((i) => (
                      <div key={i} className="h-12 bg-muted animate-pulse rounded-lg" />
                    ))}
                  </div>
                ) : status?.recommendations.length === 0 ? (
                  <p className="text-muted-foreground text-center py-4">
                    太棒了！没有安全建议
                  </p>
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
                        <p className="font-medium">{rec.title}</p>
                        <p className="text-sm text-muted-foreground">{rec.description}</p>
                      </div>
                    ))}
                  </div>
                )}
              </CardContent>
            </Card>
          </div>

          <Card>
            <CardHeader>
              <CardTitle className="text-lg">最近安全事件</CardTitle>
            </CardHeader>
            <CardContent>
              <SecurityEventList events={events.slice(0, 5)} isLoading={eventsLoading} />
            </CardContent>
          </Card>
        </TabsContent>

        <TabsContent value="firewall">
          <Card>
            <CardContent className="pt-6">
              <FirewallRuleList
                rules={firewallRules}
                isLoading={rulesLoading}
                onToggle={handleToggleRule}
                onEdit={(rule) => {
                  setEditRule(rule);
                  setNewRuleOpen(true);
                }}
                onDelete={(id) => deleteRule.mutate(id)}
                onAdd={() => {
                  setEditRule(null);
                  setNewRuleOpen(true);
                }}
              />
            </CardContent>
          </Card>
        </TabsContent>

        <TabsContent value="2fa">
          <TwoFactorSetup settings={twoFactorSettings} isLoading={twoFactorLoading} />
        </TabsContent>

        <TabsContent value="events">
          <Card>
            <CardHeader>
              <CardTitle>安全事件</CardTitle>
            </CardHeader>
            <CardContent>
              <SecurityEventList events={events} isLoading={eventsLoading} />
            </CardContent>
          </Card>
        </TabsContent>
      </Tabs>

      {/* 新建/编辑防火墙规则对话框 */}
      <NewFirewallRuleDialog
        open={newRuleOpen}
        onOpenChange={(open) => {
          setNewRuleOpen(open);
          if (!open) setEditRule(null);
        }}
        onSubmit={handleSubmitRule}
        isSubmitting={createRule.isPending || updateRule.isPending}
        editRule={editRule}
      />
    </div>
  );
}
