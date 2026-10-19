'use client';

// 卷列表组件

import { useState } from 'react';
import { Plus, Trash2, HardDrive, Loader2, Info } from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table';
import {
  AlertDialog, AlertDialogAction, AlertDialogCancel, AlertDialogContent,
  AlertDialogDescription, AlertDialogFooter, AlertDialogHeader, AlertDialogTitle,
} from '@/components/ui/alert-dialog';
import { useVolumes, useRemoveVolume } from '@/hooks/useDocker';
import { toast } from 'sonner';
import { CreateVolumeDialog } from './CreateVolumeDialog';
import { VolumeDetailDialog } from './VolumeDetailDialog';
import { Pagination } from '@/components/common';
import type { DockerVolume } from '@/types/docker';

// Docker 数据源（守护进程）本身不支持分页，列表为全量拉取后的客户端分页
const PAGE_SIZE = 20;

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
  return date.toLocaleString('zh-CN', { year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit' });
}

export function VolumeList() {
  const t = useTranslations('docker');
  const { data: volumes, isLoading, refetch } = useVolumes();
  const removeVolume = useRemoveVolume();
  const [createDialogOpen, setCreateDialogOpen] = useState(false);
  const [detailName, setDetailName] = useState<string | null>(null);
  const [deleteDialog, setDeleteDialog] = useState<{ open: boolean; name: string }>({ open: false, name: '' });
  const [page, setPage] = useState(1);

  const handleDelete = async () => {
    try {
      const result = await removeVolume.mutateAsync({ name: deleteDialog.name, force: false });
      if (result.success) { toast.success(t('volume.deleted')); refetch(); }
      else { toast.error(t('volume.deleteFailed'), { description: result.message }); }
    } catch { toast.error(t('volume.deleteFailed')); }
    setDeleteDialog({ open: false, name: '' });
  };

  if (isLoading) {
    return (<div className="space-y-4">{[1, 2, 3].map((i) => (<div key={i} className="h-16 bg-muted animate-pulse rounded-lg" />))}</div>);
  }

  const volumeList = volumes ?? [];
  const totalPages = Math.ceil(volumeList.length / PAGE_SIZE);
  const pagedVolumes = volumeList.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE);

  return (
    <>
      <div className="flex items-center justify-between mb-4">
        <h3 className="text-lg font-medium">{t('volume.title')}</h3>
        <Button onClick={() => setCreateDialogOpen(true)}><Plus className="h-4 w-4 mr-2" />{t('actions.createVolume')}</Button>
      </div>
      {!volumes || volumes.length === 0 ? (
        <div className="text-center py-12 text-muted-foreground"><HardDrive className="h-12 w-12 mx-auto mb-4 opacity-50" />{t('volume.noVolumes')}</div>
      ) : (
        <Table>
          <TableHeader><TableRow>
            <TableHead>{t('volume.name')}</TableHead><TableHead>{t('volume.driver')}</TableHead>
            <TableHead>{t('volume.mountpoint')}</TableHead><TableHead>{t('volume.size')}</TableHead>
            <TableHead>{t('volume.status')}</TableHead><TableHead>{t('volume.createdAt')}</TableHead>
            <TableHead className="text-right">{t('volume.operations')}</TableHead>
          </TableRow></TableHeader>
          <TableBody>
            {pagedVolumes.map((volume) => (
              <TableRow key={volume.name}>
                <TableCell><div className="font-medium">{volume.name}</div></TableCell>
                <TableCell><Badge variant="outline">{volume.driver}</Badge></TableCell>
                <TableCell><div className="text-sm text-muted-foreground font-mono max-w-[200px] truncate" title={volume.mountpoint}>{volume.mountpoint || '-'}</div></TableCell>
                <TableCell>{formatBytes(volume.size)}</TableCell>
                <TableCell><Badge variant={volume.inUse ? 'default' : 'secondary'}>{volume.inUse ? t('volume.inUse') : t('volume.notInUse')}</Badge></TableCell>
                <TableCell className="text-sm text-muted-foreground">{formatDate(volume.created)}</TableCell>
                <TableCell className="text-right">
                  <div className="flex items-center justify-end gap-1">
                    <Button variant="ghost" size="icon" onClick={() => setDetailName(volume.name)} title={t('actions.detail')}>
                      <Info className="h-4 w-4" />
                    </Button>
                    <Button variant="ghost" size="icon" onClick={() => setDeleteDialog({ open: true, name: volume.name })} title={t('actions.delete')} className="text-destructive hover:text-destructive" disabled={volume.inUse}><Trash2 className="h-4 w-4" /></Button>
                  </div>
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
      {totalPages > 1 && (
        <Pagination
          page={page}
          totalPages={totalPages}
          total={volumeList.length}
          onPageChange={setPage}
        />
      )}
      <CreateVolumeDialog open={createDialogOpen} onOpenChange={setCreateDialogOpen} onSuccess={() => refetch()} />
      <VolumeDetailDialog volumeName={detailName} open={detailName !== null} onOpenChange={(open) => { if (!open) setDetailName(null); }} />
      <AlertDialog open={deleteDialog.open} onOpenChange={(open) => setDeleteDialog({ ...deleteDialog, open })}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('volume.confirmDelete')}</AlertDialogTitle>
            <AlertDialogDescription>{t('volume.confirmDeleteDesc', { name: deleteDialog.name })}</AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>{t('actions.cancel')}</AlertDialogCancel>
            <AlertDialogAction onClick={handleDelete} className="bg-destructive text-destructive-foreground hover:bg-destructive/90" disabled={removeVolume.isPending}>
              {removeVolume.isPending && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}{t('actions.delete')}
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}