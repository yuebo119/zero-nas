'use client';

import { useState, useEffect } from 'react';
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
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Loader2, AlertTriangle, User, Mail, Shield, HardDrive } from 'lucide-react';
import { useUpdateUser, useUpdateUserRole, useUpdateUserQuota } from '@/hooks/useUsers';
import type { UserListItem, UserRole } from '@/types/user';

interface EditUserDialogProps {
  isOpen: boolean;
  user: UserListItem | null;
  onClose: () => void;
  onSuccess?: () => void;
}

export function EditUserDialog({ isOpen, user, onClose, onSuccess }: EditUserDialogProps) {
  const [username, setUsername] = useState('');
  const [email, setEmail] = useState('');
  const [role, setRole] = useState<UserRole>('user');
  const [storageQuota, setStorageQuota] = useState('');
  const [error, setError] = useState<string | null>(null);

  const updateUser = useUpdateUser();
  const updateRole = useUpdateUserRole();
  const updateQuota = useUpdateUserQuota();

  const isLoading = updateUser.isPending || updateRole.isPending || updateQuota.isPending;

  useEffect(() => {
    if (user && isOpen) {
      setUsername(user.username);
      setEmail(user.email);
      setRole(user.role);
      setStorageQuota((user.storageQuota / (1024 * 1024 * 1024)).toFixed(0));
      setError(null);
    }
  }, [user, isOpen]);

  const handleSubmit = async () => {
    if (!user) return;
    setError(null);

    try {
      // 更新基本信息
      if (username !== user.username || email !== user.email) {
        await updateUser.mutateAsync({
          id: user.id,
          data: { username, email },
        });
      }

      // 更新角色
      if (role !== user.role) {
        await updateRole.mutateAsync({
          id: user.id,
          data: { role },
        });
      }

      // 更新配额
      const newQuota = parseFloat(storageQuota) * 1024 * 1024 * 1024;
      if (newQuota !== user.storageQuota) {
        await updateQuota.mutateAsync({
          id: user.id,
          data: { storageQuota: newQuota },
        });
      }

      onSuccess?.();
      onClose();
    } catch (err) {
      setError(err instanceof Error ? err.message : '更新用户失败');
    }
  };

  return (
    <Dialog open={isOpen} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="sm:max-w-[425px]">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <User className="h-5 w-5" />
            编辑用户
          </DialogTitle>
          <DialogDescription>
            修改用户的基本信息、角色和存储配额
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-4 py-4">
          {error && (
            <Alert variant="destructive">
              <AlertTriangle className="h-4 w-4" />
              <AlertDescription>{error}</AlertDescription>
            </Alert>
          )}

          <div className="space-y-2">
            <Label htmlFor="username" className="flex items-center gap-2">
              <User className="h-4 w-4" />
              用户名
            </Label>
            <Input
              id="username"
              value={username}
              onChange={(e) => setUsername(e.target.value)}
              placeholder="输入用户名"
            />
          </div>

          <div className="space-y-2">
            <Label htmlFor="email" className="flex items-center gap-2">
              <Mail className="h-4 w-4" />
              邮箱
            </Label>
            <Input
              id="email"
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              placeholder="输入邮箱"
            />
          </div>

          <div className="space-y-2">
            <Label htmlFor="role" className="flex items-center gap-2">
              <Shield className="h-4 w-4" />
              角色
            </Label>
            <Select value={role} onValueChange={(v) => setRole(v as UserRole)}>
              <SelectTrigger id="role">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                <SelectItem value="user">普通用户</SelectItem>
                <SelectItem value="admin">管理员</SelectItem>
              </SelectContent>
            </Select>
          </div>

          <div className="space-y-2">
            <Label htmlFor="quota" className="flex items-center gap-2">
              <HardDrive className="h-4 w-4" />
              存储配额 (GB)
            </Label>
            <Input
              id="quota"
              type="number"
              value={storageQuota}
              onChange={(e) => setStorageQuota(e.target.value)}
              placeholder="输入存储配额"
              min="1"
            />
          </div>
        </div>

        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={isLoading}>
            取消
          </Button>
          <Button onClick={handleSubmit} disabled={isLoading}>
            {isLoading ? (
              <>
                <Loader2 className="mr-2 h-4 w-4 animate-spin" />
                保存中...
              </>
            ) : (
              '保存'
            )}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
