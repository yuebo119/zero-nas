'use client';

import { useTranslations } from 'next-intl';
import { Progress } from '@/components/ui/progress';
import { cn, formatStorageSize } from '@/lib/utils';

/**
 * 存储使用图表组件 Props
 */
interface StorageUsageChartProps {
  /** 已使用存储（字节） */
  used: number;
  /** 存储配额（字节） */
  quota: number;
  /** 使用百分比 */
  percent: number;
  /** 自定义类名 */
  className?: string;
}

/**
 * 存储使用图表组件
 * 
 * 显示存储使用情况的环形图和详细信息
 * 
 * Requirements: 2.4
 */
export function StorageUsageChart({
  used,
  quota,
  percent,
  className,
}: StorageUsageChartProps) {
  const t = useTranslations('users');
  // 获取进度条颜色
  const getProgressColor = () => {
    if (percent > 90) return '[&>div]:bg-destructive';
    if (percent > 75) return '[&>div]:bg-yellow-500';
    return '';
  };

  // 获取状态文本
  const getStatusText = () => {
    if (percent > 90) return t('storageChart.almostFull');
    if (percent > 75) return t('storageChart.highUsage');
    return t('storageChart.sufficient');
  };

  // 获取状态颜色
  const getStatusColor = () => {
    if (percent > 90) return 'text-destructive';
    if (percent > 75) return 'text-yellow-600';
    return 'text-green-600';
  };

  const available = quota - used;

  return (
    <div className={cn('space-y-4', className)}>
      {/* 环形进度指示器 */}
      <div className="flex items-center justify-center">
        <div className="relative w-32 h-32">
          {/* 背景圆环 */}
          <svg className="w-full h-full transform -rotate-90">
            <circle
              cx="64"
              cy="64"
              r="56"
              fill="none"
              stroke="currentColor"
              strokeWidth="12"
              className="text-muted"
            />
            {/* 进度圆环 */}
            <circle
              cx="64"
              cy="64"
              r="56"
              fill="none"
              stroke="currentColor"
              strokeWidth="12"
              strokeLinecap="round"
              strokeDasharray={`${(percent / 100) * 352} 352`}
              className={cn(
                percent > 90
                  ? 'text-destructive'
                  : percent > 75
                  ? 'text-yellow-500'
                  : 'text-primary'
              )}
            />
          </svg>
          {/* 中心文字 */}
          <div className="absolute inset-0 flex flex-col items-center justify-center">
            <span className="text-2xl font-bold">{percent.toFixed(0)}%</span>
            <span className="text-xs text-muted-foreground">{t('storageChart.used')}</span>
          </div>
        </div>
      </div>

      {/* 详细信息 */}
      <div className="space-y-2">
        <div className="flex items-center justify-between text-sm">
          <span className="text-muted-foreground">{t('storageChart.used')}</span>
          <span className="font-medium">{formatStorageSize(used)}</span>
        </div>
        <div className="flex items-center justify-between text-sm">
          <span className="text-muted-foreground">{t('storageChart.available')}</span>
          <span className="font-medium">{formatStorageSize(available)}</span>
        </div>
        <div className="flex items-center justify-between text-sm">
          <span className="text-muted-foreground">{t('storageChart.total')}</span>
          <span className="font-medium">{formatStorageSize(quota)}</span>
        </div>
      </div>

      {/* 进度条 */}
      <Progress
        value={percent}
        className={cn('h-2', getProgressColor())}
      />

      {/* 状态提示 */}
      <p className={cn('text-xs text-center', getStatusColor())}>
        {getStatusText()}
      </p>
    </div>
  );
}
