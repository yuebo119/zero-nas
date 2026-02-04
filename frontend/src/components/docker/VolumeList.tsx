'use client';

// 卷列表组件

import { useState } from 'react';
import { Plus, Trash2, HardDrive, Loader2 } from 'lucide-react';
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
import { useVolumes, useRemoveVolume } from '@/hooks/useDocker';
import { toast } from 'sonner';
import { CreateVolumeDialog } from './CreateVolumeDialog';
import type { DockerVolume } from '@/types/docker';

// 格式化字节大小
function formatBytes(bytes: number): string {
  if (bytes === 0) return '-';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return `${parseFloat((bytes / Math.pow(k, i)).toFixed(2))} ${sizes[i]}`;
}

// 格式化日期
function formatDate(dateString: string): string {
  if (!dateString || dateString === '0001-01-01T00:00:00') return '-';
  const date = new Date(dateString);
  return date.toLocaleString('zh-CN', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
  });
}

export function VolumeList() {
  const { data: volumes, isLoading, refetch } = useVolumes();
  const removeVolume = useRemoveVolume();
  const [createDialogOpen, setCreateDialogOpen] = useState(false);
  const [deleteDialog, setDeleteDialog] = useState<{ open: boolean; name: string }>({
    open: false,
    name: '',
  });

  const handleDelete = async () => {
    try {
      const result = await removeVolume.mutateAsync({ name: deleteDialog.name, force: false });
      if (result.success) {
        toast.success('卷已删除');
        refetch();
      } else {
        toast.error('删除失败', { description: result.message });
      }
    } catch (error) {
      toast.error('删除失败');
    }
    setDeleteDialog({ open: false, name: '' });
  };

  if (isLoading) {
    return (
      <div className="space-y-4">
        {[1, 2, 3].map((i) => (
          <div key={i} className="h-16 bg-muted animate-pulse rounded-lg" />
        ))}
      </div>
    );
  }

  return (
    <>
      <div className="flex items-center justify-between mb-4">
        <h3 className="text-lg font-medium">Docker 卷</h3>
        <Button onClick={() => setCreateDialogOpen(true)}>
          <Plus className="h-4 w-4 mr-2" />
          创建卷
        </Button>
      </div>

      {!volumes || volumes.length === 0 ? (
        <div className="text-center py-12 text-muted-foreground">
          <HardDrive className="h-12 w-12 mx-auto mb-4 opacity-50" />
          暂无卷
        </div>
      ) : (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>名称</TableHead>
              <TableHead>驱动</TableHead>
              <TableHead>挂载点</TableHead>
              <TableHead>大小</TableHead>
              <TableHead>状态</TableHead>
              <TableHead>创建时间</TableHead>
              <TableHead className="text-right">操作</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {volumes.map((volume) => (
              <TableRow key={volume.name}>
                <TableCell>
                  <div className="font-medium">{volume.name}</div>
                </TableCell>
                <TableCell>
                  <Badge variant="outline">{volume.driver}</Badge>
                </TableCell>
                <TableCell>
                  <div className="text-sm text-muted-foreground font-mono max-w-[200px] truncate" title={volume.mountpoint}>
                    {volume.mountpoint || '-'}
                  </div>
                </TableCell>
                <TableCell>{formatBytes(volume.size)}</TableCell>
                <TableCell>
                  <Badge variant={volume.inUse ? 'default' : 'secondary'}>
                    {volume.inUse ? '使用中' : '未使用'}
                  </Badge>
                </TableCell>
                <TableCell className="text-sm text-muted-foreground">
                  {formatDate(volume.created)}
                </TableCell>
                <TableCell className="text-right">
                  <Button
                    variant="ghost"
                    size="icon"
                    onClick={() => setDeleteDialog({ open: true, name: volume.name })}
                    title="删除"
                    className="text-destructive hover:text-destructive"
                    disabled={volume.inUse}
                  >
                    <Trash2 className="h-4 w-4" />
                  </Button>
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}

      <CreateVolumeDialog
        open={createDialogOpen}
        onOpenChange={setCreateDialogOpen}
        onSuccess={() => refetch()}
      />

      <AlertDialog
        open={deleteDialog.open}
        onOpenChange={(open) => setDeleteDialog({ ...deleteDialog, open })}
      >
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>确认删除卷</AlertDialogTitle>
            <AlertDialogDescription>
              确定要删除卷 &ldquo;{deleteDialog.name}&rdquo; 吗？此操作不可撤销，卷中的数据将被永久删除。
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>取消</AlertDialogCancel>
            <AlertDialogAction
              onClick={handleDelete}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
              disabled={removeVolume.isPending}
            >
              {removeVolume.isPending && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
              删除
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}
