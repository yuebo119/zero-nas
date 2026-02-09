'use client';

/**
 * 下载统计卡片组件
 * 现代化设计，实时显示下载统计
 */

import { useTranslations } from 'next-intl';
import { Download, CheckCircle, Pause, Activity, HardDrive, TrendingUp } from 'lucide-react';
import { Card, CardContent } from '@/components/ui/card';
import { cn } from '@/lib/utils';
import type { DownloadStats } from '@/types/download';

interface DownloadStatsCardsProps {
  stats: DownloadStats | undefined;
  isLoading: boolean;
}

// 格式化字节大小
function formatBytes(bytes: number): string {
  if (bytes === 0) return '0 B';
  if (!bytes || isNaN(bytes)) return '-';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return `${parseFloat((bytes / Math.pow(k, i)).toFixed(1))} ${sizes[i]}`;
}

// 格式化速度
function formatSpeed(bytesPerSecond: number): string {
  if (!bytesPerSecond || bytesPerSecond <= 0) return '0 B/s';
  return `${formatBytes(bytesPerSecond)}/s`;
}

export function DownloadStatsCards({ stats, isLoading }: DownloadStatsCardsProps) {
  const t = useTranslations('download.stats');

  const cards = [
    {
      title: t('downloading'),
      value: stats?.activeDownloads ?? 0,
      icon: Download,
      color: 'text-blue-500',
      bgColor: 'bg-blue-500/10',
      borderColor: 'border-blue-500/30',
      pulse: (stats?.activeDownloads ?? 0) > 0,
    },
    {
      title: t('completed'),
      value: stats?.completedDownloads ?? 0,
      icon: CheckCircle,
      color: 'text-green-500',
      bgColor: 'bg-green-500/10',
      borderColor: 'border-green-500/30',
      pulse: false,
    },
    {
      title: t('paused'),
      value: stats?.pausedDownloads ?? 0,
      icon: Pause,
      color: 'text-yellow-500',
      bgColor: 'bg-yellow-500/10',
      borderColor: 'border-yellow-500/30',
      pulse: false,
    },
    {
      title: t('currentSpeed'),
      value: formatSpeed(stats?.currentSpeed ?? 0),
      icon: Activity,
      color: 'text-purple-500',
      bgColor: 'bg-purple-500/10',
      borderColor: 'border-purple-500/30',
      isText: true,
      pulse: (stats?.currentSpeed ?? 0) > 0,
    },
    {
      title: t('totalDownloaded'),
      value: formatBytes(stats?.totalDownloadedBytes ?? 0),
      icon: HardDrive,
      color: 'text-cyan-500',
      bgColor: 'bg-cyan-500/10',
      borderColor: 'border-cyan-500/30',
      isText: true,
      pulse: false,
    },
    {
      title: t('totalTasks'),
      value: stats?.totalDownloads ?? 0,
      icon: TrendingUp,
      color: 'text-orange-500',
      bgColor: 'bg-orange-500/10',
      borderColor: 'border-orange-500/30',
      pulse: false,
    },
  ];

  return (
    <div className="grid grid-cols-2 md:grid-cols-3 lg:grid-cols-6 gap-4">
      {cards.map((card) => (
        <Card 
          key={card.title}
          className={cn(
            'transition-all duration-200 hover:shadow-md',
            card.pulse && 'border-l-4',
            card.pulse && card.borderColor
          )}
        >
          <CardContent className="p-4">
            <div className="flex items-center justify-between mb-3">
              <span className="text-sm font-medium text-muted-foreground">
                {card.title}
              </span>
              <div className={cn(
                'p-2 rounded-lg',
                card.bgColor,
                card.pulse && 'animate-pulse'
              )}>
                <card.icon className={cn('h-4 w-4', card.color)} />
              </div>
            </div>
            {isLoading ? (
              <div className="h-8 w-20 bg-muted animate-pulse rounded" />
            ) : (
              <div className={cn(
                'text-2xl font-bold truncate',
                card.isText && 'text-xl'
              )}>
                {card.value}
              </div>
            )}
          </CardContent>
        </Card>
      ))}
    </div>
  );
}
