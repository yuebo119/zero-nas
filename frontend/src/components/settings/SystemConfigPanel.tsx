"use client";

/**
 * 系统配置面板（管理员）
 * 
 * 提供站点设置、注册设置、存储设置的管理界面。
 * 
 * @see 需求 9.1 - 管理员可以配置站点名称
 * @see 需求 9.2 - 管理员可以配置站点描述
 * @see 需求 9.3 - 数值输入必须是正数
 * @see 需求 9.4 - 存储配额和文件大小限制必须在合理范围内
 */

import { useState, useEffect, useCallback, useMemo } from "react";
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
 * 系统配置面板组件
 */
export function SystemConfigPanel() {
  const { data: settings, isLoading, error } = useSystemSettings();
  const updateSettings = useUpdateSystemSettings();

  // 表单状态
  const [siteName, setSiteName] = useState("");
  const [siteDescription, setSiteDescription] = useState("");
  const [allowRegistration, setAllowRegistration] = useState(true);
  const [defaultQuotaGB, setDefaultQuotaGB] = useState("10");
  const [maxFileSizeGB, setMaxFileSizeGB] = useState("2");
  const [maintenanceMode, setMaintenanceMode] = useState(false);
  const [maintenanceMessage, setMaintenanceMessage] = useState("");

  // 验证错误状态
  const [errors, setErrors] = useState<Record<string, string>>({});

  // 初始化表单数据
  useEffect(() => {
    if (settings) {
      setSiteName(settings.site.name);
      setSiteDescription(settings.site.description || "");
      setAllowRegistration(settings.registration.allowRegistration);
      setDefaultQuotaGB(
        (settings.storage.defaultQuota / (1024 * 1024 * 1024)).toString()
      );
      setMaxFileSizeGB(
        (settings.storage.maxFileSize / (1024 * 1024 * 1024)).toString()
      );
      setMaintenanceMode(settings.maintenance.isEnabled);
      setMaintenanceMessage(settings.maintenance.message || "");
    }
  }, [settings]);

  /**
   * 验证存储配额
   * @see 需求 9.3, 9.4
   */
  const validateQuota = useCallback((value: string): string | undefined => {
    const numResult = validatePositiveNumber(value);
    if (!numResult.valid) return numResult.error;
    
    const rangeResult = validateRange(parseFloat(value), { min: QUOTA_RANGE.min, max: QUOTA_RANGE.max });
    if (!rangeResult.valid) return `配额必须在 ${QUOTA_RANGE.min}GB 到 ${QUOTA_RANGE.max}GB 之间`;
    
    return undefined;
  }, []);

  /**
   * 验证文件大小限制
   * @see 需求 9.3, 9.4
   */
  const validateFileSize = useCallback((value: string): string | undefined => {
    const numResult = validatePositiveNumber(value);
    if (!numResult.valid) return numResult.error;
    
    const rangeResult = validateRange(parseFloat(value), { min: FILE_SIZE_RANGE.min, max: FILE_SIZE_RANGE.max });
    if (!rangeResult.valid) return `文件大小限制必须在 ${FILE_SIZE_RANGE.min}GB 到 ${FILE_SIZE_RANGE.max}GB 之间`;
    
    return undefined;
  }, []);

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
      toast.error("站点名称不能为空");
      return;
    }

    const request: UpdateSystemSettingsRequest = {
      site: {
        name: siteName.trim(),
        description: siteDescription.trim() || undefined,
      },
    };

    try {
      await updateSettings.mutateAsync(request);
      toast.success("站点设置已保存");
    } catch {
      toast.error("保存失败，请重试");
    }
  }, [siteName, siteDescription, updateSettings]);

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
      toast.success("注册设置已保存");
    } catch {
      toast.error("保存失败，请重试");
    }
  }, [allowRegistration, updateSettings]);

  /**
   * 保存存储设置
   * @see 需求 9.3, 9.4
   */
  const handleSaveStorageSettings = useCallback(async () => {
    // 验证输入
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
      },
    };

    try {
      await updateSettings.mutateAsync(request);
      toast.success("存储设置已保存");
    } catch {
      toast.error("保存失败，请重试");
    }
  }, [defaultQuotaGB, maxFileSizeGB, validateQuota, validateFileSize, updateSettings]);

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
      toast.success("维护设置已保存");
    } catch {
      toast.error("保存失败，请重试");
    }
  }, [maintenanceMode, maintenanceMessage, updateSettings]);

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
        加载系统设置失败，请确保您有管理员权限
      </div>
    );
  }

  return (
    <div className="space-y-6">
      {/* 站点设置 */}
      <Card className="p-4 sm:p-6">
        <h3 className="text-lg font-semibold mb-4">站点设置</h3>
        <div className="space-y-4">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div className="space-y-2">
              <Label htmlFor="siteName">
                站点名称 <span className="text-destructive">*</span>
              </Label>
              <Input
                id="siteName"
                value={siteName}
                onChange={(e) => setSiteName(e.target.value)}
                placeholder="Nexus NAS"
              />
            </div>
            <div className="space-y-2">
              <Label htmlFor="siteDescription">站点描述</Label>
              <Input
                id="siteDescription"
                value={siteDescription}
                onChange={(e) => setSiteDescription(e.target.value)}
                placeholder="现代化个人云存储系统"
              />
            </div>
          </div>
          <Button
            onClick={handleSaveSiteSettings}
            disabled={updateSettings.isPending || !siteName.trim()}
            className="w-full sm:w-auto"
          >
            {updateSettings.isPending ? "保存中..." : "保存站点设置"}
          </Button>
        </div>
      </Card>

      {/* 注册设置 */}
      <Card className="p-4 sm:p-6">
        <h3 className="text-lg font-semibold mb-4">注册设置</h3>
        <div className="space-y-4">
          <div className="flex items-center space-x-2">
            <Checkbox
              id="allowRegistration"
              checked={allowRegistration}
              onCheckedChange={(checked) => setAllowRegistration(checked as boolean)}
            />
            <Label htmlFor="allowRegistration">允许新用户注册</Label>
          </div>
          <p className="text-xs sm:text-sm text-muted-foreground">
            关闭后，新用户将无法自行注册账号，只能由管理员创建
          </p>
          <Button
            onClick={handleSaveRegistrationSettings}
            disabled={updateSettings.isPending}
            className="w-full sm:w-auto"
          >
            {updateSettings.isPending ? "保存中..." : "保存注册设置"}
          </Button>
        </div>
      </Card>

      {/* 存储设置 - 需求 9.3, 9.4, 15.4 */}
      <Card className="p-4 sm:p-6">
        <h3 className="text-lg font-semibold mb-4">存储设置</h3>
        <div className="space-y-4">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div className="space-y-2">
              <Label htmlFor="defaultQuota">
                默认存储配额 (GB) <span className="text-destructive">*</span>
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
                  当前：{formatFileSize(parseFloat(defaultQuotaGB) * 1024 * 1024 * 1024 || 0)}
                </p>
              )}
            </div>
            <div className="space-y-2">
              <Label htmlFor="maxFileSize">
                最大文件大小 (GB) <span className="text-destructive">*</span>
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
                  当前：{formatFileSize(parseFloat(maxFileSizeGB) * 1024 * 1024 * 1024 || 0)}
                </p>
              )}
            </div>
          </div>
          <Button
            onClick={handleSaveStorageSettings}
            disabled={updateSettings.isPending || !isStorageValid}
            className="w-full sm:w-auto"
          >
            {updateSettings.isPending ? "保存中..." : "保存存储设置"}
          </Button>
        </div>
      </Card>

      {/* 维护模式 */}
      <Card className="p-4 sm:p-6">
        <h3 className="text-lg font-semibold mb-4">维护模式</h3>
        <div className="space-y-4">
          <div className="flex items-center space-x-2">
            <Checkbox
              id="maintenanceMode"
              checked={maintenanceMode}
              onCheckedChange={(checked) => setMaintenanceMode(checked as boolean)}
            />
            <Label htmlFor="maintenanceMode">启用维护模式</Label>
          </div>
          <p className="text-xs sm:text-sm text-muted-foreground">
            启用后，普通用户将无法访问系统，只有管理员可以登录
          </p>
          {maintenanceMode && (
            <div className="space-y-2">
              <Label htmlFor="maintenanceMessage">维护消息</Label>
              <Input
                id="maintenanceMessage"
                value={maintenanceMessage}
                onChange={(e) => setMaintenanceMessage(e.target.value)}
                placeholder="系统正在维护中，请稍后再试..."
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
              ? "保存中..."
              : maintenanceMode
              ? "启用维护模式"
              : "保存维护设置"}
          </Button>
        </div>
      </Card>
    </div>
  );
}
