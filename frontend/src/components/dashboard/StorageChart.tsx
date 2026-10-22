'use client';

import { useTranslations } from 'next-intl';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';
import { formatBytes } from '@/hooks/useSystem';
import { RefreshCw, AlertCircle } from 'lucide-react';

/**
 * 存储分布项
 */
interface StorageItem {
  type: string;
  label: string;
  size: number;
  percent: number;
  color: string;
}

/**
 * 存储图表属性
 */
interface StorageChartProps {
  /** 总使用量 */
  totalUsed: number;
  /** 总容量 */
  totalCapacity: number;
  /** 存储分布 */
  distribution: StorageItem[];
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
 * 存储环形图组件
 * 显示存储空间使用情况和文件类型分布
 */
export function StorageChart({
  totalUsed,
  totalCapacity,
  distribution,
  isLoading = false,
  isError = false,
  error,
  onRetry,
  className,
}: StorageChartProps) {
  const t = useTranslations('dashboard.storageChart');
  const tCommon = useTranslations('common.actions');

  const usagePercent = totalCapacity > 0 
    ? Math.round((totalUsed / totalCapacity) * 100) 
    : 0;
  
  // 计算环形图的 stroke-dashoffset
  const circumference = 2 * Math.PI * 40; // r=40
  const offset = circumference - (usagePercent / 100) * circumference;

  // 错误状态显示
  if (isError) {
    return (
      <Card className={className}>
        <CardHeader>
          <CardTitle>{t('title')}</CardTitle>
          <CardDescription>{t('description')}</CardDescription>
        </CardHeader>
        <CardContent>
          <div className="flex flex-col items-center justify-center h-48 space-y-4">
            <AlertCircle className="h-12 w-12 text-red-500" />
            <div className="text-center">
              <p className="font-medium text-red-500">{t('loadFailed')}</p>
              <p className="text-sm text-muted-foreground mt-1">
                {error?.message || t('cannotGetData')}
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

  return (
    <Card className={className}>
      <CardHeader>
        <CardTitle>{t('title')}</CardTitle>
        <CardDescription>{t('description')}</CardDescription>
      </CardHeader>
      <CardContent>
        {isLoading ? (
          <div className="space-y-4">
            <div className="flex items-center justify-center h-48">
              <div className="w-40 h-40 rounded-full bg-muted animate-pulse" />
            </div>
            <div className="space-y-2">
              {[1, 2, 3, 4].map((i) => (
                <div key={i} className="h-6 bg-muted animate-pulse rounded" />
              ))}
            </div>
          </div>
        ) : (
          <div className="space-y-4">
            {/* 环形图 */}
            <div className="flex items-center justify-center h-48">
              <div className="relative w-40 h-40">
                <svg
                  className="w-full h-full transform -rotate-90"
                  viewBox="0 0 100 100"
                >
                  {/* 背景圆 */}
                  <circle
                    cx="50"
                    cy="50"
                    r="40"
                    fill="none"
                    stroke="currentColor"
                    strokeWidth="12"
                    className="text-muted"
                  />
                  {/* 进度圆 */}
                  <circle
                    cx="50"
                    cy="50"
                    r="40"
                    fill="none"
                    stroke="currentColor"
                    strokeWidth="12"
                    strokeDasharray={circumference}
                    strokeDashoffset={offset}
                    strokeLinecap="round"
                    className={cn(
                      'transition-all duration-500',
                      usagePercent >= 90 ? 'text-red-500' :
                      usagePercent >= 75 ? 'text-yellow-500' :
                      'text-primary'
                    )}
                  />
                </svg>
                <div className="absolute inset-0 flex flex-col items-center justify-center">
                  <span className="text-2xl font-bold">{usagePercent}%</span>
                  <span className="text-xs text-muted-foreground">{t('used')}</span>
                </div>
              </div>
            </div>

            {/* 容量信息 */}
            <div className="text-center text-sm text-muted-foreground">
              {formatBytes(totalUsed)} / {formatBytes(totalCapacity)}
            </div>

            {/* 文件类型分布 */}
            {distribution.length > 0 ? (
              <div className="space-y-2">
                {distribution.map((item) => (
                  <StorageDistributionItem
                    key={item.type}
                    label={resolveCategoryLabel(item.type, item.label, t)}
                    value={formatBytes(item.size)}
                    percent={item.percent}
                    color={item.color}
                  />
                ))}
              </div>
            ) : (
              <div className="text-center text-sm text-muted-foreground py-4">
                {t('noDistribution')}
              </div>
            )}
          </div>
        )}
      </CardContent>
    </Card>
  );
}

/**
 * 存储分布项组件
 */
function StorageDistributionItem({
  label,
  value,
  percent,
  color,
}: {
  label: string;
  value: string;
  percent: number;
  color: string;
}) {
  return (
    <div className="flex items-center gap-3">
      <div className={cn('w-3 h-3 rounded-full', color)} />
      <div className="flex-1">
        <div className="flex justify-between text-sm">
          <span>{label}</span>
          <span className="text-muted-foreground">{value}</span>
        </div>
        <div className="mt-1 h-1.5 bg-muted rounded-full overflow-hidden">
          <div
            className={cn('h-full transition-all duration-300', color)}
            style={{ width: `${percent}%` }}
          />
        </div>
      </div>
    </div>
  );
}

/**
 * 存储分类标签本地化：后端返回中文 label，
 * 已知类型按当前语言翻译，未知类型回退原文。
 */
function resolveCategoryLabel(
  type: string,
  fallback: string,
  t: ReturnType<typeof useTranslations>
): string {
  // 命名空间已是 dashboard.storageChart，不能再拼一层 storageChart
  const key = `categories.${type}`;
  const resolved = t(key as Parameters<typeof t>[0]);
  return resolved === key ? fallback : resolved;
}
