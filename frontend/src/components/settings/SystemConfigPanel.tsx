"use client";

import { useState } from "react";
import { toast } from "sonner";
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
import type { UpdateSystemSettingsRequest } from "@/types/settings";

/**
 * 系统配置面板（管理员）
 * 提供站点设置、注册设置、存储设置的管理界面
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

  // 初始化表单数据
  useState(() => {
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
  });

  // 保存站点设置
  const handleSaveSiteSettings = async () => {
    const request: UpdateSystemSettingsRequest = {
      site: {
        name: siteName,
        description: siteDescription || undefined,
      },
    };

    try {
      await updateSettings.mutateAsync(request);
      toast.success("站点设置已保存");
    } catch {
      toast.error("保存失败，请重试");
    }
  };

  // 保存注册设置
  const handleSaveRegistrationSettings = async () => {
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
  };

  // 保存存储设置
  const handleSaveStorageSettings = async () => {
    const defaultQuota = parseFloat(defaultQuotaGB) * 1024 * 1024 * 1024;
    const maxFileSize = parseFloat(maxFileSizeGB) * 1024 * 1024 * 1024;

    if (isNaN(defaultQuota) || defaultQuota <= 0) {
      toast.error("请输入有效的默认存储配额");
      return;
    }

    if (isNaN(maxFileSize) || maxFileSize <= 0) {
      toast.error("请输入有效的最大文件大小");
      return;
    }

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
  };

  // 保存维护设置
  const handleSaveMaintenanceSettings = async () => {
    const request: UpdateSystemSettingsRequest = {
      maintenance: {
        isEnabled: maintenanceMode,
        message: maintenanceMessage || undefined,
      },
    };

    try {
      await updateSettings.mutateAsync(request);
      toast.success("维护设置已保存");
    } catch {
      toast.error("保存失败，请重试");
    }
  };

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
        加载系统设置失败，请确保您有管理员权限
      </div>
    );
  }

  return (
    <div className="space-y-6">
      {/* 站点设置 */}
      <Card className="p-6">
        <h3 className="text-lg font-semibold mb-4">站点设置</h3>
        <div className="space-y-4">
          <div className="space-y-2">
            <Label htmlFor="siteName">站点名称</Label>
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
          <Button
            onClick={handleSaveSiteSettings}
            disabled={updateSettings.isPending}
          >
            {updateSettings.isPending ? "保存中..." : "保存站点设置"}
          </Button>
        </div>
      </Card>

      {/* 注册设置 */}
      <Card className="p-6">
        <h3 className="text-lg font-semibold mb-4">注册设置</h3>
        <div className="space-y-4">
          <div className="flex items-center space-x-2">
            <Checkbox
              id="allowRegistration"
              checked={allowRegistration}
              onCheckedChange={(checked) =>
                setAllowRegistration(checked as boolean)
              }
            />
            <Label htmlFor="allowRegistration">允许新用户注册</Label>
          </div>
          <p className="text-sm text-muted-foreground">
            关闭后，新用户将无法自行注册账号，只能由管理员创建
          </p>
          <Button
            onClick={handleSaveRegistrationSettings}
            disabled={updateSettings.isPending}
          >
            {updateSettings.isPending ? "保存中..." : "保存注册设置"}
          </Button>
        </div>
      </Card>

      {/* 存储设置 */}
      <Card className="p-6">
        <h3 className="text-lg font-semibold mb-4">存储设置</h3>
        <div className="space-y-4">
          <div className="space-y-2">
            <Label htmlFor="defaultQuota">默认存储配额 (GB)</Label>
            <Input
              id="defaultQuota"
              type="number"
              min="1"
              value={defaultQuotaGB}
              onChange={(e) => setDefaultQuotaGB(e.target.value)}
              placeholder="10"
            />
            <p className="text-sm text-muted-foreground">
              新用户的默认存储空间限制，当前设置：
              {settings &&
                formatFileSize(
                  parseFloat(defaultQuotaGB) * 1024 * 1024 * 1024 || 0
                )}
            </p>
          </div>
          <div className="space-y-2">
            <Label htmlFor="maxFileSize">最大文件大小 (GB)</Label>
            <Input
              id="maxFileSize"
              type="number"
              min="0.1"
              step="0.1"
              value={maxFileSizeGB}
              onChange={(e) => setMaxFileSizeGB(e.target.value)}
              placeholder="2"
            />
            <p className="text-sm text-muted-foreground">
              单个文件的最大上传大小限制，当前设置：
              {formatFileSize(
                parseFloat(maxFileSizeGB) * 1024 * 1024 * 1024 || 0
              )}
            </p>
          </div>
          <Button
            onClick={handleSaveStorageSettings}
            disabled={updateSettings.isPending}
          >
            {updateSettings.isPending ? "保存中..." : "保存存储设置"}
          </Button>
        </div>
      </Card>

      {/* 维护模式 */}
      <Card className="p-6">
        <h3 className="text-lg font-semibold mb-4">维护模式</h3>
        <div className="space-y-4">
          <div className="flex items-center space-x-2">
            <Checkbox
              id="maintenanceMode"
              checked={maintenanceMode}
              onCheckedChange={(checked) =>
                setMaintenanceMode(checked as boolean)
              }
            />
            <Label htmlFor="maintenanceMode">启用维护模式</Label>
          </div>
          <p className="text-sm text-muted-foreground">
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
