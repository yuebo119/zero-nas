'use client';

import { useEffect, useState } from 'react';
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
  message: string;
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
        message: `CPU 使用率过高 (${Math.round(cpu.usage)}%)，可能影响系统性能`,
        value: cpu.usage,
      });
    } else if (cpu.usage >= cpuWarningThreshold) {
      newAlerts.push({
        id: 'cpu-warning',
        type: 'cpu',
        level: 'warning',
        message: `CPU 使用率较高 (${Math.round(cpu.usage)}%)，请关注系统负载`,
        value: cpu.usage,
      });
    }

    // 内存告警
    if (memory.usagePercent >= memoryDangerThreshold) {
      newAlerts.push({
        id: 'memory-danger',
        type: 'memory',
        level: 'danger',
        message: `内存使用率过高 (${Math.round(memory.usagePercent)}%)，可能导致系统不稳定`,
        value: memory.usagePercent,
      });
    } else if (memory.usagePercent >= memoryWarningThreshold) {
      newAlerts.push({
        id: 'memory-warning',
        type: 'memory',
        level: 'warning',
        message: `内存使用率较高 (${Math.round(memory.usagePercent)}%)，建议清理内存`,
        value: memory.usagePercent,
      });
    }

    // 磁盘告警
    if (disk.usagePercent >= diskDangerThreshold) {
      newAlerts.push({
        id: 'disk-danger',
        type: 'disk',
        level: 'danger',
        message: `磁盘空间严重不足 (${Math.round(disk.usagePercent)}%)，请立即清理`,
        value: disk.usagePercent,
      });
    } else if (disk.usagePercent >= diskWarningThreshold) {
      newAlerts.push({
        id: 'disk-warning',
        type: 'disk',
        level: 'warning',
        message: `磁盘空间不足 (${Math.round(disk.usagePercent)}%)，建议清理文件`,
        value: disk.usagePercent,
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
  const icons = {
    cpu: Cpu,
    memory: MemoryStick,
    disk: HardDrive,
  };
  const Icon = icons[alert.type];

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
            {alert.type === 'cpu' && 'CPU'}
            {alert.type === 'memory' && '内存'}
            {alert.type === 'disk' && '磁盘'}
            {alert.level === 'danger' ? '告警' : '警告'}
          </span>
        </div>
        <p className="text-sm mt-1 opacity-90">{alert.message}</p>
      </div>
      <button
        onClick={onDismiss}
        className="p-1 rounded hover:bg-black/10 dark:hover:bg-white/10 transition-colors"
        aria-label="关闭告警"
      >
        <X className="h-4 w-4" />
      </button>
    </div>
  );
}
