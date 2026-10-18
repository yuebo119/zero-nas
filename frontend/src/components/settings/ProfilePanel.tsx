'use client';

import { useState, useEffect, useCallback } from 'react';
import { useTranslations } from 'next-intl';
import { toast } from 'sonner';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Separator } from '@/components/ui/separator';
import { Loader2, Save, KeyRound, UserCog } from 'lucide-react';
import {
  useCurrentUser,
  useUpdateCurrentUser,
  useChangePassword,
} from '@/hooks/useUsers';
import { useAuthStore } from '@/stores/authStore';

/**
 * 个人资料面板
 * 修改昵称与头像地址，以及当前账号的登录密码
 */
export function ProfilePanel() {
  const t = useTranslations('settings.profile');
  const tc = useTranslations('common.actions');
  const { data: user, isLoading } = useCurrentUser();
  const updateProfile = useUpdateCurrentUser();
  const changePassword = useChangePassword();
  const setAuthUser = useAuthStore((s) => s.setUser);

  const [username, setUsername] = useState('');
  const [email, setEmail] = useState('');
  const [avatar, setAvatar] = useState('');
  const [profileDirty, setProfileDirty] = useState(false);

  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');

  useEffect(() => {
    if (user && !profileDirty) {
      setUsername(user.username ?? '');
      setEmail(user.email ?? '');
      setAvatar(user.avatar ?? '');
    }
  }, [user, profileDirty]);

  const handleSaveProfile = useCallback(async () => {
    const trimmed = username.trim();
    if (!trimmed) {
      toast.error(t('usernameRequired'));
      return;
    }
    try {
      const updated = await updateProfile.mutateAsync({
        username: trimmed,
        email: email.trim() || undefined,
        avatar: avatar.trim() || undefined,
      });
      // 同步登录态里会随资料变更的字段，避免顶部导航仍显示旧昵称
      const current = useAuthStore.getState().user;
      if (current) {
        setAuthUser({
          ...current,
          username: updated.username,
          email: updated.email,
          avatar: updated.avatar,
        });
      }
      setProfileDirty(false);
      toast.success(t('profileSaved'));
    } catch {
      toast.error(t('profileSaveFailed'));
    }
  }, [username, email, avatar, updateProfile, setAuthUser, t]);

  const handleChangePassword = useCallback(async () => {
    if (newPassword.length < 8) {
      toast.error(t('passwordTooShort'));
      return;
    }
    if (newPassword !== confirmPassword) {
      toast.error(t('passwordMismatch'));
      return;
    }
    try {
      await changePassword.mutateAsync({ currentPassword, newPassword });
      setCurrentPassword('');
      setNewPassword('');
      setConfirmPassword('');
      toast.success(t('passwordChanged'));
    } catch {
      toast.error(t('passwordChangeFailed'));
    }
  }, [currentPassword, newPassword, confirmPassword, changePassword, t]);

  if (isLoading) {
    return (
      <div className="flex items-center justify-center py-16">
        <Loader2 className="h-8 w-8 animate-spin text-muted-foreground" />
      </div>
    );
  }

  const passwordReady = currentPassword.length > 0 && newPassword.length > 0 && confirmPassword.length > 0;

  return (
    <div className="space-y-6">
      {/* 基本资料 */}
      <Card>
        <CardHeader>
          <CardTitle className="flex items-center gap-2 text-lg">
            <UserCog className="h-5 w-5" />
            {t('basicTitle')}
          </CardTitle>
          <CardDescription>{t('basicDescription')}</CardDescription>
        </CardHeader>
        <CardContent className="space-y-4">
          <div className="space-y-2">
            <Label htmlFor="profile-username">{t('username')}</Label>
            <Input
              id="profile-username"
              value={username}
              maxLength={50}
              onChange={(e) => {
                setUsername(e.target.value);
                setProfileDirty(true);
              }}
            />
          </div>
          <div className="space-y-2">
            <Label htmlFor="profile-email">{t('email')}</Label>
            <Input
              id="profile-email"
              type="email"
              value={email}
              maxLength={100}
              onChange={(e) => {
                setEmail(e.target.value);
                setProfileDirty(true);
              }}
            />
          </div>
          <div className="space-y-2">
            <Label htmlFor="profile-avatar">{t('avatar')}</Label>
            <Input
              id="profile-avatar"
              value={avatar}
              placeholder="https://"
              onChange={(e) => {
                setAvatar(e.target.value);
                setProfileDirty(true);
              }}
            />
            <p className="text-xs text-muted-foreground">{t('avatarHint')}</p>
          </div>
          <div className="flex items-center gap-2">
            <Button size="sm" onClick={handleSaveProfile} disabled={!profileDirty || updateProfile.isPending}>
              {updateProfile.isPending ? (
                <Loader2 className="h-4 w-4 mr-1 animate-spin" />
              ) : (
                <Save className="h-4 w-4 mr-1" />
              )}
              {tc('save')}
            </Button>
            <span className="text-xs text-muted-foreground">
              {t('roleLabel')}: {user?.role === 'admin' ? t('roleAdmin') : t('roleUser')}
            </span>
          </div>
        </CardContent>
      </Card>

      {/* 修改密码 */}
      <Card>
        <CardHeader>
          <CardTitle className="flex items-center gap-2 text-lg">
            <KeyRound className="h-5 w-5" />
            {t('passwordTitle')}
          </CardTitle>
          <CardDescription>{t('passwordDescription')}</CardDescription>
        </CardHeader>
        <CardContent className="space-y-4">
          <div className="space-y-2">
            <Label htmlFor="current-password">{t('currentPassword')}</Label>
            <Input
              id="current-password"
              type="password"
              autoComplete="current-password"
              value={currentPassword}
              onChange={(e) => setCurrentPassword(e.target.value)}
            />
          </div>
          <Separator />
          <div className="space-y-2">
            <Label htmlFor="new-password">{t('newPassword')}</Label>
            <Input
              id="new-password"
              type="password"
              autoComplete="new-password"
              value={newPassword}
              onChange={(e) => setNewPassword(e.target.value)}
            />
            <p className="text-xs text-muted-foreground">{t('passwordHint')}</p>
          </div>
          <div className="space-y-2">
            <Label htmlFor="confirm-password">{t('confirmPassword')}</Label>
            <Input
              id="confirm-password"
              type="password"
              autoComplete="new-password"
              value={confirmPassword}
              onChange={(e) => setConfirmPassword(e.target.value)}
            />
          </div>
          <Button size="sm" onClick={handleChangePassword} disabled={!passwordReady || changePassword.isPending}>
            {changePassword.isPending ? (
              <Loader2 className="h-4 w-4 mr-1 animate-spin" />
            ) : (
              <KeyRound className="h-4 w-4 mr-1" />
            )}
            {t('changePassword')}
          </Button>
        </CardContent>
      </Card>
    </div>
  );
}
