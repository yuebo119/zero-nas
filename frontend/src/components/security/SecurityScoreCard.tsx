'use client';

// 安全评分卡片组件

import { Shield, ShieldCheck, ShieldAlert, ShieldX } from 'lucide-react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Progress } from '@/components/ui/progress';
import type { SecurityStatus } from '@/types/security';

interface SecurityScoreCardProps {
  status: SecurityStatus | undefined;
  isLoading: boolean;
}

function getScoreColor(score: number): string {
  if (score >= 80) return 'text-green-500';
  if (score >= 60) return 'text-yellow-500';
  if (score >= 40) return 'text-orange-500';
  return 'text-red-500';
}

function getScoreIcon(score: number) {
  if (score >= 80) return ShieldCheck;
  if (score >= 60) return Shield;
  if (score >= 40) return ShieldAlert;
  return ShieldX;
}

function getScoreLabel(score: number): string {
  if (score >= 80) return '安全';
  if (score >= 60) return '良好';
  if (score >= 40) return '一般';
  return '危险';
}

export function SecurityScoreCard({ status, isLoading }: SecurityScoreCardProps) {
  const score = status?.securityScore ?? 0;
  const ScoreIcon = getScoreIcon(score);
  const scoreColor = getScoreColor(score);

  return (
    <Card>
      <CardHeader>
        <CardTitle className="text-lg">安全评分</CardTitle>
      </CardHeader>
      <CardContent>
        {isLoading ? (
          <div className="space-y-4">
            <div className="h-24 bg-muted animate-pulse rounded-lg" />
          </div>
        ) : (
          <div className="space-y-4">
            <div className="flex items-center justify-center">
              <div className="relative">
                <ScoreIcon className={`h-24 w-24 ${scoreColor}`} />
                <div className="absolute inset-0 flex items-center justify-center">
                  <span className={`text-2xl font-bold ${scoreColor}`}>{score}</span>
                </div>
              </div>
            </div>
            <div className="text-center">
              <span className={`text-lg font-medium ${scoreColor}`}>
                {getScoreLabel(score)}
              </span>
            </div>
            <Progress value={score} className="h-2" />
            <div className="grid grid-cols-2 gap-4 text-sm">
              <div className="flex justify-between">
                <span className="text-muted-foreground">两步验证</span>
                <span className={status?.twoFactorEnabled ? 'text-green-500' : 'text-red-500'}>
                  {status?.twoFactorEnabled ? '已启用' : '未启用'}
                </span>
              </div>
              <div className="flex justify-between">
                <span className="text-muted-foreground">防火墙</span>
                <span className={status?.firewallEnabled ? 'text-green-500' : 'text-muted-foreground'}>
                  {status?.firewallEnabled ? '已启用' : '未启用'}
                </span>
              </div>
              <div className="flex justify-between">
                <span className="text-muted-foreground">活跃会话</span>
                <span>{status?.activeSessions ?? 0}</span>
              </div>
              <div className="flex justify-between">
                <span className="text-muted-foreground">阻止 IP</span>
                <span>{status?.blockedIPs ?? 0}</span>
              </div>
            </div>
          </div>
        )}
      </CardContent>
    </Card>
  );
}
