'use client';

import { memo } from 'react';
import { X, Pause, Play, RotateCcw, Check, AlertCircle, Loader2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Progress } from '@/components/ui/progress';
import { cn } from '@/lib/utils';
import { formatFileSize } from '@/lib/utils';
import type { UploadTask, UploadStatus } from '@/stores/uploadStore';

/**
 * 上传进度组件属性
 */
interface UploadProgressProps {
  /** 上传任务 */
  task: UploadTask;
  /** 暂停回调 */
  onPause: (id: string) => void;
  /** 恢复回调 */
  onResume: (id: string) => void;
  /** 取消回调 */
  onCancel: (id: string) => void;
  /** 重试回调 */
  onRetry: (id: string) => void;
  /** 移除回调 */
  onRemove: (id: string) => void;
  /** 自定义类名 */
  className?: string;
}

/**
 * 格式化上传速度
 * @param bytesPerSecond - 每秒字节数
 * @returns 格式化后的速度字符串
 */
function formatSpeed(bytesPerSecond: number): string {
  if (bytesPerSecond === 0) return '0 B/s';
  return `${formatFileSize(bytesPerSecond)}/s`;
}

/**
 * 格式化剩余时间
 * @param seconds - 剩余秒数
 * @returns 格式化后的时间字符串
 */
function formatRemainingTime(seconds: number): string {
  if (seconds === 0 || !isFinite(seconds)) return '--';
  
  if (seconds < 60) {
    return `${Math.ceil(seconds)} 秒`;
  }
  
  if (seconds < 3600) {
    const minutes = Math.floor(seconds / 60);
    const secs = Math.ceil(seconds % 60);
    return `${minutes} 分 ${secs} 秒`;
  }
  
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.floor((seconds % 3600) / 60);
  return `${hours} 小时 ${minutes} 分`;
}

/**
 * 获取状态图标
 * @param status - 上传状态
 * @returns 状态图标组件
 */
function StatusIcon({ status }: { status: UploadStatus }) {
  switch (status) {
    case 'pending':
      return <Loader2 className="h-4 w-4 text-muted-foreground animate-spin" />;
    case 'uploading':
      return <Loader2 className="h-4 w-4 text-primary animate-spin" />;
    case 'paused':
      return <Pause className="h-4 w-4 text-yellow-500" />;
    case 'completed':
      return <Check className="h-4 w-4 text-green-500" />;
    case 'error':
      return <AlertCircle className="h-4 w-4 text-destructive" />;
    default:
      return null;
  }
}

/**
 * 获取状态文本
 * @param status - 上传状态
 * @returns 状态文本
 */
function getStatusText(status: UploadStatus): string {
  switch (status) {
    case 'pending':
      return '等待中';
    case 'uploading':
      return '上传中';
    case 'paused':
      return '已暂停';
    case 'completed':
      return '已完成';
    case 'error':
      return '上传失败';
    default:
      return '';
  }
}

/**
 * 上传进度组件
 * 
 * 显示单个文件的上传进度，包括：
 * - 文件名和大小
 * - 上传进度条
 * - 上传速度和剩余时间
 * - 暂停/恢复/取消/重试操作
 */
export const UploadProgress = memo(function UploadProgress({
  task,
  onPause,
  onResume,
  onCancel,
  onRetry,
  onRemove,
  className,
}: UploadProgressProps) {
  const { id, fileName, fileSize, status, progress, speed, remainingTime, error, isChunked, currentChunk, totalChunks } = task;

  // 是否可以暂停
  const canPause = status === 'uploading';
  // 是否可以恢复
  const canResume = status === 'paused';
  // 是否可以取消
  const canCancel = status === 'pending' || status === 'uploading' || status === 'paused';
  // 是否可以重试
  const canRetry = status === 'error';
  // 是否可以移除
  const canRemove = status === 'completed' || status === 'error';

  return (
    <div
      className={cn(
        'flex flex-col gap-2 rounded-lg border bg-card p-3',
        status === 'error' && 'border-destructive/50',
        status === 'completed' && 'border-green-500/50',
        className
      )}
    >
      {/* 文件信息行 */}
      <div className="flex items-center gap-2">
        {/* 状态图标 */}
        <StatusIcon status={status} />
        
        {/* 文件名 */}
        <div className="flex-1 min-w-0">
          <p className="truncate text-sm font-medium" title={fileName}>
            {fileName}
          </p>
          <p className="text-xs text-muted-foreground">
            {formatFileSize(fileSize)}
            {isChunked && totalChunks && (
              <span className="ml-2">
                分片 {(currentChunk || 0) + 1}/{totalChunks}
              </span>
            )}
          </p>
        </div>

        {/* 操作按钮 */}
        <div className="flex items-center gap-1">
          {/* 暂停/恢复按钮 */}
          {canPause && (
            <Button
              variant="ghost"
              size="icon"
              className="h-7 w-7"
              onClick={() => onPause(id)}
              title="暂停"
            >
              <Pause className="h-4 w-4" />
            </Button>
          )}
          {canResume && (
            <Button
              variant="ghost"
              size="icon"
              className="h-7 w-7"
              onClick={() => onResume(id)}
              title="继续"
            >
              <Play className="h-4 w-4" />
            </Button>
          )}

          {/* 重试按钮 */}
          {canRetry && (
            <Button
              variant="ghost"
              size="icon"
              className="h-7 w-7"
              onClick={() => onRetry(id)}
              title="重试"
            >
              <RotateCcw className="h-4 w-4" />
            </Button>
          )}

          {/* 取消/移除按钮 */}
          {canCancel && (
            <Button
              variant="ghost"
              size="icon"
              className="h-7 w-7 text-destructive hover:text-destructive"
              onClick={() => onCancel(id)}
              title="取消"
            >
              <X className="h-4 w-4" />
            </Button>
          )}
          {canRemove && (
            <Button
              variant="ghost"
              size="icon"
              className="h-7 w-7"
              onClick={() => onRemove(id)}
              title="移除"
            >
              <X className="h-4 w-4" />
            </Button>
          )}
        </div>
      </div>

      {/* 进度条 */}
      {status !== 'completed' && status !== 'error' && (
        <div className="space-y-1">
          <Progress value={progress} className="h-1.5" />
          <div className="flex justify-between text-xs text-muted-foreground">
            <span>{progress}%</span>
            {status === 'uploading' && (
              <span>
                {formatSpeed(speed)} · 剩余 {formatRemainingTime(remainingTime)}
              </span>
            )}
            {status === 'paused' && <span>{getStatusText(status)}</span>}
            {status === 'pending' && <span>{getStatusText(status)}</span>}
          </div>
        </div>
      )}

      {/* 完成状态 */}
      {status === 'completed' && (
        <p className="text-xs text-green-500">上传完成</p>
      )}

      {/* 错误信息 */}
      {status === 'error' && error && (
        <p className="text-xs text-destructive">{error}</p>
      )}
    </div>
  );
});
