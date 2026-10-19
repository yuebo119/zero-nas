'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import {
  useSnapshots,
  useCreateSnapshot,
  useLockSnapshot,
  useUnlockSnapshot,
  useRestoreSnapshot,
  useDeleteSnapshot,
  type Snapshot,
} from '@/hooks/useSnapshots';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Card, CardContent } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Camera, Lock, Unlock, RotateCcw, Trash2, Loader2, Plus, ShieldCheck, FolderTree } from 'lucide-react';
import { SnapshotFilesDialog } from './SnapshotFilesDialog';

function formatBytes(bytes: number): string {
  if (bytes <= 0) return '0 B';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return `${parseFloat((bytes / Math.pow(k, i)).toFixed(1))} ${sizes[i]}`;
}

/**
 * 目录快照面板
 * 创建（硬链接，跨卷自动回退复制）、WORM 锁定/解锁、恢复到源目录、删除
 */
export function SnapshotPanel() {
  const t = useTranslations('storage.snapshots');
  const tc = useTranslations('common.actions');
  const { data, isLoading } = useSnapshots();
  const createSnapshot = useCreateSnapshot();
  const lockSnapshot = useLockSnapshot();
  const unlockSnapshot = useUnlockSnapshot();
  const restoreSnapshot = useRestoreSnapshot();
  const deleteSnapshot = useDeleteSnapshot();

  const [createOpen, setCreateOpen] = useState(false);
  const [sourcePath, setSourcePath] = useState('');
  const [name, setName] = useState('');
  const [retentionDays, setRetentionDays] = useState(7);
  const [lockDays, setLockDays] = useState<number | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [confirmDelete, setConfirmDelete] = useState<Snapshot | null>(null);
  const [confirmRestore, setConfirmRestore] = useState<Snapshot | null>(null);
  const [restoreTargetPath, setRestoreTargetPath] = useState('');
  const [filesOf, setFilesOf] = useState<Snapshot | null>(null);

  const snapshots = data?.items ?? [];

  const handleCreate = async () => {
    setError(null);
    try {
      await createSnapshot.mutateAsync({
        sourcePath: sourcePath.trim(),
        name: name.trim() || undefined,
        retentionDays,
        lockDays: lockDays ?? undefined,
      });
      setSourcePath('');
      setName('');
      setCreateOpen(false);
    } catch (err) {
      setError(err instanceof Error ? err.message : t('createFailed'));
    }
  };

  const handleRestore = async () => {
    if (!confirmRestore) return;
    try {
      await restoreSnapshot.mutateAsync({
        id: confirmRestore.id,
        targetPath: restoreTargetPath.trim() || undefined,
      });
      setConfirmRestore(null);
      setRestoreTargetPath('');
    } catch {
      // 失败态由 button disabled + 列表不刷新体现
    }
  };

  return (
    <div className="space-y-4">
      <div className="flex items-center justify-between">
        <div>
          <p className="text-sm text-muted-foreground">{t('description')}</p>
          <p className="text-xs text-muted-foreground mt-1">{t('protectionNote')}</p>
        </div>
        <Button size="sm" onClick={() => setCreateOpen(true)}>
          <Plus className="h-4 w-4 mr-1" />
          {t('create')}
        </Button>
      </div>

      {isLoading ? (
        <div className="flex items-center justify-center py-16">
          <Loader2 className="h-8 w-8 animate-spin text-muted-foreground" />
        </div>
      ) : snapshots.length === 0 ? (
        <div className="flex flex-col items-center justify-center py-16 text-muted-foreground">
          <Camera className="h-12 w-12 mb-3 opacity-50" />
          <p className="text-sm">{t('empty')}</p>
        </div>
      ) : (
        <div className="space-y-3">
          {snapshots.map((snapshot) => (
            <Card key={snapshot.id}>
              <CardContent className="p-4">
                <div className="flex items-start justify-between gap-4">
                  <div className="flex-1 min-w-0">
                    <div className="flex items-center gap-2 flex-wrap">
                      <p className="text-sm font-medium truncate">{snapshot.name}</p>
                      <Badge variant="outline" className="text-xs">
                        {snapshot.storageMode === 'HardLink' ? t('modeHardLink') : t('modeCopy')}
                      </Badge>
                      {snapshot.isLocked && (
                        <Badge className="text-xs bg-amber-500/15 text-amber-700 dark:text-amber-400">
                          <ShieldCheck className="h-3 w-3 mr-0.5" />
                          {snapshot.lockedUntil
                            ? t('lockedUntil', { date: new Date(snapshot.lockedUntil).toLocaleDateString() })
                            : t('lockedForever')}
                        </Badge>
                      )}
                    </div>
                    <p className="text-xs text-muted-foreground mt-1 truncate" title={snapshot.sourcePath}>
                      {snapshot.sourcePath}
                    </p>
                    <p className="text-xs text-muted-foreground mt-0.5">
                      {t('meta', {
                        count: snapshot.fileCount,
                        size: formatBytes(snapshot.totalSize),
                        date: new Date(snapshot.createdAt).toLocaleString(),
                      })}
                    </p>
                  </div>

                  <div className="flex items-center gap-1 shrink-0">
                    <Button
                      variant="ghost"
                      size="sm"
                      className="h-8 w-8 p-0"
                      onClick={() => setFilesOf(snapshot)}
                      title={t('viewFiles')}
                    >
                      <FolderTree className="h-4 w-4" />
                    </Button>
                    <Button
                      variant="ghost"
                      size="sm"
                      className="h-8 w-8 p-0"
                      onClick={() => { setRestoreTargetPath(''); setConfirmRestore(snapshot); }}
                      disabled={restoreSnapshot.isPending}
                      title={t('restore')}
                    >
                      <RotateCcw className="h-4 w-4" />
                    </Button>
                    {snapshot.isLocked ? (
                      <Button
                        variant="ghost"
                        size="sm"
                        className="h-8 w-8 p-0"
                        onClick={() => unlockSnapshot.mutate(snapshot.id)}
                        disabled={unlockSnapshot.isPending}
                        title={t('unlock')}
                      >
                        <Unlock className="h-4 w-4" />
                      </Button>
                    ) : (
                      <Button
                        variant="ghost"
                        size="sm"
                        className="h-8 w-8 p-0"
                        onClick={() => lockSnapshot.mutate({ id: snapshot.id, lockDays: null })}
                        disabled={lockSnapshot.isPending}
                        title={t('lock')}
                      >
                        <Lock className="h-4 w-4" />
                      </Button>
                    )}
                    <Button
                      variant="ghost"
                      size="sm"
                      className="h-8 w-8 p-0 hover:text-destructive"
                      onClick={() => setConfirmDelete(snapshot)}
                      disabled={deleteSnapshot.isPending}
                      title={tc('delete')}
                    >
                      <Trash2 className="h-4 w-4" />
                    </Button>
                  </div>
                </div>
              </CardContent>
            </Card>
          ))}
        </div>
      )}

      {/* 快照文件浏览 */}
      <SnapshotFilesDialog
        open={!!filesOf}
        onOpenChange={(open) => !open && setFilesOf(null)}
        snapshotId={filesOf?.id ?? null}
        snapshotName={filesOf?.name}
      />

      {/* 创建快照对话框 */}
      <Dialog open={createOpen} onOpenChange={setCreateOpen}>
        <DialogContent className="sm:max-w-lg">
          <DialogHeader>
            <DialogTitle>{t('createTitle')}</DialogTitle>
            <DialogDescription>{t('createDescription')}</DialogDescription>
          </DialogHeader>

          <div className="space-y-3">
            <div>
              <label className="text-sm font-medium">{t('sourcePath')}</label>
              <Input
                value={sourcePath}
                onChange={(e) => setSourcePath(e.target.value)}
                placeholder="/data/photos"
              />
            </div>
            <div>
              <label className="text-sm font-medium">{t('name')}</label>
              <Input value={name} onChange={(e) => setName(e.target.value)} placeholder={t('namePlaceholder')} />
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="text-sm font-medium">{t('retentionDays')}</label>
                <Input
                  type="number"
                  min={1}
                  max={3650}
                  value={retentionDays}
                  onChange={(e) => setRetentionDays(Number(e.target.value) || 7)}
                />
              </div>
              <div>
                <label className="text-sm font-medium">{t('lockDays')}</label>
                <Input
                  type="number"
                  min={1}
                  placeholder={t('lockDaysPlaceholder')}
                  onChange={(e) => setLockDays(e.target.value ? Number(e.target.value) : null)}
                />
              </div>
            </div>
            {error && <p className="text-sm text-destructive">{error}</p>}
          </div>

          <DialogFooter>
            <Button variant="outline" onClick={() => setCreateOpen(false)}>
              {tc('cancel')}
            </Button>
            <Button onClick={handleCreate} disabled={!sourcePath.trim() || createSnapshot.isPending}>
              {createSnapshot.isPending && <Loader2 className="h-4 w-4 mr-1 animate-spin" />}
              {t('create')}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* 删除确认 */}
      <Dialog open={!!confirmDelete} onOpenChange={(open) => !open && setConfirmDelete(null)}>
        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle>{t('deleteTitle')}</DialogTitle>
            <DialogDescription>
              {confirmDelete?.isLocked ? t('deleteLockedWarning') : t('deleteDescription')}
            </DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <Button variant="outline" onClick={() => setConfirmDelete(null)}>
              {tc('cancel')}
            </Button>
            <Button
              variant="destructive"
              disabled={confirmDelete?.isLocked || deleteSnapshot.isPending}
              onClick={async () => {
                if (!confirmDelete) return;
                await deleteSnapshot.mutateAsync(confirmDelete.id);
                setConfirmDelete(null);
              }}
            >
              {tc('delete')}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* 恢复确认（可选自定义目标路径，留空恢复到原位置） */}
      <Dialog open={!!confirmRestore} onOpenChange={(open) => !open && setConfirmRestore(null)}>
        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle>{t('restoreTitle')}</DialogTitle>
            <DialogDescription>
              {t('restoreDescription', { name: confirmRestore?.name ?? confirmRestore?.sourcePath ?? '' })}
            </DialogDescription>
          </DialogHeader>
          <div className="space-y-2 py-2">
            <Label htmlFor="snapshot-restore-target">{t('restoreTargetPath')}</Label>
            <Input
              id="snapshot-restore-target"
              value={restoreTargetPath}
              onChange={(e) => setRestoreTargetPath(e.target.value)}
              placeholder={t('restoreTargetPathPlaceholder')}
              disabled={restoreSnapshot.isPending}
            />
            <p className="text-xs text-muted-foreground">{t('restoreOriginalHint')}</p>
          </div>
          <DialogFooter>
            <Button variant="outline" onClick={() => setConfirmRestore(null)}>
              {tc('cancel')}
            </Button>
            <Button onClick={handleRestore} disabled={restoreSnapshot.isPending}>
              {restoreSnapshot.isPending && <Loader2 className="h-4 w-4 mr-1 animate-spin" />}
              {t('restore')}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}
