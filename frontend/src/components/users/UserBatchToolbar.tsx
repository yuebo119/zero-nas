'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';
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
  const t = useTranslations('users');
  const tc = useTranslations('common');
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
          setResult({ success: true, message: t('batch.enabledSuccess', { count: safeCount }) });
          break;
        case 'disable':
          await onBatchDisable();
          setResult({ success: true, message: t('batch.disabledSuccess', { count: safeCount }) });
          break;
        case 'delete':
          await onBatchDelete();
          setResult({ success: true, message: t('batch.deletedSuccess', { count: safeCount }) });
          break;
        case 'changeRole':
          await onBatchChangeRole(selectedRole);
          setResult({ success: true, message: t('batch.roleChangedSuccess', { count: safeCount }) });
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
        message: error instanceof Error ? error.message : t('batch.operationFailed'),
      });
    } finally {
      setIsLoading(false);
    }
  };

  const getConfirmTitle = () => {
    switch (confirmAction) {
      case 'enable':
        return t('batch.confirmEnable');
      case 'disable':
        return t('batch.confirmDisable');
      case 'delete':
        return t('batch.confirmDelete');
      case 'changeRole':
        return t('batch.confirmChangeRole');
      default:
        return '';
    }
  };

  const getConfirmDescription = () => {
    const warning = includesCurrentUser ? t('batch.excludeCurrentUser') : '';
    switch (confirmAction) {
      case 'enable':
        return t('batch.enableDesc', { count: safeCount, warning });
      case 'disable':
        return t('batch.disableDesc', { count: safeCount, warning });
      case 'delete':
        return t('batch.deleteDesc', { count: safeCount, warning });
      case 'changeRole':
        return t('batch.changeRoleDesc', { count: safeCount, role: selectedRole === 'admin' ? t('filter.admin') : t('filter.user'), warning });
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
            {t('batch.selected', { count: selectedCount })}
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
            {t('batch.enable')}
          </Button>

          <Button
            variant="outline"
            size="sm"
            onClick={() => setConfirmAction('disable')}
            disabled={safeCount === 0}
          >
            <Lock className="mr-2 h-4 w-4" />
            {t('batch.disable')}
          </Button>

          <div className="flex items-center gap-1">
            <Select value={selectedRole} onValueChange={(v) => setSelectedRole(v as UserRole)}>
              <SelectTrigger className="h-8 w-[100px]">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                <SelectItem value="user">{t('filter.user')}</SelectItem>
                <SelectItem value="admin">{t('filter.admin')}</SelectItem>
              </SelectContent>
            </Select>
            <Button
              variant="outline"
              size="sm"
              onClick={() => setConfirmAction('changeRole')}
              disabled={safeCount === 0}
            >
              <Shield className="mr-2 h-4 w-4" />
              {t('batch.changeRole')}
            </Button>
          </div>

          <Button
            variant="destructive"
            size="sm"
            onClick={() => setConfirmAction('delete')}
            disabled={safeCount === 0}
          >
            <Trash2 className="mr-2 h-4 w-4" />
            {t('batch.delete')}
          </Button>
        </div>

        {includesCurrentUser && (
          <span className="text-xs text-muted-foreground">
            {t('batch.currentUserNote')}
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
            <AlertDialogCancel disabled={isLoading}>{tc('actions.cancel')}</AlertDialogCancel>
            <AlertDialogAction onClick={handleConfirm} disabled={isLoading || result?.success}>
              {isLoading ? (
                <>
                  <Loader2 className="mr-2 h-4 w-4 animate-spin" />
                  {t('batch.processing')}
                </>
              ) : (
                tc('actions.confirm')
              )}
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}
