'use client';

/**
 * 文件夹权限管理组件
 * 显示当前文件夹的权限列表，支持添加、编辑、删除权限
 * 
 * Requirements: 3.3, 3.7
 */

import { useState, useMemo, useCallback } from 'react';
import { useTranslations } from 'next-intl';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Badge } from '@/components/ui/badge';
import { ScrollArea } from '@/components/ui/scroll-area';
import { Separator } from '@/components/ui/separator';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu';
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
import { Alert, AlertDescription } from '@/components/ui/alert';
import { cn } from '@/lib/utils';
import {
  useFolderPermissions,
  useSetFolderPermission,
  useRemoveFolderPermission,
} from '@/hooks/useFolderPermissions';
import { useUsers } from '@/hooks/useUsers';
import {
  Folder,
  Users,
  Plus,
  MoreHorizontal,
  Edit,
  Trash2,
  Loader2,
  AlertTriangle,
  Shield,
  Eye,
  Pencil,
  Share2,
  Crown,
  Search,
} from 'lucide-react';
import { ResourcePermission, ResourcePermissionName } from '@/types/user';
import type { FolderPermission } from '@/types/permission';

/**
 * 权限级别选项配置
 * label 和 description 使用翻译键，在组件中通过 t() 获取
 */
const PERMISSION_OPTIONS = [
  {
    value: ResourcePermission.Read,
    labelKey: 'readOnly' as const,
    descKey: 'readOnlyDesc' as const,
    icon: Eye,
  },
  {
    value: ResourcePermission.ReadWrite,
    labelKey: 'readWrite' as const,
    descKey: 'readWriteDesc' as const,
    icon: Pencil,
  },
  {
    value: ResourcePermission.Full,
    labelKey: 'full' as const,
    descKey: 'fullDesc' as const,
    icon: Share2,
  },
  {
    value: ResourcePermission.Owner,
    labelKey: 'owner' as const,
    descKey: 'ownerDesc' as const,
    icon: Crown,
  },
] as const;

/**
 * 获取权限级别颜色
 */
function getPermissionBadgeVariant(
  permission: ResourcePermission
): 'default' | 'secondary' | 'destructive' | 'outline' {
  if (permission >= ResourcePermission.Owner) return 'destructive';
  if (permission >= ResourcePermission.Full) return 'default';
  if (permission >= ResourcePermission.ReadWrite) return 'secondary';
  return 'outline';
}

interface FolderPermissionManagerProps {
  /** 文件夹 ID */
  folderId: string;
  /** 文件夹名称 */
  folderName: string;
  /** 是否打开 */
  isOpen: boolean;
  /** 关闭回调 */
  onClose: () => void;
}

/**
 * 文件夹权限管理组件
 */
export function FolderPermissionManager({
  folderId,
  folderName,
  isOpen,
  onClose,
}: FolderPermissionManagerProps) {
  const t = useTranslations('files.permission');
  const tc = useTranslations('common');

  // 权限列表
  const {
    data: permissions,
    isLoading: permissionsLoading,
    error: permissionsError,
    refetch: refetchPermissions,
  } = useFolderPermissions(folderId);

  // 添加权限对话框
  const [showAddDialog, setShowAddDialog] = useState(false);
  
  // 编辑权限对话框
  const [editingPermission, setEditingPermission] = useState<FolderPermission | null>(null);
  
  // 删除确认对话框
  const [deletingPermission, setDeletingPermission] = useState<FolderPermission | null>(null);

  /**
   * 获取权限级别标签（使用翻译）
   */
  const getPermissionLabel = useCallback((permission: ResourcePermission): string => {
    const option = PERMISSION_OPTIONS.find((opt) => opt.value === permission);
    return option ? t(option.labelKey) : t('unknown');
  }, [t]);

  return (
    <Dialog open={isOpen} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="sm:max-w-[600px]">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <Shield className="h-5 w-5" />
            {t('title')}
          </DialogTitle>
          <DialogDescription className="flex items-center gap-2">
            <Folder className="h-4 w-4" />
            {folderName}
          </DialogDescription>
        </DialogHeader>

        {/* 权限列表 */}
        <div className="space-y-4">
          {/* 工具栏 */}
          <div className="flex items-center justify-between">
            <div className="flex items-center gap-2 text-sm text-muted-foreground">
              <Users className="h-4 w-4" />
              <span>
                {t('userCount', { count: permissions?.length || 0 })}
              </span>
            </div>
            <Button size="sm" onClick={() => setShowAddDialog(true)}>
              <Plus className="h-4 w-4 mr-1" />
              {t('addPermission')}
            </Button>
          </div>

          {/* 错误提示 */}
          {permissionsError && (
            <Alert variant="destructive">
              <AlertTriangle className="h-4 w-4" />
              <AlertDescription>
                {permissionsError instanceof Error
                  ? permissionsError.message
                  : t('loadFailed')}
              </AlertDescription>
            </Alert>
          )}

          {/* 权限表格 */}
          <ScrollArea className="h-[300px] rounded-md border">
            {permissionsLoading ? (
              <div className="flex items-center justify-center h-full">
                <Loader2 className="h-6 w-6 animate-spin text-muted-foreground" />
              </div>
            ) : permissions && permissions.length > 0 ? (
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>{t('user')}</TableHead>
                    <TableHead>{t('level')}</TableHead>
                    <TableHead>{t('grantedBy')}</TableHead>
                    <TableHead>{t('grantedAt')}</TableHead>
                    <TableHead className="w-[50px]"></TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {permissions.map((perm) => (
                    <TableRow key={`${perm.folderId}-${perm.userId}`}>
                      <TableCell>
                        <div className="font-medium">{perm.username}</div>
                      </TableCell>
                      <TableCell>
                        <Badge variant={getPermissionBadgeVariant(perm.permission)}>
                          {getPermissionLabel(perm.permission)}
                        </Badge>
                      </TableCell>
                      <TableCell className="text-muted-foreground">
                        {perm.grantedByUsername || '-'}
                      </TableCell>
                      <TableCell className="text-muted-foreground text-sm">
                        {new Date(perm.createdAt).toLocaleDateString('zh-CN')}
                      </TableCell>
                      <TableCell>
                        <DropdownMenu>
                          <DropdownMenuTrigger asChild>
                            <Button variant="ghost" size="icon" className="h-8 w-8">
                              <MoreHorizontal className="h-4 w-4" />
                            </Button>
                          </DropdownMenuTrigger>
                          <DropdownMenuContent align="end">
                            <DropdownMenuItem onClick={() => setEditingPermission(perm)}>
                              <Edit className="mr-2 h-4 w-4" />
                              {t('edit')}
                            </DropdownMenuItem>
                            <DropdownMenuItem
                              onClick={() => setDeletingPermission(perm)}
                              className="text-destructive focus:text-destructive"
                            >
                              <Trash2 className="mr-2 h-4 w-4" />
                              {t('delete')}
                            </DropdownMenuItem>
                          </DropdownMenuContent>
                        </DropdownMenu>
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            ) : (
              <div className="flex flex-col items-center justify-center h-full text-muted-foreground">
                <Users className="h-12 w-12 mb-2 opacity-50" />
                <p>{t('noPermissions')}</p>
                <p className="text-sm">{t('noPermissionsHint')}</p>
              </div>
            )}
          </ScrollArea>

          {/* 权限说明 */}
          <div className="text-xs text-muted-foreground bg-muted/50 rounded-md p-3 space-y-1">
            <p>• <strong>{t('readOnly')}</strong>：{t('readOnlyHint')}</p>
            <p>• <strong>{t('readWrite')}</strong>：{t('readWriteHint')}</p>
            <p>• <strong>{t('full')}</strong>：{t('fullHint')}</p>
            <p>• <strong>{t('owner')}</strong>：{t('ownerHint')}</p>
          </div>
        </div>

        <DialogFooter>
          <Button variant="outline" onClick={onClose}>
            {tc('actions.close')}
          </Button>
        </DialogFooter>
      </DialogContent>

      {/* 添加权限对话框 */}
      <AddPermissionDialog
        folderId={folderId}
        isOpen={showAddDialog}
        onClose={() => setShowAddDialog(false)}
        onSuccess={() => {
          setShowAddDialog(false);
          refetchPermissions();
        }}
        existingUserIds={permissions?.map((p) => p.userId) || []}
      />

      {/* 编辑权限对话框 */}
      {editingPermission && (
        <EditPermissionDialog
          folderId={folderId}
          permission={editingPermission}
          isOpen={!!editingPermission}
          onClose={() => setEditingPermission(null)}
          onSuccess={() => {
            setEditingPermission(null);
            refetchPermissions();
          }}
        />
      )}

      {/* 删除确认对话框 */}
      {deletingPermission && (
        <DeletePermissionDialog
          folderId={folderId}
          permission={deletingPermission}
          isOpen={!!deletingPermission}
          onClose={() => setDeletingPermission(null)}
          onSuccess={() => {
            setDeletingPermission(null);
            refetchPermissions();
          }}
        />
      )}
    </Dialog>
  );
}

/**
 * 添加权限对话框
 */
function AddPermissionDialog({
  folderId,
  isOpen,
  onClose,
  onSuccess,
  existingUserIds,
}: {
  folderId: string;
  isOpen: boolean;
  onClose: () => void;
  onSuccess: () => void;
  existingUserIds: string[];
}) {
  const t = useTranslations('files.permission');
  const tc = useTranslations('common');
  const [selectedUserId, setSelectedUserId] = useState('');
  const [permission, setPermission] = useState<ResourcePermission>(ResourcePermission.Read);
  const [searchQuery, setSearchQuery] = useState('');
  const [error, setError] = useState<string | null>(null);

  const setFolderPermission = useSetFolderPermission();
  
  // 获取用户列表
  const { data: usersData, isLoading: usersLoading } = useUsers({
    pageSize: 100,
    search: searchQuery,
  });

  // 过滤已有权限的用户
  const availableUsers = useMemo(() => {
    if (!usersData?.items) return [];
    return usersData.items.filter((user) => !existingUserIds.includes(user.id));
  }, [usersData, existingUserIds]);

  const handleSubmit = async () => {
    if (!selectedUserId) {
      setError(t('selectUserRequired'));
      return;
    }

    setError(null);
    try {
      await setFolderPermission.mutateAsync({
        folderId,
        request: { userId: selectedUserId, permission },
      });
      onSuccess();
    } catch (err) {
      setError(err instanceof Error ? err.message : t('addFailed'));
    }
  };

  // 重置表单
  const handleClose = () => {
    setSelectedUserId('');
    setPermission(ResourcePermission.Read);
    setSearchQuery('');
    setError(null);
    onClose();
  };

  return (
    <Dialog open={isOpen} onOpenChange={(open) => !open && handleClose()}>
      <DialogContent className="sm:max-w-[400px]">
        <DialogHeader>
          <DialogTitle>{t('addTitle')}</DialogTitle>
          <DialogDescription>{t('addDescription')}</DialogDescription>
        </DialogHeader>

        <div className="space-y-4">
          {error && (
            <Alert variant="destructive">
              <AlertTriangle className="h-4 w-4" />
              <AlertDescription>{error}</AlertDescription>
            </Alert>
          )}

          {/* 用户搜索 */}
          <div className="space-y-2">
            <Label>{t('selectUser')}</Label>
            <div className="relative">
              <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
              <Input
                value={searchQuery}
                onChange={(e) => setSearchQuery(e.target.value)}
                placeholder={t('searchUser')}
                className="pl-9"
              />
            </div>
          </div>

          {/* 用户列表 */}
          <ScrollArea className="h-[150px] rounded-md border">
            {usersLoading ? (
              <div className="flex items-center justify-center h-full">
                <Loader2 className="h-5 w-5 animate-spin" />
              </div>
            ) : availableUsers.length > 0 ? (
              <div className="p-2 space-y-1">
                {availableUsers.map((user) => (
                  <div
                    key={user.id}
                    className={cn(
                      'flex items-center gap-2 p-2 rounded-md cursor-pointer transition-colors',
                      selectedUserId === user.id
                        ? 'bg-primary text-primary-foreground'
                        : 'hover:bg-muted'
                    )}
                    onClick={() => setSelectedUserId(user.id)}
                  >
                    <div className="w-8 h-8 rounded-full bg-muted flex items-center justify-center text-sm font-medium">
                      {user.username.charAt(0).toUpperCase()}
                    </div>
                    <div className="flex-1 min-w-0">
                      <div className="font-medium truncate">{user.username}</div>
                      <div className="text-xs opacity-70 truncate">{user.email}</div>
                    </div>
                  </div>
                ))}
              </div>
            ) : (
              <div className="flex items-center justify-center h-full text-muted-foreground text-sm">
                {t('noUsersAvailable')}
              </div>
            )}
          </ScrollArea>

          {/* 权限级别 */}
          <div className="space-y-2">
            <Label>{t('level')}</Label>
            <Select
              value={permission.toString()}
              onValueChange={(v) => setPermission(parseInt(v) as ResourcePermission)}
            >
              <SelectTrigger>
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {PERMISSION_OPTIONS.map((opt) => (
                  <SelectItem key={opt.value} value={opt.value.toString()}>
                    <div className="flex items-center gap-2">
                      <opt.icon className="h-4 w-4" />
                      <div>
                        <div className="font-medium">{t(opt.labelKey)}</div>
                        <div className="text-xs text-muted-foreground">
                          {t(opt.descKey)}
                        </div>
                      </div>
                    </div>
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
        </div>

        <DialogFooter>
          <Button variant="outline" onClick={handleClose}>
            {tc('actions.cancel')}
          </Button>
          <Button
            onClick={handleSubmit}
            disabled={setFolderPermission.isPending || !selectedUserId}
          >
            {setFolderPermission.isPending ? (
              <>
                <Loader2 className="mr-2 h-4 w-4 animate-spin" />
                {t('adding')}
              </>
            ) : (
              t('add')
            )}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

/**
 * 编辑权限对话框
 */
function EditPermissionDialog({
  folderId,
  permission: currentPermission,
  isOpen,
  onClose,
  onSuccess,
}: {
  folderId: string;
  permission: FolderPermission;
  isOpen: boolean;
  onClose: () => void;
  onSuccess: () => void;
}) {
  const t = useTranslations('files.permission');
  const tc = useTranslations('common');
  const [permission, setPermission] = useState<ResourcePermission>(
    currentPermission.permission
  );
  const [error, setError] = useState<string | null>(null);

  const setFolderPermission = useSetFolderPermission();

  const handleSubmit = async () => {
    setError(null);
    try {
      await setFolderPermission.mutateAsync({
        folderId,
        request: { userId: currentPermission.userId, permission },
      });
      onSuccess();
    } catch (err) {
      setError(err instanceof Error ? err.message : t('updateFailed'));
    }
  };

  return (
    <Dialog open={isOpen} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="sm:max-w-[400px]">
        <DialogHeader>
          <DialogTitle>{t('editTitle')}</DialogTitle>
          <DialogDescription>
            {t('editDescription', { username: currentPermission.username })}
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-4">
          {error && (
            <Alert variant="destructive">
              <AlertTriangle className="h-4 w-4" />
              <AlertDescription>{error}</AlertDescription>
            </Alert>
          )}

          {/* 权限级别 */}
          <div className="space-y-2">
            <Label>{t('level')}</Label>
            <Select
              value={permission.toString()}
              onValueChange={(v) => setPermission(parseInt(v) as ResourcePermission)}
            >
              <SelectTrigger>
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {PERMISSION_OPTIONS.map((opt) => (
                  <SelectItem key={opt.value} value={opt.value.toString()}>
                    <div className="flex items-center gap-2">
                      <opt.icon className="h-4 w-4" />
                      <div>
                        <div className="font-medium">{t(opt.labelKey)}</div>
                        <div className="text-xs text-muted-foreground">
                          {t(opt.descKey)}
                        </div>
                      </div>
                    </div>
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
        </div>

        <DialogFooter>
          <Button variant="outline" onClick={onClose}>
            {tc('actions.cancel')}
          </Button>
          <Button
            onClick={handleSubmit}
            disabled={
              setFolderPermission.isPending ||
              permission === currentPermission.permission
            }
          >
            {setFolderPermission.isPending ? (
              <>
                <Loader2 className="mr-2 h-4 w-4 animate-spin" />
                {t('saving')}
              </>
            ) : (
              tc('actions.save')
            )}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

/**
 * 删除权限确认对话框
 */
function DeletePermissionDialog({
  folderId,
  permission,
  isOpen,
  onClose,
  onSuccess,
}: {
  folderId: string;
  permission: FolderPermission;
  isOpen: boolean;
  onClose: () => void;
  onSuccess: () => void;
}) {
  const t = useTranslations('files.permission');
  const tc = useTranslations('common');
  const removeFolderPermission = useRemoveFolderPermission();

  const handleDelete = async () => {
    try {
      await removeFolderPermission.mutateAsync({
        folderId,
        userId: permission.userId,
      });
      onSuccess();
    } catch (err) {
      // 错误处理由 mutation 的 onError 处理
      console.error(t('deleteFailed'), err);
    }
  };

  return (
    <AlertDialog open={isOpen} onOpenChange={(open) => !open && onClose()}>
      <AlertDialogContent>
        <AlertDialogHeader>
          <AlertDialogTitle>{t('deleteTitle')}</AlertDialogTitle>
          <AlertDialogDescription>
            {t('deleteDescription', { username: permission.username })}
          </AlertDialogDescription>
        </AlertDialogHeader>
        <AlertDialogFooter>
          <AlertDialogCancel>{tc('actions.cancel')}</AlertDialogCancel>
          <AlertDialogAction
            onClick={handleDelete}
            className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
            disabled={removeFolderPermission.isPending}
          >
            {removeFolderPermission.isPending ? (
              <>
                <Loader2 className="mr-2 h-4 w-4 animate-spin" />
                {t('deleting')}
              </>
            ) : (
              tc('actions.delete')
            )}
          </AlertDialogAction>
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
  );
}

export default FolderPermissionManager;
