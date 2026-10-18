'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import {
  useTorrentTasks,
  useAddMagnet,
  useAddTorrentFile,
  usePauseTorrent,
  useResumeTorrent,
  useRemoveTorrent,
  type TorrentTask,
} from '@/hooks/useTorrents';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Card, CardContent } from '@/components/ui/card';
import { Progress } from '@/components/ui/progress';
import { Badge } from '@/components/ui/badge';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Download, Pause, Play, Plus, Trash2, Loader2, Magnet } from 'lucide-react';

function formatBytes(bytes: number): string {
  if (bytes <= 0) return '0 B';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return `${parseFloat((bytes / Math.pow(k, i)).toFixed(1))} ${sizes[i]}`;
}

function formatSpeed(bytesPerSecond: number): string {
  return `${formatBytes(bytesPerSecond)}/s`;
}

/**
 * BT/PT 下载任务面板
 * 磁力链接 / 种子文件添加、暂停恢复、移除（可选删数据）
 */
export function TorrentTaskPanel() {
  const t = useTranslations('download.torrent');
  const { data: tasks, isLoading } = useTorrentTasks();
  const addMagnet = useAddMagnet();
  const addFile = useAddTorrentFile();
  const pause = usePauseTorrent();
  const resume = useResumeTorrent();
  const remove = useRemoveTorrent();

  const [addOpen, setAddOpen] = useState(false);
  const [magnetLink, setMagnetLink] = useState('');
  const [torrentPath, setTorrentPath] = useState('');
  const [mode, setMode] = useState<'magnet' | 'file'>('magnet');
  const [error, setError] = useState<string | null>(null);

  const handleAdd = async () => {
    setError(null);
    try {
      if (mode === 'magnet') {
        const link = magnetLink.trim();
        if (!link) return;
        await addMagnet.mutateAsync(link);
        setMagnetLink('');
      } else {
        const path = torrentPath.trim();
        if (!path) return;
        await addFile.mutateAsync(path);
        setTorrentPath('');
      }
      setAddOpen(false);
    } catch (err) {
      setError(err instanceof Error ? err.message : t('addFailed'));
    }
  };

  const isActive = (task: TorrentTask) =>
    !task.state.toLowerCase().includes('stopped') && task.progress < 1;

  return (
    <div className="space-y-4">
      <div className="flex items-center justify-between">
        <p className="text-sm text-muted-foreground">
          {t('description', { count: tasks?.length ?? 0 })}
        </p>
        <Button size="sm" onClick={() => setAddOpen(true)}>
          <Plus className="h-4 w-4 mr-1" />
          {t('add')}
        </Button>
      </div>

      {isLoading ? (
        <div className="flex items-center justify-center py-16">
          <Loader2 className="h-8 w-8 animate-spin text-muted-foreground" />
        </div>
      ) : !tasks || tasks.length === 0 ? (
        <div className="flex flex-col items-center justify-center py-16 text-muted-foreground">
          <Magnet className="h-12 w-12 mb-3 opacity-50" />
          <p className="text-sm">{t('empty')}</p>
        </div>
      ) : (
        <div className="space-y-3">
          {tasks.map((task) => (
            <Card key={task.taskId}>
              <CardContent className="p-4">
                <div className="flex items-start justify-between gap-4">
                  <div className="flex-1 min-w-0">
                    <div className="flex items-center gap-2">
                      <p className="text-sm font-medium truncate">{task.name}</p>
                      <Badge variant={isActive(task) ? 'default' : 'secondary'} className="text-xs">
                        {task.state}
                      </Badge>
                    </div>

                    <div className="mt-2 space-y-1">
                      <Progress value={task.progress * 100} className="h-1.5" />
                      <div className="flex justify-between text-xs text-muted-foreground">
                        <span>
                          {(task.progress * 100).toFixed(1)}% · {formatBytes(task.downloadedSize)} / {formatBytes(task.totalSize)}
                        </span>
                        <span>
                          ↓ {formatSpeed(task.downloadSpeed)} ↑ {formatSpeed(task.uploadSpeed)}
                        </span>
                      </div>
                    </div>
                  </div>

                  <div className="flex items-center gap-1">
                    {isActive(task) ? (
                      <Button
                        variant="ghost"
                        size="sm"
                        className="h-8 w-8 p-0"
                        onClick={() => pause.mutate(task.taskId)}
                        disabled={pause.isPending}
                        title={t('pause')}
                      >
                        <Pause className="h-4 w-4" />
                      </Button>
                    ) : (
                      <Button
                        variant="ghost"
                        size="sm"
                        className="h-8 w-8 p-0"
                        onClick={() => resume.mutate(task.taskId)}
                        disabled={resume.isPending}
                        title={t('resume')}
                      >
                        <Play className="h-4 w-4" />
                      </Button>
                    )}
                    <Button
                      variant="ghost"
                      size="sm"
                      className="h-8 w-8 p-0 hover:text-destructive"
                      onClick={() => remove.mutate({ taskId: task.taskId, deleteData: false })}
                      disabled={remove.isPending}
                      title={t('remove')}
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

      <Dialog open={addOpen} onOpenChange={setAddOpen}>
        <DialogContent className="sm:max-w-lg">
          <DialogHeader>
            <DialogTitle>{t('addTitle')}</DialogTitle>
            <DialogDescription>{t('addDescription')}</DialogDescription>
          </DialogHeader>

          <div className="flex gap-2">
            <Button
              variant={mode === 'magnet' ? 'default' : 'outline'}
              size="sm"
              onClick={() => setMode('magnet')}
            >
              {t('magnet')}
            </Button>
            <Button
              variant={mode === 'file' ? 'default' : 'outline'}
              size="sm"
              onClick={() => setMode('file')}
            >
              {t('torrentFile')}
            </Button>
          </div>

          {mode === 'magnet' ? (
            <Input
              value={magnetLink}
              onChange={(e) => setMagnetLink(e.target.value)}
              placeholder="magnet:?xt=urn:btih:..."
            />
          ) : (
            <Input
              value={torrentPath}
              onChange={(e) => setTorrentPath(e.target.value)}
              placeholder={t('filePathPlaceholder')}
            />
          )}

          {error && <p className="text-sm text-destructive">{error}</p>}

          <DialogFooter>
            <Button variant="outline" onClick={() => setAddOpen(false)}>
              {t('cancel')}
            </Button>
            <Button
              onClick={handleAdd}
              disabled={
                addMagnet.isPending ||
                addFile.isPending ||
                (mode === 'magnet' ? !magnetLink.trim() : !torrentPath.trim())
              }
            >
              {(addMagnet.isPending || addFile.isPending) && (
                <Loader2 className="h-4 w-4 mr-1 animate-spin" />
              )}
              {t('add')}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}
