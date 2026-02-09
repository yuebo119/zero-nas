'use client';

/**
 * 下载任务列表组件
 * 现代化设计，实时显示下载进度
 */

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import { 
  Play, 
  Pause, 
  X, 
  RotateCcw, 
  Trash2, 
  Clock, 
  Zap, 
  HardDrive, 
  AlertCircle, 
  CheckCircle2, 
  Loader2,
  Download,
  FolderOpen,
  MoreHorizontal,
  Link,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Progress } from '@/components/ui/progress';
import { Card, CardContent } from '@/components/ui/card';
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
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu';
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import { Checkbox } from '@/components/ui/checkbox';
import { cn } from '@/lib/utils';
import type { DownloadTask, DownloadStatus } from '@/types/download';

interface DownloadTaskListProps {
  tasks: DownloadTask[];
  isLoading: boolean;
  selectedIds?: Set<string>;
  onSelectTask?: (id: string, checked: boolean) => void;
  onPause: (id: string) => void;
  onResume: (id: string) => void;
  onCancel: (id: string) => void;
  onRetry: (id: string) => void;
  onDelete: (id: string, deleteFile: boolean) => void;
}

// 格式化字节大小
function formatBytes(bytes: number): string {
  if (bytes === 0) return '0 B';
  if (!bytes || isNaN(bytes)) return '-';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return `${parseFloat((bytes / Math.pow(k, i)).toFixed(1))} ${sizes[i]}`;
}

// 格式化速度
function formatSpeed(bytesPerSecond: number): string {
  if (!bytesPerSecond || bytesPerSecond <= 0) return '-';
  return `${formatBytes(bytesPerSecond)}/s`;
}

// 获取状态配置（使用翻译函数）
function getStatusConfig(status: DownloadStatus, t: (key: string) => string) {
  switch (status) {
    case 'Downloading':
      return {
        label: t('downloading'),
        icon: Loader2,
        color: 'text-blue-500',
        bgColor: 'bg-blue-500/10',
        borderColor: 'border-blue-500/30',
        animate: true,
      };
    case 'Paused':
      return {
        label: t('paused'),
        icon: Pause,
        color: 'text-yellow-500',
        bgColor: 'bg-yellow-500/10',
        borderColor: 'border-yellow-500/30',
        animate: false,
      };
    case 'Completed':
      return {
        label: t('completed'),
        icon: CheckCircle2,
        color: 'text-green-500',
        bgColor: 'bg-green-500/10',
        borderColor: 'border-green-500/30',
        animate: false,
      };
    case 'Failed':
      return {
        label: t('failed'),
        icon: AlertCircle,
        color: 'text-red-500',
        bgColor: 'bg-red-500/10',
        borderColor: 'border-red-500/30',
        animate: false,
      };
    case 'Cancelled':
      return {
        label: t('cancelled'),
        icon: X,
        color: 'text-gray-500',
        bgColor: 'bg-gray-500/10',
        borderColor: 'border-gray-500/30',
        animate: false,
      };
    case 'Pending':
      return {
        label: t('pending'),
        icon: Clock,
        color: 'text-orange-500',
        bgColor: 'bg-orange-500/10',
        borderColor: 'border-orange-500/30',
        animate: false,
      };
    default:
      return {
        label: status,
        icon: Download,
        color: 'text-gray-500',
        bgColor: 'bg-gray-500/10',
        borderColor: 'border-gray-500/30',
        animate: false,
      };
  }
}

// 单个下载任务卡片
function DownloadTaskCard({
  task,
  isSelected,
  onSelect,
  onPause,
  onResume,
  onCancel,
  onRetry,
  onDelete,
}: {
  task: DownloadTask;
  isSelected?: boolean;
  onSelect?: (checked: boolean) => void;
  onPause: () => void;
  onResume: () => void;
  onCancel: () => void;
  onRetry: () => void;
  onDelete: (deleteFile: boolean) => void;
}) {
  const t = useTranslations('download.taskList');
  const tStatus = useTranslations('download.status');
  const tTime = useTranslations('download.time');
  const tc = useTranslations('common.actions');

  const [deleteDialogOpen, setDeleteDialogOpen] = useState(false);
  const [copied, setCopied] = useState(false);
  const statusConfig = getStatusConfig(task.status, (key) => tStatus(key));
  const StatusIcon = statusConfig.icon;

  // 格式化剩余时间
  const formatRemainingTime = (totalSize: number, downloadedSize: number, speed: number): string => {
    if (speed <= 0 || totalSize <= downloadedSize) return '-';
    
    const remaining = totalSize - downloadedSize;
    const seconds = Math.ceil(remaining / speed);
    
    if (seconds < 60) return tTime('seconds', { count: seconds });
    if (seconds < 3600) return tTime('minutes', { count: Math.ceil(seconds / 60) });
    if (seconds < 86400) {
      const hours = Math.floor(seconds / 3600);
      const mins = Math.ceil((seconds % 3600) / 60);
      return tTime('hoursMinutes', { hours, minutes: mins });
    }
    return tTime('days', { count: Math.floor(seconds / 86400) });
  };

  // 复制下载链接
  const handleCopyLink = async () => {
    try {
      await navigator.clipboard.writeText(task.url);
      setCopied(true);
      setTimeout(() => setCopied(false), 2000);
    } catch (err) {
      console.error('复制失败:', err);
    }
  };

  return (
    <>
      <Card className={cn(
        'transition-all duration-200 hover:shadow-md',
        statusConfig.borderColor,
        task.status === 'Downloading' && 'border-l-4',
        isSelected && 'ring-2 ring-primary'
      )}>
        <CardContent className="p-4">
          <div className="flex items-start gap-4">
            {/* 选择框 */}
            {onSelect && (
              <div className="flex items-center pt-3">
                <Checkbox
                  checked={isSelected}
                  onCheckedChange={onSelect}
                />
              </div>
            )}
            
            {/* 状态图标 */}
            <div className={cn(
              'w-12 h-12 rounded-xl flex items-center justify-center shrink-0',
              statusConfig.bgColor
            )}>
              <StatusIcon className={cn(
                'h-6 w-6',
                statusConfig.color,
                statusConfig.animate && 'animate-spin'
              )} />
            </div>

            {/* 任务信息 */}
            <div className="flex-1 min-w-0 space-y-3">
              {/* 文件名和状态 */}
              <div className="flex items-start justify-between gap-2">
                <div className="min-w-0">
                  <Tooltip>
                    <TooltipTrigger asChild>
                      <h3 className="font-semibold truncate cursor-default">
                        {task.name}
                      </h3>
                    </TooltipTrigger>
                    <TooltipContent side="top" className="max-w-md">
                      <p className="break-all">{task.name}</p>
                    </TooltipContent>
                  </Tooltip>
                  <div className="flex items-center gap-2 mt-1 text-xs text-muted-foreground">
                    <FolderOpen className="h-3 w-3" />
                    <span className="truncate max-w-[200px]">{task.savePath}</span>
                  </div>
                </div>
                <Badge className={cn('shrink-0', statusConfig.bgColor, statusConfig.color, 'border-0')}>
                  {statusConfig.label}
                </Badge>
              </div>

              {/* 进度条 */}
              <div className="space-y-1.5">
                <div className="relative">
                  <Progress 
                    value={task.progress} 
                    className={cn(
                      'h-2',
                      task.status === 'Downloading' && 'animate-pulse'
                    )}
                  />
                  {/* 进度百分比浮动显示 */}
                  {task.status === 'Downloading' && task.progress > 0 && task.progress < 100 && (
                    <div 
                      className="absolute -top-6 transform -translate-x-1/2 px-1.5 py-0.5 bg-primary text-primary-foreground text-xs rounded"
                      style={{ left: `${task.progress}%` }}
                    >
                      {task.progress.toFixed(1)}%
                    </div>
                  )}
                </div>
                
                {/* 下载详情 */}
                <div className="flex items-center justify-between text-xs">
                  <div className="flex items-center gap-4">
                    {/* 已下载/总大小 */}
                    <span className="flex items-center gap-1 text-muted-foreground">
                      <HardDrive className="h-3 w-3" />
                      {formatBytes(task.downloadedSize)} / {formatBytes(task.totalSize)}
                    </span>
                    
                    {/* 下载速度 */}
                    {task.status === 'Downloading' && (
                      <span className="flex items-center gap-1 text-blue-500 font-medium">
                        <Zap className="h-3 w-3" />
                        {formatSpeed(task.speed)}
                      </span>
                    )}
                    
                    {/* 剩余时间 */}
                    {task.status === 'Downloading' && task.speed > 0 && (
                      <span className="flex items-center gap-1 text-orange-500 font-medium">
                        <Clock className="h-3 w-3" />
                        {formatRemainingTime(task.totalSize, task.downloadedSize, task.speed)}
                      </span>
                    )}
                  </div>

                  {/* 进度百分比 */}
                  <span className={cn(
                    'font-mono font-semibold',
                    task.status === 'Completed' ? 'text-green-500' : 'text-foreground'
                  )}>
                    {task.progress.toFixed(1)}%
                  </span>
                </div>
              </div>

              {/* 错误信息 */}
              {task.status === 'Failed' && task.errorMessage && (
                <div className="flex items-start gap-2 p-2 bg-red-500/10 rounded-lg text-xs text-red-500">
                  <AlertCircle className="h-4 w-4 shrink-0 mt-0.5" />
                  <span>{task.errorMessage}</span>
                </div>
              )}
            </div>

            {/* 操作按钮 */}
            <div className="flex items-center gap-1 shrink-0">
              {/* 暂停按钮 - 下载中时显示 */}
              {task.status === 'Downloading' && (
                <Tooltip>
                  <TooltipTrigger asChild>
                    <Button 
                      variant="outline" 
                      size="icon" 
                      onClick={onPause}
                      className="h-9 w-9 border-yellow-500/50 hover:bg-yellow-500/10"
                    >
                      <Pause className="h-4 w-4 text-yellow-500" />
                    </Button>
                  </TooltipTrigger>
                  <TooltipContent>{t('pauseDownload')}</TooltipContent>
                </Tooltip>
              )}
              
              {/* 继续按钮 - 已暂停时显示 */}
              {task.status === 'Paused' && (
                <Tooltip>
                  <TooltipTrigger asChild>
                    <Button 
                      variant="outline" 
                      size="icon" 
                      onClick={onResume}
                      className="h-9 w-9 border-green-500/50 hover:bg-green-500/10"
                    >
                      <Play className="h-4 w-4 text-green-500" />
                    </Button>
                  </TooltipTrigger>
                  <TooltipContent>{t('resumeDownload')}</TooltipContent>
                </Tooltip>
              )}
              
              {/* 重试按钮 - 失败时显示 */}
              {task.status === 'Failed' && (
                <Tooltip>
                  <TooltipTrigger asChild>
                    <Button 
                      variant="outline" 
                      size="icon" 
                      onClick={onRetry}
                      className="h-9 w-9 border-blue-500/50 hover:bg-blue-500/10"
                    >
                      <RotateCcw className="h-4 w-4 text-blue-500" />
                    </Button>
                  </TooltipTrigger>
                  <TooltipContent>{t('retryDownload')}</TooltipContent>
                </Tooltip>
              )}

              {/* 更多操作 */}
              <DropdownMenu>
                <DropdownMenuTrigger asChild>
                  <Button variant="ghost" size="icon">
                    <MoreHorizontal className="h-4 w-4" />
                  </Button>
                </DropdownMenuTrigger>
                <DropdownMenuContent align="end">
                  {/* 复制下载链接 */}
                  <DropdownMenuItem onClick={handleCopyLink}>
                    {copied ? (
                      <>
                        <CheckCircle2 className="h-4 w-4 mr-2 text-green-500" />
                        {t('copied')}
                      </>
                    ) : (
                      <>
                        <Link className="h-4 w-4 mr-2" />
                        {t('copyLink')}
                      </>
                    )}
                  </DropdownMenuItem>
                  <DropdownMenuSeparator />
                  {/* 暂停/继续选项 */}
                  {task.status === 'Downloading' && (
                    <DropdownMenuItem onClick={onPause}>
                      <Pause className="h-4 w-4 mr-2" />
                      {t('pauseDownload')}
                    </DropdownMenuItem>
                  )}
                  {task.status === 'Paused' && (
                    <DropdownMenuItem onClick={onResume}>
                      <Play className="h-4 w-4 mr-2" />
                      {t('resumeDownload')}
                    </DropdownMenuItem>
                  )}
                  {task.status === 'Failed' && (
                    <DropdownMenuItem onClick={onRetry}>
                      <RotateCcw className="h-4 w-4 mr-2" />
                      {t('retryDownload')}
                    </DropdownMenuItem>
                  )}
                  {(task.status === 'Downloading' || task.status === 'Pending') && (
                    <DropdownMenuItem onClick={onCancel}>
                      <X className="h-4 w-4 mr-2" />
                      {t('cancelDownload')}
                    </DropdownMenuItem>
                  )}
                  <DropdownMenuSeparator />
                  <DropdownMenuItem 
                    onClick={() => setDeleteDialogOpen(true)}
                    className="text-destructive focus:text-destructive"
                  >
                    <Trash2 className="h-4 w-4 mr-2" />
                    {t('deleteTask')}
                  </DropdownMenuItem>
                </DropdownMenuContent>
              </DropdownMenu>
            </div>
          </div>
        </CardContent>
      </Card>

      {/* 删除确认对话框 */}
      <AlertDialog open={deleteDialogOpen} onOpenChange={setDeleteDialogOpen}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('deleteTitle')}</AlertDialogTitle>
            <AlertDialogDescription>
              {t('deleteDescription', { name: task.name })}
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>{tc('cancel')}</AlertDialogCancel>
            <AlertDialogAction
              onClick={() => {
                onDelete(false);
                setDeleteDialogOpen(false);
              }}
            >
              {t('taskOnly')}
            </AlertDialogAction>
            <AlertDialogAction
              onClick={() => {
                onDelete(true);
                setDeleteDialogOpen(false);
              }}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
            >
              {t('taskAndFile')}
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}

export function DownloadTaskList({
  tasks,
  isLoading,
  selectedIds,
  onSelectTask,
  onPause,
  onResume,
  onCancel,
  onRetry,
  onDelete,
}: DownloadTaskListProps) {
  const t = useTranslations('download.taskList');

  if (isLoading) {
    return (
      <div className="space-y-4">
        {[1, 2, 3].map((i) => (
          <Card key={i}>
            <CardContent className="p-4">
              <div className="flex items-start gap-4">
                <div className="w-12 h-12 bg-muted animate-pulse rounded-xl" />
                <div className="flex-1 space-y-3">
                  <div className="h-5 w-48 bg-muted animate-pulse rounded" />
                  <div className="h-2 w-full bg-muted animate-pulse rounded" />
                  <div className="h-4 w-32 bg-muted animate-pulse rounded" />
                </div>
              </div>
            </CardContent>
          </Card>
        ))}
      </div>
    );
  }

  if (tasks.length === 0) {
    return (
      <div className="flex flex-col items-center justify-center py-16 text-muted-foreground">
        <Download className="h-16 w-16 mb-4 opacity-30" />
        <p className="text-lg font-medium">{t('empty')}</p>
        <p className="text-sm mt-1">{t('emptyHint')}</p>
      </div>
    );
  }

  return (
    <TooltipProvider>
      <div className="space-y-3">
        {tasks.map((task) => (
          <DownloadTaskCard
            key={task.id}
            task={task}
            isSelected={selectedIds?.has(task.id)}
            onSelect={onSelectTask ? (checked) => onSelectTask(task.id, checked as boolean) : undefined}
            onPause={() => onPause(task.id)}
            onResume={() => onResume(task.id)}
            onCancel={() => onCancel(task.id)}
            onRetry={() => onRetry(task.id)}
            onDelete={(deleteFile) => onDelete(task.id, deleteFile)}
          />
        ))}
      </div>
    </TooltipProvider>
  );
}
