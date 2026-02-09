'use client';

import { useEffect, useState } from 'react';
import { useTranslations } from 'next-intl';
import { AlertTriangle, X, Cpu, MemoryStick, HardDrive } from 'lucide-react';
import { cn } from '@/lib/utils';
import type { SystemStatus } from '@/types/system';

/**
 * 告警项
 */
interface Alert {
  id: string;
  type: 'cpu' | 'memory' | 'disk';
  level: 'warning' | 'danger';
  messageKey: string;
  value: number;
}

/**
 * 资源告警属性
 */
interface ResourceAlertsProps {
  /** 系统状态 */
  status?: SystemStatus;
  /** CPU 警告阈值 */
  cpuWarningThreshold?: number;
  /** CPU 危险阈值 */
  cpuDangerThreshold?: number;
  /** 内存警告阈值 */
  memoryWarningThreshold?: number;
  /** 内存危险阈值 */
  memoryDangerThreshold?: number;
  /** 磁盘警告阈值 */
  diskWarningThreshold?: number;
  /** 磁盘危险阈值 */
  diskDangerThreshold?: number;
  /** 自定义类名 */
  className?: string;
}

/**
 * 资源告警组件
 * 检测资源使用超过阈值时显示警告
 */
export function ResourceAlerts({
  status,
  cpuWarningThreshold = 75,
  cpuDangerThreshold = 90,
  memoryWarningThreshold = 75,
  memoryDangerThreshold = 90,
  diskWarningThreshold = 80,
  diskDangerThreshold = 95,
  className,
}: ResourceAlertsProps) {
  const [alerts, setAlerts] = useState<Alert[]>([]);
  const [dismissedAlerts, setDismissedAlerts] = useState<Set<string>>(new Set());

  // 检测资源使用情况并生成告警
  useEffect(() => {
    if (!status?.resources) return;

    const newAlerts: Alert[] = [];
    const { cpu, memory, disk } = status.resources;

    // CPU 告警
    if (cpu.usage >= cpuDangerThreshold) {
      newAlerts.push({
        id: 'cpu-danger',
        type: 'cpu',
        level: 'danger',
        messageKey: 'cpuDanger',
        value: Math.round(cpu.usage),
      });
    } else if (cpu.usage >= cpuWarningThreshold) {
      newAlerts.push({
        id: 'cpu-warning',
        type: 'cpu',
        level: 'warning',
        messageKey: 'cpuWarning',
        value: Math.round(cpu.usage),
      });
    }

    // 内存告警
    if (memory.usagePercent >= memoryDangerThreshold) {
      newAlerts.push({
        id: 'memory-danger',
        type: 'memory',
        level: 'danger',
        messageKey: 'memoryDanger',
        value: Math.round(memory.usagePercent),
      });
    } else if (memory.usagePercent >= memoryWarningThreshold) {
      newAlerts.push({
        id: 'memory-warning',
        type: 'memory',
        level: 'warning',
        messageKey: 'memoryWarning',
        value: Math.round(memory.usagePercent),
      });
    }

    // 磁盘告警
    if (disk.usagePercent >= diskDangerThreshold) {
      newAlerts.push({
        id: 'disk-danger',
        type: 'disk',
        level: 'danger',
        messageKey: 'diskDanger',
        value: Math.round(disk.usagePercent),
      });
    } else if (disk.usagePercent >= diskWarningThreshold) {
      newAlerts.push({
        id: 'disk-warning',
        type: 'disk',
        level: 'warning',
        messageKey: 'diskWarning',
        value: Math.round(disk.usagePercent),
      });
    }

    setAlerts(newAlerts);
  }, [
    status,
    cpuWarningThreshold,
    cpuDangerThreshold,
    memoryWarningThreshold,
    memoryDangerThreshold,
    diskWarningThreshold,
    diskDangerThreshold,
  ]);

  // 关闭告警
  const dismissAlert = (alertId: string) => {
    setDismissedAlerts((prev) => new Set([...prev, alertId]));
  };

  // 过滤已关闭的告警
  const visibleAlerts = alerts.filter((alert) => !dismissedAlerts.has(alert.id));

  if (visibleAlerts.length === 0) {
    return null;
  }

  return (
    <div className={cn('space-y-2', className)}>
      {visibleAlerts.map((alert) => (
        <AlertItem
          key={alert.id}
          alert={alert}
          onDismiss={() => dismissAlert(alert.id)}
        />
      ))}
    </div>
  );
}

/**
 * 告警项组件
 */
function AlertItem({
  alert,
  onDismiss,
}: {
  alert: Alert;
  onDismiss: () => void;
}) {
  const t = useTranslations('dashboard.resourceAlerts');

  const icons = {
    cpu: Cpu,
    memory: MemoryStick,
    disk: HardDrive,
  };
  const Icon = icons[alert.type];

  // 获取资源类型名称
  const typeLabel = t(alert.type as Parameters<typeof t>[0]);
  // 获取告警级别名称
  const levelLabel = alert.level === 'danger' ? t('alert') : t('warning');
  // 获取告警消息（使用变量插值）
  const message = t(alert.messageKey as Parameters<typeof t>[0], { value: alert.value });

  return (
    <div
      className={cn(
        'flex items-start gap-3 p-3 rounded-lg border',
        alert.level === 'danger'
          ? 'bg-red-500/10 border-red-500/50 text-red-700 dark:text-red-400'
          : 'bg-yellow-500/10 border-yellow-500/50 text-yellow-700 dark:text-yellow-400'
      )}
    >
      <AlertTriangle className="h-5 w-5 flex-shrink-0 mt-0.5" />
      <div className="flex-1 min-w-0">
        <div className="flex items-center gap-2">
          <Icon className="h-4 w-4" />
          <span className="font-medium text-sm">
            {typeLabel} {levelLabel}
          </span>
        </div>
        <p className="text-sm mt-1 opacity-90">{message}</p>
      </div>
      <button
        onClick={onDismiss}
        className="p-1 rounded hover:bg-black/10 dark:hover:bg-white/10 transition-colors"
        aria-label={t('closeAlert')}
      >
        <X className="h-4 w-4" />
      </button>
    </div>
  );
}
