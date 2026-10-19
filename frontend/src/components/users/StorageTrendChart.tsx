'use client';

/**
 * 存储使用趋势图表组件
 * 使用 Recharts 显示最近 30 天的存储使用趋势
 * 
 * Requirements: 6.4
 */

import { useMemo } from 'react';
import { useTranslations } from 'next-intl';
import {
  Area,
  AreaChart,
  CartesianGrid,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { cn } from '@/lib/utils';
import { formatStorageSize } from '@/hooks/useQuota';
import { useStorageTrend } from '@/hooks/useQuota';
import { TrendingUp, TrendingDown, Minus, AlertTriangle } from 'lucide-react';
import type { StorageUsageTrend } from '@/types/permission';

interface StorageTrendChartProps {
  /** 天数，默认 30 */
  days?: number;
  /** 查看指定用户的趋势（管理员用）；不传则查当前用户 */
  userId?: string;
  /** 存储限制（用于显示参考线） */
  storageLimit?: number;
  /** 是否显示卡片包装 */
  showCard?: boolean;
  /** 图表高度 */
  height?: number;
  /** 自定义类名 */
  className?: string;
}

/**
 * 格式化日期为短格式
 */
function formatDate(dateStr: string): string {
  const date = new Date(dateStr);
  return `${date.getMonth() + 1}/${date.getDate()}`;
}

/**
 * 格式化存储大小为简短格式
 */
function formatShortSize(bytes: number): string {
  if (bytes >= 1024 * 1024 * 1024 * 1024) {
    return `${(bytes / (1024 * 1024 * 1024 * 1024)).toFixed(1)}T`;
  }
  if (bytes >= 1024 * 1024 * 1024) {
    return `${(bytes / (1024 * 1024 * 1024)).toFixed(1)}G`;
  }
  if (bytes >= 1024 * 1024) {
    return `${(bytes / (1024 * 1024)).toFixed(0)}M`;
  }
  return `${(bytes / 1024).toFixed(0)}K`;
}

/**
 * 自定义 Tooltip 组件
 */
function CustomTooltip({
  active,
  payload,
  label,
}: {
  active?: boolean;
  payload?: Array<{ value: number }>;
  label?: string;
}) {
  if (!active || !payload || !payload.length) return null;

  return (
    <div className="bg-popover border border-border rounded-md shadow-md p-2">
      <p className="text-xs text-muted-foreground mb-1">{label}</p>
      <p className="text-sm font-medium">
        {formatStorageSize(payload[0].value)}
      </p>
    </div>
  );
}

/**
 * 存储使用趋势图表组件
 */
export function StorageTrendChart({
  days = 30,
  userId,
  storageLimit,
  showCard = true,
  height = 200,
  className,
}: StorageTrendChartProps) {
  const t = useTranslations('users');
  const { data: trendData, isLoading, error } = useStorageTrend(days, userId);

  // 处理图表数据
  const chartData = useMemo(() => {
    if (!trendData || trendData.length === 0) return [];
    return trendData.map((item) => ({
      date: formatDate(item.date),
      fullDate: new Date(item.date).toLocaleDateString(),
      storageUsed: item.storageUsed,
    }));
  }, [trendData]);

  // 计算趋势
  const trend = useMemo(() => {
    if (!trendData || trendData.length < 2) {
      return { direction: 'stable', change: 0, percent: 0 };
    }

    const first = trendData[0].storageUsed;
    const last = trendData[trendData.length - 1].storageUsed;
    const change = last - first;
    const percent = first > 0 ? (change / first) * 100 : 0;

    if (change > 0) {
      return { direction: 'up', change, percent };
    } else if (change < 0) {
      return { direction: 'down', change: Math.abs(change), percent: Math.abs(percent) };
    }
    return { direction: 'stable', change: 0, percent: 0 };
  }, [trendData]);

  // 趋势图标
  const TrendIcon = useMemo(() => {
    if (trend.direction === 'up') return TrendingUp;
    if (trend.direction === 'down') return TrendingDown;
    return Minus;
  }, [trend.direction]);

  // 图表内容
  const chartContent = (
    <>
      {isLoading ? (
        <div className="space-y-2">
          <Skeleton className="h-4 w-32" />
          <Skeleton className={`h-[${height}px] w-full`} />
        </div>
      ) : error ? (
        <div className="flex flex-col items-center justify-center h-[200px] text-muted-foreground">
          <AlertTriangle className="h-8 w-8 mb-2" />
          <p className="text-sm">{t('storageTrend.loadFailed')}</p>
        </div>
      ) : chartData.length === 0 ? (
        <div className="flex flex-col items-center justify-center h-[200px] text-muted-foreground">
          <TrendingUp className="h-8 w-8 mb-2 opacity-50" />
          <p className="text-sm">{t('storageTrend.noData')}</p>
        </div>
      ) : (
        <ResponsiveContainer width="100%" height={height}>
          <AreaChart
            data={chartData}
            margin={{ top: 10, right: 10, left: 0, bottom: 0 }}
          >
            <defs>
              <linearGradient id="storageGradient" x1="0" y1="0" x2="0" y2="1">
                <stop offset="5%" stopColor="hsl(var(--primary))" stopOpacity={0.3} />
                <stop offset="95%" stopColor="hsl(var(--primary))" stopOpacity={0} />
              </linearGradient>
            </defs>
            <CartesianGrid
              strokeDasharray="3 3"
              stroke="hsl(var(--border))"
              vertical={false}
            />
            <XAxis
              dataKey="date"
              tick={{ fontSize: 11, fill: 'hsl(var(--muted-foreground))' }}
              tickLine={false}
              axisLine={false}
              interval="preserveStartEnd"
            />
            <YAxis
              tick={{ fontSize: 11, fill: 'hsl(var(--muted-foreground))' }}
              tickLine={false}
              axisLine={false}
              tickFormatter={formatShortSize}
              width={50}
            />
            <Tooltip content={<CustomTooltip />} />
            <Area
              type="monotone"
              dataKey="storageUsed"
              stroke="hsl(var(--primary))"
              strokeWidth={2}
              fill="url(#storageGradient)"
            />
            {/* 存储限制参考线 */}
            {storageLimit && storageLimit > 0 && (
              <Area
                type="monotone"
                dataKey={() => storageLimit}
                stroke="hsl(var(--destructive))"
                strokeWidth={1}
                strokeDasharray="5 5"
                fill="none"
              />
            )}
          </AreaChart>
        </ResponsiveContainer>
      )}
    </>
  );

  if (!showCard) {
    return <div className={className}>{chartContent}</div>;
  }

  return (
    <Card className={className}>
      <CardHeader className="pb-2">
        <div className="flex items-center justify-between">
          <CardTitle className="text-lg flex items-center gap-2">
            <TrendingUp className="h-5 w-5" />
            {t('storageTrend.title')}
          </CardTitle>
          {!isLoading && !error && chartData.length > 0 && (
            <div
              className={cn(
                'flex items-center gap-1 text-sm',
                trend.direction === 'up' && 'text-red-500',
                trend.direction === 'down' && 'text-green-500',
                trend.direction === 'stable' && 'text-muted-foreground'
              )}
            >
              <TrendIcon className="h-4 w-4" />
              <span>
                {trend.direction === 'stable'
                  ? t('storageTrend.stable')
                  : `${trend.direction === 'up' ? '+' : '-'}${formatStorageSize(trend.change)}`}
              </span>
              {trend.percent > 0 && (
                <span className="text-xs">({trend.percent.toFixed(1)}%)</span>
              )}
            </div>
          )}
        </div>
        <CardDescription>
          {t('storageTrend.description', { days })}
        </CardDescription>
      </CardHeader>
      <CardContent>{chartContent}</CardContent>
    </Card>
  );
}

/**
 * 简化版存储趋势组件
 * 仅显示趋势方向和变化量
 */
export function StorageTrendBadge({
  days = 7,
  className,
}: {
  days?: number;
  className?: string;
}) {
  const t = useTranslations('users');
  const { data: trendData, isLoading } = useStorageTrend(days);

  const trend = useMemo(() => {
    if (!trendData || trendData.length < 2) {
      return { direction: 'stable', change: 0 };
    }

    const first = trendData[0].storageUsed;
    const last = trendData[trendData.length - 1].storageUsed;
    const change = last - first;

    if (change > 0) {
      return { direction: 'up', change };
    } else if (change < 0) {
      return { direction: 'down', change: Math.abs(change) };
    }
    return { direction: 'stable', change: 0 };
  }, [trendData]);

  if (isLoading) {
    return <Skeleton className="h-5 w-16" />;
  }

  const TrendIcon =
    trend.direction === 'up'
      ? TrendingUp
      : trend.direction === 'down'
      ? TrendingDown
      : Minus;

  return (
    <div
      className={cn(
        'flex items-center gap-1 text-xs',
        trend.direction === 'up' && 'text-red-500',
        trend.direction === 'down' && 'text-green-500',
        trend.direction === 'stable' && 'text-muted-foreground',
        className
      )}
    >
      <TrendIcon className="h-3 w-3" />
      <span>
        {trend.direction === 'stable'
          ? t('storageTrend.stable')
          : `${trend.direction === 'up' ? '+' : '-'}${formatStorageSize(trend.change)}`}
      </span>
    </div>
  );
}

