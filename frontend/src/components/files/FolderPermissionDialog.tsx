'use client';

import { useState, useEffect, useCallback, useMemo } from 'react';
import { useTranslations } from 'next-intl';
import { toast } from 'sonner';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Label } from '@/components/ui/label';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { Badge } from '@/components/ui/badge';
import { Loader2, ShieldCheck, Trash2, UserPlus } from 'lucide-react';
import {
  useFolderPermissions,
  useSetFolderPermission,
  useRemoveFolderPermission,
} from '@/hooks/usePermissions';
import { useUsers } from '@/hooks/useUsers';
import { ResourcePermission } from '@/types/user';
import type { FileItem } from '@/types/file';

/** 权限档位：把位标志枚举收敛成用户能理解的几档 */
const PERMISSION_LEVELS = [
  { value: ResourcePermission.Read, key: 'readOnly' },
  { value: ResourcePermission.ReadWrite, key: 'readWrite' },
  { value: ResourcePermission.Full, key: 'full' },
  { value: ResourcePermission.Owner, key: 'owner' },
] as const;

/** 已授予的权限值归一到最近的档位，无法精确匹配时返回 null（显示自定义） */
function toLevel(permission: ResourcePermission): ResourcePermission | null {
  const exact = PERMISSION_LEVELS.find((level) => level.value === permission);
  return exact ? exact.value : null;
}

interface FolderPermissionDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  folder: FileItem | null;
}

/**
 * 文件夹访问权限对话框
 * 查看/授予/移除单个用户对该文件夹的访问权限；未列出的用户按角色默认权限访问
 */
export function FolderPermissionDialog({
  open,
  onOpenChange,
  folder,
}: FolderPermissionDialogProps) {
  const t = useTranslations('files.permission');
  const tc = useTranslations('common.actions');
  const folderId = folder?.type === 'folder' ? folder.id : null;

  const { data: permissions, isLoading } = useFolderPermissions(open ? folderId : null);
  const setPermission = useSetFolderPermission();
  const removePermission = useRemoveFolderPermission();
  const { data: usersData } = useUsers({ page: 1, pageSize: 100 });

  const [targetUserId, setTargetUserId] = useState('');
  const [level, setLevel] = useState<ResourcePermission>(ResourcePermission.ReadWrite);

  useEffect(() => {
    if (open) {
      setTargetUserId('');
      setLevel(ResourcePermission.ReadWrite);
    }
  }, [open]);

  // 已授权的用户不再出现在待选列表里
  const selectableUsers = useMemo(() => {
    const granted = new Set((permissions ?? []).map((p) => p.userId));
    return (usersData?.items ?? []).filter((u) => !granted.has(u.id));
  }, [usersData?.items, permissions]);

  const handleGrant = useCallback(async () => {
    if (!folderId || !targetUserId) return;
    try {
      await setPermission.mutateAsync({
        folderId,
        request: { userId: targetUserId, permission: level },
      });
      setTargetUserId('');
      toast.success(t('added'));
    } catch {
      toast.error(t('addFailed'));
    }
  }, [folderId, targetUserId, level, setPermission, t]);

  const handleRemove = useCallback(
    async (userId: string) => {
      if (!folderId) return;
      try {
        await removePermission.mutateAsync({ folderId, userId });
        toast.success(t('deleted'));
      } catch {
        toast.error(t('deleteFailed'));
      }
    },
    [folderId, removePermission, t]
  );

  const levelLabel = (permission: ResourcePermission) => {
    const matched = toLevel(permission);
    const key = PERMISSION_LEVELS.find((l) => l.value === matched)?.key;
    return key ? t(key) : t('custom');
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-lg">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <ShieldCheck className="h-5 w-5" />
            {t('title')}
          </DialogTitle>
          <DialogDescription>
            {folder ? t('description', { name: folder.name }) : t('descriptionFallback')}
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-4">
          <p className="text-xs text-muted-foreground">{t('note')}</p>

          {/* 已授权列表 */}
          {isLoading ? (
            <div className="flex items-center justify-center py-10">
              <Loader2 className="h-6 w-6 animate-spin text-muted-foreground" />
            </div>
          ) : !permissions || permissions.length === 0 ? (
            <div className="flex flex-col items-center justify-center py-10 text-muted-foreground">
              <ShieldCheck className="h-10 w-10 mb-2 opacity-50" />
              <p className="text-sm">{t('noPermissions')}</p>
              <p className="text-xs mt-1">{t('noPermissionsHint')}</p>
            </div>
          ) : (
            <div className="max-h-[240px] space-y-2 overflow-y-auto">
              {permissions.map((item) => (
                <div
                  key={`${item.folderId}-${item.userId}`}
                  className="flex items-center gap-3 rounded-lg border p-3"
                >
                  <div className="min-w-0 flex-1">
                    <p className="truncate text-sm font-medium">{item.username}</p>
                    <p className="text-xs text-muted-foreground">
                      {t('grantedBy')}: {item.grantedByUsername ?? t('unknown')} ·{' '}
                      {new Date(item.createdAt).toLocaleString()}
                    </p>
                  </div>
                  <Badge variant="outline" className="shrink-0">
                    {levelLabel(item.permission)}
                  </Badge>
                  <Button
                    variant="ghost"
                    size="sm"
                    className="h-8 w-8 shrink-0 p-0 hover:text-destructive"
                    onClick={() => handleRemove(item.userId)}
                    disabled={removePermission.isPending}
                    title={t('delete')}
                  >
                    <Trash2 className="h-4 w-4" />
                  </Button>
                </div>
              ))}
            </div>
          )}

          {/* 新增授权 */}
          <div className="space-y-3 rounded-lg border p-3">
            <div className="flex items-center gap-2 text-sm font-medium">
              <UserPlus className="h-4 w-4" />
              {t('addTitle')}
            </div>
            <div className="grid gap-3 sm:grid-cols-2">
              <div className="space-y-1.5">
                <Label htmlFor="perm-user">{t('user')}</Label>
                <Select value={targetUserId} onValueChange={setTargetUserId}>
                  <SelectTrigger id="perm-user">
                    <SelectValue placeholder={t('selectUser')} />
                  </SelectTrigger>
                  <SelectContent>
                    {selectableUsers.length === 0 ? (
                      <div className="px-2 py-1.5 text-sm text-muted-foreground">
                        {t('noUsersAvailable')}
                      </div>
                    ) : (
                      selectableUsers.map((user) => (
                        <SelectItem key={user.id} value={user.id}>
                          {user.username}
                        </SelectItem>
                      ))
                    )}
                  </SelectContent>
                </Select>
              </div>
              <div className="space-y-1.5">
                <Label htmlFor="perm-level">{t('level')}</Label>
                <Select
                  value={String(level)}
                  onValueChange={(value) => setLevel(Number(value) as ResourcePermission)}
                >
                  <SelectTrigger id="perm-level">
                    <SelectValue />
                  </SelectTrigger>
                  <SelectContent>
                    {PERMISSION_LEVELS.map((item) => (
                      <SelectItem key={item.key} value={String(item.value)}>
                        {t(item.key)}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              </div>
            </div>
            <p className="text-xs text-muted-foreground">{t('levelHint')}</p>
          </div>
        </div>

        <DialogFooter>
          <Button variant="outline" onClick={() => onOpenChange(false)}>
            {tc('close')}
          </Button>
          <Button
            onClick={handleGrant}
            disabled={!targetUserId || setPermission.isPending}
            title={targetUserId ? undefined : t('selectUserRequired')}
          >
            {setPermission.isPending ? (
              <Loader2 className="h-4 w-4 mr-1 animate-spin" />
            ) : (
              <UserPlus className="h-4 w-4 mr-1" />
            )}
            {t('add')}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
