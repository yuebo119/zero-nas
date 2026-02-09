'use client';

import { useState, useEffect, useCallback } from 'react';
import { useTranslations } from 'next-intl';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Progress } from '@/components/ui/progress';
import { Alert, AlertDescription } from '@/components/ui/alert';
import {
  Loader2,
  CheckCircle2,
  XCircle,
  Image,
  Film,
  AlertTriangle,
  RefreshCw,
  Clock,
} from 'lucide-react';
import {
  useStartMediaScan,
  useMediaScanStatus,
  type MediaScanStatus,
} from '@/hooks/useMedia';
import { cn } from '@/lib/utils';

/**
 * 媒体扫描对话框组件属性
 */
interface MediaScanDialogProps {
  /** 是否打开对话框 */
  isOpen: boolean;
  /** 关闭对话框回调 */
  onClose: () => void;
  /** 扫描完成回调 */
  onComplete?: () => void;
  /** 指定扫描的目录 ID（可选） */
  directoryId?: string;
}

/**
 * 媒体扫描对话框组件
 * 显示扫描进度和结果
 */
export function MediaScanDialog({
  isOpen,
  onClose,
  onComplete,
  directoryId,
}: MediaScanDialogProps) {
  const t = useTranslations('media.scan');
  const tTabs = useTranslations('media.tabs');

  // 当前扫描任务 ID
  const [taskId, setTaskId] = useState<string | null>(null);
  // 是否已完成（用于显示结果）
  const [showResult, setShowResult] = useState(false);

  // 启动扫描 mutation
  const startScan = useStartMediaScan();
  // 获取扫描状态
  const { data: scanStatus, isLoading: isLoadingStatus } = useMediaScanStatus(taskId);

  // 计算进度百分比
  const progress = scanStatus?.totalFiles
    ? Math.round((scanStatus.processedFiles / scanStatus.totalFiles) * 100)
    : 0;

  // 判断扫描是否完成
  const isCompleted = scanStatus?.status === 'completed';
  const isFailed = scanStatus?.status === 'failed';
  const isRunning = scanStatus?.status === 'running' || scanStatus?.status === 'pending';

  // 当扫描完成时触发回调
  useEffect(() => {
    if (isCompleted && !showResult) {
      setShowResult(true);
      onComplete?.();
    }
  }, [isCompleted, showResult, onComplete]);

  // 启动扫描
  const handleStartScan = useCallback(async () => {
    try {
      setShowResult(false);
      const result = await startScan.mutateAsync(directoryId);
      setTaskId(result.taskId);
    } catch (error) {
      console.error('启动扫描失败:', error);
    }
  }, [startScan, directoryId]);

  // 对话框打开时自动开始扫描
  useEffect(() => {
    if (isOpen && !taskId && !startScan.isPending) {
      handleStartScan();
    }
  }, [isOpen, taskId, startScan.isPending, handleStartScan]);

  // 关闭对话框时重置状态
  const handleClose = () => {
    if (!isRunning) {
      setTaskId(null);
      setShowResult(false);
      onClose();
    }
  };

  // 重新扫描
  const handleRescan = () => {
    setTaskId(null);
    setShowResult(false);
    handleStartScan();
  };

  // 获取状态图标
  const getStatusIcon = () => {
    if (startScan.isPending || isLoadingStatus) {
      return <Loader2 className="h-8 w-8 animate-spin text-primary" />;
    }
    if (isCompleted) {
      return <CheckCircle2 className="h-8 w-8 text-green-500" />;
    }
    if (isFailed) {
      return <XCircle className="h-8 w-8 text-destructive" />;
    }
    if (isRunning) {
      return <Loader2 className="h-8 w-8 animate-spin text-primary" />;
    }
    return <RefreshCw className="h-8 w-8 text-muted-foreground" />;
  };

  // 获取状态文本
  const getStatusText = () => {
    if (startScan.isPending) {
      return t('starting');
    }
    if (scanStatus?.status === 'pending') {
      return t('preparing');
    }
    if (isRunning) {
      return t('scanning');
    }
    if (isCompleted) {
      return t('completed');
    }
    if (isFailed) {
      return t('failed');
    }
    return t('ready');
  };

  // 格式化预计剩余时间
  const formatEstimatedTime = (status: MediaScanStatus) => {
    if (!status.startedAt || status.processedFiles === 0) {
      return t('calculating');
    }

    const startTime = new Date(status.startedAt).getTime();
    const elapsed = Date.now() - startTime;
    const rate = status.processedFiles / elapsed; // 文件/毫秒
    const remaining = status.totalFiles - status.processedFiles;
    const estimatedMs = remaining / rate;

    if (estimatedMs < 1000) {
      return t('almostDone');
    }
    if (estimatedMs < 60000) {
      return t('seconds', { count: Math.ceil(estimatedMs / 1000) });
    }
    return t('minutes', { count: Math.ceil(estimatedMs / 60000) });
  };

  return (
    <Dialog open={isOpen} onOpenChange={(open) => !open && handleClose()}>
      <DialogContent className="sm:max-w-[500px]">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <RefreshCw className="h-5 w-5" />
            {t('dialogTitle')}
          </DialogTitle>
          <DialogDescription>
            {t('dialogDescription')}
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-6 py-4">
          {/* 状态显示 */}
          <div className="flex flex-col items-center gap-4">
            {getStatusIcon()}
            <p className="text-lg font-medium">{getStatusText()}</p>
          </div>

          {/* 进度条 */}
          {(isRunning || isCompleted) && scanStatus && (
            <div className="space-y-2">
              <Progress value={progress} className="h-2" />
              <div className="flex justify-between text-sm text-muted-foreground">
                <span>
                  {t('files', { processed: scanStatus.processedFiles, total: scanStatus.totalFiles })}
                </span>
                <span>{progress}%</span>
              </div>
            </div>
          )}

          {/* 扫描统计 */}
          {scanStatus && (isRunning || isCompleted) && (
            <div className="grid grid-cols-2 gap-4">
              <StatCard
                icon={Image}
                label={tTabs('photos')}
                value={scanStatus.photosFound}
                color="text-blue-500"
              />
              <StatCard
                icon={Film}
                label={tTabs('videos')}
                value={scanStatus.videosFound}
                color="text-purple-500"
              />
            </div>
          )}

          {/* 预计剩余时间 */}
          {isRunning && scanStatus && scanStatus.totalFiles > 0 && (
            <div className="flex items-center justify-center gap-2 text-sm text-muted-foreground">
              <Clock className="h-4 w-4" />
              <span>{t('estimatedTime', { time: formatEstimatedTime(scanStatus) })}</span>
            </div>
          )}

          {/* 错误信息 */}
          {scanStatus?.errors && scanStatus.errors.length > 0 && (
            <Alert variant={isFailed ? 'destructive' : 'default'}>
              <AlertTriangle className="h-4 w-4" />
              <AlertDescription>
                <div className="space-y-1">
                  <p className="font-medium">
                    {isFailed ? t('failed') : t('errorCount', { count: scanStatus.errors.length })}
                  </p>
                  <ul className="text-xs max-h-24 overflow-y-auto">
                    {scanStatus.errors.slice(0, 5).map((error, index) => (
                      <li key={index} className="truncate">
                        • {error}
                      </li>
                    ))}
                    {scanStatus.errors.length > 5 && (
                      <li className="text-muted-foreground">
                        {t('moreErrors', { count: scanStatus.errors.length - 5 })}
                      </li>
                    )}
                  </ul>
                </div>
              </AlertDescription>
            </Alert>
          )}

          {/* 完成摘要 */}
          {isCompleted && (
            <Alert className="border-green-500 bg-green-50 dark:bg-green-950">
              <CheckCircle2 className="h-4 w-4 text-green-500" />
              <AlertDescription className="text-green-700 dark:text-green-300">
                {t('completeSummary', {
                  photos: scanStatus?.photosFound ?? 0,
                  videos: scanStatus?.videosFound ?? 0,
                })}
              </AlertDescription>
            </Alert>
          )}
        </div>

        <DialogFooter>
          {isRunning ? (
            <Button variant="outline" disabled>
              <Loader2 className="mr-2 h-4 w-4 animate-spin" />
              {t('inProgress')}
            </Button>
          ) : (
            <>
              {(isCompleted || isFailed) && (
                <Button variant="outline" onClick={handleRescan}>
                  <RefreshCw className="mr-2 h-4 w-4" />
                  {t('rescan')}
                </Button>
              )}
              <Button onClick={handleClose}>
                {isCompleted ? t('done') : t('close')}
              </Button>
            </>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

/**
 * 统计卡片组件
 */
interface StatCardProps {
  icon: React.ComponentType<{ className?: string }>;
  label: string;
  value: number;
  color: string;
}

function StatCard({ icon: Icon, label, value, color }: StatCardProps) {
  return (
    <div className="flex items-center gap-3 p-3 rounded-lg bg-muted/50">
      <Icon className={cn('h-8 w-8', color)} />
      <div>
        <p className="text-2xl font-bold">{value}</p>
        <p className="text-sm text-muted-foreground">{label}</p>
      </div>
    </div>
  );
}
