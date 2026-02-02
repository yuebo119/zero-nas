'use client';

// 容器列表组件

import { useState } from 'react';
import { Play, Square, RotateCcw, Trash2, Terminal } from 'lucide-react';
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
import type { Container } from '@/types/docker';

interface ContainerListProps {
  containers: Container[];
  isLoading: boolean;
  onStart: (id: string) => void;
  onStop: (id: string) => void;
  onRestart: (id: string) => void;
  onRemove: (id: string, force: boolean) => void;
  onViewLogs: (id: string) => void;
}

// 格式化字节大小
function formatBytes(bytes: number): string {
  if (bytes === 0) return '0 B';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return `${parseFloat((bytes / Math.pow(k, i)).toFixed(1))} ${sizes[i]}`;
}

// 获取状态徽章样式
function getStatusBadge(state: string) {
  switch (state) {
    case 'running':
      return <Badge className="bg-green-500">运行中</Badge>;
    case 'paused':
      return <Badge className="bg-yellow-500">已暂停</Badge>;
    case 'exited':
    case 'created':
      return <Badge variant="secondary">已停止</Badge>;
    default:
      return <Badge variant="outline">{state}</Badge>;
  }
}

export function ContainerList({
  containers,
  isLoading,
  onStart,
  onStop,
  onRestart,
  onRemove,
  onViewLogs,
}: ContainerListProps) {
  const [deleteDialog, setDeleteDialog] = useState<{ open: boolean; id: string; name: string }>({
    open: false,
    id: '',
    name: '',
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

  if (containers.length === 0) {
    return (
      <div className="text-center py-12 text-muted-foreground">
        暂无容器
      </div>
    );
  }

  return (
    <>
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>名称</TableHead>
            <TableHead>镜像</TableHead>
            <TableHead>状态</TableHead>
            <TableHead>端口</TableHead>
            <TableHead>CPU / 内存</TableHead>
            <TableHead className="text-right">操作</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {containers.map((container) => (
            <TableRow key={container.id}>
              <TableCell>
                <div>
                  <div className="font-medium">{container.name}</div>
                  <div className="text-xs text-muted-foreground">{container.id}</div>
                </div>
              </TableCell>
              <TableCell>
                <div className="text-sm">{container.image}</div>
              </TableCell>
              <TableCell>{getStatusBadge(container.state)}</TableCell>
              <TableCell>
                <div className="text-sm">
                  {container.ports.length > 0 ? (
                    container.ports.map((port, idx) => (
                      <div key={idx}>
                        {port.publicPort ? `${port.publicPort}:` : ''}
                        {port.privatePort}/{port.type}
                      </div>
                    ))
                  ) : (
                    <span className="text-muted-foreground">-</span>
                  )}
                </div>
              </TableCell>
              <TableCell>
                {container.resourceUsage ? (
                  <div className="space-y-1 min-w-[120px]">
                    <div className="flex items-center gap-2">
                      <span className="text-xs w-8">CPU</span>
                      <Progress value={container.resourceUsage.cpuPercent} className="h-2" />
                      <span className="text-xs w-12">
                        {container.resourceUsage.cpuPercent.toFixed(1)}%
                      </span>
                    </div>
                    <div className="flex items-center gap-2">
                      <span className="text-xs w-8">内存</span>
                      <Progress value={container.resourceUsage.memoryPercent} className="h-2" />
                      <span className="text-xs w-12">
                        {formatBytes(container.resourceUsage.memoryUsage)}
                      </span>
                    </div>
                  </div>
                ) : (
                  <span className="text-muted-foreground">-</span>
                )}
              </TableCell>
              <TableCell className="text-right">
                <div className="flex items-center justify-end gap-1">
                  {container.state === 'running' ? (
                    <Button
                      variant="ghost"
                      size="icon"
                      onClick={() => onStop(container.id)}
                      title="停止"
                    >
                      <Square className="h-4 w-4" />
                    </Button>
                  ) : (
                    <Button
                      variant="ghost"
                      size="icon"
                      onClick={() => onStart(container.id)}
                      title="启动"
                    >
                      <Play className="h-4 w-4" />
                    </Button>
                  )}
                  <Button
                    variant="ghost"
                    size="icon"
                    onClick={() => onRestart(container.id)}
                    title="重启"
                  >
                    <RotateCcw className="h-4 w-4" />
                  </Button>
                  <Button
                    variant="ghost"
                    size="icon"
                    onClick={() => onViewLogs(container.id)}
                    title="日志"
                  >
                    <Terminal className="h-4 w-4" />
                  </Button>
                  <Button
                    variant="ghost"
                    size="icon"
                    onClick={() =>
                      setDeleteDialog({ open: true, id: container.id, name: container.name })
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
            <AlertDialogTitle>确认删除容器</AlertDialogTitle>
            <AlertDialogDescription>
              确定要删除容器 &ldquo;{deleteDialog.name}&rdquo; 吗？此操作不可撤销。
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>取消</AlertDialogCancel>
            <AlertDialogAction
              onClick={() => {
                onRemove(deleteDialog.id, true);
                setDeleteDialog({ open: false, id: '', name: '' });
              }}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
            >
              删除
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}
