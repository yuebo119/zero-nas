'use client';

// 备份历史列表组件

import { useState } from 'react';
import { RotateCcw, Trash2, FileArchive } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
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
import type { BackupHistory, BackupStatus } from '@/types/backup';

interface BackupHistoryListProps {
  history: BackupHistory[];
  isLoading: boolean;
  onRestore: (id: string) => void;
  onDelete: (id: string, deleteFiles: boolean) => void;
}

// 格式化字节大小
function formatBytes(bytes: number): string {
  if (bytes === 0) return '0 B';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return `${parseFloat((bytes / Math.pow(k, i)).toFixed(2))} ${sizes[i]}`;
}

// 格式化日期
function formatDate(dateStr: string | null): string {
  if (!dateStr) return '-';
  return new Date(dateStr).toLocaleString('zh-CN');
}

// 格式化持续时间
function formatDuration(start: string, end: string | null): string {
  if (!end) return '进行中';
  const startDate = new Date(start);
  const endDate = new Date(end);
  const seconds = Math.floor((endDate.getTime() - startDate.getTime()) / 1000);
  
  if (seconds < 60) return `${seconds}秒`;
  if (seconds < 3600) return `${Math.floor(seconds / 60)}分${seconds % 60}秒`;
  return `${Math.floor(seconds / 3600)}小时${Math.floor((seconds % 3600) / 60)}分`;
}

// 获取状态徽章
function getStatusBadge(status: BackupStatus) {
  switch (status) {
    case 'Running':
      return <Badge className="bg-blue-500">运行中</Badge>;
    case 'Completed':
      return <Badge className="bg-green-500">已完成</Badge>;
    case 'Failed':
      return <Badge variant="destructive">失败</Badge>;
    case 'Cancelled':
      return <Badge variant="secondary">已取消</Badge>;
    case 'Pending':
    default:
      return <Badge variant="outline">等待中</Badge>;
  }
}

export function BackupHistoryList({
  history,
  isLoading,
  onRestore,
  onDelete,
}: BackupHistoryListProps) {
  const [deleteDialog, setDeleteDialog] = useState<{
    open: boolean;
    id: string;
    planName: string;
  }>({
    open: false,
    id: '',
    planName: '',
  });

  if (isLoading) {
    return (
      <div className="space-y-4">
        {[1, 2, 3].map((i) => (
          <div key={i} className="h-16 bg-muted animate-pulse rounded-lg" />
        ))}
      </div>
    );
  }

  if (history.length === 0) {
    return (
      <div className="text-center py-12 text-muted-foreground">
        <FileArchive className="h-12 w-12 mx-auto mb-4 opacity-50" />
        <p>暂无备份历史</p>
      </div>
    );
  }

  return (
    <>
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>备份计划</TableHead>
            <TableHead>类型</TableHead>
            <TableHead>开始时间</TableHead>
            <TableHead>耗时</TableHead>
            <TableHead>大小</TableHead>
            <TableHead>文件数</TableHead>
            <TableHead>状态</TableHead>
            <TableHead className="text-right">操作</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {history.map((item) => (
            <TableRow key={item.id}>
              <TableCell className="font-medium">{item.planName}</TableCell>
              <TableCell>
                <Badge variant="outline">
                  {item.type === 'Full' ? '完整' : '增量'}
                </Badge>
              </TableCell>
              <TableCell>{formatDate(item.startTime)}</TableCell>
              <TableCell>{formatDuration(item.startTime, item.endTime)}</TableCell>
              <TableCell>{formatBytes(item.totalSize)}</TableCell>
              <TableCell>{item.fileCount.toLocaleString()}</TableCell>
              <TableCell>
                {getStatusBadge(item.status)}
                {item.errorMessage && (
                  <p className="text-xs text-destructive mt-1 truncate max-w-[150px]" title={item.errorMessage}>
                    {item.errorMessage}
                  </p>
                )}
              </TableCell>
              <TableCell className="text-right">
                <div className="flex items-center justify-end gap-1">
                  {item.status === 'Completed' && (
                    <Button
                      variant="ghost"
                      size="icon"
                      onClick={() => onRestore(item.id)}
                      title="恢复"
                    >
                      <RotateCcw className="h-4 w-4" />
                    </Button>
                  )}
                  <Button
                    variant="ghost"
                    size="icon"
                    onClick={() =>
                      setDeleteDialog({ open: true, id: item.id, planName: item.planName })
                    }
                    title="删除"
                    className="text-destructive hover:text-destructive"
                  >
                    <Trash2 className="h-4 w-4" />
                  </Button>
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
            <AlertDialogTitle>删除备份历史</AlertDialogTitle>
            <AlertDialogDescription>
              确定要删除此备份记录吗？
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>取消</AlertDialogCancel>
            <AlertDialogAction
              onClick={() => {
                onDelete(deleteDialog.id, false);
                setDeleteDialog({ open: false, id: '', planName: '' });
              }}
            >
              仅删除记录
            </AlertDialogAction>
            <AlertDialogAction
              onClick={() => {
                onDelete(deleteDialog.id, true);
                setDeleteDialog({ open: false, id: '', planName: '' });
              }}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
            >
              删除记录和文件
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}
