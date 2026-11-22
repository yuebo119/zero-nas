'use client';

import { useTranslations } from 'next-intl';
import { AlertTriangle, ShieldAlert } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Progress } from '@/components/ui/progress';
import { useQuotaWarnings, type QuotaWarningUser } from '@/hooks/useQuota';
import { formatStorageSize } from '@/lib/utils';

interface QuotaWarningsPanelProps {
  /** 点击「调整配额」后的回调，通常打开编辑对话框 */
  onAdjustQuota: (userId: string) => void;
  /** 把 userId 解析为用户名；预警接口只返回 id */
  resolveName?: (userId: string) => string | undefined;
}

/** 单行预警用户 */
function WarningRow({
  user,
  level,
  onAdjust,
  resolveName,
}: {
  user: QuotaWarningUser;
  level: 'warning' | 'critical';
  onAdjust: () => void;
  resolveName?: (userId: string) => string | undefined;
}) {
  const t = useTranslations('users.quotaWarnings');
  const name = resolveName?.(user.userId) ?? user.userId;

  return (
    <div className="flex items-center gap-3 rounded-lg border p-3">
      {level === 'critical' ? (
        <ShieldAlert className="h-4 w-4 shrink-0 text-destructive" />
      ) : (
        <AlertTriangle className="h-4 w-4 shrink-0 text-amber-500" />
      )}
      <div className="flex-1 min-w-0 space-y-1.5">
        <div className="flex items-center justify-between gap-2 text-sm">
          <span className="truncate font-medium">{name}</span>
          <span className={level === 'critical' ? 'shrink-0 text-destructive' : 'shrink-0 text-amber-600'}>
            {t('percent', { percent: user.usagePercent.toFixed(1) })}
          </span>
        </div>
        <Progress
          value={Math.min(user.usagePercent, 100)}
          className={level === 'critical' ? '[&>div]:bg-destructive' : '[&>div]:bg-amber-500'}
        />
        <p className="text-xs text-muted-foreground">
          {t('usage', {
            used: formatStorageSize(user.storageUsed),
            limit: user.storageLimit > 0 ? formatStorageSize(user.storageLimit) : t('unlimited'),
          })}
        </p>
      </div>
      <Button size="sm" variant="outline" className="shrink-0" onClick={onAdjust}>
        {t('adjust')}
      </Button>
    </div>
  );
}

/**
 * 配额预警面板
 * 汇总接近上限（默认 80%）与已达上限（默认 95%）的用户，管理员可据此调整配额
 */
export function QuotaWarningsPanel({ onAdjustQuota, resolveName }: QuotaWarningsPanelProps) {
  const t = useTranslations('users.quotaWarnings');
  const { data, isLoading } = useQuotaWarnings();

  if (isLoading || !data) return null;

  const total = data.nearLimitUsers.length + data.atLimitUsers.length;
  if (total === 0) return null;

  return (
    <div className="space-y-2 rounded-lg border border-amber-500/40 bg-amber-500/5 p-4">
      <div className="flex items-center gap-2">
        <AlertTriangle className="h-4 w-4 text-amber-500" />
        <p className="text-sm font-medium">{t('title', { count: total })}</p>
        <p className="text-xs text-muted-foreground">
          {t('thresholds', {
            warning: data.warningThreshold,
            critical: data.criticalThreshold,
          })}
        </p>
      </div>
      <div className="space-y-2">
        {data.atLimitUsers.map((user) => (
          <WarningRow
            key={user.userId}
            user={user}
            level="critical"
            onAdjust={() => onAdjustQuota(user.userId)}
            resolveName={resolveName}
          />
        ))}
        {data.nearLimitUsers.map((user) => (
          <WarningRow
            key={user.userId}
            user={user}
            level="warning"
            onAdjust={() => onAdjustQuota(user.userId)}
            resolveName={resolveName}
          />
        ))}
      </div>
    </div>
  );
}
