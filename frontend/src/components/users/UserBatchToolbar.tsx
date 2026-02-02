'use client';

import { useState } from 'react';
import { Button } from '@/components/ui/button';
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
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { Alert, AlertDescription } from '@/components/ui/alert';
import {
  X,
  Trash2,
  Lock,
  Unlock,
  Shield,
  Loader2,
  CheckCircle2,
  AlertTriangle,
} from 'lucide-react';
import type { UserRole } from '@/types/user';

interface UserBatchToolbarProps {
  selectedCount: number;
  selectedUserIds: string[];
  currentUserId: string;
  onBatchEnable: () => Promise<void>;
  onBatchDisable: () => Promise<void>;
  onBatchDelete: () => Promise<void>;
  onBatchChangeRole: (role: UserRole) => Promise<void>;
  onClearSelection: () => void;
}

type BatchAction = 'enable' | 'disable' | 'delete' | 'changeRole';

export function UserBatchToolbar({
  selectedCount,
  selectedUserIds,
  currentUserId,
  onBatchEnable,
  onBatchDisable,
  onBatchDelete,
  onBatchChangeRole,
  onClearSelection,
}: UserBatchToolbarProps) {
  const [confirmAction, setConfirmAction] = useState<BatchAction | null>(null);
  const [selectedRole, setSelectedRole] = useState<UserRole>('user');
  const [isLoading, setIsLoading] = useState(false);
  const [result, setResult] = useState<{ success: boolean; message: string } | null>(null);

  // 检查是否包含当前用户
  const includesCurrentUser = selectedUserIds.includes(currentUserId);
  const safeCount = includesCurrentUser ? selectedCount - 1 : selectedCount;

  const handleConfirm = async () => {
    if (!confirmAction) return;
    setIsLoading(true);
    setResult(null);

    try {
      switch (confirmAction) {
        case 'enable':
          await onBatchEnable();
          setResult({ success: true, message: `已启用 ${safeCount} 个用户` });
          break;
        case 'disable':
          await onBatchDisable();
          setResult({ success: true, message: `已禁用 ${safeCount} 个用户` });
          break;
        case 'delete':
          await onBatchDelete();
          setResult({ success: true, message: `已删除 ${safeCount} 个用户` });
          break;
        case 'changeRole':
          await onBatchChangeRole(selectedRole);
          setResult({ success: true, message: `已修改 ${safeCount} 个用户的角色` });
          break;
      }
      setTimeout(() => {
        setConfirmAction(null);
        setResult(null);
        onClearSelection();
      }, 1500);
    } catch (error) {
      setResult({
        success: false,
        message: error instanceof Error ? error.message : '操作失败',
      });
    } finally {
      setIsLoading(false);
    }
  };

  const getConfirmTitle = () => {
    switch (confirmAction) {
      case 'enable':
        return '批量启用用户';
      case 'disable':
        return '批量禁用用户';
      case 'delete':
        return '批量删除用户';
      case 'changeRole':
        return '批量修改角色';
      default:
        return '';
    }
  };

  const getConfirmDescription = () => {
    const warning = includesCurrentUser ? '（不包含当前登录用户）' : '';
    switch (confirmAction) {
      case 'enable':
        return `确定要启用选中的 ${safeCount} 个用户吗？${warning}`;
      case 'disable':
        return `确定要禁用选中的 ${safeCount} 个用户吗？${warning}`;
      case 'delete':
        return `确定要删除选中的 ${safeCount} 个用户吗？此操作不可恢复。${warning}`;
      case 'changeRole':
        return `确定要将选中的 ${safeCount} 个用户的角色修改为 ${selectedRole === 'admin' ? '管理员' : '普通用户'} 吗？${warning}`;
      default:
        return '';
    }
  };

  if (selectedCount === 0) return null;

  return (
    <>
      <div className="flex items-center gap-4 p-4 bg-primary/5 border rounded-lg">
        <div className="flex items-center gap-2">
          <span className="text-sm font-medium">
            已选择 <span className="text-primary">{selectedCount}</span> 个用户
          </span>
          <Button variant="ghost" size="sm" onClick={onClearSelection}>
            <X className="h-4 w-4" />
          </Button>
        </div>

        <div className="h-6 w-px bg-border" />

        <div className="flex items-center gap-2">
          <Button
            variant="outline"
            size="sm"
            onClick={() => setConfirmAction('enable')}
            disabled={safeCount === 0}
          >
            <Unlock className="mr-2 h-4 w-4" />
            启用
          </Button>

          <Button
            variant="outline"
            size="sm"
            onClick={() => setConfirmAction('disable')}
            disabled={safeCount === 0}
          >
            <Lock className="mr-2 h-4 w-4" />
            禁用
          </Button>

          <div className="flex items-center gap-1">
            <Select value={selectedRole} onValueChange={(v) => setSelectedRole(v as UserRole)}>
              <SelectTrigger className="h-8 w-[100px]">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                <SelectItem value="user">普通用户</SelectItem>
                <SelectItem value="admin">管理员</SelectItem>
              </SelectContent>
            </Select>
            <Button
              variant="outline"
              size="sm"
              onClick={() => setConfirmAction('changeRole')}
              disabled={safeCount === 0}
            >
              <Shield className="mr-2 h-4 w-4" />
              修改角色
            </Button>
          </div>

          <Button
            variant="destructive"
            size="sm"
            onClick={() => setConfirmAction('delete')}
            disabled={safeCount === 0}
          >
            <Trash2 className="mr-2 h-4 w-4" />
            删除
          </Button>
        </div>

        {includesCurrentUser && (
          <span className="text-xs text-muted-foreground">
            * 当前登录用户不会被操作
          </span>
        )}
      </div>

      <AlertDialog open={!!confirmAction} onOpenChange={(open) => !open && setConfirmAction(null)}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{getConfirmTitle()}</AlertDialogTitle>
            <AlertDialogDescription>{getConfirmDescription()}</AlertDialogDescription>
          </AlertDialogHeader>

          {result && (
            <Alert variant={result.success ? 'default' : 'destructive'}>
              {result.success ? (
                <CheckCircle2 className="h-4 w-4 text-green-500" />
              ) : (
                <AlertTriangle className="h-4 w-4" />
              )}
              <AlertDescription>{result.message}</AlertDescription>
            </Alert>
          )}

          <AlertDialogFooter>
            <AlertDialogCancel disabled={isLoading}>取消</AlertDialogCancel>
            <AlertDialogAction onClick={handleConfirm} disabled={isLoading || result?.success}>
              {isLoading ? (
                <>
                  <Loader2 className="mr-2 h-4 w-4 animate-spin" />
                  处理中...
                </>
              ) : (
                '确认'
              )}
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}
