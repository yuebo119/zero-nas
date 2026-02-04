'use client';

import dynamic from 'next/dynamic';
import { Suspense, memo } from 'react';
import { Cpu, MemoryStick, HardDrive, Wifi } from 'lucide-react';
import { StatsCard } from '@/components/dashboard';
import {
  useSystemStatus,
  useRecentActivities,
  useStorageDistribution,
  formatBytes,
  formatSpeed,
  getStatusTrend,
} from '@/hooks/useSystem';

// 动态导入重型组件 - 减少首屏加载时间
const StorageChart = dynamic(
  () => import('@/components/dashboard').then(mod => ({ default: mod.StorageChart })),
  { 
    loading: () => <ChartSkeleton />,
    ssr: false 
  }
);

const ActivityFeed = dynamic(
  () => import('@/components/dashboard').then(mod => ({ default: mod.ActivityFeed })),
  { 
    loading: () => <FeedSkeleton />,
    ssr: false 
  }
);

const SystemHealth = dynamic(
  () => import('@/components/dashboard').then(mod => ({ default: mod.SystemHealth })),
  { 
    loading: () => <HealthSkeleton />,
    ssr: false 
  }
);

const QuickActions = dynamic(
  () => import('@/components/dashboard').then(mod => ({ default: mod.QuickActions })),
  { 
    loading: () => <ActionsSkeleton />,
    ssr: false 
  }
);

const ResourceAlerts = dynamic(
  () => import('@/components/dashboard').then(mod => ({ default: mod.ResourceAlerts })),
  { ssr: false }
);

// 骨架屏组件
const ChartSkeleton = memo(() => (
  <div className="rounded-lg border bg-card p-6 h-[300px] animate-pulse">
    <div className="h-5 w-32 bg-muted rounded mb-4" />
    <div className="h-[200px] bg-muted rounded" />
  </div>
));
ChartSkeleton.displayName = 'ChartSkeleton';

const FeedSkeleton = memo(() => (
  <div className="rounded-lg border bg-card p-6 h-[300px] animate-pulse">
    <div className="h-5 w-24 bg-muted rounded mb-4" />
    <div className="space-y-3">
      {[0, 1, 2, 3].map(i => (
        <div key={i} className="flex gap-3">
          <div className="h-8 w-8 bg-muted rounded-full" />
          <div className="flex-1 space-y-2">
            <div className="h-4 w-3/4 bg-muted rounded" />
            <div className="h-3 w-1/2 bg-muted rounded" />
          </div>
        </div>
      ))}
    </div>
  </div>
));
FeedSkeleton.displayName = 'FeedSkeleton';

const HealthSkeleton = memo(() => (
  <div className="rounded-lg border bg-card p-6 h-[200px] animate-pulse">
    <div className="h-5 w-28 bg-muted rounded mb-4" />
    <div className="grid grid-cols-2 gap-4">
      {[0, 1, 2, 3].map(i => (
        <div key={i} className="h-12 bg-muted rounded" />
      ))}
    </div>
  </div>
));
HealthSkeleton.displayName = 'HealthSkeleton';

const ActionsSkeleton = memo(() => (
  <div className="rounded-lg border bg-card p-6 h-[200px] animate-pulse">
    <div className="h-5 w-24 bg-muted rounded mb-4" />
    <div className="grid grid-cols-4 gap-3">
      {[0, 1, 2, 3, 4, 5, 6, 7].map(i => (
        <div key={i} className="h-16 bg-muted rounded" />
      ))}
    </div>
  </div>
));
ActionsSkeleton.displayName = 'ActionsSkeleton';

/**
 * 仪表盘首页
 * 优化：使用动态导入减少首屏加载时间
 */
export default function DashboardPage() {
  // 获取系统状态
  const { 
    data: systemStatus, 
    isLoading: isStatusLoading, 
    isError: isStatusError,
    error: statusError,
    retry: retryStatus,
  } = useSystemStatus();
  
  // 获取最近活动
  const { data: activities = [], isLoading: isActivitiesLoading } = useRecentActivities(5);
  
  // 获取存储分布
  const {
    data: storageDistribution = [],
    isLoading: isDistributionLoading,
    isError: isDistributionError,
    error: distributionError,
    retry: retryDistribution,
  } = useStorageDistribution();

  const resources = systemStatus?.resources;

  return (
    <div className="space-y-6">
      {/* 资源告警 */}
      <Suspense fallback={null}>
        <ResourceAlerts
          status={systemStatus}
          cpuWarningThreshold={75}
          cpuDangerThreshold={90}
          memoryWarningThreshold={75}
          memoryDangerThreshold={90}
          diskWarningThreshold={80}
          diskDangerThreshold={95}
        />
      </Suspense>

      {/* 页面标题 */}
      <div>
        <h1 className="text-3xl font-bold">仪表盘</h1>
        <p className="text-muted-foreground">
          欢迎回来！这是您的系统概览。
        </p>
      </div>

      {/* 统计卡片 - 优先加载 */}
      <div className="grid gap-4 md:grid-cols-2 lg:grid-cols-4">
        <StatsCard
          title="CPU 使用率"
          value={resources ? `${Math.round(resources.cpu.usage)}%` : '--'}
          description={resources ? `${resources.cpu.cores} 核心` : '加载中...'}
          icon={Cpu}
          trend={resources ? getStatusTrend(resources.cpu.usage) : 'normal'}
          isLoading={isStatusLoading}
        />
        <StatsCard
          title="内存使用"
          value={resources ? formatBytes(resources.memory.used) : '--'}
          description={resources ? `共 ${formatBytes(resources.memory.total)}` : '加载中...'}
          icon={MemoryStick}
          trend={resources ? getStatusTrend(resources.memory.usagePercent) : 'normal'}
          isLoading={isStatusLoading}
        />
        <StatsCard
          title="磁盘使用"
          value={resources ? formatBytes(resources.disk.used) : '--'}
          description={resources ? `共 ${formatBytes(resources.disk.total)}` : '加载中...'}
          icon={HardDrive}
          trend={resources ? getStatusTrend(resources.disk.usagePercent) : 'normal'}
          isLoading={isStatusLoading}
        />
        <StatsCard
          title="网络速度"
          value={resources?.network ? formatSpeed(resources.network.downloadSpeed) : '--'}
          description={resources?.network ? `上传 ${formatSpeed(resources.network.uploadSpeed)}` : '加载中...'}
          icon={Wifi}
          trend="normal"
          isLoading={isStatusLoading}
        />
      </div>

      {/* 存储和活动 - 懒加载 */}
      <div className="grid gap-6 md:grid-cols-2">
        <Suspense fallback={<ChartSkeleton />}>
          <StorageChart
            totalUsed={resources?.disk.used || 0}
            totalCapacity={resources?.disk.total || 0}
            distribution={storageDistribution}
            isLoading={isStatusLoading || isDistributionLoading}
            isError={isDistributionError}
            error={distributionError}
            onRetry={retryDistribution}
          />
        </Suspense>

        <Suspense fallback={<FeedSkeleton />}>
          <ActivityFeed
            activities={activities}
            isLoading={isActivitiesLoading}
          />
        </Suspense>
      </div>

      {/* 系统健康和快捷操作 - 懒加载 */}
      <div className="grid gap-6 md:grid-cols-2">
        <Suspense fallback={<HealthSkeleton />}>
          <SystemHealth
            status={systemStatus}
            isLoading={isStatusLoading}
            isError={isStatusError}
            error={statusError}
            onRetry={retryStatus}
          />
        </Suspense>

        <Suspense fallback={<ActionsSkeleton />}>
          <QuickActions limit={8} />
        </Suspense>
      </div>
    </div>
  );
}
