'use client';

// 下载任务列表组件

import { useState } from 'react';
import { Play, Pause, X, RotateCcw, Trash2, Clock, Zap, HardDrive, AlertCircle, CheckCircle2, Loader2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Progress } from '@/components/ui/progress';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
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
import type { DownloadTask, DownloadStatus } from '@/types/download';

interface DownloadTaskListProps {
  tasks: DownloadTask[];
  isLoading: boolean;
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

// 格式化剩余时间
function formatRemainingTime(remainingTime: string | null | undefined, totalSize: number, downloadedSize: number, speed: number): string {
  // 如果有后端返回的剩余时间，尝试解析
  if (remainingTime) {
    // 解析 .NET TimeSpan 格式 (如 "00:05:30" 或 "1.02:30:00")
    const match = remainingTime.match(/(?:(\d+)\.)?(\d+):(\d+):(\d+)/);
    if (match) {
      const [, days, hours, minutes, seconds] = match;
      const d = parseInt(days || '0');
      const h = parseInt(hours);
      const m = parseInt(minutes);
      const s = parseInt(seconds);
      
      if (d > 0) return `${d}天${h}小时`;
      if (h > 0) return `${h}小时${m}分钟`;
      if (m > 0) return `${m}分${s}秒`;
      return `${s}秒`;
    }
  }
  
  // 如果没有后端数据，根据速度计算
  if (speed > 0 && totalSize > downloadedSize) {
    const remaining = totalSize - downloadedSize;
    const seconds = Math.ceil(remaining / speed);
    
    if (seconds < 60) return `${seconds}秒`;
    if (seconds < 3600) return `${Math.ceil(seconds / 60)}分钟`;
    if (seconds < 86400) return `${Math.floor(seconds / 3600)}小时${Math.ceil((seconds % 3600) / 60)}分`;
    return `${Math.floor(seconds / 86400)}天`;
  }
  
  return '-';
}

// 获取状态徽章
function getStatusBadge(status: DownloadStatus) {
  switch (status) {
    case 'Downloading':
      return (
        <Badge className="bg-blue-500 gap-1">
          <Loader2 className="h-3 w-3 animate-spin" />
          下载中
        </Badge>
      );
    case 'Paused':
      return (
        <Badge className="bg-yellow-500 gap-1">
          <Pause className="h-3 w-3" />
          已暂停
        </Badge>
      );
    case 'Completed':
      return (
        <Badge className="bg-green-500 gap-1">
          <CheckCircle2 className="h-3 w-3" />
          已完成
        </Badge>
      );
    case 'Failed':
      return (
        <Badge variant="destructive" className="gap-1">
          <AlertCircle className="h-3 w-3" />
          失败
        </Badge>
      );
    case 'Cancelled':
      return (
        <Badge variant="secondary" className="gap-1">
          <X className="h-3 w-3" />
          已取消
        </Badge>
      );
    case 'Pending':
      return (
        <Badge variant="outline" className="gap-1">
          <Clock className="h-3 w-3" />
          等待中
        </Badge>
      );
    default:
      return <Badge variant="outline">{status}</Badge>;
  }
}

export function DownloadTaskList({
  tasks,
  isLoading,
  onPause,
  onResume,
  onCancel,
  onRetry,
  onDelete,
}: DownloadTaskListProps) {
  const [deleteDialog, setDeleteDialog] = useState<{
    open: boolean;
    id: string;
    name: string;
  }>({
    open: false,
    id: '',
    name: '',
  });

  if (isLoading) {
    return (
      <div className="space-y-4">
        {[1, 2, 3].map((i) => (
          <div key={i} className="h-20 bg-muted animate-pulse rounded-lg" />
        ))}
      </div>
    );
  }

  if (tasks.length === 0) {
    return (
      <div className="text-center py-12 text-muted-foreground">
        暂无下载任务
      </div>
    );
  }

  return (
    <TooltipProvider>
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>文件名</TableHead>
            <TableHead>状态</TableHead>
            <TableHead>进度</TableHead>
            <TableHead>
              <div className="flex items-center gap-1">
                <Zap className="h-4 w-4" />
                速度
              </div>
            </TableHead>
            <TableHead>
              <div className="flex items-center gap-1">
                <Clock className="h-4 w-4" />
                剩余时间
              </div>
            </TableHead>
            <TableHead className="text-right">操作</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {tasks.map((task) => (
            <TableRow key={task.id}>
              <TableCell>
                <div>
                  <Tooltip>
                    <TooltipTrigger asChild>
                      <div className="font-medium truncate max-w-[200px] cursor-default">
                        {task.name}
                      </div>
                    </TooltipTrigger>
                    <TooltipContent side="top" className="max-w-[400px]">
                      <p className="break-all">{task.name}</p>
                      <p className="text-xs text-muted-foreground mt-1">{task.url}</p>
                    </TooltipContent>
                  </Tooltip>
                  <div className="flex items-center gap-1 text-xs text-muted-foreground mt-1">
                    <HardDrive className="h-3 w-3" />
                    {formatBytes(task.downloadedSize)} / {formatBytes(task.totalSize)}
                  </div>
                </div>
              </TableCell>
              <TableCell>{getStatusBadge(task.status)}</TableCell>
              <TableCell>
                <div className="min-w-[120px]">
                  <Progress 
                    value={task.progress} 
                    className="h-2"
                  />
                  <div className="text-xs text-muted-foreground mt-1 font-medium">
                    {task.progress.toFixed(1)}%
                  </div>
                </div>
              </TableCell>
              <TableCell>
                <div className="font-mono text-sm">
                  {task.status === 'Downloading' ? (
                    <span className="text-blue-500 font-medium">
                      {formatSpeed(task.speed)}
                    </span>
                  ) : (
                    <span className="text-muted-foreground">-</span>
                  )}
                </div>
              </TableCell>
              <TableCell>
                <div className="font-mono text-sm">
                  {task.status === 'Downloading' ? (
                    <span className="text-orange-500 font-medium">
                      {formatRemainingTime(task.remainingTime, task.totalSize, task.downloadedSize, task.speed)}
                    </span>
                  ) : task.status === 'Completed' ? (
                    <span className="text-green-500">已完成</span>
                  ) : task.status === 'Failed' && task.errorMessage ? (
                    <Tooltip>
                      <TooltipTrigger asChild>
                        <span className="text-destructive cursor-help">查看错误</span>
                      </TooltipTrigger>
                      <TooltipContent side="top" className="max-w-[300px]">
                        <p className="text-destructive">{task.errorMessage}</p>
                      </TooltipContent>
                    </Tooltip>
                  ) : (
                    <span className="text-muted-foreground">-</span>
                  )}
                </div>
              </TableCell>
              <TableCell className="text-right">
                <div className="flex items-center justify-end gap-1">
                  {task.status === 'Downloading' && (
                    <Tooltip>
                      <TooltipTrigger asChild>
                        <Button
                          variant="ghost"
                          size="icon"
                          onClick={() => onPause(task.id)}
                        >
                          <Pause className="h-4 w-4" />
                        </Button>
                      </TooltipTrigger>
                      <TooltipContent>暂停</TooltipContent>
                    </Tooltip>
                  )}
                  {task.status === 'Paused' && (
                    <Tooltip>
                      <TooltipTrigger asChild>
                        <Button
                          variant="ghost"
                          size="icon"
                          onClick={() => onResume(task.id)}
                        >
                          <Play className="h-4 w-4" />
                        </Button>
                      </TooltipTrigger>
                      <TooltipContent>继续</TooltipContent>
                    </Tooltip>
                  )}
                  {task.status === 'Failed' && (
                    <Tooltip>
                      <TooltipTrigger asChild>
                        <Button
                          variant="ghost"
                          size="icon"
                          onClick={() => onRetry(task.id)}
                        >
                          <RotateCcw className="h-4 w-4" />
                        </Button>
                      </TooltipTrigger>
                      <TooltipContent>重试</TooltipContent>
                    </Tooltip>
                  )}
                  {(task.status === 'Downloading' || task.status === 'Pending') && (
                    <Tooltip>
                      <TooltipTrigger asChild>
                        <Button
                          variant="ghost"
                          size="icon"
                          onClick={() => onCancel(task.id)}
                        >
                          <X className="h-4 w-4" />
                        </Button>
                      </TooltipTrigger>
                      <TooltipContent>取消</TooltipContent>
                    </Tooltip>
                  )}
                  <Tooltip>
                    <TooltipTrigger asChild>
                      <Button
                        variant="ghost"
                        size="icon"
                        onClick={() =>
                          setDeleteDialog({ open: true, id: task.id, name: task.name })
                        }
                        className="text-destructive hover:text-destructive"
                      >
                        <Trash2 className="h-4 w-4" />
                      </Button>
                    </TooltipTrigger>
                    <TooltipContent>删除</TooltipContent>
                  </Tooltip>
                </div>
              </TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>

      <AlertDialog
        open={deleteDialog.open}
        onOpenChange={(open) => setDeleteDialog({ ...deleteDialog, open })}
      >
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>删除下载任务</AlertDialogTitle>
            <AlertDialogDescription>
              确定要删除 &ldquo;{deleteDialog.name}&rdquo; 吗？
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>取消</AlertDialogCancel>
            <AlertDialogAction
              onClick={() => {
                onDelete(deleteDialog.id, false);
                setDeleteDialog({ open: false, id: '', name: '' });
              }}
            >
              仅删除任务
            </AlertDialogAction>
            <AlertDialogAction
              onClick={() => {
                onDelete(deleteDialog.id, true);
                setDeleteDialog({ open: false, id: '', name: '' });
              }}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
            >
              删除任务和文件
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </TooltipProvider>
  );
}
