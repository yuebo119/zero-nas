"use client";

/**
 * 系统配置面板（管理员）
 * 
 * 提供站点设置、注册设置、存储设置的管理界面。
 */

import { useState, useEffect, useCallback, useMemo } from "react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { AlertCircle, Loader2 } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Card } from "@/components/ui/card";
import { Checkbox } from "@/components/ui/checkbox";
import {
  useSystemSettings,
  useUpdateSystemSettings,
  formatFileSize,
} from "@/hooks/useSettings";
import { validatePositiveNumber, validateRange } from "@/lib/settings-validation";
import type { UpdateSystemSettingsRequest } from "@/types/settings";

/**
 * 存储配额范围常量
 */
const QUOTA_RANGE = { min: 1, max: 10000 }; // 1GB - 10TB
const FILE_SIZE_RANGE = { min: 0.01, max: 100 }; // 10MB - 100GB

/**
 * 解析扩展名列表输入（逗号/空格/换行分隔），统一为小写带点格式
 */
function parseExtensionList(text: string): string[] {
  return [...new Set(
    text
      .split(/[,，\s]+/)
      .map((e) => e.trim().toLowerCase())
      .filter(Boolean)
      .map((e) => (e.startsWith('.') ? e : `.${e}`))
  )];
}

/**
 * 系统配置面板组件
 */
export function SystemConfigPanel() {
  const t = useTranslations('settings');
  const { data: settings, isLoading, error } = useSystemSettings();
  const updateSettings = useUpdateSystemSettings();

  // 表单状态
  const [siteName, setSiteName] = useState("");
  const [siteDescription, setSiteDescription] = useState("");
  const [siteLogo, setSiteLogo] = useState("");
  const [allowRegistration, setAllowRegistration] = useState(true);
  const [defaultQuotaGB, setDefaultQuotaGB] = useState("10");
  const [maxFileSizeGB, setMaxFileSizeGB] = useState("2");
  const [allowedFileTypesText, setAllowedFileTypesText] = useState("");
  const [maintenanceMode, setMaintenanceMode] = useState(false);
  const [maintenanceMessage, setMaintenanceMessage] = useState("");

  // 验证错误状态
  const [errors, setErrors] = useState<Record<string, string>>({});

  // 初始化表单数据
  useEffect(() => {
    if (settings) {
      setSiteName(settings.site.name);
      setSiteDescription(settings.site.description || "");
      setSiteLogo(settings.site.logo || "");
      setAllowRegistration(settings.registration.allowRegistration);
      setDefaultQuotaGB(
        (settings.storage.defaultQuota / (1024 * 1024 * 1024)).toString()
      );
      setMaxFileSizeGB(
        (settings.storage.maxFileSize / (1024 * 1024 * 1024)).toString()
      );
      setAllowedFileTypesText((settings.storage.allowedFileTypes ?? []).join(", "));
      setMaintenanceMode(settings.maintenance.isEnabled);
      setMaintenanceMessage(settings.maintenance.message || "");
    }
  }, [settings]);

  /**
   * 验证存储配额
   */
  const validateQuota = useCallback((value: string): string | undefined => {
    const numResult = validatePositiveNumber(value);
    if (!numResult.valid) return numResult.error;
    
    const rangeResult = validateRange(parseFloat(value), { min: QUOTA_RANGE.min, max: QUOTA_RANGE.max });
    if (!rangeResult.valid) return t('system.storage.quotaRangeError', { min: QUOTA_RANGE.min, max: QUOTA_RANGE.max });
    
    return undefined;
  }, [t]);

  /**
   * 验证文件大小限制
   */
  const validateFileSize = useCallback((value: string): string | undefined => {
    const numResult = validatePositiveNumber(value);
    if (!numResult.valid) return numResult.error;
    
    const rangeResult = validateRange(parseFloat(value), { min: FILE_SIZE_RANGE.min, max: FILE_SIZE_RANGE.max });
    if (!rangeResult.valid) return t('system.storage.fileSizeRangeError', { min: FILE_SIZE_RANGE.min, max: FILE_SIZE_RANGE.max });
    
    return undefined;
  }, [t]);

  /**
   * 处理配额输入变化
   */
  const handleQuotaChange = useCallback((value: string) => {
    setDefaultQuotaGB(value);
    const error = validateQuota(value);
    setErrors(prev => {
      if (error) return { ...prev, quota: error };
      const { quota: _quota, ...rest } = prev;
      return rest;
    });
  }, [validateQuota]);

  /**
   * 处理文件大小输入变化
   */
  const handleFileSizeChange = useCallback((value: string) => {
    setMaxFileSizeGB(value);
    const error = validateFileSize(value);
    setErrors(prev => {
      if (error) return { ...prev, fileSize: error };
      const { fileSize: _fileSize, ...rest } = prev;
      return rest;
    });
  }, [validateFileSize]);

  /**
   * 检查存储设置是否有效
   */
  const isStorageValid = useMemo(() => {
    return !errors.quota && !errors.fileSize;
  }, [errors]);

  /**
   * 保存站点设置
   */
  const handleSaveSiteSettings = useCallback(async () => {
    if (!siteName.trim()) {
      toast.error(t('system.site.siteNameRequired'));
      return;
    }

    const request: UpdateSystemSettingsRequest = {
      site: {
        name: siteName.trim(),
        description: siteDescription.trim() || undefined,
        logo: siteLogo.trim(),
      },
    };

    try {
      await updateSettings.mutateAsync(request);
      toast.success(t('system.toast.siteSaved'));
    } catch {
      toast.error(t('system.toast.saveFailed'));
    }
  }, [siteName, siteDescription, siteLogo, updateSettings, t]);

  /**
   * 保存注册设置
   */
  const handleSaveRegistrationSettings = useCallback(async () => {
    const request: UpdateSystemSettingsRequest = {
      registration: {
        allowRegistration,
      },
    };

    try {
      await updateSettings.mutateAsync(request);
      toast.success(t('system.toast.registrationSaved'));
    } catch {
      toast.error(t('system.toast.saveFailed'));
    }
  }, [allowRegistration, updateSettings, t]);

  /**
   * 保存存储设置
   */
  const handleSaveStorageSettings = useCallback(async () => {
    const quotaError = validateQuota(defaultQuotaGB);
    const fileSizeError = validateFileSize(maxFileSizeGB);

    if (quotaError || fileSizeError) {
      if (quotaError) toast.error(quotaError);
      if (fileSizeError) toast.error(fileSizeError);
      return;
    }

    const defaultQuota = parseFloat(defaultQuotaGB) * 1024 * 1024 * 1024;
    const maxFileSize = parseFloat(maxFileSizeGB) * 1024 * 1024 * 1024;

    const request: UpdateSystemSettingsRequest = {
      storage: {
        defaultQuota,
        maxFileSize,
        allowedFileTypes: parseExtensionList(allowedFileTypesText),
      },
    };

    try {
      await updateSettings.mutateAsync(request);
      toast.success(t('system.toast.storageSaved'));
    } catch {
      toast.error(t('system.toast.saveFailed'));
    }
  }, [defaultQuotaGB, maxFileSizeGB, allowedFileTypesText, validateQuota, validateFileSize, updateSettings, t]);

  /**
   * 保存维护设置
   */
  const handleSaveMaintenanceSettings = useCallback(async () => {
    const request: UpdateSystemSettingsRequest = {
      maintenance: {
        isEnabled: maintenanceMode,
        message: maintenanceMessage.trim() || undefined,
      },
    };

    try {
      await updateSettings.mutateAsync(request);
      toast.success(t('system.toast.maintenanceSaved'));
    } catch {
      toast.error(t('system.toast.saveFailed'));
    }
  }, [maintenanceMode, maintenanceMessage, updateSettings, t]);

  // 加载状态
  if (isLoading) {
    return (
      <div className="flex items-center justify-center py-8">
        <Loader2 className="h-8 w-8 animate-spin text-primary" />
      </div>
    );
  }

  // 错误状态
  if (error) {
    return (
      <div className="text-center py-8 text-destructive">
        <AlertCircle className="h-8 w-8 mx-auto mb-2" />
        {t('system.loadFailed')}
      </div>
    );
  }

  return (
    <div className="space-y-6">
      {/* 站点设置 */}
      <Card className="p-4 sm:p-6">
        <h3 className="text-lg font-semibold mb-4">{t('system.site.title')}</h3>
        <div className="space-y-4">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div className="space-y-2">
              <Label htmlFor="siteName">
                {t('system.site.siteName')} <span className="text-destructive">*</span>
              </Label>
              <Input
                id="siteName"
                value={siteName}
                onChange={(e) => setSiteName(e.target.value)}
                placeholder={t('system.site.siteNamePlaceholder')}
              />
            </div>
            <div className="space-y-2">
              <Label htmlFor="siteDescription">{t('system.site.siteDescription')}</Label>
              <Input
                id="siteDescription"
                value={siteDescription}
                onChange={(e) => setSiteDescription(e.target.value)}
                placeholder={t('system.site.siteDescriptionPlaceholder')}
              />
            </div>
          </div>
          <div className="space-y-2">
            <Label htmlFor="siteLogo">{t('system.site.logo')}</Label>
            <Input
              id="siteLogo"
              value={siteLogo}
              onChange={(e) => setSiteLogo(e.target.value)}
              placeholder={t('system.site.logoPlaceholder')}
            />
            <p className="text-xs text-muted-foreground">{t('system.site.logoHint')}</p>
          </div>
          <Button
            onClick={handleSaveSiteSettings}
            disabled={updateSettings.isPending || !siteName.trim()}
            className="w-full sm:w-auto"
          >
            {updateSettings.isPending ? t('system.saving') : t('system.site.saveButton')}
          </Button>
        </div>
      </Card>

      {/* 注册设置 */}
      <Card className="p-4 sm:p-6">
        <h3 className="text-lg font-semibold mb-4">{t('system.registration.title')}</h3>
        <div className="space-y-4">
          <div className="flex items-center space-x-2">
            <Checkbox
              id="allowRegistration"
              checked={allowRegistration}
              onCheckedChange={(checked) => setAllowRegistration(checked as boolean)}
            />
            <Label htmlFor="allowRegistration">{t('system.registration.allowRegistration')}</Label>
          </div>
          <p className="text-xs sm:text-sm text-muted-foreground">
            {t('system.registration.description')}
          </p>
          <Button
            onClick={handleSaveRegistrationSettings}
            disabled={updateSettings.isPending}
            className="w-full sm:w-auto"
          >
            {updateSettings.isPending ? t('system.saving') : t('system.registration.saveButton')}
          </Button>
        </div>
      </Card>

      {/* 存储设置 */}
      <Card className="p-4 sm:p-6">
        <h3 className="text-lg font-semibold mb-4">{t('system.storage.title')}</h3>
        <div className="space-y-4">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div className="space-y-2">
              <Label htmlFor="defaultQuota">
                {t('system.storage.defaultQuota')} <span className="text-destructive">*</span>
              </Label>
              <Input
                id="defaultQuota"
                type="number"
                min={QUOTA_RANGE.min}
                max={QUOTA_RANGE.max}
                value={defaultQuotaGB}
                onChange={(e) => handleQuotaChange(e.target.value)}
                placeholder="10"
                className={errors.quota ? "border-destructive" : ""}
              />
              {errors.quota ? (
                <p className="text-sm text-destructive flex items-center gap-1">
                  <AlertCircle className="h-3 w-3" />
                  {errors.quota}
                </p>
              ) : (
                <p className="text-xs sm:text-sm text-muted-foreground">
                  {t('system.storage.currentValue', { value: formatFileSize(parseFloat(defaultQuotaGB) * 1024 * 1024 * 1024 || 0) })}
                </p>
              )}
            </div>
            <div className="space-y-2">
              <Label htmlFor="maxFileSize">
                {t('system.storage.maxFileSize')} <span className="text-destructive">*</span>
              </Label>
              <Input
                id="maxFileSize"
                type="number"
                min={FILE_SIZE_RANGE.min}
                max={FILE_SIZE_RANGE.max}
                step="0.1"
                value={maxFileSizeGB}
                onChange={(e) => handleFileSizeChange(e.target.value)}
                placeholder="2"
                className={errors.fileSize ? "border-destructive" : ""}
              />
              {errors.fileSize ? (
                <p className="text-sm text-destructive flex items-center gap-1">
                  <AlertCircle className="h-3 w-3" />
                  {errors.fileSize}
                </p>
              ) : (
                <p className="text-xs sm:text-sm text-muted-foreground">
                  {t('system.storage.currentValue', { value: formatFileSize(parseFloat(maxFileSizeGB) * 1024 * 1024 * 1024 || 0) })}
                </p>
              )}
            </div>
          </div>
          <div className="space-y-2">
            <Label htmlFor="allowedFileTypes">{t('system.storage.allowedFileTypes')}</Label>
            <textarea
              id="allowedFileTypes"
              rows={3}
              spellCheck={false}
              placeholder=".jpg, .png, .mp4, .pdf"
              className="flex w-full rounded-md border border-input bg-transparent px-3 py-2 text-sm shadow-sm placeholder:text-muted-foreground focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring font-mono"
              value={allowedFileTypesText}
              onChange={(e) => setAllowedFileTypesText(e.target.value)}
            />
            <p className="text-xs sm:text-sm text-muted-foreground">
              {t('system.storage.allowedFileTypesHint')}
            </p>
            <p className="text-xs text-muted-foreground">
              {t('system.storage.allowedFileTypesCount', { count: parseExtensionList(allowedFileTypesText).length })}
            </p>
          </div>
          <Button
            onClick={handleSaveStorageSettings}
            disabled={updateSettings.isPending || !isStorageValid}
            className="w-full sm:w-auto"
          >
            {updateSettings.isPending ? t('system.saving') : t('system.storage.saveButton')}
          </Button>
        </div>
      </Card>

      {/* 维护模式 */}
      <Card className="p-4 sm:p-6">
        <h3 className="text-lg font-semibold mb-4">{t('system.maintenance.title')}</h3>
        <div className="space-y-4">
          <div className="flex items-center space-x-2">
            <Checkbox
              id="maintenanceMode"
              checked={maintenanceMode}
              onCheckedChange={(checked) => setMaintenanceMode(checked as boolean)}
            />
            <Label htmlFor="maintenanceMode">{t('system.maintenance.enableMaintenance')}</Label>
          </div>
          <p className="text-xs sm:text-sm text-muted-foreground">
            {t('system.maintenance.description')}
          </p>
          {maintenanceMode && (
            <div className="space-y-2">
              <Label htmlFor="maintenanceMessage">{t('system.maintenance.maintenanceMessage')}</Label>
              <Input
                id="maintenanceMessage"
                value={maintenanceMessage}
                onChange={(e) => setMaintenanceMessage(e.target.value)}
                placeholder={t('system.maintenance.messagePlaceholder')}
              />
            </div>
          )}
          <Button
            onClick={handleSaveMaintenanceSettings}
            disabled={updateSettings.isPending}
            variant={maintenanceMode ? "destructive" : "default"}
            className="w-full sm:w-auto"
          >
            {updateSettings.isPending
              ? t('system.saving')
              : maintenanceMode
              ? t('system.maintenance.enableButton')
              : t('system.maintenance.saveButton')}
          </Button>
        </div>
      </Card>
    </div>
  );
}
