'use client';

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
 * 健康状态配置
 */
const healthConfig: Record<HealthStatus, { icon: typeof CheckCircle2; label: string; color: string }> = {
  healthy: { icon: CheckCircle2, label: '运行正常', color: 'text-green-500' },
  warning: { icon: AlertCircle, label: '需要注意', color: 'text-yellow-500' },
  error: { icon: XCircle, label: '存在问题', color: 'text-red-500' },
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
  // 加载状态骨架屏
  if (isLoading) {
    return (
      <Card className={className}>
        <CardHeader>
          <CardTitle>系统健康</CardTitle>
          <CardDescription>组件运行状态</CardDescription>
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
          <CardTitle>系统健康</CardTitle>
          <CardDescription>组件运行状态</CardDescription>
        </CardHeader>
        <CardContent>
          <div className="flex flex-col items-center justify-center py-8 space-y-4">
            <XCircle className="h-12 w-12 text-red-500" />
            <div className="text-center">
              <p className="font-medium text-red-500">加载失败</p>
              <p className="text-sm text-muted-foreground mt-1">
                {error?.message || '无法获取系统状态'}
              </p>
            </div>
            {onRetry && (
              <Button variant="outline" size="sm" onClick={onRetry}>
                <RefreshCw className="h-4 w-4 mr-2" />
                重试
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
          <CardTitle>系统健康</CardTitle>
          <CardDescription>组件运行状态</CardDescription>
        </CardHeader>
        <CardContent>
          <div className="flex flex-col items-center justify-center py-8 space-y-4">
            <AlertCircle className="h-12 w-12 text-muted-foreground" />
            <div className="text-center">
              <p className="font-medium text-muted-foreground">暂无数据</p>
              <p className="text-sm text-muted-foreground mt-1">
                系统状态数据尚未加载
              </p>
            </div>
            {onRetry && (
              <Button variant="outline" size="sm" onClick={onRetry}>
                <RefreshCw className="h-4 w-4 mr-2" />
                刷新
              </Button>
            )}
          </div>
        </CardContent>
      </Card>
    );
  }

  // 防御性处理：如果状态值不在配置中，使用默认值
  const healthInfo = healthConfig[status.status] || healthConfig.healthy;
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
        <CardTitle>系统健康</CardTitle>
        <CardDescription>组件运行状态</CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        {/* 整体状态 */}
        <div className="flex items-center justify-between p-3 rounded-lg bg-muted/50">
          <div className="flex items-center gap-3">
            <HealthIcon className={cn('h-6 w-6', healthInfo.color)} />
            <div>
              <p className="font-medium">{healthInfo.label}</p>
              <p className="text-xs text-muted-foreground">
                版本 {status.version || '未知'} · 运行 {formatUptime(status.uptime || 0)}
              </p>
            </div>
          </div>
        </div>

        {/* 组件状态 */}
        <div className="space-y-2">
          <ComponentStatus
            icon={Database}
            label="数据库"
            status={components.database === 'connected' ? 'healthy' : 'error'}
            statusText={components.database === 'connected' ? '已连接' : '未连接'}
          />
          <ComponentStatus
            icon={HardDrive}
            label="存储服务"
            status={components.storage === 'available' ? 'healthy' : 'error'}
            statusText={components.storage === 'available' ? '可用' : '不可用'}
          />
          <ComponentStatus
            icon={Cpu}
            label="AI 服务"
            status={components.aiService === 'running' ? 'healthy' : 'warning'}
            statusText={components.aiService === 'running' ? '运行中' : '已停止'}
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
  const config = healthConfig[status] || healthConfig.healthy;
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
