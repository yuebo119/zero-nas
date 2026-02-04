'use client';

// Docker 统计卡片组件

import { Box, Play, Pause, Square, Image } from 'lucide-react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import type { DockerStats } from '@/types/docker';

interface DockerStatsCardsProps {
  stats: DockerStats | undefined;
  isLoading: boolean;
  onCardClick?: (filter: string) => void;
}

// 格式化字节大小
function formatBytes(bytes: number): string {
  if (bytes === 0) return '0 B';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return `${parseFloat((bytes / Math.pow(k, i)).toFixed(2))} ${sizes[i]}`;
}

export function DockerStatsCards({ stats, isLoading, onCardClick }: DockerStatsCardsProps) {
  const cards = [
    {
      title: '运行中',
      value: stats?.runningContainers ?? 0,
      icon: Play,
      color: 'text-green-500',
      bgColor: 'bg-green-500/10',
      filter: 'running',
    },
    {
      title: '已暂停',
      value: stats?.pausedContainers ?? 0,
      icon: Pause,
      color: 'text-yellow-500',
      bgColor: 'bg-yellow-500/10',
      filter: 'paused',
    },
    {
      title: '已停止',
      value: stats?.stoppedContainers ?? 0,
      icon: Square,
      color: 'text-gray-500',
      bgColor: 'bg-gray-500/10',
      filter: 'exited',
    },
    {
      title: '总容器',
      value: stats?.totalContainers ?? 0,
      icon: Box,
      color: 'text-blue-500',
      bgColor: 'bg-blue-500/10',
      filter: 'all',
    },
    {
      title: '镜像数',
      value: stats?.totalImages ?? 0,
      icon: Image,
      color: 'text-purple-500',
      bgColor: 'bg-purple-500/10',
      filter: 'images',
    },
    {
      title: '镜像大小',
      value: formatBytes(stats?.totalImageSize ?? 0),
      icon: Image,
      color: 'text-indigo-500',
      bgColor: 'bg-indigo-500/10',
      isText: true,
      filter: 'images',
    },
  ];

  return (
    <div className="grid grid-cols-2 md:grid-cols-3 lg:grid-cols-6 gap-4">
      {cards.map((card) => (
        <Card 
          key={card.title}
          className={onCardClick ? 'cursor-pointer hover:bg-muted/50 transition-colors' : ''}
          onClick={() => onCardClick?.(card.filter)}
        >
          <CardHeader className="flex flex-row items-center justify-between space-y-0 pb-2">
            <CardTitle className="text-sm font-medium text-muted-foreground">
              {card.title}
            </CardTitle>
            <div className={`p-2 rounded-lg ${card.bgColor}`}>
              <card.icon className={`h-4 w-4 ${card.color}`} />
            </div>
          </CardHeader>
          <CardContent>
            {isLoading ? (
              <div className="h-8 w-16 bg-muted animate-pulse rounded" />
            ) : (
              <div className="text-2xl font-bold">
                {card.isText ? card.value : card.value}
              </div>
            )}
          </CardContent>
        </Card>
      ))}
    </div>
  );
}
