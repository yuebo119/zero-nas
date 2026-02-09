'use client';

/**
 * 审计日志统计卡片组件
 * 显示审计日志的统计信息
 */

import { useTranslations } from 'next-intl';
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
  const t = useTranslations('audit.stats');

  const cards = [
    {
      titleKey: 'totalLogs' as const,
      value: stats?.totalCount ?? 0,
      icon: Activity,
      descKey: 'totalLogsDesc' as const,
    },
    {
      titleKey: 'todayLogs' as const,
      value: stats?.todayCount ?? 0,
      icon: Calendar,
      descKey: 'todayLogsDesc' as const,
    },
    {
      titleKey: 'weekLogs' as const,
      value: stats?.weekCount ?? 0,
      icon: TrendingUp,
      descKey: 'weekLogsDesc' as const,
    },
    {
      titleKey: 'actionTypes' as const,
      value: stats?.byAction ? Object.keys(stats.byAction).length : 0,
      icon: FileText,
      descKey: 'actionTypesDesc' as const,
    },
  ];

  return (
    <div className="grid gap-4 md:grid-cols-2 lg:grid-cols-4">
      {cards.map((card) => (
        <Card key={card.titleKey}>
          <CardHeader className="flex flex-row items-center justify-between space-y-0 pb-2">
            <CardTitle className="text-sm font-medium">{t(card.titleKey)}</CardTitle>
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
                <p className="text-xs text-muted-foreground">{t(card.descKey)}</p>
              </>
            )}
          </CardContent>
        </Card>
      ))}
    </div>
  );
}
