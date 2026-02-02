'use client';

import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { cn } from '@/lib/utils';
import { LucideIcon } from 'lucide-react';

/**
 * 统计卡片属性
 */
interface StatsCardProps {
  /** 标题 */
  title: string;
  /** 数值 */
  value: string;
  /** 描述 */
  description?: string;
  /** 图标 */
  icon?: LucideIcon;
  /** 状态趋势 */
  trend?: 'normal' | 'warning' | 'danger';
  /** 是否加载中 */
  isLoading?: boolean;
  /** 自定义类名 */
  className?: string;
}

/**
 * 统计卡片组件
 * 用于显示系统资源使用情况
 */
export function StatsCard({
  title,
  value,
  description,
  icon: Icon,
  trend = 'normal',
  isLoading = false,
  className,
}: StatsCardProps) {
  const trendColors = {
    normal: 'text-green-500',
    warning: 'text-yellow-500',
    danger: 'text-red-500',
  };

  return (
    <Card className={cn('relative overflow-hidden', className)}>
      <CardHeader className="flex flex-row items-center justify-between space-y-0 pb-2">
        <CardTitle className="text-sm font-medium">{title}</CardTitle>
        {Icon && (
          <Icon className="h-4 w-4 text-muted-foreground" />
        )}
      </CardHeader>
      <CardContent>
        {isLoading ? (
          <div className="space-y-2">
            <div className="h-8 w-24 bg-muted animate-pulse rounded" />
            <div className="h-4 w-16 bg-muted animate-pulse rounded" />
          </div>
        ) : (
          <>
            <div className={cn('text-2xl font-bold', trendColors[trend])}>
              {value}
            </div>
            {description && (
              <p className="text-xs text-muted-foreground">{description}</p>
            )}
          </>
        )}
      </CardContent>
      
      {/* 状态指示条 */}
      <div
        className={cn(
          'absolute bottom-0 left-0 right-0 h-1',
          trend === 'normal' && 'bg-green-500',
          trend === 'warning' && 'bg-yellow-500',
          trend === 'danger' && 'bg-red-500'
        )}
      />
    </Card>
  );
}
