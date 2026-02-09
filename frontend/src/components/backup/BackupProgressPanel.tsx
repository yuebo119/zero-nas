'use client';

/**
 * 备份进度面板组件
 * 
 * 显示备份任务的实时执行进度，包括：
 * - 实时进度条
 * - 已处理文件数/总文件数
 * - 已处理大小/总大小
 * - 当前正在处理的文件名
 * - 预估剩余时间
 * - 传输速度
 * - 取消按钮
 * 
 * 特性：
 * - 使用 SignalR 实时更新进度
 * - Framer Motion 动画效果
 * - 适配三种主题风格
 * 
 * Feature: backup-restore-enhancement
 * 需求: 3.1, 3.2, 3.3, 3.4, 3.5, 8.1
 */

import { useEffect, useState, useCallback } from 'react';
import { motion, AnimatePresence } from 'framer-motion';
import {
  Loader2,
  CheckCircle2,
  XCircle,
  Clock,
  FileText,
  HardDrive,
  Zap,
  X,
  AlertCircle,
  Ban,
} from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import {
  AlertDialog,
  AlertDialogAction,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from '@/components/ui/alert-dialog';
import { cn } from '@/lib/utils';
import { formatStorageSize } from '@/lib/utils';
import { useBackupHub } from '@/hooks/useBackupHub';
import type { BackupProgress, BackupStatus } from '@/types/backup';
import type { BackupResult, BackupError } from '@/hooks/useBackupHub';

/**
 * BackupProgressPanel 组件 Props
 */
export interface BackupProgressPanelProps {
  /** 任务 ID */
  taskId: string;
  /** 计划名称 */
  planName: string;
  /** 取消回调 */
  onCancel: () => void;
  /** 完成回调 */
  onComplete: () => void;
  /** 自定义类名 */
  className?: string;
}

/**
 * 进度信息项组件 Props
 */
interface ProgressInfoItemProps {
  /** 图标组件 */
  icon: React.ElementType;
  /** 标签 */
  label: string;
  /** 值 */
  value: React.ReactNode;
  /** 图标颜色 */
  iconColor?: string;
}

/**
 * 进度信息项组件
 */
function ProgressInfoItem({
  icon: Icon,
  label,
  value,
  iconColor = 'text-muted-foreground',
}: ProgressInfoItemProps) {
  return (
    <div className="flex items-center gap-2">
      <Icon className={cn('h-4 w-4', iconColor)} />
      <span className="text-xs text-muted-foreground">{label}:</span>
      <span className="text-sm font-medium">{value}</span>
    </div>
  );
}

/**
 * 格式化预估剩余时间
 * 
 * @param seconds - 剩余秒数
 * @returns 格式化后的时间字符串
 */
export function formatEstimatedTime(seconds: number, t?: ReturnType<typeof useTranslations>): string {
  if (seconds <= 0 || !isFinite(seconds)) {
    return t ? t('progress.estimateCalculating') : '计算中...';
  }

  const hours = Math.floor(seconds / 3600);
  const minutes = Math.floor((seconds % 3600) / 60);
  const secs = Math.floor(seconds % 60);

  if (t) {
    if (hours > 0) {
      return t('progress.estimateHours', { hours, minutes });
    } else if (minutes > 0) {
      return t('progress.estimateMinutes', { minutes, seconds: secs });
    } else {
      return t('progress.estimateSeconds', { seconds: secs });
    }
  }

  if (hours > 0) {
    return `约 ${hours} 小时 ${minutes} 分钟`;
  } else if (minutes > 0) {
    return `约 ${minutes} 分钟 ${secs} 秒`;
  } else {
    return `约 ${secs} 秒`;
  }
}

/**
 * 格式化传输速度
 * 
 * @param bytesPerSecond - 每秒字节数
 * @returns 格式化后的速度字符串
 */
export function formatSpeed(bytesPerSecond: number): string {
  if (bytesPerSecond <= 0 || !isFinite(bytesPerSecond)) {
    return '0 B/s';
  }

  return `${formatStorageSize(bytesPerSecond)}/s`;
}

/**
 * 计算预估剩余时间
 * 
 * 根据当前速度和剩余数据量计算预估剩余时间。
 * 
 * @param totalSize - 总大小（字节）
 * @param processedSize - 已处理大小（字节）
 * @param speed - 当前速度（字节/秒）
 * @returns 预估剩余时间（秒）
 * 
 * **验证: 需求 3.4**
 * **属性 6: 预估剩余时间计算正确性**
 */
export function calculateEstimatedTimeRemaining(
  totalSize: number,
  processedSize: number,
  speed: number
): number {
  // 如果速度为 0 或负数，无法计算
  if (speed <= 0) {
    return 0;
  }

  // 计算剩余大小
  const remainingSize = totalSize - processedSize;

  // 如果剩余大小为 0 或负数，返回 0
  if (remainingSize <= 0) {
    return 0;
  }

  // 计算预估剩余时间：剩余大小 / 速度
  return remainingSize / speed;
}

/**
 * 获取状态配置
 * 
 * @param status - 备份状态
 * @returns 状态配置（图标、颜色、文本）
 */
function getStatusConfig(status: BackupStatus, t?: ReturnType<typeof useTranslations>): {
  icon: React.ElementType;
  color: string;
  bgColor: string;
  text: string;
} {
  switch (status) {
    case 'Running':
      return {
        icon: Loader2,
        color: 'text-blue-500',
        bgColor: 'bg-blue-500/10',
        text: t ? t('progress.statusBackingUp') : '备份中',
      };
    case 'Completed':
      return {
        icon: CheckCircle2,
        color: 'text-green-500',
        bgColor: 'bg-green-500/10',
        text: t ? t('progress.statusCompleted') : '已完成',
      };
    case 'Failed':
      return {
        icon: XCircle,
        color: 'text-red-500',
        bgColor: 'bg-red-500/10',
        text: t ? t('progress.statusFailed') : '失败',
      };
    case 'Cancelled':
      return {
        icon: Ban,
        color: 'text-gray-500',
        bgColor: 'bg-gray-500/10',
        text: t ? t('progress.statusCancelled') : '已取消',
      };
    case 'Pending':
      return {
        icon: Clock,
        color: 'text-yellow-500',
        bgColor: 'bg-yellow-500/10',
        text: t ? t('progress.statusPending') : '等待中',
      };
    default:
      return {
        icon: AlertCircle,
        color: 'text-gray-500',
        bgColor: 'bg-gray-500/10',
        text: status,
      };
  }
}

/**
 * 截断文件路径显示
 * 
 * @param filePath - 文件路径
 * @param maxLength - 最大长度
 * @returns 截断后的路径
 */
function truncateFilePath(filePath: string | null, maxLength: number = 50): string {
  if (!filePath) {
    return '-';
  }

  if (filePath.length <= maxLength) {
    return filePath;
  }

  // 保留文件名和部分路径
  const parts = filePath.split(/[/\\]/);
  const fileName = parts[parts.length - 1];

  if (fileName.length >= maxLength - 3) {
    return `...${fileName.slice(-(maxLength - 3))}`;
  }

  return `...${filePath.slice(-(maxLength - 3))}`;
}

/**
 * 动画配置
 */
const panelVariants = {
  hidden: { opacity: 0, y: 20, scale: 0.95 },
  visible: {
    opacity: 1,
    y: 0,
    scale: 1,
    transition: { duration: 0.3, ease: [0.4, 0, 0.2, 1] as const },
  },
  exit: {
    opacity: 0,
    y: -20,
    scale: 0.95,
    transition: { duration: 0.2, ease: [0.4, 0, 1, 1] as const },
  },
};

const progressBarVariants = {
  initial: { width: 0 },
  animate: (progress: number) => ({
    width: `${progress}%`,
    transition: { duration: 0.5, ease: [0.4, 0, 0.2, 1] as const },
  }),
};

/**
 * 备份进度面板组件
 * 
 * 显示备份任务的实时执行进度。
 * 
 * 显示内容：
 * - 进度条（需求 3.1）
 * - 已处理文件数/总文件数（需求 3.2）
 * - 已处理大小/总大小（需求 3.2）
 * - 当前正在处理的文件名（需求 3.3）
 * - 预估剩余时间（需求 3.4）
 * - 最终状态和摘要（需求 3.5）
 * - 取消按钮（需求 8.1）
 */
export function BackupProgressPanel({
  taskId,
  planName,
  onCancel,
  onComplete,
  className,
}: BackupProgressPanelProps) {
  // 进度状态
  const [progress, setProgress] = useState<BackupProgress | null>(null);
  // 完成结果
  const [result, setResult] = useState<BackupResult | null>(null);
  // 错误信息
  const [error, setError] = useState<BackupError | null>(null);
  // 取消确认对话框
  const [showCancelDialog, setShowCancelDialog] = useState(false);
  // 是否正在取消
  const [isCancelling, setIsCancelling] = useState(false);
  // 翻译函数
  const t = useTranslations('backup');

  // 处理进度更新
  const handleProgressUpdate = useCallback((newProgress: BackupProgress) => {
    if (newProgress.taskId === taskId) {
      setProgress(newProgress);
    }
  }, [taskId]);

  // 处理备份完成
  const handleBackupCompleted = useCallback((completedResult: BackupResult) => {
    if (completedResult.taskId === taskId) {
      setResult(completedResult);
      // 延迟调用完成回调，让用户看到完成状态
      setTimeout(() => {
        onComplete();
      }, 2000);
    }
  }, [taskId, onComplete]);

  // 处理备份失败
  const handleBackupFailed = useCallback((failedError: BackupError) => {
    if (failedError.taskId === taskId) {
      setError(failedError);
    }
  }, [taskId]);

  // 使用备份 Hub
  const { subscribeToTask, unsubscribeFromTask, isConnected } = useBackupHub({
    onProgressUpdate: handleProgressUpdate,
    onBackupCompleted: handleBackupCompleted,
    onBackupFailed: handleBackupFailed,
    showToasts: false,
  });

  // 订阅任务进度
  useEffect(() => {
    if (taskId) {
      subscribeToTask(taskId);
    }

    return () => {
      if (taskId) {
        unsubscribeFromTask(taskId);
      }
    };
  }, [taskId, subscribeToTask, unsubscribeFromTask]);

  // 处理取消
  const handleCancel = useCallback(async () => {
    setIsCancelling(true);
    try {
      onCancel();
    } finally {
      setIsCancelling(false);
      setShowCancelDialog(false);
    }
  }, [onCancel]);

  // 获取当前状态
  const currentStatus = progress?.status ?? 'Pending';
  const statusConfig = getStatusConfig(currentStatus, t);
  const StatusIcon = statusConfig.icon;

  // 是否显示取消按钮
  const showCancelButton = currentStatus === 'Running' || currentStatus === 'Pending';

  // 是否已完成（成功或失败）
  const isFinished = currentStatus === 'Completed' || currentStatus === 'Failed' || currentStatus === 'Cancelled';

  return (
    <>
      <AnimatePresence mode="wait">
        <motion.div
          key={taskId}
          variants={panelVariants}
          initial="hidden"
          animate="visible"
          exit="exit"
          className={className}
        >
          <Card className="overflow-hidden">
            <CardHeader className="pb-2">
              <div className="flex items-center justify-between">
                <div className="flex items-center gap-3">
                  <div className={cn('p-2 rounded-lg', statusConfig.bgColor)}>
                    <StatusIcon
                      className={cn(
                        'h-5 w-5',
                        statusConfig.color,
                        currentStatus === 'Running' && 'animate-spin'
                      )}
                    />
                  </div>
                  <div>
                    <CardTitle className="text-base">{planName}</CardTitle>
                    <p className="text-xs text-muted-foreground mt-0.5">
                      {t('progress.taskId', { id: taskId.slice(0, 8) })}...
                    </p>
                  </div>
                </div>
                <div className="flex items-center gap-2">
                  <Badge
                    variant={currentStatus === 'Completed' ? 'default' : 'secondary'}
                    className={cn(
                      currentStatus === 'Completed' && 'bg-green-500 hover:bg-green-600',
                      currentStatus === 'Failed' && 'bg-red-500 hover:bg-red-600',
                      currentStatus === 'Running' && 'bg-blue-500 hover:bg-blue-600',
                      currentStatus === 'Cancelled' && 'bg-gray-500 hover:bg-gray-600'
                    )}
                  >
                    {statusConfig.text}
                  </Badge>
                  {showCancelButton && (
                    <Button
                      variant="ghost"
                      size="icon"
                      onClick={() => setShowCancelDialog(true)}
                      disabled={isCancelling}
                      className="h-8 w-8"
                    >
                      <X className="h-4 w-4" />
                    </Button>
                  )}
                </div>
              </div>
            </CardHeader>

            <CardContent className="space-y-4">
              {/* 进度条 */}
              <div className="space-y-2">
                <div className="flex items-center justify-between text-sm">
                  <span className="text-muted-foreground">{t('progress.progressLabel')}</span>
                  <span className="font-medium">
                    {(progress?.progress ?? 0).toFixed(1)}%
                  </span>
                </div>
                <div className="relative h-2 bg-muted rounded-full overflow-hidden">
                  <motion.div
                    className={cn(
                      'absolute inset-y-0 left-0 rounded-full',
                      currentStatus === 'Completed' && 'bg-green-500',
                      currentStatus === 'Failed' && 'bg-red-500',
                      currentStatus === 'Running' && 'bg-blue-500',
                      currentStatus === 'Cancelled' && 'bg-gray-500',
                      currentStatus === 'Pending' && 'bg-yellow-500'
                    )}
                    variants={progressBarVariants}
                    initial="initial"
                    animate="animate"
                    custom={progress?.progress ?? 0}
                  />
                </div>
              </div>

              {/* 进度详情 */}
              <div className="grid grid-cols-2 gap-3">
                {/* 文件数量 - 需求 3.2 */}
                <ProgressInfoItem
                  icon={FileText}
                  label={t('progress.files')}
                  value={`${(progress?.processedFiles ?? 0).toLocaleString()} / ${(progress?.totalFiles ?? 0).toLocaleString()}`}
                  iconColor="text-blue-500"
                />

                {/* 数据大小 - 需求 3.2 */}
                <ProgressInfoItem
                  icon={HardDrive}
                  label={t('progress.size')}
                  value={`${formatStorageSize(progress?.processedSize ?? 0)} / ${formatStorageSize(progress?.totalSize ?? 0)}`}
                  iconColor="text-purple-500"
                />

                {/* 传输速度 */}
                <ProgressInfoItem
                  icon={Zap}
                  label={t('progress.speed')}
                  value={formatSpeed(progress?.speed ?? 0)}
                  iconColor="text-yellow-500"
                />

                {/* 预估剩余时间 - 需求 3.4 */}
                <ProgressInfoItem
                  icon={Clock}
                  label={t('progress.remaining')}
                  value={formatEstimatedTime(progress?.estimatedTimeRemaining ?? 0, t)}
                  iconColor="text-cyan-500"
                />
              </div>

              {/* 当前文件 - 需求 3.3 */}
              {progress?.currentFile && currentStatus === 'Running' && (
                <div className="pt-2 border-t">
                  <p className="text-xs text-muted-foreground mb-1">{t('progress.currentFile')}</p>
                  <p className="text-sm font-mono bg-muted px-2 py-1 rounded truncate">
                    {truncateFilePath(progress.currentFile)}
                  </p>
                </div>
              )}

              {/* 错误信息 */}
              {error && (
                <div className="pt-2 border-t">
                  <div className="p-3 bg-red-50 dark:bg-red-900/20 rounded-lg border border-red-200 dark:border-red-800">
                    <div className="flex items-start gap-2">
                      <XCircle className="h-4 w-4 text-red-500 mt-0.5 flex-shrink-0" />
                      <div>
                        <p className="text-sm font-medium text-red-700 dark:text-red-400">
                          {t('progress.backupFailed')}
                        </p>
                        <p className="text-xs text-red-600 dark:text-red-300 mt-1">
                          {error.errorMessage}
                        </p>
                      </div>
                    </div>
                  </div>
                </div>
              )}

              {/* 完成摘要 - 需求 3.5 */}
              {result && currentStatus === 'Completed' && (
                <div className="pt-2 border-t">
                  <div className="p-3 bg-green-50 dark:bg-green-900/20 rounded-lg border border-green-200 dark:border-green-800">
                    <div className="flex items-start gap-2">
                      <CheckCircle2 className="h-4 w-4 text-green-500 mt-0.5 flex-shrink-0" />
                      <div className="space-y-1">
                        <p className="text-sm font-medium text-green-700 dark:text-green-400">
                          {t('progress.backupCompleted')}
                        </p>
                        <div className="text-xs text-green-600 dark:text-green-300 space-y-0.5">
                          <p>{t('progress.totalFiles', { count: result.totalFiles.toLocaleString() })}</p>
                          <p>{t('progress.totalSize', { size: formatStorageSize(result.totalSize) })}</p>
                          <p>{t('progress.totalDuration', { duration: result.duration.toFixed(1) })}</p>
                        </div>
                      </div>
                    </div>
                  </div>
                </div>
              )}

              {/* 错误列表 */}
              {progress?.errors && progress.errors.length > 0 && (
                <div className="pt-2 border-t">
                  <p className="text-xs text-muted-foreground mb-2">
                    {t('progress.errors')} ({progress.errors.length})
                  </p>
                  <div className="max-h-24 overflow-y-auto space-y-1">
                    {progress.errors.slice(0, 5).map((err, index) => (
                      <p
                        key={index}
                        className="text-xs text-red-600 dark:text-red-400 bg-red-50 dark:bg-red-900/20 px-2 py-1 rounded"
                      >
                        {err}
                      </p>
                    ))}
                    {progress.errors.length > 5 && (
                      <p className="text-xs text-muted-foreground">
                        {t('progress.moreErrors', { count: progress.errors.length - 5 })}
                      </p>
                    )}
                  </div>
                </div>
              )}

              {/* 连接状态指示 */}
              {!isConnected && !isFinished && (
                <div className="pt-2 border-t">
                  <div className="flex items-center gap-2 text-xs text-yellow-600 dark:text-yellow-400">
                    <AlertCircle className="h-3 w-3" />
                    <span>{t('progress.connectionLost')}</span>
                  </div>
                </div>
              )}
            </CardContent>
          </Card>
        </motion.div>
      </AnimatePresence>

      {/* 取消确认对话框 */}
      <AlertDialog open={showCancelDialog} onOpenChange={setShowCancelDialog}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('progress.confirmCancel')}</AlertDialogTitle>
            <AlertDialogDescription>
              {t('progress.confirmCancelDesc')}
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel disabled={isCancelling}>
              {t('progress.continueBackup')}
            </AlertDialogCancel>
            <AlertDialogAction
              onClick={handleCancel}
              disabled={isCancelling}
              className="bg-red-500 hover:bg-red-600"
            >
              {isCancelling ? (
                <>
                  <Loader2 className="h-4 w-4 mr-2 animate-spin" />
                  {t('progress.cancelling')}
                </>
              ) : (
                t('progress.confirmCancelBtn')
              )}
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}

export default BackupProgressPanel;
