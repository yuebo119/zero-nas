'use client';

/**
 * 审计日志统计卡片组件
 * 显示审计日志的统计信息
 */

import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Activity, Calendar, TrendingUp, FileText } from 'lucide-react';
import type { AuditLogStats } from '@/types/audit';

interface AuditStatsCardsProps {
  /** 统计信息 */
  stats?: AuditLogStats;
  /** 是否加载中 */
  isLoading?: boolean;
}

export function AuditStatsCards({ stats, isLoading }: AuditStatsCardsProps) {
  const cards = [
    {
      title: '总日志数',
      value: stats?.totalCount ?? 0,
      icon: Activity,
      description: '所有审计日志',
    },
    {
      title: '今日日志',
      value: stats?.todayCount ?? 0,
      icon: Calendar,
      description: '今天产生的日志',
    },
    {
      title: '本周日志',
      value: stats?.weekCount ?? 0,
      icon: TrendingUp,
      description: '本周产生的日志',
    },
    {
      title: '操作类型',
      value: stats?.byAction ? Object.keys(stats.byAction).length : 0,
      icon: FileText,
      description: '不同的操作类型',
    },
  ];

  return (
    <div className="grid gap-4 md:grid-cols-2 lg:grid-cols-4">
      {cards.map((card) => (
        <Card key={card.title}>
          <CardHeader className="flex flex-row items-center justify-between space-y-0 pb-2">
            <CardTitle className="text-sm font-medium">{card.title}</CardTitle>
            <card.icon className="h-4 w-4 text-muted-foreground" />
          </CardHeader>
          <CardContent>
            {isLoading ? (
              <div className="h-8 w-20 animate-pulse rounded bg-muted" />
            ) : (
              <>
                <div className="text-2xl font-bold">
                  {card.value.toLocaleString()}
                </div>
                <p className="text-xs text-muted-foreground">{card.description}</p>
              </>
            )}
          </CardContent>
        </Card>
      ))}
    </div>
  );
}

