'use client';

import { useTranslations } from 'next-intl';
import { HardDrive, Thermometer, Clock, Activity } from 'lucide-react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Progress } from '@/components/ui/progress';
import {
  formatBytes,
  formatSpeed,
  getHealthStatusColor,
  getHealthStatusBgColor,
  getHealthStatusLabel,
} from '@/hooks/useStorage';
import type { DiskStatusInfo } from '@/types/storage';

interface DiskStatusCardProps {
  disk: DiskStatusInfo;
}

/**
 * 单个磁盘状态卡片
 */
export function DiskStatusCard({ disk }: DiskStatusCardProps) {
  const t = useTranslations('storage.overview');
  const tStorage = useTranslations('storage');

  const healthColor = getHealthStatusColor(disk.healthStatus);
  const healthBgColor = getHealthStatusBgColor(disk.healthStatus);
  const healthLabel = getHealthStatusLabel(disk.healthStatus, tStorage);

  return (
    <Card>
      <CardHeader className="pb-2">
        <div className="flex items-center justify-between">
          <div className="flex items-center gap-2">
            <HardDrive className="h-5 w-5 text-muted-foreground" />
            <CardTitle className="text-base">{disk.name}</CardTitle>
          </div>
          <span
            className={`px-2 py-1 rounded-full text-xs font-medium ${healthColor} ${healthBgColor}`}
          >
            {healthLabel}
          </span>
        </div>
        <p className="text-sm text-muted-foreground">{disk.model}</p>
      </CardHeader>
      <CardContent className="space-y-4">
        {/* 使用率进度条 */}
        <div className="space-y-2">
          <div className="flex justify-between text-sm">
            <span className="text-muted-foreground">{t('usageRate')}</span>
            <span className="font-medium">{disk.usagePercent.toFixed(1)}%</span>
          </div>
          <Progress
            value={disk.usagePercent}
            className={`h-2 ${
              disk.usagePercent >= 90
                ? '[&>div]:bg-red-500'
                : disk.usagePercent >= 75
                ? '[&>div]:bg-yellow-500'
                : '[&>div]:bg-green-500'
            }`}
          />
          <div className="flex justify-between text-xs text-muted-foreground">
            <span>{t('used', { size: formatBytes(disk.usedSpace) })}</span>
            <span>{t('total', { size: formatBytes(disk.totalCapacity) })}</span>
          </div>
        </div>

        {/* 详细信息 */}
        <div className="grid grid-cols-2 gap-4 pt-2 border-t">
          <div className="flex items-center gap-2">
            <div className="p-1.5 rounded-md bg-muted">
              <Activity className="h-4 w-4 text-muted-foreground" />
            </div>
            <div>
              <p className="text-xs text-muted-foreground">{t('availableSpace')}</p>
              <p className="text-sm font-medium">{formatBytes(disk.availableSpace)}</p>
            </div>
          </div>

          <div className="flex items-center gap-2">
            <div className="p-1.5 rounded-md bg-muted">
              <HardDrive className="h-4 w-4 text-muted-foreground" />
            </div>
            <div>
              <p className="text-xs text-muted-foreground">{t('fileSystem')}</p>
              <p className="text-sm font-medium">{disk.fileSystem}</p>
            </div>
          </div>

          {disk.temperature >= 0 && (
            <div className="flex items-center gap-2">
              <div className="p-1.5 rounded-md bg-muted">
                <Thermometer className="h-4 w-4 text-muted-foreground" />
              </div>
              <div>
                <p className="text-xs text-muted-foreground">{t('temperature')}</p>
                <p className="text-sm font-medium">{disk.temperature}°C</p>
              </div>
            </div>
          )}

          {disk.powerOnHours >= 0 && (
            <div className="flex items-center gap-2">
              <div className="p-1.5 rounded-md bg-muted">
                <Clock className="h-4 w-4 text-muted-foreground" />
              </div>
              <div>
                <p className="text-xs text-muted-foreground">{t('powerOnHours')}</p>
                <p className="text-sm font-medium">{t('hours', { count: disk.powerOnHours })}</p>
              </div>
            </div>
          )}
        </div>
      </CardContent>
    </Card>
  );
}

interface StorageOverviewCardProps {
  totalCapacity: number;
  usedSpace: number;
  availableSpace: number;
  usagePercent: number;
  healthStatus: string;
  readSpeed: number;
  writeSpeed: number;
}

/**
 * 存储概览卡片
 */
export function StorageOverviewCard({
  totalCapacity,
  usedSpace,
  availableSpace,
  usagePercent,
  healthStatus,
  readSpeed,
  writeSpeed,
}: StorageOverviewCardProps) {
  const t = useTranslations('storage.overview');
  const tStorage = useTranslations('storage');

  const healthColor = getHealthStatusColor(healthStatus);
  const healthBgColor = getHealthStatusBgColor(healthStatus);
  const healthLabel = getHealthStatusLabel(healthStatus, tStorage);

  return (
    <Card className="col-span-full">
      <CardHeader>
        <div className="flex items-center justify-between">
          <CardTitle className="flex items-center gap-2">
            <HardDrive className="h-5 w-5" />
            {t('title')}
          </CardTitle>
          <span
            className={`px-3 py-1 rounded-full text-sm font-medium ${healthColor} ${healthBgColor}`}
          >
            {healthLabel}
          </span>
        </div>
      </CardHeader>
      <CardContent>
        <div className="grid grid-cols-1 md:grid-cols-4 gap-6">
          {/* 总容量 */}
          <div className="space-y-2">
            <p className="text-sm text-muted-foreground">{t('totalCapacity')}</p>
            <p className="text-2xl font-bold">{formatBytes(totalCapacity)}</p>
          </div>

          {/* 已用空间 */}
          <div className="space-y-2">
            <p className="text-sm text-muted-foreground">{t('usedSpace')}</p>
            <p className="text-2xl font-bold">{formatBytes(usedSpace)}</p>
            <p className="text-xs text-muted-foreground">{usagePercent.toFixed(1)}%</p>
          </div>

          {/* 可用空间 */}
          <div className="space-y-2">
            <p className="text-sm text-muted-foreground">{t('availableSpace')}</p>
            <p className="text-2xl font-bold text-green-500">
              {formatBytes(availableSpace)}
            </p>
          </div>

          {/* 读写速度 */}
          <div className="space-y-2">
            <p className="text-sm text-muted-foreground">{t('readWrite')}</p>
            <div className="flex flex-col gap-1">
              <p className="text-sm">
                <span className="text-muted-foreground">{t('read')}</span>{' '}
                <span className="font-medium">{formatSpeed(readSpeed)}</span>
              </p>
              <p className="text-sm">
                <span className="text-muted-foreground">{t('write')}</span>{' '}
                <span className="font-medium">{formatSpeed(writeSpeed)}</span>
              </p>
            </div>
          </div>
        </div>

        {/* 使用率进度条 */}
        <div className="mt-6 space-y-2">
          <Progress
            value={usagePercent}
            className={`h-3 ${
              usagePercent >= 90
                ? '[&>div]:bg-red-500'
                : usagePercent >= 75
                ? '[&>div]:bg-yellow-500'
                : '[&>div]:bg-green-500'
            }`}
          />
        </div>
      </CardContent>
    </Card>
  );
}
