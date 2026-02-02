'use client';

// 两步验证设置组件

import { useState } from 'react';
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
  const [setupOpen, setSetupOpen] = useState(false);
  const [setupData, setSetupData] = useState<TwoFactorSetupResponse | null>(null);
  const [verifyCode, setVerifyCode] = useState('');
  const [copiedSecret, setCopiedSecret] = useState(false);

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
    await disableTwoFactor.mutateAsync();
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
          <CardTitle>两步验证</CardTitle>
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
            两步验证
          </CardTitle>
          <CardDescription>
            使用验证器应用为您的账户添加额外的安全保护
          </CardDescription>
        </CardHeader>
        <CardContent>
          {settings?.isEnabled ? (
            <div className="space-y-4">
              <div className="flex items-center justify-between p-4 bg-green-500/10 rounded-lg">
                <div>
                  <p className="font-medium text-green-600">两步验证已启用</p>
                  <p className="text-sm text-muted-foreground">
                    启用时间: {settings.enabledAt ? new Date(settings.enabledAt).toLocaleString('zh-CN') : '-'}
                  </p>
                </div>
                <Button variant="outline" onClick={handleDisable} disabled={disableTwoFactor.isPending}>
                  {disableTwoFactor.isPending ? (
                    <Loader2 className="h-4 w-4 animate-spin" />
                  ) : (
                    '禁用'
                  )}
                </Button>
              </div>
            </div>
          ) : (
            <div className="space-y-4">
              <p className="text-sm text-muted-foreground">
                两步验证可以大大提高您账户的安全性。启用后，登录时除了密码外，还需要输入验证器应用生成的验证码。
              </p>
              <Button onClick={handleEnable} disabled={enableTwoFactor.isPending}>
                {enableTwoFactor.isPending ? (
                  <>
                    <Loader2 className="h-4 w-4 mr-2 animate-spin" />
                    设置中...
                  </>
                ) : (
                  '启用两步验证'
                )}
              </Button>
            </div>
          )}
        </CardContent>
      </Card>

      <Dialog open={setupOpen} onOpenChange={setSetupOpen}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle>设置两步验证</DialogTitle>
            <DialogDescription>
              使用 Google Authenticator 或其他验证器应用扫描二维码
            </DialogDescription>
          </DialogHeader>

          {setupData && (
            <div className="space-y-4 py-4">
              <div className="flex justify-center">
                <div className="p-4 bg-white rounded-lg">
                  {/* 这里应该显示 QR 码，简化处理显示密钥 */}
                  <div className="w-48 h-48 bg-muted flex items-center justify-center text-center text-sm text-muted-foreground">
                    扫描二维码或手动输入密钥
                  </div>
                </div>
              </div>

              <div className="space-y-2">
                <Label>密钥</Label>
                <div className="flex gap-2">
                  <Input value={setupData.secret} readOnly className="font-mono" />
                  <Button variant="outline" size="icon" onClick={copySecret}>
                    {copiedSecret ? <Check className="h-4 w-4" /> : <Copy className="h-4 w-4" />}
                  </Button>
                </div>
              </div>

              <div className="space-y-2">
                <Label>验证码</Label>
                <Input
                  placeholder="输入 6 位验证码"
                  value={verifyCode}
                  onChange={(e) => setVerifyCode(e.target.value)}
                  maxLength={6}
                />
              </div>

              <div className="space-y-2">
                <Label>备份码</Label>
                <div className="grid grid-cols-2 gap-2 p-3 bg-muted rounded-lg">
                  {setupData.backupCodes.slice(0, 6).map((code, i) => (
                    <code key={i} className="text-sm">{code}</code>
                  ))}
                </div>
                <p className="text-xs text-muted-foreground">
                  请妥善保存这些备份码，当您无法使用验证器时可以使用它们登录
                </p>
              </div>
            </div>
          )}

          <DialogFooter>
            <Button variant="outline" onClick={() => setSetupOpen(false)}>
              取消
            </Button>
            <Button
              onClick={handleVerify}
              disabled={verifyCode.length !== 6 || verifyTwoFactor.isPending}
            >
              {verifyTwoFactor.isPending ? (
                <Loader2 className="h-4 w-4 animate-spin" />
              ) : (
                '验证并启用'
              )}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
