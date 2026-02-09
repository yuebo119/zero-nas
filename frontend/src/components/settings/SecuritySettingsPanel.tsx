"use client";

import { useState, useEffect, useMemo, useCallback } from "react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Card } from "@/components/ui/card";
import { Shield, Lock, Clock, AlertCircle } from "lucide-react";
import {
  useSystemSettings,
  useUpdateSystemSettings,
} from "@/hooks/useSettings";
import type { UpdateSystemSettingsRequest } from "@/types/settings";
import {
  validateRange,
  VALIDATION_RULES,
  getSecuritySettingLabel,
  type ValidationResult,
} from "@/lib/settings-validation";

/**
 * 安全设置面板（管理员）
 * 提供登录保护、会话管理等安全相关设置
 */
export function SecuritySettingsPanel() {
  const t = useTranslations('settings');
  const { data: settings, isLoading, error } = useSystemSettings();
  const updateSettings = useUpdateSystemSettings();

  // 表单状态
  const [maxLoginAttempts, setMaxLoginAttempts] = useState("5");
  const [lockoutDuration, setLockoutDuration] = useState("15");
  const [sessionTimeout, setSessionTimeout] = useState("60");

  // 验证状态
  const [validationErrors, setValidationErrors] = useState<Record<string, string>>({});

  // 初始化表单数据
  useEffect(() => {
    if (settings) {
      setMaxLoginAttempts(settings.security.maxLoginAttempts.toString());
      setLockoutDuration(settings.security.lockoutDurationMinutes.toString());
      setSessionTimeout(settings.security.sessionTimeoutMinutes.toString());
    }
  }, [settings]);

  // 验证单个字段
  const validateField = useCallback((
    field: 'maxLoginAttempts' | 'lockoutDuration' | 'sessionTimeout',
    value: string
  ): ValidationResult => {
    const rule = VALIDATION_RULES[field];
    return validateRange(value, rule);
  }, []);

  // 处理字段变更并验证
  const handleFieldChange = useCallback((
    field: 'maxLoginAttempts' | 'lockoutDuration' | 'sessionTimeout',
    value: string,
    setter: (value: string) => void
  ) => {
    setter(value);
    const result = validateField(field, value);
    setValidationErrors(prev => ({
      ...prev,
      [field]: result.valid ? '' : result.error || '',
    }));
  }, [validateField]);

  // 计算表单是否有效
  const isFormValid = useMemo(() => {
    const maxLoginResult = validateField('maxLoginAttempts', maxLoginAttempts);
    const lockoutResult = validateField('lockoutDuration', lockoutDuration);
    const sessionResult = validateField('sessionTimeout', sessionTimeout);
    return maxLoginResult.valid && lockoutResult.valid && sessionResult.valid;
  }, [maxLoginAttempts, lockoutDuration, sessionTimeout, validateField]);

  // 保存安全设置
  const handleSaveSecuritySettings = useCallback(async () => {
    const maxLoginResult = validateField('maxLoginAttempts', maxLoginAttempts);
    if (!maxLoginResult.valid) {
      toast.error(`${getSecuritySettingLabel('maxLoginAttempts')}: ${maxLoginResult.error}`);
      return;
    }

    const lockoutResult = validateField('lockoutDuration', lockoutDuration);
    if (!lockoutResult.valid) {
      toast.error(`${getSecuritySettingLabel('lockoutDuration')}: ${lockoutResult.error}`);
      return;
    }

    const sessionResult = validateField('sessionTimeout', sessionTimeout);
    if (!sessionResult.valid) {
      toast.error(`${getSecuritySettingLabel('sessionTimeout')}: ${sessionResult.error}`);
      return;
    }

    const request: UpdateSystemSettingsRequest = {
      security: {
        maxLoginAttempts: parseInt(maxLoginAttempts),
        lockoutDurationMinutes: parseInt(lockoutDuration),
        sessionTimeoutMinutes: parseInt(sessionTimeout),
      },
    };

    try {
      await updateSettings.mutateAsync(request);
      toast.success(t('security.toast.saved'));
    } catch {
      toast.error(t('security.toast.saveFailed'));
    }
  }, [maxLoginAttempts, lockoutDuration, sessionTimeout, validateField, updateSettings, t]);

  if (isLoading) {
    return (
      <div className="flex items-center justify-center py-8">
        <div className="animate-spin rounded-full h-8 w-8 border-b-2 border-primary"></div>
      </div>
    );
  }

  if (error) {
    return (
      <div className="text-center py-8 text-destructive">
        {t('security.loadFailed')}
      </div>
    );
  }

  return (
    <div className="space-y-6">
      {/* 登录保护 */}
      <Card className="p-6">
        <div className="flex items-center gap-2 mb-4">
          <Shield className="h-5 w-5 text-primary" />
          <h3 className="text-lg font-semibold">{t('security.loginProtection.title')}</h3>
        </div>
        <div className="space-y-4">
          <div className="space-y-2">
            <Label htmlFor="maxLoginAttempts">{t('security.loginProtection.maxLoginAttempts')}</Label>
            <Input
              id="maxLoginAttempts"
              type="number"
              min={VALIDATION_RULES.maxLoginAttempts.min}
              max={VALIDATION_RULES.maxLoginAttempts.max}
              value={maxLoginAttempts}
              onChange={(e) => handleFieldChange('maxLoginAttempts', e.target.value, setMaxLoginAttempts)}
              placeholder="5"
              className={validationErrors.maxLoginAttempts ? "border-destructive" : ""}
            />
            {validationErrors.maxLoginAttempts ? (
              <p className="text-sm text-destructive flex items-center gap-1">
                <AlertCircle className="h-3 w-3" />
                {validationErrors.maxLoginAttempts}
              </p>
            ) : (
              <p className="text-sm text-muted-foreground">
                {t('security.loginProtection.maxLoginAttemptsHint', { min: VALIDATION_RULES.maxLoginAttempts.min, max: VALIDATION_RULES.maxLoginAttempts.max })}
              </p>
            )}
          </div>
          <div className="space-y-2">
            <div className="flex items-center gap-2">
              <Lock className="h-4 w-4 text-muted-foreground" />
              <Label htmlFor="lockoutDuration">{t('security.loginProtection.lockoutDuration')}</Label>
            </div>
            <Input
              id="lockoutDuration"
              type="number"
              min={VALIDATION_RULES.lockoutDuration.min}
              max={VALIDATION_RULES.lockoutDuration.max}
              value={lockoutDuration}
              onChange={(e) => handleFieldChange('lockoutDuration', e.target.value, setLockoutDuration)}
              placeholder="15"
              className={validationErrors.lockoutDuration ? "border-destructive" : ""}
            />
            {validationErrors.lockoutDuration ? (
              <p className="text-sm text-destructive flex items-center gap-1">
                <AlertCircle className="h-3 w-3" />
                {validationErrors.lockoutDuration}
              </p>
            ) : (
              <p className="text-sm text-muted-foreground">
                {t('security.loginProtection.lockoutDurationHint', { min: VALIDATION_RULES.lockoutDuration.min, max: VALIDATION_RULES.lockoutDuration.max })}
              </p>
            )}
          </div>
        </div>
      </Card>

      {/* 会话管理 */}
      <Card className="p-6">
        <div className="flex items-center gap-2 mb-4">
          <Clock className="h-5 w-5 text-primary" />
          <h3 className="text-lg font-semibold">{t('security.sessionManagement.title')}</h3>
        </div>
        <div className="space-y-4">
          <div className="space-y-2">
            <Label htmlFor="sessionTimeout">{t('security.sessionManagement.sessionTimeout')}</Label>
            <Input
              id="sessionTimeout"
              type="number"
              min={VALIDATION_RULES.sessionTimeout.min}
              max={VALIDATION_RULES.sessionTimeout.max}
              value={sessionTimeout}
              onChange={(e) => handleFieldChange('sessionTimeout', e.target.value, setSessionTimeout)}
              placeholder="60"
              className={validationErrors.sessionTimeout ? "border-destructive" : ""}
            />
            {validationErrors.sessionTimeout ? (
              <p className="text-sm text-destructive flex items-center gap-1">
                <AlertCircle className="h-3 w-3" />
                {validationErrors.sessionTimeout}
              </p>
            ) : (
              <p className="text-sm text-muted-foreground">
                {t('security.sessionManagement.sessionTimeoutHint', { min: VALIDATION_RULES.sessionTimeout.min, max: VALIDATION_RULES.sessionTimeout.max })}
              </p>
            )}
          </div>
        </div>
      </Card>

      {/* 保存按钮 */}
      <div className="flex justify-end">
        <Button
          onClick={handleSaveSecuritySettings}
          disabled={updateSettings.isPending || !isFormValid}
        >
          {updateSettings.isPending ? t('security.saving') : t('security.saveButton')}
        </Button>
      </div>
    </div>
  );
}
