'use client';

/**
 * 两步验证设置组件
 */

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import { Shield, ShieldCheck, Loader2, Copy, Check } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { useEnableTwoFactor, useVerifyTwoFactor, useDisableTwoFactor } from '@/hooks/useSecurity';
import type { TwoFactorSettings, TwoFactorSetupResponse } from '@/types/security';

interface TwoFactorSetupProps {
  settings: TwoFactorSettings | undefined;
  isLoading: boolean;
}

export function TwoFactorSetup({ settings, isLoading }: TwoFactorSetupProps) {
  const t = useTranslations('security.twoFactor');
  const tCommon = useTranslations('common.actions');

  const [setupOpen, setSetupOpen] = useState(false);
  const [setupData, setSetupData] = useState<TwoFactorSetupResponse | null>(null);
  const [verifyCode, setVerifyCode] = useState('');
  const [copiedSecret, setCopiedSecret] = useState(false);
  const [disableOpen, setDisableOpen] = useState(false);
  const [disableCode, setDisableCode] = useState('');

  const enableTwoFactor = useEnableTwoFactor();
  const verifyTwoFactor = useVerifyTwoFactor();
  const disableTwoFactor = useDisableTwoFactor();

  const handleEnable = async () => {
    const data = await enableTwoFactor.mutateAsync({ method: 'Authenticator' });
    setSetupData(data);
    setSetupOpen(true);
  };

  const handleVerify = async () => {
    await verifyTwoFactor.mutateAsync(verifyCode);
    setSetupOpen(false);
    setSetupData(null);
    setVerifyCode('');
  };

  const handleDisable = async () => {
    try {
      await disableTwoFactor.mutateAsync(disableCode);
      setDisableOpen(false);
      setDisableCode('');
    } catch {
      // 错误由全局 mutation onError 统一提示，保留弹窗让用户重试
    }
  };

  const copySecret = () => {
    if (setupData?.secret) {
      navigator.clipboard.writeText(setupData.secret);
      setCopiedSecret(true);
      setTimeout(() => setCopiedSecret(false), 2000);
    }
  };

  if (isLoading) {
    return (
      <Card>
        <CardHeader>
          <CardTitle>{t('title')}</CardTitle>
        </CardHeader>
        <CardContent>
          <div className="h-20 bg-muted animate-pulse rounded-lg" />
        </CardContent>
      </Card>
    );
  }

  return (
    <>
      <Card>
        <CardHeader>
          <CardTitle className="flex items-center gap-2">
            {settings?.isEnabled ? (
              <ShieldCheck className="h-5 w-5 text-green-500" />
            ) : (
              <Shield className="h-5 w-5" />
            )}
            {t('title')}
          </CardTitle>
          <CardDescription>
            {t('description')}
          </CardDescription>
        </CardHeader>
        <CardContent>
          {settings?.isEnabled ? (
            <div className="space-y-4">
              <div className="flex items-center justify-between p-4 bg-green-500/10 rounded-lg">
                <div>
                  <p className="font-medium text-green-600">{t('enabled')}</p>
                  <p className="text-sm text-muted-foreground">
                    {t('enabledAt', { time: settings.enabledAt ? new Date(settings.enabledAt).toLocaleString() : '-' })}
                  </p>
                </div>
                <Button variant="outline" onClick={() => setDisableOpen(true)} disabled={disableTwoFactor.isPending}>
                  {disableTwoFactor.isPending ? (
                    <Loader2 className="h-4 w-4 animate-spin" />
                  ) : (
                    t('disable')
                  )}
                </Button>
              </div>
            </div>
          ) : (
            <div className="space-y-4">
              <p className="text-sm text-muted-foreground">
                {t('enableDescription')}
              </p>
              <Button onClick={handleEnable} disabled={enableTwoFactor.isPending}>
                {enableTwoFactor.isPending ? (
                  <>
                    <Loader2 className="h-4 w-4 mr-2 animate-spin" />
                    {t('settingUp')}
                  </>
                ) : (
                  t('enable')
                )}
              </Button>
            </div>
          )}
        </CardContent>
      </Card>

      <Dialog open={setupOpen} onOpenChange={setSetupOpen}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle>{t('setupTitle')}</DialogTitle>
            <DialogDescription>
              {t('setupDescription')}
            </DialogDescription>
          </DialogHeader>

          {setupData && (
            <div className="space-y-4 py-4">
              <div className="flex justify-center">
                <div className="p-4 bg-white rounded-lg">
                  {/* 这里应该显示 QR 码，简化处理显示密钥 */}
                  <div className="w-48 h-48 bg-muted flex items-center justify-center text-center text-sm text-muted-foreground">
                    {t('scanQrCode')}
                  </div>
                </div>
              </div>

              <div className="space-y-2">
                <Label>{t('secret')}</Label>
                <div className="flex gap-2">
                  <Input value={setupData.secret} readOnly className="font-mono" />
                  <Button variant="outline" size="icon" onClick={copySecret} aria-label={tCommon('copySecret')}>
                    {copiedSecret ? <Check className="h-4 w-4" /> : <Copy className="h-4 w-4" />}
                  </Button>
                </div>
              </div>

              <div className="space-y-2">
                <Label>{t('verificationCode')}</Label>
                <Input
                  placeholder={t('verificationCodePlaceholder')}
                  value={verifyCode}
                  onChange={(e) => setVerifyCode(e.target.value)}
                  maxLength={6}
                />
              </div>

              <div className="space-y-2">
                <Label>{t('backupCodes')}</Label>
                <div className="grid grid-cols-2 gap-2 p-3 bg-muted rounded-lg">
                  {setupData.backupCodes.slice(0, 6).map((code, i) => (
                    <code key={i} className="text-sm">{code}</code>
                  ))}
                </div>
                <p className="text-xs text-muted-foreground">
                  {t('backupCodesHint')}
                </p>
              </div>
            </div>
          )}

          <DialogFooter>
            <Button variant="outline" onClick={() => setSetupOpen(false)}>
              {tCommon('cancel')}
            </Button>
            <Button
              onClick={handleVerify}
              disabled={verifyCode.length !== 6 || verifyTwoFactor.isPending}
            >
              {verifyTwoFactor.isPending ? (
                <Loader2 className="h-4 w-4 animate-spin" />
              ) : (
                t('verifyAndEnable')
              )}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      <Dialog open={disableOpen} onOpenChange={setDisableOpen}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle>{t('disableTitle')}</DialogTitle>
            <DialogDescription>{t('disableDescription')}</DialogDescription>
          </DialogHeader>
          <div className="space-y-2 py-4">
            <Label>{t('verificationCode')}</Label>
            <Input
              placeholder={t('disableCodePlaceholder')}
              value={disableCode}
              onChange={(e) => setDisableCode(e.target.value)}
              maxLength={8}
            />
          </div>
          <DialogFooter>
            <Button variant="outline" onClick={() => setDisableOpen(false)}>
              {tCommon('cancel')}
            </Button>
            <Button
              variant="destructive"
              onClick={handleDisable}
              disabled={disableCode.trim().length < 6 || disableTwoFactor.isPending}
            >
              {disableTwoFactor.isPending ? (
                <Loader2 className="h-4 w-4 animate-spin" />
              ) : (
                t('confirmDisable')
              )}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
