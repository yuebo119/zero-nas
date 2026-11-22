'use client';

/**
 * 系统配额统计条
 * 展示全站存储配额总览：总用户数、已用/已分配、平均使用率、接近与已达上限人数、无限配额用户数
 * 数据来自 GET /quota/stats（管理员）
 */

import { useTranslations } from 'next-intl';
import { Users, HardDrive, Gauge, Infinity as InfinityIcon } from 'lucide-react';
import { Progress } from '@/components/ui/progress';
import { Skeleton } from '@/components/ui/skeleton';
import { useSystemQuotaStats } from '@/hooks/useQuota';
import { formatStorageSize } from '@/lib/utils';

/** 单个统计项 */
function StatItem({
  icon: Icon,
  label,
  value,
  hint,
}: {
  icon: React.ElementType;
  label: string;
  value: string;
  hint?: string;
}) {
  return (
    <div className="flex items-center gap-3">
      <Icon className="h-4 w-4 shrink-0 text-muted-foreground" />
      <div className="min-w-0">
        <p className="text-xs text-muted-foreground">{label}</p>
        <p className="text-sm font-medium tabular-nums">{value}</p>
        {hint && <p className="text-xs text-muted-foreground">{hint}</p>}
      </div>
    </div>
  );
}

export function SystemQuotaStatsBar() {
  const t = useTranslations('users.quotaStats');
  const { data, isLoading } = useSystemQuotaStats();

  // 加载中显示骨架；失败或暂无数据时不渲染（统计条是增强信息，不应占据版面）
  if (isLoading) {
    return (
      <div className="flex flex-wrap items-center gap-6 rounded-lg border p-4">
        {[1, 2, 3, 4].map((i) => (
          <Skeleton key={i} className="h-9 w-32" />
        ))}
      </div>
    );
  }

  if (!data) return null;

  const usedPercent =
    data.totalStorageAllocated > 0
      ? Math.min((data.totalStorageUsed / data.totalStorageAllocated) * 100, 100)
      : 0;

  return (
    <div className="space-y-3 rounded-lg border p-4">
      <div className="flex flex-wrap items-center gap-x-8 gap-y-3">
        <StatItem icon={Users} label={t('totalUsers')} value={String(data.totalUsers)} />
        <StatItem
          icon={HardDrive}
          label={t('usedOfAllocated')}
          value={`${formatStorageSize(data.totalStorageUsed)} / ${formatStorageSize(data.totalStorageAllocated)}`}
        />
        <StatItem icon={Gauge} label={t('averageUsage')} value={t('percent', { percent: data.averageUsagePercent.toFixed(1) })} />
        <StatItem icon={InfinityIcon} label={t('unlimitedUsers')} value={String(data.unlimitedStorageUsers)} />
      </div>

      <div className="space-y-1.5">
        <Progress value={usedPercent} className="h-1.5" />
        <p className="text-xs text-muted-foreground">
          {t('summary', {
            percent: usedPercent.toFixed(1),
            near: data.usersNearLimit,
            at: data.usersAtLimit,
          })}
        </p>
      </div>
    </div>
  );
}
