'use client';

/**
 * 创建用户对话框
 * 支持四种角色选择和配额设置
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
import {
  Loader2,
  AlertTriangle,
  UserPlus,
  User,
  Mail,
  Key,
  Eye,
  EyeOff,
} from 'lucide-react';
import { useCreateUser } from '@/hooks/useUsers';
import { RoleSelector } from './RoleSelector';
import { RolePermissionSummary } from './RolePermissionSummary';
import { QuotaSettings, QuotaSettingsValue } from './QuotaSettings';
import type { UserRole } from '@/types/user';
import { DefaultRoleQuotas } from '@/types/user';

interface CreateUserDialogProps {
  isOpen: boolean;
  onClose: () => void;
  onSuccess?: () => void;
}

export function CreateUserDialog({ isOpen, onClose, onSuccess }: CreateUserDialogProps) {
  const t = useTranslations('users');
  const tc = useTranslations('common');
  // 基本信息
  const [username, setUsername] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  
  // 角色
  const [role, setRole] = useState<UserRole>('user');
  
  // 配额设置
  const [quotaSettings, setQuotaSettings] = useState<QuotaSettingsValue>(() => ({
    storageLimit: DefaultRoleQuotas.user.storageLimit,
    singleFileLimit: DefaultRoleQuotas.user.singleFileLimit,
    unlimitedStorage: DefaultRoleQuotas.user.unlimitedStorage,
  }));
  
  // 是否使用自定义配额
  const [useCustomQuota, setUseCustomQuota] = useState(false);
  
  // 当前标签页
  const [activeTab, setActiveTab] = useState('basic');
  
  // 错误信息
  const [error, setError] = useState<string | null>(null);

  const createUser = useCreateUser();

  // 当角色变更时，更新默认配额
  useEffect(() => {
    if (!useCustomQuota) {
      const defaults = DefaultRoleQuotas[role];
      setQuotaSettings({
        storageLimit: defaults.storageLimit,
        singleFileLimit: defaults.singleFileLimit,
        unlimitedStorage: defaults.unlimitedStorage,
      });
    }
  }, [role, useCustomQuota]);

  // 重置表单
  useEffect(() => {
    if (isOpen) {
      setUsername('');
      setEmail('');
      setPassword('');
      setRole('user');
      setQuotaSettings({
        storageLimit: DefaultRoleQuotas.user.storageLimit,
        singleFileLimit: DefaultRoleQuotas.user.singleFileLimit,
        unlimitedStorage: DefaultRoleQuotas.user.unlimitedStorage,
      });
      setUseCustomQuota(false);
      setActiveTab('basic');
      setError(null);
    }
  }, [isOpen]);

  // 计算最终配额值
  const finalQuota = useMemo(() => {
    if (useCustomQuota) {
      return quotaSettings;
    }
    const defaults = DefaultRoleQuotas[role];
    return {
      storageLimit: defaults.storageLimit,
      singleFileLimit: defaults.singleFileLimit,
      unlimitedStorage: defaults.unlimitedStorage,
    };
  }, [useCustomQuota, quotaSettings, role]);

  const handleSubmit = async () => {
    setError(null);

    // 验证基本信息
    if (!username.trim()) {
      setError(t('create.validation.usernameRequired'));
      setActiveTab('basic');
      return;
    }

    if (!email.trim()) {
      setError(t('create.validation.emailRequired'));
      setActiveTab('basic');
      return;
    }

    // 验证邮箱格式
    const emailRegex = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
    if (!emailRegex.test(email)) {
      setError(t('create.validation.emailInvalid'));
      setActiveTab('basic');
      return;
    }

    if (password.length < 6) {
      setError(t('create.validation.passwordMinLength'));
      setActiveTab('basic');
      return;
    }

    try {
      await createUser.mutateAsync({
        username: username.trim(),
        email: email.trim(),
        password,
        role,
        storageQuota: finalQuota.unlimitedStorage ? -1 : finalQuota.storageLimit,
      });
      onSuccess?.();
      onClose();
    } catch (err) {
      setError(err instanceof Error ? err.message : t('create.validation.createFailed'));
    }
  };

  return (
    <Dialog open={isOpen} onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="sm:max-w-[500px]">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <UserPlus className="h-5 w-5" />
            {t('create.title')}
          </DialogTitle>
          <DialogDescription>
            {t('create.description')}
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
            <TabsTrigger value="basic">{t('create.basicInfo')}</TabsTrigger>
            <TabsTrigger value="quota">{t('create.roleAndQuota')}</TabsTrigger>
          </TabsList>

          <TabsContent value="basic" className="space-y-4 mt-4">
            {/* 用户名 */}
            <div className="space-y-2">
              <Label htmlFor="create-username" className="flex items-center gap-2">
                <User className="h-4 w-4" />
                {t('create.username')}
              </Label>
              <Input
                id="create-username"
                value={username}
                onChange={(e) => setUsername(e.target.value)}
                placeholder={t('create.usernamePlaceholder')}
                autoComplete="off"
              />
            </div>

            {/* 邮箱 */}
            <div className="space-y-2">
              <Label htmlFor="create-email" className="flex items-center gap-2">
                <Mail className="h-4 w-4" />
                {t('create.email')}
              </Label>
              <Input
                id="create-email"
                type="email"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                placeholder={t('create.emailPlaceholder')}
                autoComplete="off"
              />
            </div>

            {/* 密码 */}
            <div className="space-y-2">
              <Label htmlFor="create-password" className="flex items-center gap-2">
                <Key className="h-4 w-4" />
                {t('create.password')}
              </Label>
              <div className="relative">
                <Input
                  id="create-password"
                  type={showPassword ? 'text' : 'password'}
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  placeholder={t('create.passwordPlaceholder')}
                  className="pr-10"
                  autoComplete="new-password"
                />
                <button
                  type="button"
                  onClick={() => setShowPassword(!showPassword)}
                  className="absolute right-3 top-1/2 -translate-y-1/2 text-muted-foreground hover:text-foreground"
                >
                  {showPassword ? <EyeOff className="h-4 w-4" /> : <Eye className="h-4 w-4" />}
                </button>
              </div>
            </div>
          </TabsContent>

          <TabsContent value="quota" className="space-y-4 mt-4">
            {/* 角色选择 */}
            <div className="space-y-2">
              <Label className="font-medium">{t('create.userRole')}</Label>
              <RoleSelector
                value={role}
                onChange={setRole}
                showQuotaInfo={!useCustomQuota}
              />
              <RolePermissionSummary role={role} className="rounded-md border p-3" />
            </div>

            <Separator />

            {/* 自定义配额开关 */}
            <div className="flex items-center justify-between">
              <div>
                <Label className="font-medium">{t('create.customQuota')}</Label>
                <p className="text-xs text-muted-foreground mt-0.5">
                  {t('create.customQuotaDesc')}
                </p>
              </div>
              <Button
                variant={useCustomQuota ? 'default' : 'outline'}
                size="sm"
                onClick={() => setUseCustomQuota(!useCustomQuota)}
              >
                {useCustomQuota ? t('create.useCustom') : t('create.useDefault')}
              </Button>
            </div>

            {/* 配额设置 */}
            {useCustomQuota && (
              <QuotaSettings
                value={quotaSettings}
                onChange={setQuotaSettings}
                role={role}
                compact
              />
            )}
          </TabsContent>
        </Tabs>

        <DialogFooter className="mt-4">
          <Button variant="outline" onClick={onClose} disabled={createUser.isPending}>
            {tc('actions.cancel')}
          </Button>
          <Button onClick={handleSubmit} disabled={createUser.isPending}>
            {createUser.isPending ? (
              <>
                <Loader2 className="mr-2 h-4 w-4 animate-spin" />
                {t('create.creating')}
              </>
            ) : (
              t('actions.createUser')
            )}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
