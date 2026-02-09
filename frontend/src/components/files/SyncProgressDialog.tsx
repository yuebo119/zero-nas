'use client';

import { useEffect, useState, useCallback } from 'react';
import { useTranslations } from 'next-intl';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Progress } from '@/components/ui/progress';
import {
  RefreshCw,
  CheckCircle2,
  XCircle,
  AlertCircle,
  FileText,
  FilePlus,
  FileX,
  FileEdit,
} from 'lucide-react';
import type { SyncStatusResponse } from '@/types/file';

/**
 * 同步进度对话框组件
 * 显示文件同步的实时进度和结果
 */

interface SyncProgressDialogProps {
  /** 是否打开对话框 */
  isOpen: boolean;
  /** 同步任务 ID */
  taskId: string | null;
  /** 关闭对话框回调 */
  onClose: () => void;
  /** 同步完成回调 */
  onComplete: () => void;
  /** 获取同步状态的函数 */
  getSyncStatus: (taskId: string) => Promise<SyncStatusResponse>;
}

export function SyncProgressDialog({
  isOpen,
  taskId,
  onClose,
  onComplete,
  getSyncStatus,
}: SyncProgressDialogProps) {
  const t = useTranslations('files.sync');
  const tc = useTranslations('common');
  const [status, setStatus] = useState<SyncStatusResponse | null>(null);
  const [error, setError] = useState<string | null>(null);

  // 轮询同步状态
  const pollStatus = useCallback(async () => {
    if (!taskId) return;

    try {
      const result = await getSyncStatus(taskId);
      setStatus(result);
      setError(null);

      // 如果同步完成或失败，停止轮询
      if (result.status === 'completed' || result.status === 'failed') {
        if (result.status === 'completed') {
          onComplete();
        }
        return false; // 停止轮询
      }
      return true; // 继续轮询
    } catch (err) {
      setError(err instanceof Error ? err.message : t('getSyncStatusFailed'));
      return false; // 停止轮询
    }
  }, [taskId, getSyncStatus, onComplete, t]);

  // 启动轮询
  useEffect(() => {
    if (!isOpen || !taskId) return;

    let isActive = true;
    let timeoutId: NodeJS.Timeout;

    const poll = async () => {
      if (!isActive) return;
      
      const shouldContinue = await pollStatus();
      
      if (shouldContinue && isActive) {
        timeoutId = setTimeout(poll, 1000); // 每秒轮询一次
      }
    };

    poll();

    return () => {
      isActive = false;
      if (timeoutId) {
        clearTimeout(timeoutId);
      }
    };
  }, [isOpen, taskId, pollStatus]);

  // 重置状态
  useEffect(() => {
    if (!isOpen) {
      setStatus(null);
      setError(null);
    }
  }, [isOpen]);

  // 计算进度百分比
  const progressPercent = status
    ? status.totalFiles > 0
      ? Math.round((status.processedFiles / status.totalFiles) * 100)
      : 0
    : 0;

  // 获取状态图标和颜色
  const getStatusIcon = () => {
    if (!status) return <RefreshCw className="h-5 w-5 animate-spin text-muted-foreground" />;
    
    switch (status.status) {
      case 'pending':
        return <RefreshCw className="h-5 w-5 animate-spin text-muted-foreground" />;
      case 'running':
        return <RefreshCw className="h-5 w-5 animate-spin text-blue-500" />;
      case 'completed':
        return <CheckCircle2 className="h-5 w-5 text-green-500" />;
      case 'failed':
        return <XCircle className="h-5 w-5 text-red-500" />;
      default:
        return <RefreshCw className="h-5 w-5 animate-spin text-muted-foreground" />;
    }
  };

  // 获取状态文本
  const getStatusText = () => {
    if (!status) return t('initializing');
    
    switch (status.status) {
      case 'pending':
        return t('pending');
      case 'running':
        return t('running');
      case 'completed':
        return t('completed');
      case 'failed':
        return t('failed');
      default:
        return t('unknown');
    }
  };

  const isFinished = status?.status === 'completed' || status?.status === 'failed';

  return (
    <Dialog open={isOpen} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="sm:max-w-md">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            {getStatusIcon()}
            {t('title')}
          </DialogTitle>
          <DialogDescription>
            {getStatusText()}
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-4 py-4">
          {/* 进度条 */}
          {status && status.status !== 'pending' && (
            <div className="space-y-2">
              <div className="flex justify-between text-sm">
                <span className="text-muted-foreground">{t('progress')}</span>
                <span className="font-medium">
                  {t('fileCount', { processed: status.processedFiles, total: status.totalFiles })}
                </span>
              </div>
              <Progress value={progressPercent} className="h-2" />
              <div className="text-right text-sm text-muted-foreground">
                {progressPercent}%
              </div>
            </div>
          )}

          {/* 同步结果统计 */}
          {status && (status.status === 'completed' || status.status === 'running') && (
            <div className="grid grid-cols-2 gap-3">
              <div className="flex items-center gap-2 rounded-lg border p-3">
                <FilePlus className="h-4 w-4 text-green-500" />
                <div>
                  <div className="text-sm font-medium">{status.addedFiles}</div>
                  <div className="text-xs text-muted-foreground">{t('added')}</div>
                </div>
              </div>
              <div className="flex items-center gap-2 rounded-lg border p-3">
                <FileX className="h-4 w-4 text-red-500" />
                <div>
                  <div className="text-sm font-medium">{status.removedFiles}</div>
                  <div className="text-xs text-muted-foreground">{t('removed')}</div>
                </div>
              </div>
              <div className="flex items-center gap-2 rounded-lg border p-3">
                <FileEdit className="h-4 w-4 text-blue-500" />
                <div>
                  <div className="text-sm font-medium">{status.updatedFiles}</div>
                  <div className="text-xs text-muted-foreground">{t('updated')}</div>
                </div>
              </div>
              <div className="flex items-center gap-2 rounded-lg border p-3">
                <FileText className="h-4 w-4 text-muted-foreground" />
                <div>
                  <div className="text-sm font-medium">{status.totalFiles}</div>
                  <div className="text-xs text-muted-foreground">{t('total')}</div>
                </div>
              </div>
            </div>
          )}

          {/* 错误信息 */}
          {error && (
            <div className="flex items-start gap-2 rounded-lg border border-red-200 bg-red-50 p-3 dark:border-red-900 dark:bg-red-950">
              <AlertCircle className="h-4 w-4 text-red-500 mt-0.5" />
              <div className="text-sm text-red-700 dark:text-red-300">{error}</div>
            </div>
          )}

          {/* 同步错误列表 */}
          {status && status.errors.length > 0 && (
            <div className="space-y-2">
              <div className="flex items-center gap-2 text-sm font-medium text-amber-600">
                <AlertCircle className="h-4 w-4" />
                {t('errorCount', { count: status.errors.length })}
              </div>
              <div className="max-h-32 overflow-y-auto rounded-lg border bg-muted/50 p-2">
                {status.errors.slice(0, 10).map((err, index) => (
                  <div key={index} className="text-xs text-muted-foreground py-0.5">
                    {err}
                  </div>
                ))}
                {status.errors.length > 10 && (
                  <div className="text-xs text-muted-foreground py-0.5 italic">
                    {t('moreErrors', { count: status.errors.length - 10 })}
                  </div>
                )}
              </div>
            </div>
          )}
        </div>

        {/* 操作按钮 */}
        <div className="flex justify-end gap-2">
          {isFinished ? (
            <Button onClick={onClose}>{tc('actions.close')}</Button>
          ) : (
            <Button variant="outline" onClick={onClose} disabled>
              {t('syncing')}
            </Button>
          )}
        </div>
      </DialogContent>
    </Dialog>
  );
}
