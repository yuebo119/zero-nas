'use client';

import { useState, useEffect, useCallback } from 'react';
import { useTranslations } from 'next-intl';
import { toast } from 'sonner';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Switch } from '@/components/ui/switch';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Loader2, RotateCcw, Save, ShieldAlert } from 'lucide-react';
import { useLoginProtection, useUpdateLoginProtection } from '@/hooks/useSecurity';
import type { LoginProtection } from '@/types/security';

/** 各字段的服务端约束边界，超出即前端拦截 */
const LIMITS = {
  maxFailedAttempts: { min: 1, max: 20 },
  lockoutDurationMinutes: { min: 1, max: 1440 },
  captchaThreshold: { min: 1, max: 10 },
} as const;

interface FormState {
  isEnabled: boolean;
  maxFailedAttempts: string;
  lockoutDurationMinutes: string;
  ipWhitelistEnabled: boolean;
  ipWhitelistText: string;
  captchaEnabled: boolean;
  captchaThreshold: string;
}

function toForm(data: LoginProtection): FormState {
  return {
    isEnabled: data.isEnabled,
    maxFailedAttempts: String(data.maxFailedAttempts),
    lockoutDurationMinutes: String(data.lockoutDurationMinutes),
    ipWhitelistEnabled: data.ipWhitelistEnabled,
    ipWhitelistText: (data.ipWhitelist ?? []).join('\n'),
    captchaEnabled: data.captchaEnabled,
    captchaThreshold: String(data.captchaThreshold),
  };
}

/** 解析 IP 白名单文本，返回去空去重后的条目 */
function parseIpList(text: string): string[] {
  return [...new Set(text.split('\n').map((line) => line.trim()).filter(Boolean))];
}

/**
 * 登录保护面板
 * 配置失败登录锁定、锁定时长、验证码阈值与 IP 白名单
 */
export function LoginProtectionPanel() {
  const t = useTranslations('security.protection');
  const tc = useTranslations('common.actions');
  const { data, isLoading } = useLoginProtection();
  const update = useUpdateLoginProtection();

  const [form, setForm] = useState<FormState | null>(null);
  const [dirty, setDirty] = useState(false);

  useEffect(() => {
    if (data && !dirty) setForm(toForm(data));
  }, [data, dirty]);

  const patch = useCallback((next: Partial<FormState>) => {
    setForm((prev) => (prev ? { ...prev, ...next } : prev));
    setDirty(true);
  }, []);

  const handleReset = useCallback(() => {
    if (data) setForm(toForm(data));
    setDirty(false);
  }, [data]);

  const handleSave = useCallback(async () => {
    if (!form) return;

    const maxFailedAttempts = Number(form.maxFailedAttempts);
    const lockoutDurationMinutes = Number(form.lockoutDurationMinutes);
    const captchaThreshold = Number(form.captchaThreshold);

    if (!Number.isInteger(maxFailedAttempts) || maxFailedAttempts < LIMITS.maxFailedAttempts.min || maxFailedAttempts > LIMITS.maxFailedAttempts.max) {
      toast.error(t('invalidMaxAttempts', LIMITS.maxFailedAttempts));
      return;
    }
    if (!Number.isInteger(lockoutDurationMinutes) || lockoutDurationMinutes < LIMITS.lockoutDurationMinutes.min || lockoutDurationMinutes > LIMITS.lockoutDurationMinutes.max) {
      toast.error(t('invalidLockout', LIMITS.lockoutDurationMinutes));
      return;
    }
    if (form.captchaEnabled && (!Number.isInteger(captchaThreshold) || captchaThreshold < LIMITS.captchaThreshold.min || captchaThreshold > LIMITS.captchaThreshold.max)) {
      toast.error(t('invalidCaptchaThreshold', LIMITS.captchaThreshold));
      return;
    }

    await update.mutateAsync({
      isEnabled: form.isEnabled,
      maxFailedAttempts,
      lockoutDurationMinutes,
      ipWhitelistEnabled: form.ipWhitelistEnabled,
      ipWhitelist: parseIpList(form.ipWhitelistText),
      captchaEnabled: form.captchaEnabled,
      captchaThreshold,
    });
    setDirty(false);
    toast.success(t('saved'));
  }, [form, update, t]);

  if (isLoading || !form) {
    return (
      <div className="flex items-center justify-center py-16">
        <Loader2 className="h-8 w-8 animate-spin text-muted-foreground" />
      </div>
    );
  }

  const whitelistCount = parseIpList(form.ipWhitelistText).length;

  return (
    <div className="space-y-6">
      <p className="text-sm text-muted-foreground">{t('description')}</p>

      {/* 生效范围说明：失败锁定已接入强制链路，其余两项仅保存配置 */}
      <p className="text-xs text-muted-foreground rounded-md border bg-muted/40 px-3 py-2">
        {t('enforcedNote')}
      </p>

      {/* 总开关 */}
      <div className="flex items-center justify-between rounded-lg border p-4">
        <div className="space-y-0.5">
          <Label htmlFor="protection-enabled">{t('enable')}</Label>
          <p className="text-xs text-muted-foreground">{t('enableHint')}</p>
        </div>
        <Switch
          id="protection-enabled"
          checked={form.isEnabled}
          onCheckedChange={(checked) => patch({ isEnabled: checked })}
        />
      </div>

      {form.isEnabled && (
        <>
          {/* 失败锁定 */}
          <div className="grid gap-4 sm:grid-cols-2">
            <div className="space-y-2">
              <Label htmlFor="max-attempts">{t('maxFailedAttempts')}</Label>
              <Input
                id="max-attempts"
                type="number"
                inputMode="numeric"
                min={LIMITS.maxFailedAttempts.min}
                max={LIMITS.maxFailedAttempts.max}
                value={form.maxFailedAttempts}
                onChange={(e) => patch({ maxFailedAttempts: e.target.value })}
              />
              <p className="text-xs text-muted-foreground">{t('maxFailedAttemptsHint')}</p>
            </div>
            <div className="space-y-2">
              <Label htmlFor="lockout-duration">{t('lockoutDuration')}</Label>
              <Input
                id="lockout-duration"
                type="number"
                inputMode="numeric"
                min={LIMITS.lockoutDurationMinutes.min}
                max={LIMITS.lockoutDurationMinutes.max}
                value={form.lockoutDurationMinutes}
                onChange={(e) => patch({ lockoutDurationMinutes: e.target.value })}
              />
              <p className="text-xs text-muted-foreground">{t('lockoutDurationHint')}</p>
            </div>
          </div>

          {/* 验证码 */}
          <div className="space-y-3 rounded-lg border p-4">
            <div className="flex items-center justify-between">
              <div className="space-y-0.5">
                <Label htmlFor="captcha-enabled">{t('captcha')}</Label>
                <p className="text-xs text-muted-foreground">{t('captchaHint')}</p>
              </div>
              <Switch
                id="captcha-enabled"
                checked={form.captchaEnabled}
                onCheckedChange={(checked) => patch({ captchaEnabled: checked })}
              />
            </div>
            {form.captchaEnabled && (
              <>
                <div className="space-y-2">
                  <Label htmlFor="captcha-threshold">{t('captchaThreshold')}</Label>
                  <Input
                    id="captcha-threshold"
                    type="number"
                    inputMode="numeric"
                    min={LIMITS.captchaThreshold.min}
                    max={LIMITS.captchaThreshold.max}
                    className="max-w-[160px]"
                    value={form.captchaThreshold}
                    onChange={(e) => patch({ captchaThreshold: e.target.value })}
                  />
                </div>
                <p className="text-xs text-amber-600 dark:text-amber-400">{t('captchaNotEnforced')}</p>
              </>
            )}
          </div>

          {/* IP 白名单 */}
          <div className="space-y-3 rounded-lg border p-4">
            <div className="flex items-center justify-between">
              <div className="space-y-0.5">
                <Label htmlFor="whitelist-enabled">{t('ipWhitelist')}</Label>
                <p className="text-xs text-muted-foreground">{t('ipWhitelistHint')}</p>
              </div>
              <Switch
                id="whitelist-enabled"
                checked={form.ipWhitelistEnabled}
                onCheckedChange={(checked) => patch({ ipWhitelistEnabled: checked })}
              />
            </div>
            {form.ipWhitelistEnabled && (
              <>
                <div className="space-y-2">
                  <Label htmlFor="whitelist-text">{t('ipWhitelistLabel')}</Label>
                  <textarea
                    id="whitelist-text"
                    rows={4}
                    spellCheck={false}
                    placeholder={'192.168.1.10\n192.168.1.20'}
                    className="flex w-full rounded-md border border-input bg-transparent px-3 py-2 text-sm shadow-sm placeholder:text-muted-foreground focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring font-mono"
                    value={form.ipWhitelistText}
                    onChange={(e) => patch({ ipWhitelistText: e.target.value })}
                  />
                  <p className="text-xs text-muted-foreground">
                    {t('ipWhitelistCount', { count: whitelistCount })}
                  </p>
                </div>
                <p className="text-xs text-amber-600 dark:text-amber-400">{t('ipWhitelistNotEnforced')}</p>
              </>
            )}
          </div>

          {form.isEnabled && Number(form.maxFailedAttempts) <= 2 && (
            <Alert variant="destructive">
              <ShieldAlert className="h-4 w-4" />
              <AlertDescription>{t('selfLockWarning')}</AlertDescription>
            </Alert>
          )}
        </>
      )}

      <div className="flex items-center gap-2">
        <Button size="sm" onClick={handleSave} disabled={!dirty || update.isPending}>
          {update.isPending ? (
            <Loader2 className="h-4 w-4 mr-1 animate-spin" />
          ) : (
            <Save className="h-4 w-4 mr-1" />
          )}
          {tc('save')}
        </Button>
        <Button size="sm" variant="outline" onClick={handleReset} disabled={!dirty || update.isPending}>
          <RotateCcw className="h-4 w-4 mr-1" />
          {tc('reset')}
        </Button>
      </div>
    </div>
  );
}
