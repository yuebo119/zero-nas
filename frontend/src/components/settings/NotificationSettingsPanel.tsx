"use client";

import { useState, useEffect, useMemo, useCallback } from "react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Card } from "@/components/ui/card";
import { Checkbox } from "@/components/ui/checkbox";
import { Mail, Server, AlertCircle } from "lucide-react";
import {
  useSystemSettings,
  useUpdateSystemSettings,
} from "@/hooks/useSettings";
import type { UpdateSystemSettingsRequest } from "@/types/settings";
import {
  validateSMTPPort,
  validateEmail,
  SMTP_PORT_RANGE,
} from "@/lib/settings-validation";

/**
 * 通知设置面板（管理员）
 * 提供 SMTP 邮件服务器配置
 */
export function NotificationSettingsPanel() {
  const t = useTranslations('settings');
  const { data: settings, isLoading, error } = useSystemSettings();
  const updateSettings = useUpdateSystemSettings();

  // 表单状态
  const [smtpEnabled, setSmtpEnabled] = useState(false);
  const [smtpHost, setSmtpHost] = useState("");
  const [smtpPort, setSmtpPort] = useState("587");
  const [smtpUsername, setSmtpUsername] = useState("");
  const [smtpPassword, setSmtpPassword] = useState("");
  const [fromEmail, setFromEmail] = useState("");
  const [fromName, setFromName] = useState("");

  // 验证状态
  const [validationErrors, setValidationErrors] = useState<Record<string, string>>({});

  // 初始化表单数据
  useEffect(() => {
    if (settings) {
      setSmtpEnabled(settings.notification.smtpEnabled);
      setSmtpHost(settings.notification.smtpHost || "");
      setSmtpPort(settings.notification.smtpPort.toString());
      setFromEmail(settings.notification.fromEmail || "");
      setFromName(settings.notification.fromName || "");
    }
  }, [settings]);

  // 验证端口
  const handlePortChange = useCallback((value: string) => {
    setSmtpPort(value);
    if (value.trim()) {
      const result = validateSMTPPort(value);
      setValidationErrors(prev => ({
        ...prev,
        smtpPort: result.valid ? '' : result.error || '',
      }));
    } else {
      setValidationErrors(prev => ({ ...prev, smtpPort: '' }));
    }
  }, []);

  // 验证邮箱
  const handleEmailChange = useCallback((value: string) => {
    setFromEmail(value);
    if (value.trim()) {
      const result = validateEmail(value);
      setValidationErrors(prev => ({
        ...prev,
        fromEmail: result.valid ? '' : result.error || '',
      }));
    } else {
      setValidationErrors(prev => ({ ...prev, fromEmail: '' }));
    }
  }, []);

  // 计算表单是否有效
  const isFormValid = useMemo(() => {
    if (!smtpEnabled) return true;
    
    if (!smtpHost.trim()) return false;
    
    const portResult = validateSMTPPort(smtpPort);
    if (!portResult.valid) return false;
    
    if (!fromEmail.trim()) return false;
    const emailResult = validateEmail(fromEmail);
    if (!emailResult.valid) return false;
    
    return true;
  }, [smtpEnabled, smtpHost, smtpPort, fromEmail]);

  // 保存通知设置
  const handleSaveNotificationSettings = useCallback(async () => {
    if (smtpEnabled) {
      if (!smtpHost.trim()) {
        toast.error(t('notification.smtp.enterSmtpServer'));
        return;
      }

      const portResult = validateSMTPPort(smtpPort);
      if (!portResult.valid) {
        toast.error(portResult.error);
        return;
      }

      if (!fromEmail.trim()) {
        toast.error(t('notification.smtp.enterFromEmail'));
        return;
      }

      const emailResult = validateEmail(fromEmail);
      if (!emailResult.valid) {
        toast.error(emailResult.error);
        return;
      }
    }

    const request: UpdateSystemSettingsRequest = {
      notification: {
        smtpEnabled,
        smtpHost: smtpHost || undefined,
        smtpPort: parseInt(smtpPort),
        smtpUsername: smtpUsername || undefined,
        smtpPassword: smtpPassword || undefined,
        fromEmail: fromEmail || undefined,
        fromName: fromName || undefined,
      },
    };

    try {
      await updateSettings.mutateAsync(request);
      toast.success(t('notification.toast.saved'));
      // 清空密码字段
      setSmtpPassword("");
    } catch {
      toast.error(t('notification.toast.saveFailed'));
    }
  }, [smtpEnabled, smtpHost, smtpPort, smtpUsername, smtpPassword, fromEmail, fromName, updateSettings, t]);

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
        {t('notification.loadFailed')}
      </div>
    );
  }

  return (
    <div className="space-y-6">
      {/* SMTP 设置 */}
      <Card className="p-4 sm:p-6">
        <div className="flex items-center gap-2 mb-4">
          <Mail className="h-5 w-5 text-primary" />
          <h3 className="text-lg font-semibold">{t('notification.smtp.title')}</h3>
        </div>
        <div className="space-y-4">
          <div className="flex items-center space-x-2">
            <Checkbox
              id="smtpEnabled"
              checked={smtpEnabled}
              onCheckedChange={(checked) => setSmtpEnabled(checked as boolean)}
            />
            <Label htmlFor="smtpEnabled">{t('notification.smtp.enableEmail')}</Label>
          </div>
          <p className="text-xs sm:text-sm text-muted-foreground">
            {t('notification.smtp.enableDescription')}
          </p>

          {smtpEnabled && (
            <div className="space-y-4 pt-4 border-t">
              <div className="flex items-center gap-2 mb-2">
                <Server className="h-4 w-4 text-muted-foreground" />
                <span className="text-sm font-medium">{t('notification.smtp.serverConfig')}</span>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
                <div className="space-y-2">
                  <Label htmlFor="smtpHost">
                    {t('notification.smtp.smtpServer')} <span className="text-destructive">*</span>
                  </Label>
                  <Input
                    id="smtpHost"
                    value={smtpHost}
                    onChange={(e) => setSmtpHost(e.target.value)}
                    placeholder="smtp.example.com"
                  />
                </div>
                <div className="space-y-2">
                  <Label htmlFor="smtpPort">
                    {t('notification.smtp.port')} <span className="text-destructive">*</span>
                  </Label>
                  <Input
                    id="smtpPort"
                    type="number"
                    min={SMTP_PORT_RANGE.min}
                    max={SMTP_PORT_RANGE.max}
                    value={smtpPort}
                    onChange={(e) => handlePortChange(e.target.value)}
                    placeholder="587"
                    className={validationErrors.smtpPort ? "border-destructive" : ""}
                  />
                  {validationErrors.smtpPort && (
                    <p className="text-xs sm:text-sm text-destructive flex items-center gap-1">
                      <AlertCircle className="h-3 w-3" />
                      {validationErrors.smtpPort}
                    </p>
                  )}
                </div>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
                <div className="space-y-2">
                  <Label htmlFor="smtpUsername">{t('notification.smtp.username')}</Label>
                  <Input
                    id="smtpUsername"
                    value={smtpUsername}
                    onChange={(e) => setSmtpUsername(e.target.value)}
                    placeholder="your-email@example.com"
                  />
                </div>
                <div className="space-y-2">
                  <Label htmlFor="smtpPassword">{t('notification.smtp.password')}</Label>
                  <Input
                    id="smtpPassword"
                    type="password"
                    value={smtpPassword}
                    onChange={(e) => setSmtpPassword(e.target.value)}
                    placeholder={t('notification.smtp.passwordPlaceholder')}
                  />
                </div>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
                <div className="space-y-2">
                  <Label htmlFor="fromEmail">
                    {t('notification.smtp.fromEmail')} <span className="text-destructive">*</span>
                  </Label>
                  <Input
                    id="fromEmail"
                    type="email"
                    value={fromEmail}
                    onChange={(e) => handleEmailChange(e.target.value)}
                    placeholder="noreply@example.com"
                    className={validationErrors.fromEmail ? "border-destructive" : ""}
                  />
                  {validationErrors.fromEmail && (
                    <p className="text-xs sm:text-sm text-destructive flex items-center gap-1">
                      <AlertCircle className="h-3 w-3" />
                      {validationErrors.fromEmail}
                    </p>
                  )}
                </div>
                <div className="space-y-2">
                  <Label htmlFor="fromName">{t('notification.smtp.fromName')}</Label>
                  <Input
                    id="fromName"
                    value={fromName}
                    onChange={(e) => setFromName(e.target.value)}
                    placeholder="Nexus NAS"
                  />
                </div>
              </div>
            </div>
          )}
        </div>
      </Card>

      {/* 保存按钮 */}
      <div className="flex justify-end">
        <Button
          onClick={handleSaveNotificationSettings}
          disabled={updateSettings.isPending || !isFormValid}
          className="w-full sm:w-auto"
        >
          {updateSettings.isPending ? t('notification.saving') : t('notification.saveButton')}
        </Button>
      </div>
    </div>
  );
}
