'use client';

// 备份历史列表组件

import { useState, Fragment } from 'react';
import { RotateCcw, Trash2, FileArchive, ChevronDown, ChevronRight } from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table';
import {
  AlertDialog, AlertDialogAction, AlertDialogCancel, AlertDialogContent,
  AlertDialogDescription, AlertDialogFooter, AlertDialogHeader, AlertDialogTitle,
} from '@/components/ui/alert-dialog';
import { ExecutionTimeline } from './ExecutionTimeline';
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

export function BackupHistoryList({ history, isLoading, onRestore, onDelete }: BackupHistoryListProps) {
  const t = useTranslations('backup');
  const [deleteDialog, setDeleteDialog] = useState<{ open: boolean; id: string; planName: string }>({ open: false, id: '', planName: '' });
  const [logsOf, setLogsOf] = useState<string | null>(null);

  // 格式化持续时间
  function formatDuration(start: string, end: string | null): string {
    if (!end) return t('status.inProgress');
    const seconds = Math.floor((new Date(end).getTime() - new Date(start).getTime()) / 1000);
    if (seconds < 60) return t('history.durationSeconds', { count: seconds });
    if (seconds < 3600) return t('history.durationMinutes', { min: Math.floor(seconds / 60), sec: seconds % 60 });
    return t('history.durationHours', { hour: Math.floor(seconds / 3600), min: Math.floor((seconds % 3600) / 60) });
  }

  // 获取状态徽章
  function getStatusBadge(status: BackupStatus) {
    switch (status) {
      case 'Running': return <Badge className="bg-blue-500">{t('status.running')}</Badge>;
      case 'Completed': return <Badge className="bg-green-500">{t('status.completed')}</Badge>;
      case 'Failed': return <Badge variant="destructive">{t('status.failed')}</Badge>;
      case 'Cancelled': return <Badge variant="secondary">{t('status.cancelled')}</Badge>;
      case 'Pending': default: return <Badge variant="outline">{t('status.pending')}</Badge>;
    }
  }

  if (isLoading) {
    return (<div className="space-y-4">{[1, 2, 3].map((i) => (<div key={i} className="h-16 bg-muted animate-pulse rounded-lg" />))}</div>);
  }

  if (history.length === 0) {
    return (<div className="text-center py-12 text-muted-foreground"><FileArchive className="h-12 w-12 mx-auto mb-4 opacity-50" /><p>{t('history.noHistory')}</p></div>);
  }

  return (
    <>
      <Table>
        <TableHeader><TableRow>
          <TableHead>{t('history.planName')}</TableHead><TableHead>{t('history.type')}</TableHead>
          <TableHead>{t('history.startTime')}</TableHead><TableHead>{t('history.duration')}</TableHead>
          <TableHead>{t('history.size')}</TableHead><TableHead>{t('history.fileCount')}</TableHead>
          <TableHead>{t('history.status')}</TableHead><TableHead className="text-right">{t('history.operations')}</TableHead>
        </TableRow></TableHeader>
        <TableBody>
          {history.map((item) => (
            <Fragment key={item.id}>
              <TableRow>
                <TableCell className="font-medium">{item.planName}</TableCell>
                <TableCell><Badge variant="outline">{item.type === 'Full' ? t('plan.full') : t('plan.incremental')}</Badge></TableCell>
                <TableCell>{formatDate(item.startTime)}</TableCell>
                <TableCell>{formatDuration(item.startTime, item.endTime)}</TableCell>
                <TableCell>{formatBytes(item.totalSize)}</TableCell>
                <TableCell>{item.fileCount.toLocaleString()}</TableCell>
                <TableCell>
                  {getStatusBadge(item.status)}
                  {item.errorMessage && (<p className="text-xs text-destructive mt-1 truncate max-w-[150px]" title={item.errorMessage}>{item.errorMessage}</p>)}
                </TableCell>
                <TableCell className="text-right">
                  <div className="flex items-center justify-end gap-1">
                    <Button
                      variant="ghost"
                      size="icon"
                      onClick={() => setLogsOf(logsOf === item.id ? null : item.id)}
                      title={t('history.viewLogs')}
                      aria-expanded={logsOf === item.id}
                    >
                      {logsOf === item.id ? <ChevronDown className="h-4 w-4" /> : <ChevronRight className="h-4 w-4" />}
                    </Button>
                    {item.status === 'Completed' && (<Button variant="ghost" size="icon" onClick={() => onRestore(item.id)} title={t('actions.restore')}><RotateCcw className="h-4 w-4" /></Button>)}
                    <Button variant="ghost" size="icon" onClick={() => setDeleteDialog({ open: true, id: item.id, planName: item.planName })} title={t('actions.delete')} className="text-destructive hover:text-destructive"><Trash2 className="h-4 w-4" /></Button>
                  </div>
                </TableCell>
              </TableRow>
              {logsOf === item.id && (
                <TableRow>
                  <TableCell colSpan={8} className="bg-muted/30 p-4">
                    <ExecutionTimeline
                      taskId={item.id}
                      taskType="backup"
                      showHeader
                      autoRefresh={item.status === 'Running'}
                    />
                  </TableCell>
                </TableRow>
              )}
            </Fragment>
          ))}
        </TableBody>
      </Table>
      <AlertDialog open={deleteDialog.open} onOpenChange={(open) => setDeleteDialog({ ...deleteDialog, open })}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('history.confirmDelete')}</AlertDialogTitle>
            <AlertDialogDescription>{t('history.confirmDeleteDesc')}</AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>{t('actions.cancel')}</AlertDialogCancel>
            <AlertDialogAction onClick={() => { onDelete(deleteDialog.id, false); setDeleteDialog({ open: false, id: '', planName: '' }); }}>{t('history.deleteRecordOnly')}</AlertDialogAction>
            <AlertDialogAction onClick={() => { onDelete(deleteDialog.id, true); setDeleteDialog({ open: false, id: '', planName: '' }); }} className="bg-destructive text-destructive-foreground hover:bg-destructive/90">{t('history.deleteRecordAndFiles')}</AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}