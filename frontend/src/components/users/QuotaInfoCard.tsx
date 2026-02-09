'use client';

/**
 * 配额信息卡片组件
 * 显示总配额、已用空间、剩余空间、使用百分比、单文件大小限制
 * 
 * Requirements: 6.2, 6.3
 */

import { useMemo } from 'react';
import { useTranslations } from 'next-intl';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Progress } from '@/components/ui/progress';
import { Badge } from '@/components/ui/badge';
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import { cn } from '@/lib/utils';
import { formatStorageSize, getQuotaStatusColor, getQuotaStatusLabel } from '@/hooks/useQuota';
import { QUOTA_WARNING_THRESHOLD, QUOTA_CRITICAL_THRESHOLD } from '@/stores/quotaStore';
import {
  HardDrive,
  FileUp,
  Infinity,
  AlertTriangle,
  CheckCircle,
  TrendingUp,
  Database,
} from 'lucide-react';
import type { UserQuota } from '@/types/user';

interface QuotaInfoCardProps {
  /** 配额信息 */
  quota: UserQuota;
  /** 是否显示详细信息 */
  showDetails?: boolean;
  /** 是否紧凑模式 */
  compact?: boolean;
  /** 自定义类名 */
  className?: string;
}

/**
 * 配额信息卡片组件
 */
export function QuotaInfoCard({
  quota,
  showDetails = true,
  compact = false,
  className,
}: QuotaInfoCardProps) {
  const t = useTranslations('users');
  // 配额状态
  const quotaStatus = useMemo(() => {
    if (quota.unlimitedStorage) {
      return { level: 'unlimited', labelKey: 'quota.unlimitedStorage', color: 'text-green-500' };
    }
    if (quota.usagePercent >= QUOTA_CRITICAL_THRESHOLD) {
      return { level: 'critical', labelKey: 'quota.storageTight', color: 'text-red-500' };
    }
    if (quota.usagePercent >= QUOTA_WARNING_THRESHOLD) {
      return { level: 'warning', labelKey: 'quota.storageLow', color: 'text-yellow-500' };
    }
    return { level: 'normal', labelKey: 'quota.storageSufficient', color: 'text-green-500' };
  }, [quota.unlimitedStorage, quota.usagePercent]);

  // 状态图标
  const StatusIcon = useMemo(() => {
    if (quota.unlimitedStorage) return Infinity;
    if (quotaStatus.level === 'critical' || quotaStatus.level === 'warning') {
      return AlertTriangle;
    }
    return CheckCircle;
  }, [quota.unlimitedStorage, quotaStatus.level]);

  if (compact) {
    return (
      <div className={cn('space-y-2', className)}>
        <div className="flex items-center justify-between text-sm">
          <span className="flex items-center gap-1.5 text-muted-foreground">
            <HardDrive className="h-4 w-4" />
            {t('quota.storageUsage')}
          </span>
          <span className={cn('font-medium', quotaStatus.color)}>
            {quota.unlimitedStorage ? (
              <span className="flex items-center gap-1">
                <Infinity className="h-4 w-4" />
                {t('quota.unlimited')}
              </span>
            ) : (
              `${formatStorageSize(quota.storageUsed)} / ${formatStorageSize(quota.storageLimit)}`
            )}
          </span>
        </div>
        {!quota.unlimitedStorage && (
          <Progress
            value={quota.usagePercent}
            className={cn(
              'h-2',
              quotaStatus.level === 'critical' && '[&>div]:bg-destructive',
              quotaStatus.level === 'warning' && '[&>div]:bg-yellow-500'
            )}
          />
        )}
      </div>
    );
  }

  return (
    <Card className={className}>
      <CardHeader className="pb-2">
        <div className="flex items-center justify-between">
          <CardTitle className="text-lg flex items-center gap-2">
            <Database className="h-5 w-5" />
            {t('quota.storageQuota')}
          </CardTitle>
          <Badge
            variant={
              quotaStatus.level === 'critical'
                ? 'destructive'
                : quotaStatus.level === 'warning'
                ? 'default'
                : 'secondary'
            }
            className="gap-1"
          >
            <StatusIcon className="h-3 w-3" />
            {t(quotaStatus.labelKey)}
          </Badge>
        </div>
        <CardDescription>
          {quota.unlimitedStorage
            ? t('quota.unlimitedDesc')
            : t('quota.usedPercent', { percent: quota.usagePercent.toFixed(1) })}
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        {/* 存储使用进度 */}
        {!quota.unlimitedStorage && (
          <div className="space-y-2">
            <div className="flex items-center justify-between text-sm">
              <span className="text-muted-foreground">{t('quota.storageUsage')}</span>
              <span className="font-medium">
                {formatStorageSize(quota.storageUsed)} / {formatStorageSize(quota.storageLimit)}
              </span>
            </div>
            <Progress
              value={quota.usagePercent}
              className={cn(
                'h-3',
                quotaStatus.level === 'critical' && '[&>div]:bg-destructive',
                quotaStatus.level === 'warning' && '[&>div]:bg-yellow-500'
              )}
            />
          </div>
        )}

        {/* 详细信息 */}
        {showDetails && (
          <div className="grid grid-cols-2 gap-4 pt-2">
            {/* 总配额 */}
            <div className="space-y-1">
              <div className="flex items-center gap-1.5 text-xs text-muted-foreground">
                <HardDrive className="h-3.5 w-3.5" />
                {t('quota.total')}
              </div>
              <div className="text-lg font-semibold">
                {quota.unlimitedStorage ? (
                  <span className="flex items-center gap-1 text-green-500">
                    <Infinity className="h-5 w-5" />
                    {t('quota.unlimited')}
                  </span>
                ) : (
                  formatStorageSize(quota.storageLimit)
                )}
              </div>
            </div>

            {/* 已使用 */}
            <div className="space-y-1">
              <div className="flex items-center gap-1.5 text-xs text-muted-foreground">
                <TrendingUp className="h-3.5 w-3.5" />
                {t('quota.used')}
              </div>
              <div className="text-lg font-semibold">
                {formatStorageSize(quota.storageUsed)}
              </div>
            </div>

            {/* 剩余空间 */}
            <div className="space-y-1">
              <div className="flex items-center gap-1.5 text-xs text-muted-foreground">
                <Database className="h-3.5 w-3.5" />
                {t('quota.available')}
              </div>
              <div className={cn('text-lg font-semibold', quotaStatus.color)}>
                {quota.unlimitedStorage ? (
                  <span className="flex items-center gap-1">
                    <Infinity className="h-5 w-5" />
                    {t('quota.unlimited')}
                  </span>
                ) : (
                  formatStorageSize(quota.storageAvailable)
                )}
              </div>
            </div>

            {/* 单文件限制 */}
            <div className="space-y-1">
              <div className="flex items-center gap-1.5 text-xs text-muted-foreground">
                <FileUp className="h-3.5 w-3.5" />
                {t('quota.singleFileLimit')}
              </div>
              <div className="text-lg font-semibold">
                {quota.singleFileLimit < 0 ? (
                  <span className="flex items-center gap-1 text-green-500">
                    <Infinity className="h-5 w-5" />
                    {t('quota.unlimited')}
                  </span>
                ) : (
                  formatStorageSize(quota.singleFileLimit)
                )}
              </div>
            </div>
          </div>
        )}

        {/* 警告提示 */}
        {quotaStatus.level === 'warning' && (
          <div className="flex items-center gap-2 text-sm text-yellow-600 bg-yellow-50 dark:bg-yellow-900/20 rounded-md p-2">
            <AlertTriangle className="h-4 w-4 flex-shrink-0" />
            <span>{t('quota.warningMessage')}</span>
          </div>
        )}

        {quotaStatus.level === 'critical' && (
          <div className="flex items-center gap-2 text-sm text-red-600 bg-red-50 dark:bg-red-900/20 rounded-md p-2">
            <AlertTriangle className="h-4 w-4 flex-shrink-0" />
            <span>{t('quota.criticalMessage')}</span>
          </div>
        )}
      </CardContent>
    </Card>
  );
}

/**
 * 迷你配额信息组件
 * 用于在其他组件中嵌入显示
 */
export function QuotaInfoMini({
  quota,
  className,
}: {
  quota: UserQuota;
  className?: string;
}) {
  const t = useTranslations('users');
  const quotaStatus = useMemo(() => {
    if (quota.unlimitedStorage) return 'unlimited';
    if (quota.usagePercent >= QUOTA_CRITICAL_THRESHOLD) return 'critical';
    if (quota.usagePercent >= QUOTA_WARNING_THRESHOLD) return 'warning';
    return 'normal';
  }, [quota.unlimitedStorage, quota.usagePercent]);

  return (
    <TooltipProvider>
      <Tooltip>
        <TooltipTrigger asChild>
          <div
            className={cn(
              'flex items-center gap-2 text-sm cursor-help',
              className
            )}
          >
            <HardDrive
              className={cn(
                'h-4 w-4',
                quotaStatus === 'critical' && 'text-red-500',
                quotaStatus === 'warning' && 'text-yellow-500',
                quotaStatus === 'normal' && 'text-muted-foreground',
                quotaStatus === 'unlimited' && 'text-green-500'
              )}
            />
            <span>
              {quota.unlimitedStorage
                ? t('quota.unlimited')
                : `${quota.usagePercent.toFixed(0)}%`}
            </span>
          </div>
        </TooltipTrigger>
        <TooltipContent>
          <div className="space-y-1">
            <p className="font-medium">{t('quota.storageQuota')}</p>
            {quota.unlimitedStorage ? (
              <p className="text-green-500">{t('quota.unlimitedStorage')}</p>
            ) : (
              <>
                <p>
                  {t('quota.used')}: {formatStorageSize(quota.storageUsed)} /{' '}
                  {formatStorageSize(quota.storageLimit)}
                </p>
                <p>{t('quota.available')}: {formatStorageSize(quota.storageAvailable)}</p>
              </>
            )}
          </div>
        </TooltipContent>
      </Tooltip>
    </TooltipProvider>
  );
}

export default QuotaInfoCard;
