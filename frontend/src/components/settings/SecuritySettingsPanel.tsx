"use client";

import { useState, useEffect, useMemo, useCallback } from "react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Card } from "@/components/ui/card";
import { Clock, AlertCircle } from "lucide-react";
import {
  useSystemSettings,
  useUpdateSystemSettings,
} from "@/hooks/useSettings";
import type { UpdateSystemSettingsRequest } from "@/types/settings";
import {
  validateRange,
  VALIDATION_RULES,
  type ValidationResult,
} from "@/lib/settings-validation";

/**
 * 安全设置面板（管理员）
 * 登录失败锁定策略在安全中心「登录保护」面板配置（单一入口，避免同功能两个入口）；
 * 本面板负责会话时长：写入 security.session_timeout，由认证服务在签发访问令牌时读取。
 */
export function SecuritySettingsPanel() {
  const t = useTranslations('settings');
  const { data: settings, isLoading, error } = useSystemSettings();
  const updateSettings = useUpdateSystemSettings();

  // 表单状态
  const [sessionTimeout, setSessionTimeout] = useState("60");

  // 验证状态
  const [validationErrors, setValidationErrors] = useState<Record<string, string>>({});

  // 初始化表单数据
  useEffect(() => {
    if (settings) {
      setSessionTimeout(settings.security.sessionTimeoutMinutes.toString());
    }
  }, [settings]);

  // 验证单个字段
  const validateField = useCallback((value: string): ValidationResult => {
    return validateRange(value, VALIDATION_RULES.sessionTimeout);
  }, []);

  // 处理字段变更并验证
  const handleFieldChange = useCallback((value: string) => {
    setSessionTimeout(value);
    const result = validateField(value);
    setValidationErrors({ sessionTimeout: result.valid ? '' : result.error || '' });
  }, [validateField]);

  // 计算表单是否有效
  const isFormValid = useMemo(() => {
    return validateField(sessionTimeout).valid;
  }, [sessionTimeout, validateField]);

  // 保存安全设置
  const handleSaveSecuritySettings = useCallback(async () => {
    const sessionResult = validateField(sessionTimeout);
    if (!sessionResult.valid) {
      toast.error(`${t('security.sessionManagement.sessionTimeout')}: ${sessionResult.error}`);
      return;
    }

    const request: UpdateSystemSettingsRequest = {
      security: {
        sessionTimeoutMinutes: parseInt(sessionTimeout),
      },
    };

    try {
      await updateSettings.mutateAsync(request);
      toast.success(t('security.toast.saved'));
    } catch {
      toast.error(t('security.toast.saveFailed'));
    }
  }, [sessionTimeout, validateField, updateSettings, t]);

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
              onChange={(e) => handleFieldChange(e.target.value)}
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
