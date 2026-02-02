"use client";

import { useState, useEffect } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Card } from "@/components/ui/card";
import { Shield, Lock, Clock } from "lucide-react";
import {
  useSystemSettings,
  useUpdateSystemSettings,
} from "@/hooks/useSettings";
import type { UpdateSystemSettingsRequest } from "@/types/settings";

/**
 * 安全设置面板（管理员）
 * 提供登录保护、会话管理等安全相关设置
 */
export function SecuritySettingsPanel() {
  const { data: settings, isLoading, error } = useSystemSettings();
  const updateSettings = useUpdateSystemSettings();

  // 表单状态
  const [maxLoginAttempts, setMaxLoginAttempts] = useState("5");
  const [lockoutDuration, setLockoutDuration] = useState("15");
  const [sessionTimeout, setSessionTimeout] = useState("60");

  // 初始化表单数据
  useEffect(() => {
    if (settings) {
      setMaxLoginAttempts(settings.security.maxLoginAttempts.toString());
      setLockoutDuration(settings.security.lockoutDurationMinutes.toString());
      setSessionTimeout(settings.security.sessionTimeoutMinutes.toString());
    }
  }, [settings]);

  // 保存安全设置
  const handleSaveSecuritySettings = async () => {
    const maxAttempts = parseInt(maxLoginAttempts);
    const lockout = parseInt(lockoutDuration);
    const timeout = parseInt(sessionTimeout);

    if (isNaN(maxAttempts) || maxAttempts < 1) {
      toast.error("最大登录尝试次数至少为 1");
      return;
    }

    if (isNaN(lockout) || lockout < 1) {
      toast.error("锁定时长至少为 1 分钟");
      return;
    }

    if (isNaN(timeout) || timeout < 5) {
      toast.error("会话超时时间至少为 5 分钟");
      return;
    }

    const request: UpdateSystemSettingsRequest = {
      security: {
        maxLoginAttempts: maxAttempts,
        lockoutDurationMinutes: lockout,
        sessionTimeoutMinutes: timeout,
      },
    };

    try {
      await updateSettings.mutateAsync(request);
      toast.success("安全设置已保存");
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
        加载安全设置失败，请确保您有管理员权限
      </div>
    );
  }

  return (
    <div className="space-y-6">
      {/* 登录保护 */}
      <Card className="p-6">
        <div className="flex items-center gap-2 mb-4">
          <Shield className="h-5 w-5 text-primary" />
          <h3 className="text-lg font-semibold">登录保护</h3>
        </div>
        <div className="space-y-4">
          <div className="space-y-2">
            <Label htmlFor="maxLoginAttempts">最大登录尝试次数</Label>
            <Input
              id="maxLoginAttempts"
              type="number"
              min="1"
              max="20"
              value={maxLoginAttempts}
              onChange={(e) => setMaxLoginAttempts(e.target.value)}
              placeholder="5"
            />
            <p className="text-sm text-muted-foreground">
              连续登录失败超过此次数后，账号将被临时锁定
            </p>
          </div>
          <div className="space-y-2">
            <div className="flex items-center gap-2">
              <Lock className="h-4 w-4 text-muted-foreground" />
              <Label htmlFor="lockoutDuration">锁定时长（分钟）</Label>
            </div>
            <Input
              id="lockoutDuration"
              type="number"
              min="1"
              max="1440"
              value={lockoutDuration}
              onChange={(e) => setLockoutDuration(e.target.value)}
              placeholder="15"
            />
            <p className="text-sm text-muted-foreground">
              账号被锁定后需要等待的时间，最长 24 小时（1440 分钟）
            </p>
          </div>
        </div>
      </Card>

      {/* 会话管理 */}
      <Card className="p-6">
        <div className="flex items-center gap-2 mb-4">
          <Clock className="h-5 w-5 text-primary" />
          <h3 className="text-lg font-semibold">会话管理</h3>
        </div>
        <div className="space-y-4">
          <div className="space-y-2">
            <Label htmlFor="sessionTimeout">会话超时时间（分钟）</Label>
            <Input
              id="sessionTimeout"
              type="number"
              min="5"
              max="10080"
              value={sessionTimeout}
              onChange={(e) => setSessionTimeout(e.target.value)}
              placeholder="60"
            />
            <p className="text-sm text-muted-foreground">
              用户无操作超过此时间后需要重新登录，最长 7 天（10080 分钟）
            </p>
          </div>
        </div>
      </Card>

      {/* 保存按钮 */}
      <div className="flex justify-end">
        <Button
          onClick={handleSaveSecuritySettings}
          disabled={updateSettings.isPending}
        >
          {updateSettings.isPending ? "保存中..." : "保存安全设置"}
        </Button>
      </div>
    </div>
  );
}
