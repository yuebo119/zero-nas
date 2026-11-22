'use client';

/**
 * 编辑用户对话框
 * 支持角色变更和配额编辑
 * 
 * Requirements: 8.5, 8.6
 */

import { useState, useEffect, useMemo } from 'react';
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
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { Separator } from '@/components/ui/separator';
import { Badge } from '@/components/ui/badge';
import {
  Loader2,
  AlertTriangle,
  User,
  Mail,
  Info,
} from 'lucide-react';
import { useUpdateUser, useUpdateUserRole, useUpdateUserQuota } from '@/hooks/useUsers';
import { RoleSelector, RoleBadge } from './RoleSelector';
import { RolePermissionSummary } from './RolePermissionSummary';
import { QuotaSettings, QuotaSettingsValue, QuotaDisplay } from './QuotaSettings';
import type { UserListItem, UserRole } from '@/types/user';
import { DefaultRoleQuotas } from '@/types/user';

interface EditUserDialogProps {
  isOpen: boolean;
  user: UserListItem | null;
  onClose: () => void;
  onSuccess?: () => void;
}

export function EditUserDialog({ isOpen, user, onClose, onSuccess }: EditUserDialogProps) {
  const t = useTranslations('users');
  const tc = useTranslations('common');
  // 基本信息
  const [username, setUsername] = useState('');
  const [email, setEmail] = useState('');
  
  // 角色
  const [role, setRole] = useState<UserRole>('user');
  const [originalRole, setOriginalRole] = useState<UserRole>('user');
  
  // 配额设置
  const [quotaSettings, setQuotaSettings] = useState<QuotaSettingsValue>({
    storageLimit: 0,
    singleFileLimit: 0,
    unlimitedStorage: false,
  });
  
  // 当前标签页
  const [activeTab, setActiveTab] = useState('basic');
  
  // 错误信息
  const [error, setError] = useState<string | null>(null);

  const updateUser = useUpdateUser();
  const updateRole = useUpdateUserRole();
  const updateQuota = useUpdateUserQuota();

  const isLoading = updateUser.isPending || updateRole.isPending || updateQuota.isPending;

  // 初始化表单数据
  useEffect(() => {
    if (user && isOpen) {
      setUsername(user.username);
      setEmail(user.email);
      setRole(user.role);
      setOriginalRole(user.role);
      
      // 判断是否为无限存储
      const isUnlimited = user.storageQuota < 0;
      setQuotaSettings({
        storageLimit: isUnlimited ? DefaultRoleQuotas[user.role].storageLimit : user.storageQuota,
        singleFileLimit: DefaultRoleQuotas[user.role].singleFileLimit, // 从角色默认值获取
        unlimitedStorage: isUnlimited,
      });
      
      setActiveTab('basic');
      setError(null);
    }
  }, [user, isOpen]);

  // 检查是否有变更
  const hasChanges = useMemo(() => {
    if (!user) return false;
    
    const basicChanged = username !== user.username || email !== user.email;
    const roleChanged = role !== user.role;
    
    const originalUnlimited = user.storageQuota < 0;
    const quotaChanged = 
      quotaSettings.unlimitedStorage !== originalUnlimited ||
      (!quotaSettings.unlimitedStorage && quotaSettings.storageLimit !== user.storageQuota);
    
    return basicChanged || roleChanged || quotaChanged;
  }, [user, username, email, role, quotaSettings]);

  // 角色是否变更
  const roleChanged = role !== originalRole;

  const handleSubmit = async () => {
    if (!user) return;
    setError(null);

    // 验证基本信息
    if (!username.trim()) {
      setError(t('edit.validation.usernameRequired'));
      setActiveTab('basic');
      return;
    }

    if (!email.trim()) {
      setError(t('edit.validation.emailRequired'));
      setActiveTab('basic');
      return;
    }

    // 验证邮箱格式
    const emailRegex = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
    if (!emailRegex.test(email)) {
      setError(t('edit.validation.emailInvalid'));
      setActiveTab('basic');
      return;
    }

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
      const originalUnlimited = user.storageQuota < 0;
      const quotaChanged = 
        quotaSettings.unlimitedStorage !== originalUnlimited ||
        (!quotaSettings.unlimitedStorage && quotaSettings.storageLimit !== user.storageQuota);
      
      if (quotaChanged) {
        const newQuota = quotaSettings.unlimitedStorage ? -1 : quotaSettings.storageLimit;
        await updateQuota.mutateAsync({
          id: user.id,
          data: { storageQuota: newQuota },
        });
      }

      onSuccess?.();
      onClose();
    } catch (err) {
      setError(err instanceof Error ? err.message : t('edit.validation.updateFailed'));
    }
  };

  if (!user) return null;

  return (
    <Dialog open={isOpen} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="sm:max-w-[500px]">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <User className="h-5 w-5" />
            {t('edit.title')}
          </DialogTitle>
          <DialogDescription>
            {t('edit.description')}
          </DialogDescription>
        </DialogHeader>

        {error && (
          <Alert variant="destructive">
            <AlertTriangle className="h-4 w-4" />
            <AlertDescription>{error}</AlertDescription>
          </Alert>
        )}

        <Tabs value={activeTab} onValueChange={setActiveTab}>
          <TabsList className="grid w-full grid-cols-2">
            <TabsTrigger value="basic">{t('edit.basicInfo')}</TabsTrigger>
            <TabsTrigger value="quota">{t('edit.roleAndQuota')}</TabsTrigger>
          </TabsList>

          <TabsContent value="basic" className="space-y-4 mt-4">
            {/* 用户 ID（只读） */}
            <div className="space-y-2">
              <Label className="text-muted-foreground">{t('edit.userId')}</Label>
              <div className="text-sm font-mono bg-muted px-3 py-2 rounded-md">
                {user.id}
              </div>
            </div>

            {/* 用户名 */}
            <div className="space-y-2">
              <Label htmlFor="edit-username" className="flex items-center gap-2">
                <User className="h-4 w-4" />
                {t('edit.username')}
              </Label>
              <Input
                id="edit-username"
                value={username}
                onChange={(e) => setUsername(e.target.value)}
                placeholder={t('edit.usernamePlaceholder')}
              />
            </div>

            {/* 邮箱 */}
            <div className="space-y-2">
              <Label htmlFor="edit-email" className="flex items-center gap-2">
                <Mail className="h-4 w-4" />
                {t('edit.email')}
              </Label>
              <Input
                id="edit-email"
                type="email"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                placeholder={t('edit.emailPlaceholder')}
              />
            </div>

            {/* 账号状态 */}
            <div className="flex items-center justify-between text-sm">
              <span className="text-muted-foreground">{t('edit.accountStatus')}</span>
              <Badge variant={user.isActive ? 'default' : 'secondary'}>
                {user.isActive ? t('status.active') : t('status.disabled')}
              </Badge>
            </div>

            {/* 创建时间 */}
            <div className="flex items-center justify-between text-sm">
              <span className="text-muted-foreground">{t('edit.createdAt')}</span>
              <span>{new Date(user.createdAt).toLocaleString()}</span>
            </div>
          </TabsContent>

          <TabsContent value="quota" className="space-y-4 mt-4">
            {/* 当前角色 */}
            <div className="flex items-center justify-between">
              <span className="text-sm text-muted-foreground">{t('edit.currentRole')}</span>
              <RoleBadge role={originalRole} />
            </div>

            <Separator />

            {/* 角色选择 */}
            <div className="space-y-2">
              <Label className="font-medium">{t('edit.changeRole')}</Label>
              <RoleSelector
                value={role}
                onChange={setRole}
                showQuotaInfo={false}
              />
              <RolePermissionSummary role={role} className="rounded-md border p-3" />
              {roleChanged && (
                <Alert>
                  <Info className="h-4 w-4" />
                  <AlertDescription>
                    {t('edit.roleChangeNotice')}
                  </AlertDescription>
                </Alert>
              )}
            </div>

            <Separator />

            {/* 当前配额使用情况 */}
            <div className="space-y-2">
              <Label className="font-medium">{t('edit.currentQuotaUsage')}</Label>
              <QuotaDisplay
                storageLimit={user.storageQuota}
                storageUsed={user.storageUsed}
                singleFileLimit={DefaultRoleQuotas[user.role].singleFileLimit}
                unlimitedStorage={user.storageQuota < 0}
              />
            </div>

            <Separator />

            {/* 配额设置 */}
            <div className="space-y-2">
              <Label className="font-medium">{t('edit.quotaSettings')}</Label>
              <QuotaSettings
                value={quotaSettings}
                onChange={setQuotaSettings}
                storageUsed={user.storageUsed}
                role={role}
                showUsageProgress
                compact
              />
            </div>
          </TabsContent>
        </Tabs>

        <DialogFooter className="mt-4">
          <Button variant="outline" onClick={onClose} disabled={isLoading}>
            {tc('actions.cancel')}
          </Button>
          <Button 
            onClick={handleSubmit} 
            disabled={isLoading || !hasChanges}
          >
            {isLoading ? (
              <>
                <Loader2 className="mr-2 h-4 w-4 animate-spin" />
                {t('edit.saving')}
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
