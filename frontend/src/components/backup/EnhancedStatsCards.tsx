'use client';

/**
 * 增强版备份统计卡片组件
 * 
 * 显示备份系统的关键统计信息，包括：
 * - 备份计划数量（活跃/总数）
 * - 下次计划备份时间
 * - 最近备份时间
 * - 备份成功率
 * - 存储空间使用情况
 * 
 * 特性：
 * - 骨架屏加载状态
 * - Hover 提示显示详细信息
 * - Framer Motion 数字变化动画
 * - 适配三种主题风格
 * 
 * Feature: backup-restore-enhancement
 * 需求: 1.1, 1.2, 1.3, 1.4, 1.5
 */

import { useEffect, useState } from 'react';
import { motion, useSpring, useTransform } from 'framer-motion';
import {
  Database,
  Clock,
  CheckCircle,
  HardDrive,
  Calendar,
  TrendingUp,
} from 'lucide-react';
import { useTranslations, useLocale } from 'next-intl';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import { Skeleton } from '@/components/ui/skeleton';
import { cn } from '@/lib/utils';
import { formatStorageSize, formatRelativeTime, formatDate } from '@/lib/utils';
import { formatSuccessRate } from '@/lib/backup-utils';
import type { BackupStats } from '@/types/backup';

/**
 * EnhancedStatsCards 组件 Props
 */
export interface EnhancedStatsCardsProps {
  /** 备份统计数据 */
  stats: BackupStats | undefined;
  /** 是否正在加载 */
  isLoading: boolean;
  /** 自定义类名 */
  className?: string;
}

/**
 * 动画数字组件 Props
 */
interface AnimatedNumberProps {
  /** 目标数值 */
  value: number;
  /** 格式化函数 */
  formatter?: (value: number) => string;
  /** 动画持续时间（毫秒） */
  duration?: number;
}

/**
 * 动画数字组件
 * 
 * 使用 Framer Motion 的 spring 动画实现数字平滑变化效果
 */
function AnimatedNumber({
  value,
  formatter = (v) => Math.round(v).toString(),
  duration = 500,
}: AnimatedNumberProps) {
  const spring = useSpring(0, {
    stiffness: 100,
    damping: 30,
    duration,
  });
  
  const display = useTransform(spring, (current) => formatter(current));
  const [displayValue, setDisplayValue] = useState(formatter(0));
  
  useEffect(() => {
    spring.set(value);
  }, [spring, value]);
  
  useEffect(() => {
    const unsubscribe = display.on('change', (latest) => {
      setDisplayValue(latest);
    });
    return unsubscribe;
  }, [display]);
  
  return <span>{displayValue}</span>;
}

/**
 * 统计卡片骨架屏组件
 * 
 * 在数据加载时显示占位骨架
 * 需求: 1.4
 */
function StatsCardSkeleton() {
  return (
    <Card>
      <CardHeader className="flex flex-row items-center justify-between space-y-0 pb-2">
        <Skeleton className="h-4 w-20" />
        <Skeleton className="h-8 w-8 rounded-lg" />
      </CardHeader>
      <CardContent>
        <Skeleton className="h-8 w-24 mb-1" />
        <Skeleton className="h-3 w-32" />
      </CardContent>
    </Card>
  );
}

/**
 * 格式化日期时间为友好显示
 * 
 * @param dateStr - ISO 日期字符串或 null
 * @returns 格式化后的日期字符串
 */
function formatDateTime(dateStr: string | null, t: ReturnType<typeof useTranslations>, locale: string): string {
  if (!dateStr) return t('time.none');
  
  try {
    return formatDate(dateStr, {
      locale,
      month: 'short',
      day: 'numeric',
      hour: '2-digit',
      minute: '2-digit',
    });
  } catch {
    return t('time.none');
  }
}

/**
 * 格式化相对时间显示
 * 
 * @param dateStr - ISO 日期字符串或 null
 * @returns 相对时间字符串
 */
function formatRelative(dateStr: string | null, t: ReturnType<typeof useTranslations>, locale: string): string {
  if (!dateStr) return t('time.noRecord');
  
  try {
    return formatRelativeTime(dateStr, locale);
  } catch {
    return t('time.noRecord');
  }
}

/**
 * 计算距离下次备份的时间
 * 
 * @param dateStr - ISO 日期字符串或 null
 * @returns 距离时间字符串
 */
function formatTimeUntil(dateStr: string | null, t: ReturnType<typeof useTranslations>): string {
  if (!dateStr) return t('time.unplanned');
  
  try {
    const targetDate = new Date(dateStr);
    const now = new Date();
    const diff = targetDate.getTime() - now.getTime();
    
    if (diff <= 0) return t('time.imminent');
    
    const minutes = Math.floor(diff / (1000 * 60));
    const hours = Math.floor(minutes / 60);
    const days = Math.floor(hours / 24);
    
    if (days > 0) return t('time.inDays', { count: days });
    if (hours > 0) return t('time.inHours', { count: hours });
    if (minutes > 0) return t('time.inMinutes', { count: minutes });
    return t('time.imminent');
  } catch {
    return t('time.unplanned');
  }
}

/**
 * 获取成功率对应的颜色类名
 * 
 * @param rate - 成功率百分比
 * @returns Tailwind 颜色类名
 */
function getSuccessRateColor(rate: number): string {
  if (rate >= 90) return 'text-green-500';
  if (rate >= 70) return 'text-yellow-500';
  return 'text-red-500';
}

/**
 * 获取存储空间使用率对应的颜色类名
 * 
 * @param used - 已使用空间
 * @param available - 可用空间
 * @returns Tailwind 颜色类名
 */
function getStorageColor(used: number, available: number): string {
  const total = used + available;
  if (total === 0) return 'text-muted-foreground';
  
  const usageRate = (used / total) * 100;
  if (usageRate >= 90) return 'text-red-500';
  if (usageRate >= 70) return 'text-yellow-500';
  return 'text-green-500';
}

/**
 * 卡片动画变体配置
 */
const cardVariants = {
  hidden: { opacity: 0, y: 20 },
  visible: (i: number) => ({
    opacity: 1,
    y: 0,
    transition: { delay: i * 0.1, duration: 0.3 },
  }),
};

/**
 * 增强版备份统计卡片组件
 * 
 * 显示备份系统的关键统计信息，支持：
 * - 下次计划备份时间（需求 1.1）
 * - 最近备份时间（需求 1.2）
 * - 备份成功率（需求 1.3）
 * - 骨架屏加载状态（需求 1.4）
 * - Hover 提示信息（需求 1.5）
 */
export function EnhancedStatsCards({
  stats,
  isLoading,
  className,
}: EnhancedStatsCardsProps) {
  const t = useTranslations('backup');
  const locale = useLocale();

  // 如果正在加载，显示骨架屏
  if (isLoading) {
    return (
      <div className={cn('grid grid-cols-2 lg:grid-cols-3 xl:grid-cols-6 gap-4', className)}>
        {Array.from({ length: 6 }).map((_, index) => (
          <StatsCardSkeleton key={index} />
        ))}
      </div>
    );
  }

  // 统计卡片配置
  const cards = [
    {
      id: 'plans',
      title: t('statsCards.plans'),
      value: stats?.activePlans ?? 0,
      displayValue: `${stats?.activePlans ?? 0} / ${stats?.totalPlans ?? 0}`,
      description: t('statsCards.activeTotalDesc'),
      icon: Database,
      color: 'text-blue-500',
      bgColor: 'bg-blue-500/10',
      tooltip: t('stats.plansTooltip', { total: stats?.totalPlans ?? 0, active: stats?.activePlans ?? 0 }),
    },
    {
      id: 'nextBackup',
      title: t('statsCards.nextBackup'),
      value: null,
      displayValue: formatTimeUntil(stats?.nextScheduledBackup ?? null, t),
      description: formatDateTime(stats?.nextScheduledBackup ?? null, t, locale),
      icon: Calendar,
      color: 'text-indigo-500',
      bgColor: 'bg-indigo-500/10',
      tooltip: stats?.nextScheduledBackup
        ? t('stats.nextBackupTooltip', { time: formatDateTime(stats.nextScheduledBackup, t, locale) })
        : t('stats.nextBackupNone'),
    },
    {
      id: 'lastBackup',
      title: t('statsCards.lastBackup'),
      value: null,
      displayValue: formatRelative(stats?.lastBackupTime ?? null, t, locale),
      description: formatDateTime(stats?.lastBackupTime ?? null, t, locale),
      icon: Clock,
      color: 'text-cyan-500',
      bgColor: 'bg-cyan-500/10',
      tooltip: stats?.lastBackupTime
        ? t('stats.lastBackupTooltip', { time: formatDateTime(stats.lastBackupTime, t, locale) })
        : t('stats.lastBackupNone'),
    },
    {
      id: 'successRate',
      title: t('statsCards.successRate'),
      value: stats?.successRate ?? 0,
      displayValue: formatSuccessRate(stats?.successRate ?? 0),
      description: t('stats.successRateDesc', { success: stats?.successfulBackups ?? 0, failed: stats?.failedBackups ?? 0 }),
      icon: TrendingUp,
      color: getSuccessRateColor(stats?.successRate ?? 0),
      bgColor: stats?.successRate && stats.successRate >= 90
        ? 'bg-green-500/10'
        : stats?.successRate && stats.successRate >= 70
          ? 'bg-yellow-500/10'
          : 'bg-red-500/10',
      tooltip: t('stats.successRateTooltip', { rate: formatSuccessRate(stats?.successRate ?? 0), success: stats?.successfulBackups ?? 0, failed: stats?.failedBackups ?? 0, total: stats?.totalBackups ?? 0 }),
      useAnimation: true,
      formatter: (v: number) => formatSuccessRate(v),
    },
    {
      id: 'totalBackups',
      title: t('statsCards.totalBackups'),
      value: stats?.totalBackups ?? 0,
      displayValue: (stats?.totalBackups ?? 0).toString(),
      description: t('statsCards.historyCount'),
      icon: CheckCircle,
      color: 'text-green-500',
      bgColor: 'bg-green-500/10',
      tooltip: t('stats.totalBackupsTooltip', { count: stats?.totalBackups ?? 0 }),
      useAnimation: true,
    },
    {
      id: 'storage',
      title: t('statsCards.storage'),
      value: stats?.storageUsed ?? 0,
      displayValue: formatStorageSize(stats?.storageUsed ?? 0),
      description: t('statsCards.availableStorage', { size: formatStorageSize(stats?.storageAvailable ?? 0) }),
      icon: HardDrive,
      color: getStorageColor(stats?.storageUsed ?? 0, stats?.storageAvailable ?? 0),
      bgColor: 'bg-purple-500/10',
      tooltip: t('stats.storageTooltip', { used: formatStorageSize(stats?.storageUsed ?? 0), available: formatStorageSize(stats?.storageAvailable ?? 0) }),
      useAnimation: true,
      formatter: (v: number) => formatStorageSize(v),
    },
  ];

  return (
    <TooltipProvider>
      <div className={cn('grid grid-cols-2 lg:grid-cols-3 xl:grid-cols-6 gap-4', className)}>
        {cards.map((card, index) => (
          <motion.div
            key={card.id}
            custom={index}
            variants={cardVariants}
            initial="hidden"
            animate="visible"
          >
            <Tooltip>
              <TooltipTrigger asChild>
                <Card className="cursor-default hover:shadow-md transition-shadow duration-200">
                  <CardHeader className="flex flex-row items-center justify-between space-y-0 pb-2">
                    <CardTitle className="text-sm font-medium text-muted-foreground">
                      {card.title}
                    </CardTitle>
                    <div className={cn('p-2 rounded-lg', card.bgColor)}>
                      <card.icon className={cn('h-4 w-4', card.color)} />
                    </div>
                  </CardHeader>
                  <CardContent>
                    <div className={cn('text-2xl font-bold', card.color)}>
                      {card.useAnimation && card.value !== null ? (
                        <AnimatedNumber
                          value={card.value}
                          formatter={card.formatter}
                        />
                      ) : (
                        card.displayValue
                      )}
                    </div>
                    <p className="text-xs text-muted-foreground mt-1">
                      {card.description}
                    </p>
                  </CardContent>
                </Card>
              </TooltipTrigger>
              <TooltipContent side="bottom" className="max-w-xs">
                <p>{card.tooltip}</p>
              </TooltipContent>
            </Tooltip>
          </motion.div>
        ))}
      </div>
    </TooltipProvider>
  );
}

