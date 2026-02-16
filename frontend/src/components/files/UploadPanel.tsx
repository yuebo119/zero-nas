'use client';

import { useTranslations } from 'next-intl';
import {
  X,
  Pause,
  Play,
  RotateCcw,
  Trash2,
  CheckCircle2,
  AlertCircle,
  Upload,
  ChevronDown,
  ChevronUp,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Progress } from '@/components/ui/progress';
import { cn } from '@/lib/utils';
import { useUploadStore, UploadTask, UploadStatus } from '@/stores/uploadStore';
import { useUploadManager } from '@/hooks/useUploadManager';

/**
 * 上传面板组件
 * 显示上传队列和进度
 */
export function UploadPanel() {
  const t = useTranslations('files.upload');
  const { isPanelOpen, togglePanel } = useUploadStore();
  const {
    tasks,
    stats,
    isAllPaused,
    pauseTask,
    resumeTask,
    cancelTask,
    retryTask,
    removeTask,
    clearCompleted,
    clearAll,
    pauseAll,
    resumeAll,
  } = useUploadManager();

  // 如果没有任务，不显示面板
  if (tasks.length === 0) {
    return null;
  }

  return (
    <div className="fixed bottom-4 right-4 w-96 bg-card border rounded-lg shadow-lg z-50">
      {/* 面板头部 */}
      <div
        className="flex items-center justify-between p-3 border-b cursor-pointer hover:bg-muted/50"
        onClick={togglePanel}
      >
        <div className="flex items-center gap-2">
          <Upload className="h-4 w-4" />
          <span className="font-medium text-sm">
            {t('queue')} ({stats.uploading + stats.pending}/{stats.total})
          </span>
        </div>
        <div className="flex items-center gap-2">
          {stats.uploading > 0 && (
            <span className="text-xs text-muted-foreground">
              {stats.overallProgress}%
            </span>
          )}
          {isPanelOpen ? (
            <ChevronDown className="h-4 w-4" />
          ) : (
            <ChevronUp className="h-4 w-4" />
          )}
        </div>
      </div>

      {/* 面板内容 */}
      {isPanelOpen && (
        <>
          {/* 工具栏 */}
          <div className="flex items-center justify-between p-2 border-b bg-muted/30">
            <div className="flex gap-1">
              {isAllPaused ? (
                <Button variant="ghost" size="sm" onClick={resumeAll}>
                  <Play className="h-3 w-3 mr-1" />
                  {t('resumeAll')}
                </Button>
              ) : (
                <Button variant="ghost" size="sm" onClick={pauseAll}>
                  <Pause className="h-3 w-3 mr-1" />
                  {t('pauseAll')}
                </Button>
              )}
            </div>
            <div className="flex gap-1">
              {stats.completed > 0 && (
                <Button variant="ghost" size="sm" onClick={clearCompleted}>
                  {t('clearCompleted')}
                </Button>
              )}
              <Button variant="ghost" size="sm" onClick={clearAll}>
                <Trash2 className="h-3 w-3" />
              </Button>
            </div>
          </div>

          {/* 任务列表 */}
          <div className="max-h-64 overflow-y-auto">
            {tasks.map((task) => (
              <UploadTaskItem
                key={task.id}
                task={task}
                onPause={() => pauseTask(task.id)}
                onResume={() => resumeTask(task.id)}
                onCancel={() => cancelTask(task.id)}
                onRetry={() => retryTask(task.id)}
                onRemove={() => removeTask(task.id)}
              />
            ))}
          </div>
        </>
      )}
    </div>
  );
}

/**
 * 上传任务项属性
 */
interface UploadTaskItemProps {
  task: UploadTask;
  onPause: () => void;
  onResume: () => void;
  onCancel: () => void;
  onRetry: () => void;
  onRemove: () => void;
}

/**
 * 上传任务项组件
 */
function UploadTaskItem({
  task,
  onPause,
  onResume,
  onCancel,
  onRetry,
  onRemove,
}: UploadTaskItemProps) {
  const t = useTranslations('files.upload');

  return (
    <div className="p-3 border-b last:border-b-0 hover:bg-muted/30">
      <div className="flex items-start justify-between gap-2">
        {/* 文件信息 */}
        <div className="flex-1 min-w-0">
          <p className="text-sm font-medium truncate" title={task.fileName}>
            {task.fileName}
          </p>
          <div className="flex items-center gap-2 mt-1">
            <StatusBadge status={task.status} />
            <span className="text-xs text-muted-foreground">
              {formatFileSize(task.loaded)} / {formatFileSize(task.fileSize)}
            </span>
            {task.status === 'uploading' && task.speed > 0 && (
              <span className="text-xs text-muted-foreground">
                {formatSpeed(task.speed)}
              </span>
            )}
          </div>
        </div>

        {/* 操作按钮 */}
        <div className="flex items-center gap-1">
          {task.status === 'uploading' && (
            <Button variant="ghost" size="icon" className="h-6 w-6" onClick={onPause}>
              <Pause className="h-3 w-3" />
            </Button>
          )}
          {task.status === 'paused' && (
            <Button variant="ghost" size="icon" className="h-6 w-6" onClick={onResume}>
              <Play className="h-3 w-3" />
            </Button>
          )}
          {task.status === 'error' && (
            <Button variant="ghost" size="icon" className="h-6 w-6" onClick={onRetry}>
              <RotateCcw className="h-3 w-3" />
            </Button>
          )}
          {(task.status === 'pending' || task.status === 'uploading' || task.status === 'paused') && (
            <Button variant="ghost" size="icon" className="h-6 w-6" onClick={onCancel}>
              <X className="h-3 w-3" />
            </Button>
          )}
          {(task.status === 'completed' || task.status === 'error') && (
            <Button variant="ghost" size="icon" className="h-6 w-6" onClick={onRemove}>
              <X className="h-3 w-3" />
            </Button>
          )}
        </div>
      </div>

      {/* 进度条 */}
      {(task.status === 'uploading' || task.status === 'paused') && (
        <Progress value={task.progress} className="h-1 mt-2" />
      )}

      {/* 错误信息 */}
      {task.status === 'error' && task.error && (
        <p className="text-xs text-destructive mt-1">{task.error}</p>
      )}

      {/* 分片进度 */}
      {task.isChunked && task.status === 'uploading' && (
        <p className="text-xs text-muted-foreground mt-1">
          {t('chunk', { current: task.currentChunk ?? 0, total: task.totalChunks ?? 0 })}
        </p>
      )}
    </div>
  );
}

/**
 * 状态徽章组件
 */
function StatusBadge({ status }: { status: UploadStatus }) {
  const t = useTranslations('files.upload');

  const config = {
    pending: { icon: Upload, textKey: 'statusPending' as const, className: 'text-muted-foreground' },
    uploading: { icon: Upload, textKey: 'statusUploading' as const, className: 'text-blue-500' },
    paused: { icon: Pause, textKey: 'statusPaused' as const, className: 'text-yellow-500' },
    completed: { icon: CheckCircle2, textKey: 'statusCompleted' as const, className: 'text-green-500' },
    error: { icon: AlertCircle, textKey: 'statusError' as const, className: 'text-destructive' },
  };

  const { icon: Icon, textKey, className } = config[status];

  return (
    <span className={cn('flex items-center gap-1 text-xs', className)}>
      <Icon className="h-3 w-3" />
      {t(textKey)}
    </span>
  );
}

/**
 * 格式化文件大小
 */
function formatFileSize(bytes: number): string {
  if (bytes === 0) return '0 B';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return parseFloat((bytes / Math.pow(k, i)).toFixed(2)) + ' ' + sizes[i];
}

/**
 * 格式化上传速度
 */
function formatSpeed(bytesPerSecond: number): string {
  return formatFileSize(bytesPerSecond) + '/s';
}
