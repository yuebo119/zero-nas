'use client';

// 恢复对话框组件

import { useState, useEffect } from 'react';
import { Loader2, CheckCircle, XCircle } from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Progress } from '@/components/ui/progress';
import { Switch } from '@/components/ui/switch';
import {
  Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle,
} from '@/components/ui/dialog';
import { useRestoreBackup, useRestoreProgress, useCancelRestore } from '@/hooks/useBackup';

interface RestoreDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  backupId: string;
}

export function RestoreDialog({ open, onOpenChange, backupId }: RestoreDialogProps) {
  const t = useTranslations('backup');
  const [targetPath, setTargetPath] = useState('');
  const [overwriteExisting, setOverwriteExisting] = useState(false);
  const [taskId, setTaskId] = useState<string | null>(null);

  const restoreBackup = useRestoreBackup();
  const cancelRestore = useCancelRestore();
  const { data: progress } = useRestoreProgress(taskId ?? '', !!taskId);

  useEffect(() => { if (!open) { setTaskId(null); setTargetPath(''); setOverwriteExisting(false); } }, [open]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    const result = await restoreBackup.mutateAsync({ backupId, targetPath: targetPath || undefined, overwriteExisting });
    setTaskId(result.taskId);
  };

  const isRestoring = taskId && progress?.status === 'Running';
  const isCompleted = progress?.status === 'Completed';
  const isFailed = progress?.status === 'Failed';

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{t('restore.title')}</DialogTitle>
          <DialogDescription>{t('restore.description')}</DialogDescription>
        </DialogHeader>
        {!taskId ? (
          <form onSubmit={handleSubmit}>
            <div className="space-y-4 py-4">
              <div className="space-y-2">
                <Label htmlFor="targetPath">{t('restore.targetPath')}</Label>
                <Input id="targetPath" placeholder={t('restore.targetPathPlaceholder')} value={targetPath} onChange={(e) => setTargetPath(e.target.value)} disabled={restoreBackup.isPending} />
              </div>
              <div className="flex items-center justify-between">
                <Label htmlFor="overwrite">{t('restore.overwriteExisting')}</Label>
                <Switch id="overwrite" checked={overwriteExisting} onCheckedChange={setOverwriteExisting} disabled={restoreBackup.isPending} />
              </div>
            </div>
            <DialogFooter>
              <Button type="button" variant="outline" onClick={() => onOpenChange(false)} disabled={restoreBackup.isPending}>{t('actions.cancel')}</Button>
              <Button type="submit" disabled={restoreBackup.isPending}>
                {restoreBackup.isPending ? (<><Loader2 className="h-4 w-4 mr-2 animate-spin" />{t('restore.starting')}</>) : t('restore.startRestore')}
              </Button>
            </DialogFooter>
          </form>
        ) : (
          <div className="space-y-4 py-4">
            {isRestoring && (
              <>
                <div className="space-y-2">
                  <div className="flex justify-between text-sm"><span>{t('restore.progress')}</span><span>{progress?.progress.toFixed(1)}%</span></div>
                  <Progress value={progress?.progress ?? 0} />
                </div>
                <div className="text-sm text-muted-foreground">
                  <p>{t('restore.processed', { processed: progress?.processedFiles, total: progress?.totalFiles })}</p>
                  {progress?.currentFile && <p className="truncate">{t('restore.currentFile', { file: progress.currentFile })}</p>}
                </div>
                <DialogFooter><Button variant="outline" onClick={() => taskId && cancelRestore.mutate(taskId)}>{t('restore.cancelRestore')}</Button></DialogFooter>
              </>
            )}
            {isCompleted && (
              <div className="text-center py-4">
                <CheckCircle className="h-12 w-12 text-green-500 mx-auto mb-4" />
                <p className="font-medium">{t('restore.completed')}</p>
                <p className="text-sm text-muted-foreground">{t('restore.completedDesc', { count: progress?.processedFiles })}</p>
                <DialogFooter className="mt-4"><Button onClick={() => onOpenChange(false)}>{t('actions.close')}</Button></DialogFooter>
              </div>
            )}
            {isFailed && (
              <div className="text-center py-4">
                <XCircle className="h-12 w-12 text-destructive mx-auto mb-4" />
                <p className="font-medium">{t('restore.failed')}</p>
                <p className="text-sm text-destructive">{progress?.errorMessage}</p>
                <DialogFooter className="mt-4">
                  <Button variant="outline" onClick={() => setTaskId(null)}>{t('actions.retry')}</Button>
                  <Button onClick={() => onOpenChange(false)}>{t('actions.close')}</Button>
                </DialogFooter>
              </div>
            )}
          </div>
        )}
      </DialogContent>
    </Dialog>
  );
}