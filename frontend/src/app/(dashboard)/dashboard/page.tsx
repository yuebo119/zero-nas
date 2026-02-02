'use client';

import { Cpu, MemoryStick, HardDrive, Wifi } from 'lucide-react';
import {
  StatsCard,
  StorageChart,
  ActivityFeed,
  SystemHealth,
  QuickActions,
  ResourceAlerts,
} from '@/components/dashboard';
import {
  useSystemStatus,
  useRecentActivities,
  useStorageDistribution,
  formatBytes,
  formatSpeed,
  getStatusTrend,
} from '@/hooks/useSystem';

/**
 * 仪表盘首页
 * 
 * 显示系统状态概览，包括：
 * - 系统资源使用情况（CPU、内存、磁盘、网络）
 * - 存储空间使用情况
 * - 最近活动
 * - 快捷操作
 * - 资源告警（当资源使用超过阈值时显示）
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
  
  // 获取存储分布（从 API 获取真实数据）
  const {
    data: storageDistribution = [],
    isLoading: isDistributionLoading,
    isError: isDistributionError,
    error: distributionError,
    retry: retryDistribution,
  } = useStorageDistribution();

  // 资源数据
  const resources = systemStatus?.resources;

  return (
    <div className="space-y-6">
      {/* 资源告警 - 当资源使用超过阈值时显示 */}
      <ResourceAlerts
        status={systemStatus}
        cpuWarningThreshold={75}
        cpuDangerThreshold={90}
        memoryWarningThreshold={75}
        memoryDangerThreshold={90}
        diskWarningThreshold={80}
        diskDangerThreshold={95}
      />

      {/* 页面标题 */}
      <div>
        <h1 className="text-3xl font-bold">仪表盘</h1>
        <p className="text-muted-foreground">
          欢迎回来！这是您的系统概览。
        </p>
      </div>

      {/* 统计卡片 */}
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

      {/* 存储和活动 */}
      <div className="grid gap-6 md:grid-cols-2">
        {/* 存储使用情况 - 从 API 获取真实数据 */}
        <StorageChart
          totalUsed={resources?.disk.used || 0}
          totalCapacity={resources?.disk.total || 0}
          distribution={storageDistribution}
          isLoading={isStatusLoading || isDistributionLoading}
          isError={isDistributionError}
          error={distributionError}
          onRetry={retryDistribution}
        />

        {/* 最近活动 */}
        <ActivityFeed
          activities={activities}
          isLoading={isActivitiesLoading}
        />
      </div>

      {/* 系统健康和快捷操作 */}
      <div className="grid gap-6 md:grid-cols-2">
        {/* 系统健康 - 添加错误状态和重试功能 */}
        <SystemHealth
          status={systemStatus}
          isLoading={isStatusLoading}
          isError={isStatusError}
          error={statusError}
          onRetry={retryStatus}
        />

        {/* 快捷操作 */}
        <QuickActions limit={8} />
      </div>
    </div>
  );
}
