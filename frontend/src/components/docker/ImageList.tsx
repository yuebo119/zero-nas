'use client';

// 镜像列表组件

import { useState } from 'react';
import { Trash2 } from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table';
import {
  AlertDialog, AlertDialogAction, AlertDialogCancel, AlertDialogContent,
  AlertDialogDescription, AlertDialogFooter, AlertDialogHeader, AlertDialogTitle,
} from '@/components/ui/alert-dialog';
import { Pagination } from '@/components/common';
import type { DockerImage } from '@/types/docker';

// Docker 数据源（守护进程）本身不支持分页，列表为全量拉取后的客户端分页
const PAGE_SIZE = 20;

interface ImageListProps {
  images: DockerImage[];
  isLoading: boolean;
  onRemove: (id: string, force: boolean) => void;
}

// 格式化字节大小
function formatBytes(bytes: number): string {
  if (bytes === 0) return '0 B';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return `${parseFloat((bytes / Math.pow(k, i)).toFixed(1))} ${sizes[i]}`;
}

// 格式化日期
function formatDate(dateStr: string): string {
  const date = new Date(dateStr);
  return date.toLocaleDateString('zh-CN', { year: 'numeric', month: '2-digit', day: '2-digit' });
}

export function ImageList({ images, isLoading, onRemove }: ImageListProps) {
  const t = useTranslations('docker');
  const [deleteDialog, setDeleteDialog] = useState<{ open: boolean; id: string; name: string }>({ open: false, id: '', name: '' });
  const [page, setPage] = useState(1);

  if (isLoading) {
    return (<div className="space-y-4">{[1, 2, 3].map((i) => (<div key={i} className="h-16 bg-muted animate-pulse rounded-lg" />))}</div>);
  }

  if (images.length === 0) {
    return <div className="text-center py-12 text-muted-foreground">{t('image.noImages')}</div>;
  }

  const totalPages = Math.ceil(images.length / PAGE_SIZE);
  const pagedImages = images.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE);

  return (
    <>
      <Table>
        <TableHeader><TableRow>
          <TableHead>{t('image.name')}</TableHead><TableHead>{t('image.id')}</TableHead>
          <TableHead>{t('image.size')}</TableHead><TableHead>{t('image.createdAt')}</TableHead>
          <TableHead>{t('image.containerCount')}</TableHead><TableHead className="text-right">{t('image.operations')}</TableHead>
        </TableRow></TableHeader>
        <TableBody>
          {pagedImages.map((image) => (
            <TableRow key={image.id}>
              <TableCell>
                <div className="space-y-1">
                  {image.repoTags.map((tag, idx) => (<Badge key={idx} variant="outline" className="mr-1">{tag}</Badge>))}
                </div>
              </TableCell>
              <TableCell><code className="text-xs bg-muted px-1 py-0.5 rounded">{image.id}</code></TableCell>
              <TableCell>{formatBytes(image.size)}</TableCell>
              <TableCell>{formatDate(image.created)}</TableCell>
              <TableCell>{image.containers > 0 ? <Badge>{image.containers}</Badge> : <span className="text-muted-foreground">0</span>}</TableCell>
              <TableCell className="text-right">
                <Button variant="ghost" size="icon" onClick={() => setDeleteDialog({ open: true, id: image.id, name: image.repoTags[0] || image.id })} title={t('actions.delete')} className="text-destructive hover:text-destructive" disabled={image.containers > 0}><Trash2 className="h-4 w-4" /></Button>
              </TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
      {totalPages > 1 && (
        <Pagination
          page={page}
          totalPages={totalPages}
          total={images.length}
          onPageChange={setPage}
        />
      )}
      <AlertDialog open={deleteDialog.open} onOpenChange={(open) => setDeleteDialog({ ...deleteDialog, open })}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('image.confirmDelete')}</AlertDialogTitle>
            <AlertDialogDescription>{t('image.confirmDeleteDesc', { name: deleteDialog.name })}</AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>{t('actions.cancel')}</AlertDialogCancel>
            <AlertDialogAction onClick={() => { onRemove(deleteDialog.id, false); setDeleteDialog({ open: false, id: '', name: '' }); }} className="bg-destructive text-destructive-foreground hover:bg-destructive/90">{t('actions.delete')}</AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}