'use client';

import { useTranslations } from 'next-intl';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';
import { CheckCircle2, AlertCircle, XCircle, Database, HardDrive, Cpu, RefreshCw } from 'lucide-react';
import type { SystemStatus, HealthStatus } from '@/types/system';
import { formatUptime } from '@/hooks/useSystem';

/**
 * 系统健康属性
 */
interface SystemHealthProps {
  /** 系统状态 */
  status?: SystemStatus;
  /** 是否加载中 */
  isLoading?: boolean;
  /** 是否有错误 */
  isError?: boolean;
  /** 错误信息 */
  error?: Error | null;
  /** 重试回调 */
  onRetry?: () => void;
  /** 自定义类名 */
  className?: string;
}

/**
 * 健康状态图标配置（不含翻译文本）
 */
const healthIconConfig: Record<HealthStatus, { icon: typeof CheckCircle2; labelKey: string; color: string }> = {
  healthy: { icon: CheckCircle2, labelKey: 'healthy', color: 'text-green-500' },
  warning: { icon: AlertCircle, labelKey: 'warning', color: 'text-yellow-500' },
  error: { icon: XCircle, labelKey: 'error', color: 'text-red-500' },
};

/**
 * 系统健康指示器组件
 * 显示系统整体健康状态和各组件状态
 */
export function SystemHealth({
  status,
  isLoading = false,
  isError = false,
  error,
  onRetry,
  className,
}: SystemHealthProps) {
  const t = useTranslations('dashboard.systemHealth');
  // 运行时长单位在 dashboard 根命名空间下（dashboard.uptime.*），
  // 传 systemHealth 命名空间的 t 会解析成 dashboard.systemHealth.uptime.*
  // 并抛 MISSING_MESSAGE，开发环境会触发渲染重试/请求风暴。
  const tDashboard = useTranslations('dashboard');
  const tCommon = useTranslations('common.actions');

  // 加载状态骨架屏
  if (isLoading) {
    return (
      <Card className={className}>
        <CardHeader>
          <CardTitle>{t('title')}</CardTitle>
          <CardDescription>{t('description')}</CardDescription>
        </CardHeader>
        <CardContent>
          <div className="space-y-4">
            <div className="h-12 bg-muted animate-pulse rounded" />
            <div className="space-y-2">
              {[1, 2, 3].map((i) => (
                <div key={i} className="h-8 bg-muted animate-pulse rounded" />
              ))}
            </div>
          </div>
        </CardContent>
      </Card>
    );
  }

  // 错误状态显示
  if (isError) {
    return (
      <Card className={className}>
        <CardHeader>
          <CardTitle>{t('title')}</CardTitle>
          <CardDescription>{t('description')}</CardDescription>
        </CardHeader>
        <CardContent>
          <div className="flex flex-col items-center justify-center py-8 space-y-4">
            <XCircle className="h-12 w-12 text-red-500" />
            <div className="text-center">
              <p className="font-medium text-red-500">{t('loadFailed')}</p>
              <p className="text-sm text-muted-foreground mt-1">
                {error?.message || t('cannotGetStatus')}
              </p>
            </div>
            {onRetry && (
              <Button variant="outline" size="sm" onClick={onRetry}>
                <RefreshCw className="h-4 w-4 mr-2" />
                {tCommon('retry')}
              </Button>
            )}
          </div>
        </CardContent>
      </Card>
    );
  }

  // 空数据状态
  if (!status) {
    return (
      <Card className={className}>
        <CardHeader>
          <CardTitle>{t('title')}</CardTitle>
          <CardDescription>{t('description')}</CardDescription>
        </CardHeader>
        <CardContent>
          <div className="flex flex-col items-center justify-center py-8 space-y-4">
            <AlertCircle className="h-12 w-12 text-muted-foreground" />
            <div className="text-center">
              <p className="font-medium text-muted-foreground">{t('noData')}</p>
              <p className="text-sm text-muted-foreground mt-1">
                {t('statusNotLoaded')}
              </p>
            </div>
            {onRetry && (
              <Button variant="outline" size="sm" onClick={onRetry}>
                <RefreshCw className="h-4 w-4 mr-2" />
                {tCommon('refresh')}
              </Button>
            )}
          </div>
        </CardContent>
      </Card>
    );
  }

  // 防御性处理：如果状态值不在配置中，使用默认值
  const healthInfo = healthIconConfig[status.status] || healthIconConfig.healthy;
  const HealthIcon = healthInfo.icon;

  // 防御性处理：确保 components 存在
  const components = status.components || {
    database: 'disconnected',
    storage: 'unavailable',
    aiService: 'stopped',
  };

  return (
    <Card className={className}>
      <CardHeader>
        <CardTitle>{t('title')}</CardTitle>
        <CardDescription>{t('description')}</CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        {/* 整体状态 */}
        <div className="flex items-center justify-between p-3 rounded-lg bg-muted/50">
          <div className="flex items-center gap-3">
            <HealthIcon className={cn('h-6 w-6', healthInfo.color)} />
            <div>
              <p className="font-medium">{t(healthInfo.labelKey as Parameters<typeof t>[0])}</p>
              <p className="text-xs text-muted-foreground">
                {t('version', { version: status.version || t('unknown') })} · {t('uptime', { time: formatUptime(status.uptime || 0, tDashboard) })}
              </p>
            </div>
          </div>
        </div>

        {/* 组件状态 */}
        <div className="space-y-2">
          <ComponentStatus
            icon={Database}
            label={t('database')}
            status={components.database === 'connected' ? 'healthy' : 'error'}
            statusText={components.database === 'connected' ? t('connected') : t('disconnected')}
          />
          <ComponentStatus
            icon={HardDrive}
            label={t('storageService')}
            status={components.storage === 'available' ? 'healthy' : 'error'}
            statusText={components.storage === 'available' ? t('available') : t('unavailable')}
          />
          <ComponentStatus
            icon={Cpu}
            label={t('aiService')}
            status={components.aiService === 'running' ? 'healthy' : 'warning'}
            statusText={components.aiService === 'running' ? t('running') : t('stopped')}
          />
        </div>
      </CardContent>
    </Card>
  );
}

/**
 * 组件状态项
 */
function ComponentStatus({
  icon: Icon,
  label,
  status,
  statusText,
}: {
  icon: typeof Database;
  label: string;
  status: HealthStatus;
  statusText: string;
}) {
  // 防御性处理：如果状态值不在配置中，使用默认值
  const config = healthIconConfig[status] || healthIconConfig.healthy;
  const StatusIcon = config.icon;

  return (
    <div className="flex items-center justify-between p-2 rounded-lg hover:bg-muted/50 transition-colors">
      <div className="flex items-center gap-2">
        <Icon className="h-4 w-4 text-muted-foreground" />
        <span className="text-sm">{label}</span>
      </div>
      <div className="flex items-center gap-1">
        <StatusIcon className={cn('h-4 w-4', config.color)} />
        <span className={cn('text-xs', config.color)}>{statusText}</span>
      </div>
    </div>
  );
}
