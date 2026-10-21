'use client';

/**
 * 运行中任务面板组件
 * 
 * 显示所有正在执行的备份/恢复任务列表，支持：
 * - 显示任务类型、计划名称、进度
 * - 取消单个任务
 * - 查看任务详情
 * - 任务队列状态显示
 * 
 * 特性：
 * - Framer Motion 动画效果
 * - 适配三种主题风格
 * - 实时进度更新
 * 
 * Feature: backup-restore-enhancement
 * 需求: 8.3, 8.4
 */

import { useState, useCallback } from 'react';
import { motion, AnimatePresence } from 'framer-motion';
import {
  Loader2,
  Play,
  RotateCcw,
  X,
  Clock,
  ChevronRight,
  AlertCircle,
  ListTodo,
} from 'lucide-react';
import { useTranslations, useLocale } from 'next-intl';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Progress } from '@/components/ui/progress';
import { Badge } from '@/components/ui/badge';
import { ScrollArea } from '@/components/ui/scroll-area';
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
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import { cn } from '@/lib/utils';
import { formatRelativeTime } from '@/lib/utils';
import type { RunningTask, TaskType } from '@/types/backup';

/**
 * RunningTasksPanel 组件 Props
 */
export interface RunningTasksPanelProps {
  /** 运行中的任务列表 */
  tasks: RunningTask[];
  /** 取消任务回调 */
  onCancel: (taskId: string) => void;
  /** 查看任务详情回调 */
  onViewDetails: (taskId: string) => void;
  /** 是否正在加载 */
  isLoading?: boolean;
  /** 自定义类名 */
  className?: string;
}

/**
 * 任务项组件 Props
 */
interface TaskItemProps {
  /** 任务数据 */
  task: RunningTask;
  /** 取消回调 */
  onCancel: () => void;
  /** 查看详情回调 */
  onViewDetails: () => void;
  /** 是否正在取消 */
  isCancelling: boolean;
}

/**
 * 获取任务类型配置
 * 
 * @param type - 任务类型
 * @returns 类型配置（图标、颜色、文本）
 */
function getTaskTypeConfig(type: TaskType): {
  icon: React.ElementType;
  color: string;
  bgColor: string;
  textKey: string;
} {
  switch (type) {
    case 'backup':
      return {
        icon: Play,
        color: 'text-blue-500',
        bgColor: 'bg-blue-500/10',
        textKey: 'runningPanel.backup',
      };
    case 'restore':
      return {
        icon: RotateCcw,
        color: 'text-green-500',
        bgColor: 'bg-green-500/10',
        textKey: 'runningPanel.restore',
      };
    default:
      return {
        icon: AlertCircle,
        color: 'text-gray-500',
        bgColor: 'bg-gray-500/10',
        textKey: type,
      };
  }
}

/**
 * 格式化开始时间
 * 
 * @param startTime - ISO 日期字符串
 * @returns 格式化后的相对时间
 */
function formatStartTime(startTime: string, locale: string): string {
  try {
    return formatRelativeTime(startTime, locale);
  } catch {
    return '-';
  }
}

/**
 * 任务项动画配置
 */
const taskItemVariants = {
  hidden: { opacity: 0, x: -20 },
  visible: {
    opacity: 1,
    x: 0,
    transition: { duration: 0.2 },
  },
  exit: {
    opacity: 0,
    x: 20,
    transition: { duration: 0.15 },
  },
};

/**
 * 任务项组件
 * 
 * 显示单个运行中任务的信息
 */
function TaskItem({
  task,
  onCancel,
  onViewDetails,
  isCancelling,
}: TaskItemProps) {
  const t = useTranslations('backup');
  const locale = useLocale();
  const typeConfig = getTaskTypeConfig(task.type);
  const TypeIcon = typeConfig.icon;

  return (
    <motion.div
      variants={taskItemVariants}
      initial="hidden"
      animate="visible"
      exit="exit"
      layout
      className={cn(
        'p-3 rounded-lg border bg-card',
        'hover:shadow-sm transition-shadow duration-200'
      )}
    >
      <div className="flex items-start gap-3">
        {/* 任务类型图标 */}
        <div className={cn('p-2 rounded-lg flex-shrink-0', typeConfig.bgColor)}>
          <TypeIcon className={cn('h-4 w-4', typeConfig.color)} />
        </div>

        {/* 任务信息 */}
        <div className="flex-1 min-w-0">
          <div className="flex items-center justify-between gap-2">
            <div className="flex items-center gap-2 min-w-0">
              <h4 className="text-sm font-medium truncate">
                {task.planName}
              </h4>
              <Badge variant="outline" className="flex-shrink-0">
                {t(typeConfig.textKey)}
              </Badge>
            </div>
            
            {/* 操作按钮 */}
            <div className="flex items-center gap-1 flex-shrink-0">
              <TooltipProvider>
                <Tooltip>
                  <TooltipTrigger asChild>
                    <Button
                      variant="ghost"
                      size="icon"
                      onClick={onViewDetails}
                      className="h-7 w-7"
                  aria-label={t('runningPanel.viewDetails')}
                    >
                      <ChevronRight className="h-4 w-4" />
                    </Button>
                  </TooltipTrigger>
                  <TooltipContent>{t('runningPanel.viewDetails')}</TooltipContent>
                </Tooltip>
              </TooltipProvider>

              <TooltipProvider>
                <Tooltip>
                  <TooltipTrigger asChild>
                    <Button
                      variant="ghost"
                      size="icon"
                      onClick={onCancel}
                      disabled={isCancelling}
                      aria-label={t('runningPanel.cancelTask')}
                      className="h-7 w-7 text-red-500 hover:text-red-600 hover:bg-red-50 dark:hover:bg-red-900/20"
                    >
                      {isCancelling ? (
                        <Loader2 className="h-4 w-4 animate-spin" />
                      ) : (
                        <X className="h-4 w-4" />
                      )}
                    </Button>
                  </TooltipTrigger>
                  <TooltipContent>{t('runningPanel.cancelTask')}</TooltipContent>
                </Tooltip>
              </TooltipProvider>
            </div>
          </div>

          {/* 进度条 */}
          <div className="mt-2 space-y-1">
            <div className="flex items-center justify-between text-xs">
              <span className="text-muted-foreground flex items-center gap-1">
                <Clock className="h-3 w-3" />
                {formatStartTime(task.startTime, locale)}
              </span>
              <span className="font-medium">{task.progress.toFixed(1)}%</span>
            </div>
            <Progress value={task.progress} className="h-1.5" />
          </div>

          {/* 任务 ID */}
          <p className="text-xs text-muted-foreground mt-1">
            ID: {task.taskId.slice(0, 8)}...
          </p>
        </div>
      </div>
    </motion.div>
  );
}

/**
 * 空状态组件
 */
function EmptyState() {
  const t = useTranslations('backup');
  return (
    <div className="flex flex-col items-center justify-center py-8 text-muted-foreground">
      <ListTodo className="h-10 w-10 mb-3 opacity-50" />
      <p className="text-sm font-medium">{t('runningPanel.noTasks')}</p>
      <p className="text-xs mt-1">{t('runningPanel.noTasksDesc')}</p>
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
      <span className="ml-2 text-sm text-muted-foreground">{t('runningPanel.loading')}</span>
    </div>
  );
}

/**
 * 面板动画配置
 */
const panelVariants = {
  hidden: { opacity: 0, y: 10 },
  visible: {
    opacity: 1,
    y: 0,
    transition: { duration: 0.3 },
  },
};

/**
 * 运行中任务面板组件
 * 
 * 显示所有正在执行的备份/恢复任务。
 * 
 * 功能：
 * - 显示任务列表（需求 8.3）
 * - 支持取消单个任务（需求 8.4）
 * - 显示任务队列状态（需求 8.4）
 */
export function RunningTasksPanel({
  tasks,
  onCancel,
  onViewDetails,
  isLoading = false,
  className,
}: RunningTasksPanelProps) {
  // 取消确认对话框状态
  const [cancelDialogOpen, setCancelDialogOpen] = useState(false);
  const [taskToCancel, setTaskToCancel] = useState<RunningTask | null>(null);
  const [cancellingTaskIds, setCancellingTaskIds] = useState<Set<string>>(new Set());
  const t = useTranslations('backup');

  // 打开取消确认对话框
  const handleCancelClick = useCallback((task: RunningTask) => {
    setTaskToCancel(task);
    setCancelDialogOpen(true);
  }, []);

  // 确认取消任务
  const handleConfirmCancel = useCallback(async () => {
    if (!taskToCancel) return;

    const taskId = taskToCancel.taskId;
    
    // 标记为正在取消
    setCancellingTaskIds((prev) => new Set(prev).add(taskId));
    
    try {
      onCancel(taskId);
    } finally {
      // 移除取消中状态
      setCancellingTaskIds((prev) => {
        const next = new Set(prev);
        next.delete(taskId);
        return next;
      });
      setCancelDialogOpen(false);
      setTaskToCancel(null);
    }
  }, [taskToCancel, onCancel]);

  // 关闭对话框
  const handleCloseDialog = useCallback(() => {
    setCancelDialogOpen(false);
    setTaskToCancel(null);
  }, []);

  // 统计信息
  const backupCount = tasks.filter((t) => t.type === 'backup').length;
  const restoreCount = tasks.filter((t) => t.type === 'restore').length;

  return (
    <>
      <motion.div
        variants={panelVariants}
        initial="hidden"
        animate="visible"
        className={className}
      >
        <Card>
          <CardHeader className="pb-3">
            <div className="flex items-center justify-between">
              <CardTitle className="text-base flex items-center gap-2">
                <Loader2 className="h-4 w-4 animate-spin text-blue-500" />
                {t('runningPanel.title')}
              </CardTitle>
              {tasks.length > 0 && (
                <div className="flex items-center gap-2">
                  {backupCount > 0 && (
                    <Badge variant="secondary" className="text-xs">
                      {t('runningPanel.backupCount', { count: backupCount })}
                    </Badge>
                  )}
                  {restoreCount > 0 && (
                    <Badge variant="secondary" className="text-xs">
                      {t('runningPanel.restoreCount', { count: restoreCount })}
                    </Badge>
                  )}
                </div>
              )}
            </div>
          </CardHeader>

          <CardContent>
            {isLoading ? (
              <LoadingState />
            ) : tasks.length === 0 ? (
              <EmptyState />
            ) : (
              <ScrollArea className="max-h-[400px]">
                <AnimatePresence mode="popLayout">
                  <div className="space-y-2">
                    {tasks.map((task) => (
                      <TaskItem
                        key={task.taskId}
                        task={task}
                        onCancel={() => handleCancelClick(task)}
                        onViewDetails={() => onViewDetails(task.taskId)}
                        isCancelling={cancellingTaskIds.has(task.taskId)}
                      />
                    ))}
                  </div>
                </AnimatePresence>
              </ScrollArea>
            )}

            {/* 队列状态提示 - 需求 8.4 */}
            {tasks.length > 1 && (
              <div className="mt-3 pt-3 border-t">
                <p className="text-xs text-muted-foreground flex items-center gap-1">
                  <AlertCircle className="h-3 w-3" />
                  {t('runningPanel.queueNote', { count: tasks.length })}
                </p>
              </div>
            )}
          </CardContent>
        </Card>
      </motion.div>

      {/* 取消确认对话框 */}
      <AlertDialog open={cancelDialogOpen} onOpenChange={handleCloseDialog}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('runningPanel.confirmCancel')}</AlertDialogTitle>
            <AlertDialogDescription>
              {taskToCancel && (
                <>
                  {t('runningPanel.confirmCancelDesc', { type: taskToCancel.type === 'backup' ? t('runningPanel.backup') : t('runningPanel.restore'), name: taskToCancel.planName })}
                  <br />
                  <br />
                  {t('runningPanel.currentProgress', { progress: taskToCancel.progress.toFixed(1) })}
                  <br />
                  <br />
                  {t('runningPanel.cancelNote')}
                </>
              )}
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>{t('runningPanel.continueExecution')}</AlertDialogCancel>
            <AlertDialogAction
              onClick={handleConfirmCancel}
              className="bg-red-500 hover:bg-red-600"
            >
              {t('runningPanel.confirmCancelBtn')}
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}

