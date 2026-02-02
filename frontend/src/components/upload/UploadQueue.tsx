'use client';

import { memo, useMemo } from 'react';
import { X, Pause, Play, Trash2, ChevronDown, ChevronUp, Upload } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Progress } from '@/components/ui/progress';
import { cn } from '@/lib/utils';
import { formatFileSize } from '@/lib/utils';
import { UploadProgress } from './UploadProgress';
import { useUploadStore } from '@/stores/uploadStore';

/**
 * 上传队列组件属性
 */
interface UploadQueueProps {
  /** 是否展开 */
  isExpanded?: boolean;
  /** 展开状态变更回调 */
  onExpandedChange?: (expanded: boolean) => void;
  /** 自定义类名 */
  className?: string;
}

/**
 * 上传队列组件
 * 
 * 显示所有上传任务的队列，包括：
 * - 总体进度统计
 * - 全部暂停/继续/清除操作
 * - 单个任务的进度显示
 */
export const UploadQueue = memo(function UploadQueue({
  isExpanded = true,
  onExpandedChange,
  className,
}: UploadQueueProps) {
  // 从 store 获取状态和操作
  const tasks = useUploadStore((state) => state.tasks);
  const isAllPaused = useUploadStore((state) => state.isAllPaused);
  const pauseTask = useUploadStore((state) => state.pauseTask);
  const resumeTask = useUploadStore((state) => state.resumeTask);
  const cancelTask = useUploadStore((state) => state.cancelTask);
  const retryTask = useUploadStore((state) => state.retryTask);
  const removeTask = useUploadStore((state) => state.removeTask);
  const clearCompleted = useUploadStore((state) => state.clearCompleted);
  const clearAll = useUploadStore((state) => state.clearAll);
  const pauseAll = useUploadStore((state) => state.pauseAll);
  const resumeAll = useUploadStore((state) => state.resumeAll);
  const getStats = useUploadStore((state) => state.getStats);

  // 获取任务列表
  const taskList = useMemo(() => Array.from(tasks.values()), [tasks]);

  // 获取统计信息
  const stats = useMemo(() => getStats(), [getStats]);

  // 如果没有任务，不显示
  if (taskList.length === 0) {
    return null;
  }

  // 是否有进行中的任务
  const hasActiveTasks = stats.uploading > 0 || stats.pending > 0;
  // 是否有已完成的任务
  const hasCompletedTasks = stats.completed > 0;

  return (
    <div
      className={cn(
        'fixed bottom-4 right-4 z-50 w-96 rounded-lg border bg-card shadow-lg',
        className
      )}
    >
      {/* 头部 */}
      <div
        className="flex items-center justify-between border-b px-4 py-3 cursor-pointer"
        onClick={() => onExpandedChange?.(!isExpanded)}
      >
        <div className="flex items-center gap-2">
          <Upload className="h-4 w-4 text-primary" />
          <span className="font-medium">上传队列</span>
          <span className="text-sm text-muted-foreground">
            ({stats.completed}/{stats.total})
          </span>
        </div>
        <div className="flex items-center gap-1">
          {/* 全部暂停/继续 */}
          {hasActiveTasks && (
            <>
              {isAllPaused ? (
                <Button
                  variant="ghost"
                  size="icon"
                  className="h-7 w-7"
                  onClick={(e) => {
                    e.stopPropagation();
                    resumeAll();
                  }}
                  title="全部继续"
                >
                  <Play className="h-4 w-4" />
                </Button>
              ) : (
                <Button
                  variant="ghost"
                  size="icon"
                  className="h-7 w-7"
                  onClick={(e) => {
                    e.stopPropagation();
                    pauseAll();
                  }}
                  title="全部暂停"
                >
                  <Pause className="h-4 w-4" />
                </Button>
              )}
            </>
          )}

          {/* 清除已完成 */}
          {hasCompletedTasks && (
            <Button
              variant="ghost"
              size="icon"
              className="h-7 w-7"
              onClick={(e) => {
                e.stopPropagation();
                clearCompleted();
              }}
              title="清除已完成"
            >
              <Trash2 className="h-4 w-4" />
            </Button>
          )}

          {/* 清除全部 */}
          <Button
            variant="ghost"
            size="icon"
            className="h-7 w-7 text-destructive hover:text-destructive"
            onClick={(e) => {
              e.stopPropagation();
              clearAll();
            }}
            title="清除全部"
          >
            <X className="h-4 w-4" />
          </Button>

          {/* 展开/收起 */}
          <Button
            variant="ghost"
            size="icon"
            className="h-7 w-7"
            onClick={(e) => {
              e.stopPropagation();
              onExpandedChange?.(!isExpanded);
            }}
          >
            {isExpanded ? (
              <ChevronDown className="h-4 w-4" />
            ) : (
              <ChevronUp className="h-4 w-4" />
            )}
          </Button>
        </div>
      </div>

      {/* 总体进度 */}
      <div className="px-4 py-2 border-b">
        <div className="flex justify-between text-xs text-muted-foreground mb-1">
          <span>
            {stats.uploading > 0 && `${stats.uploading} 个上传中`}
            {stats.pending > 0 && ` · ${stats.pending} 个等待中`}
            {stats.paused > 0 && ` · ${stats.paused} 个已暂停`}
            {stats.error > 0 && ` · ${stats.error} 个失败`}
          </span>
          <span>
            {formatFileSize(stats.uploadedSize)} / {formatFileSize(stats.totalSize)}
          </span>
        </div>
        <Progress value={stats.overallProgress} className="h-1.5" />
      </div>

      {/* 任务列表 */}
      {isExpanded && (
        <div className="max-h-80 overflow-y-auto p-2 space-y-2">
          {taskList.map((task) => (
            <UploadProgress
              key={task.id}
              task={task}
              onPause={pauseTask}
              onResume={resumeTask}
              onCancel={cancelTask}
              onRetry={retryTask}
              onRemove={removeTask}
            />
          ))}
        </div>
      )}
    </div>
  );
});
