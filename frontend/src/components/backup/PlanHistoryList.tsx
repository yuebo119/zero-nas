'use client';

/**
 * 计划历史记录列表组件
 * 
 * 显示备份计划最近的执行历史记录。
 * 
 * 特性：
 * - 显示最近 5 次执行历史
 * - 按时间倒序排列（最新的在前）
 * - 显示执行状态、时间、大小等信息
 * 
 * Feature: backup-restore-enhancement
 * 需求: 2.3
 * **Validates: Requirements 2.3**
 */

import {
  CheckCircle2,
  XCircle,
  Clock,
  Loader2,
  AlertCircle,
  Ban,
  FileText,
  HardDrive,
  Calendar,
  AlertTriangle,
} from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Badge } from '@/components/ui/badge';
import { cn } from '@/lib/utils';
import { formatDate, formatStorageSize } from '@/lib/utils';
import type { BackupHistory, BackupStatus } from '@/types/backup';

/**
 * 历史记录列表最大显示数量
 * 属性 3：详情面板历史记录限制 - 最多显示 5 条
 */
export const MAX_HISTORY_COUNT = 5;

/**
 * PlanHistoryList 组件 Props
 */
export interface PlanHistoryListProps {
  /** 历史记录数组 */
  history: BackupHistory[];
  /** 是否正在加载 */
  isLoading?: boolean;
  /** 自定义类名 */
  className?: string;
}

/**
 * 历史记录项组件 Props
 */
interface HistoryItemProps {
  /** 历史记录数据 */
  record: BackupHistory;
  /** 是否为最后一项 */
  isLast: boolean;
}

/**
 * 获取状态图标和颜色配置
 * 
 * @param status - 备份状态
 * @returns 图标组件和颜色类名
 */
function getStatusConfig(status: BackupStatus): {
  icon: React.ElementType;
  color: string;
  bgColor: string;
  textKey: string;
} {
  switch (status) {
    case 'Completed':
      return {
        icon: CheckCircle2,
        color: 'text-green-600',
        bgColor: 'bg-green-100 dark:bg-green-900/30',
        textKey: 'planHistory.success',
      };
    case 'Failed':
      return {
        icon: XCircle,
        color: 'text-red-600',
        bgColor: 'bg-red-100 dark:bg-red-900/30',
        textKey: 'planHistory.failed',
      };
    case 'Running':
      return {
        icon: Loader2,
        color: 'text-blue-600',
        bgColor: 'bg-blue-100 dark:bg-blue-900/30',
        textKey: 'planHistory.running',
      };
    case 'Pending':
      return {
        icon: Clock,
        color: 'text-yellow-600',
        bgColor: 'bg-yellow-100 dark:bg-yellow-900/30',
        textKey: 'planHistory.pending',
      };
    case 'Cancelled':
      return {
        icon: Ban,
        color: 'text-gray-600',
        bgColor: 'bg-gray-100 dark:bg-gray-900/30',
        textKey: 'planHistory.cancelled',
      };
    default:
      return {
        icon: AlertCircle,
        color: 'text-gray-600',
        bgColor: 'bg-gray-100 dark:bg-gray-900/30',
        textKey: status,
      };
  }
}

/**
 * 格式化日期时间为友好显示
 * 
 * @param dateStr - ISO 日期字符串或 null
 * @returns 格式化后的日期字符串
 */
function formatDateTime(dateStr: string | null): string {
  if (!dateStr) return '-';
  
  try {
    return formatDate(dateStr, {
      year: 'numeric',
      month: 'short',
      day: 'numeric',
      hour: '2-digit',
      minute: '2-digit',
    });
  } catch {
    return '-';
  }
}

/**
 * 计算执行时长
 * 
 * @param startTime - 开始时间
 * @param endTime - 结束时间
 * @returns 格式化后的时长字符串
 */
function calculateDuration(startTime: string, endTime: string | null, t: ReturnType<typeof useTranslations>): string {
  if (!endTime) return t('planHistory.inProgress');
  
  try {
    const start = new Date(startTime).getTime();
    const end = new Date(endTime).getTime();
    const durationMs = end - start;
    
    if (durationMs < 0) return '-';
    
    const seconds = Math.floor(durationMs / 1000);
    const minutes = Math.floor(seconds / 60);
    const hours = Math.floor(minutes / 60);
    
    if (hours > 0) {
      return t('planHistory.duration', { hours, minutes: minutes % 60 });
    } else if (minutes > 0) {
      return t('planHistory.durationMinutes', { minutes, seconds: seconds % 60 });
    } else {
      return t('planHistory.durationSeconds', { seconds });
    }
  } catch {
    return '-';
  }
}

/**
 * 历史记录项组件
 * 
 * 显示单条历史记录的详细信息
 */
function HistoryItem({ record, isLast }: HistoryItemProps) {
  const t = useTranslations('backup');
  const statusConfig = getStatusConfig(record.status);
  const StatusIcon = statusConfig.icon;
  
  return (
    <div
      className={cn(
        'relative pl-8 pb-4',
        !isLast && 'border-l-2 border-muted ml-3'
      )}
    >
      {/* 状态图标 */}
      <div
        className={cn(
          'absolute left-0 -translate-x-1/2 w-6 h-6 rounded-full flex items-center justify-center',
          statusConfig.bgColor
        )}
      >
        <StatusIcon
          className={cn(
            'h-4 w-4',
            statusConfig.color,
            record.status === 'Running' && 'animate-spin'
          )}
        />
      </div>

      {/* 记录内容 */}
      <div className="space-y-2">
        {/* 状态和时间 */}
        <div className="flex items-center gap-2 flex-wrap">
          <Badge
            variant={record.status === 'Completed' ? 'default' : 'secondary'}
            className={cn(
              record.status === 'Completed' && 'bg-green-500 hover:bg-green-600',
              record.status === 'Failed' && 'bg-red-500 hover:bg-red-600',
              record.status === 'Running' && 'bg-blue-500 hover:bg-blue-600',
              record.status === 'Cancelled' && 'bg-gray-500 hover:bg-gray-600'
            )}
          >
            {t(statusConfig.textKey)}
          </Badge>
          <span className="text-xs text-muted-foreground flex items-center gap-1">
            <Calendar className="h-3 w-3" />
            {formatDateTime(record.startTime)}
          </span>
        </div>

        {/* 详细信息 */}
        <div className="grid grid-cols-2 md:grid-cols-4 gap-2 text-xs">
          {/* 文件数量 */}
          <div className="flex items-center gap-1 text-muted-foreground">
            <FileText className="h-3 w-3" />
            <span>{t('planHistory.files', { count: record.fileCount.toLocaleString() })}</span>
          </div>

          {/* 备份大小 */}
          <div className="flex items-center gap-1 text-muted-foreground">
            <HardDrive className="h-3 w-3" />
            <span>{formatStorageSize(record.totalSize)}</span>
          </div>

          {/* 执行时长 */}
          <div className="flex items-center gap-1 text-muted-foreground">
            <Clock className="h-3 w-3" />
            <span>{calculateDuration(record.startTime, record.endTime, t)}</span>
          </div>

          {/* 警告/错误数量 */}
          {(record.warningCount > 0 || record.errorCount > 0) && (
            <div className="flex items-center gap-2">
              {record.warningCount > 0 && (
                <span className="flex items-center gap-1 text-yellow-600">
                  <AlertTriangle className="h-3 w-3" />
                  {record.warningCount}
                </span>
              )}
              {record.errorCount > 0 && (
                <span className="flex items-center gap-1 text-red-600">
                  <XCircle className="h-3 w-3" />
                  {record.errorCount}
                </span>
              )}
            </div>
          )}
        </div>

        {/* 错误信息 */}
        {record.errorMessage && (
          <div className="mt-2 p-2 bg-red-50 dark:bg-red-900/20 rounded-md border border-red-200 dark:border-red-800">
            <p className="text-xs text-red-700 dark:text-red-400 flex items-start gap-1">
              <AlertCircle className="h-3 w-3 mt-0.5 flex-shrink-0" />
              <span>{record.errorMessage}</span>
            </p>
          </div>
        )}
      </div>
    </div>
  );
}

/**
 * 空状态组件
 */
function EmptyState() {
  const t = useTranslations('backup');
  return (
    <div className="flex flex-col items-center justify-center py-8 text-muted-foreground">
      <Clock className="h-8 w-8 mb-2 opacity-50" />
      <p className="text-sm">{t('planHistory.noHistory')}</p>
      <p className="text-xs mt-1">{t('planHistory.noHistoryDesc')}</p>
    </div>
  );
}

/**
 * 加载状态组件
 */
function LoadingState() {
  const t = useTranslations('backup');
  return (
    <div className="flex items-center justify-center py-8">
      <Loader2 className="h-6 w-6 animate-spin text-muted-foreground" />
      <span className="ml-2 text-sm text-muted-foreground">{t('planHistory.loading')}</span>
    </div>
  );
}

/**
 * 处理历史记录数据
 * 
 * 按时间倒序排列并限制数量为最多 5 条
 * 属性 3：详情面板历史记录限制
 * 
 * @param history - 原始历史记录数组
 * @returns 处理后的历史记录数组（最多 5 条，按时间倒序）
 */
export function processHistoryRecords(history: BackupHistory[]): BackupHistory[] {
  // 按开始时间倒序排列（最新的在前）
  const sorted = [...history].sort((a, b) => {
    const timeA = new Date(a.startTime).getTime();
    const timeB = new Date(b.startTime).getTime();
    return timeB - timeA;
  });
  
  // 限制最多显示 5 条
  return sorted.slice(0, MAX_HISTORY_COUNT);
}

/**
 * 计划历史记录列表组件
 * 
 * 显示备份计划最近 5 次执行的历史记录。
 * 
 * 显示内容：
 * - 执行状态（Completed/Failed/Running 等）
 * - 开始时间
 * - 结束时间（通过计算时长显示）
 * - 备份大小
 * - 文件数量
 * - 错误信息（如果有）
 * 
 * 属性 3：详情面板历史记录限制
 * - 最多显示 5 条记录
 * - 按时间倒序排列（最新的在前）
 */
export function PlanHistoryList({
  history,
  isLoading = false,
  className,
}: PlanHistoryListProps) {
  const t = useTranslations('backup');

  // 加载状态
  if (isLoading) {
    return (
      <div className={className}>
        <LoadingState />
      </div>
    );
  }

  // 处理历史记录：排序并限制数量
  const processedHistory = processHistoryRecords(history);

  // 空状态
  if (processedHistory.length === 0) {
    return (
      <div className={className}>
        <EmptyState />
      </div>
    );
  }

  return (
    <div className={cn('space-y-2', className)}>
      {/* 标题 */}
      <div className="flex items-center justify-between mb-4">
        <h4 className="text-sm font-medium flex items-center gap-2">
          <Clock className="h-4 w-4" />
          {t('planHistory.title')}
        </h4>
        <span className="text-xs text-muted-foreground">
          {t('planHistory.showRecent', { count: processedHistory.length })}
        </span>
      </div>

      {/* 历史记录列表 */}
      <div className="relative">
        {processedHistory.map((record, index) => (
          <HistoryItem
            key={record.id}
            record={record}
            isLast={index === processedHistory.length - 1}
          />
        ))}
      </div>
    </div>
  );
}

export default PlanHistoryList;
