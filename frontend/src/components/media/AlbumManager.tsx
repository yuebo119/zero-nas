'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import { useAlbums, useCreateAlbum } from '@/hooks/useMedia';
import { api } from '@/lib/api';
import { useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { FolderHeart, Plus, Trash2, ImageOff, Loader2 } from 'lucide-react';
import { cn } from '@/lib/utils';

/**
 * 相册管理组件
 * 列表 + 创建 + 删除（删除仅移除相册记录，不删照片文件）
 */
export function AlbumManager() {
  const t = useTranslations('media.albums');
  const queryClient = useQueryClient();
  const { data: albums, isLoading } = useAlbums();
  const createAlbum = useCreateAlbum();

  const [createOpen, setCreateOpen] = useState(false);
  const [newName, setNewName] = useState('');
  const [deletingId, setDeletingId] = useState<string | null>(null);

  const handleCreate = async () => {
    const name = newName.trim();
    if (!name) return;
    try {
      await createAlbum.mutateAsync({ name });
      setNewName('');
      setCreateOpen(false);
    } catch {
      // 错误由 mutation 状态呈现，创建对话框保持打开
    }
  };

  const handleDelete = async (id: string) => {
    setDeletingId(id);
    try {
      await api.delete(`/media/albums/${id}`);
      queryClient.invalidateQueries({ queryKey: ['albums'] });
    } catch {
      // 删除失败：列表不刷新，按钮状态由 finally 复位
    } finally {
      setDeletingId(null);
    }
  };

  return (
    <div className="p-4">
      <div className="flex items-center justify-between mb-4">
        <p className="text-sm text-muted-foreground">
          {t('description', { count: albums?.length ?? 0 })}
        </p>
        <Button size="sm" onClick={() => setCreateOpen(true)}>
          <Plus className="h-4 w-4 mr-1" />
          {t('create')}
        </Button>
      </div>

      {isLoading ? (
        <div className="flex items-center justify-center py-16">
          <Loader2 className="h-8 w-8 animate-spin text-muted-foreground" />
        </div>
      ) : !albums || albums.length === 0 ? (
        <div className="flex flex-col items-center justify-center py-16 text-muted-foreground">
          <ImageOff className="h-12 w-12 mb-3 opacity-50" />
          <p className="text-sm">{t('empty')}</p>
        </div>
      ) : (
        <div className="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-4 gap-4">
          {albums.map((album) => (
            <div
              key={album.id}
              className="group relative rounded-lg border bg-card overflow-hidden hover:shadow-md transition-shadow"
            >
              {/* 封面 */}
              <div className="aspect-[4/3] bg-muted flex items-center justify-center overflow-hidden">
                {album.coverUrl ? (
                  // eslint-disable-next-line @next/next/no-img-element
                  <img
                    src={album.coverUrl}
                    alt={album.name}
                    className="h-full w-full object-cover"
                  />
                ) : (
                  <FolderHeart className="h-10 w-10 text-muted-foreground/50" />
                )}
              </div>

              {/* 信息 */}
              <div className="p-3">
                <p className="text-sm font-medium truncate">{album.name}</p>
                <p className="text-xs text-muted-foreground mt-0.5">
                  {t('photoCount', { count: album.photoCount })}
                </p>
              </div>

              {/* 删除按钮 */}
              <Button
                variant="ghost"
                size="sm"
                className={cn(
                  'absolute top-2 right-2 h-7 w-7 p-0 bg-background/80 backdrop-blur-sm',
                  'opacity-0 group-hover:opacity-100 transition-opacity',
                  'hover:bg-destructive hover:text-destructive-foreground'
                )}
                disabled={deletingId === album.id}
                onClick={() => handleDelete(album.id)}
                title={t('delete')}
              >
                {deletingId === album.id ? (
                  <Loader2 className="h-3.5 w-3.5 animate-spin" />
                ) : (
                  <Trash2 className="h-3.5 w-3.5" />
                )}
              </Button>
            </div>
          ))}
        </div>
      )}

      {/* 创建相册对话框 */}
      <Dialog open={createOpen} onOpenChange={setCreateOpen}>
        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle>{t('createTitle')}</DialogTitle>
            <DialogDescription>{t('createDescription')}</DialogDescription>
          </DialogHeader>
          <Input
            value={newName}
            onChange={(e) => setNewName(e.target.value)}
            placeholder={t('namePlaceholder')}
            maxLength={50}
            onKeyDown={(e) => {
              if (e.key === 'Enter') handleCreate();
            }}
          />
          <DialogFooter>
            <Button variant="outline" onClick={() => setCreateOpen(false)}>
              {t('cancel')}
            </Button>
            <Button onClick={handleCreate} disabled={!newName.trim() || createAlbum.isPending}>
              {createAlbum.isPending && <Loader2 className="h-4 w-4 mr-1 animate-spin" />}
              {t('create')}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}
