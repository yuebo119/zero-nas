'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import {
  usePasskeys,
  useRegisterPasskey,
  useDeletePasskey,
  type PasskeyCredential,
} from '@/hooks/usePasskeys';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Fingerprint, Plus, Trash2, Loader2, AlertCircle, KeyRound } from 'lucide-react';

/**
 * Passkey（FIDO2/WebAuthn）管理面板
 * 注册新凭据（需浏览器支持 + 安全上下文）、删除、查看最近使用
 */
export function PasskeyPanel() {
  const t = useTranslations('security.passkeys');
  const tc = useTranslations('common.actions');
  const { data: passkeys, isLoading } = usePasskeys();
  const register = useRegisterPasskey();
  const remove = useDeletePasskey();

  const [registerOpen, setRegisterOpen] = useState(false);
  const [nickname, setNickname] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [confirmDelete, setConfirmDelete] = useState<PasskeyCredential | null>(null);

  // WebAuthn 仅在安全上下文（HTTPS 或 localhost）可用
  const webAuthnSupported =
    typeof window !== 'undefined' && typeof window.PublicKeyCredential !== 'undefined';

  const handleRegister = async () => {
    setError(null);
    try {
      await register.mutateAsync(nickname.trim() || undefined);
      setNickname('');
      setRegisterOpen(false);
    } catch (err) {
      setError(err instanceof Error ? err.message : t('registerFailed'));
    }
  };

  return (
    <div className="space-y-4">
      <div className="flex items-start justify-between gap-4">
        <div>
          <p className="text-sm text-muted-foreground">{t('description')}</p>
          <p className="text-xs text-muted-foreground mt-1">{t('requirement')}</p>
        </div>
        <Button size="sm" onClick={() => setRegisterOpen(true)} disabled={!webAuthnSupported}>
          <Plus className="h-4 w-4 mr-1" />
          {t('register')}
        </Button>
      </div>

      {!webAuthnSupported && (
        <div className="flex items-start gap-2 rounded-md border border-amber-500/40 bg-amber-500/10 p-3 text-sm text-amber-700 dark:text-amber-400">
          <AlertCircle className="h-4 w-4 mt-0.5 shrink-0" />
          <span>{t('unsupported')}</span>
        </div>
      )}

      {isLoading ? (
        <div className="flex items-center justify-center py-16">
          <Loader2 className="h-8 w-8 animate-spin text-muted-foreground" />
        </div>
      ) : !passkeys || passkeys.length === 0 ? (
        <div className="flex flex-col items-center justify-center py-16 text-muted-foreground">
          <Fingerprint className="h-12 w-12 mb-3 opacity-50" />
          <p className="text-sm">{t('empty')}</p>
        </div>
      ) : (
        <div className="space-y-3">
          {passkeys.map((passkey) => (
            <Card key={passkey.id}>
              <CardContent className="p-4">
                <div className="flex items-start justify-between gap-4">
                  <div className="flex-1 min-w-0">
                    <div className="flex items-center gap-2">
                      <KeyRound className="h-4 w-4 text-muted-foreground shrink-0" />
                      <p className="text-sm font-medium truncate">
                        {passkey.nickname || t('unnamed')}
                      </p>
                      <Badge variant="outline" className="text-xs">
                        {t('signCount', { count: passkey.signCount })}
                      </Badge>
                    </div>
                    <p className="text-xs text-muted-foreground mt-1 font-mono truncate" title={passkey.credentialId}>
                      {passkey.credentialId}
                    </p>
                    <p className="text-xs text-muted-foreground mt-0.5">
                      {passkey.lastUsedAt
                        ? t('lastUsed', { date: new Date(passkey.lastUsedAt).toLocaleString() })
                        : t('neverUsed')}
                      {' · '}
                      {t('createdAt', { date: new Date(passkey.createdAt).toLocaleDateString() })}
                    </p>
                  </div>
                  <Button
                    variant="ghost"
                    size="sm"
                    className="h-8 w-8 p-0 hover:text-destructive shrink-0"
                    onClick={() => setConfirmDelete(passkey)}
                    disabled={remove.isPending}
                    title={t('delete')}
                  >
                    <Trash2 className="h-4 w-4" />
                  </Button>
                </div>
              </CardContent>
            </Card>
          ))}
        </div>
      )}

      {/* 注册对话框 */}
      <Dialog open={registerOpen} onOpenChange={setRegisterOpen}>
        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle>{t('registerTitle')}</DialogTitle>
            <DialogDescription>{t('registerDescription')}</DialogDescription>
          </DialogHeader>

          <div className="space-y-3">
            <div>
              <label className="text-sm font-medium">{t('nickname')}</label>
              <Input
                value={nickname}
                onChange={(e) => setNickname(e.target.value)}
                placeholder={t('nicknamePlaceholder')}
                maxLength={50}
              />
            </div>
            {error && <p className="text-sm text-destructive">{error}</p>}
          </div>

          <DialogFooter>
            <Button variant="outline" onClick={() => setRegisterOpen(false)}>
              {tc('cancel')}
            </Button>
            <Button onClick={handleRegister} disabled={register.isPending}>
              {register.isPending ? (
                <Loader2 className="h-4 w-4 mr-1 animate-spin" />
              ) : (
                <Fingerprint className="h-4 w-4 mr-1" />
              )}
              {t('register')}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* 删除确认 */}
      <Dialog open={!!confirmDelete} onOpenChange={(open) => !open && setConfirmDelete(null)}>
        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle>{t('deleteTitle')}</DialogTitle>
            <DialogDescription>{t('deleteDescription')}</DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <Button variant="outline" onClick={() => setConfirmDelete(null)}>
              {tc('cancel')}
            </Button>
            <Button
              variant="destructive"
              disabled={remove.isPending}
              onClick={async () => {
                if (!confirmDelete) return;
                await remove.mutateAsync(confirmDelete.id);
                setConfirmDelete(null);
              }}
            >
              {tc('delete')}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}
