"use client";

import { useState, useEffect } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Card } from "@/components/ui/card";
import { Checkbox } from "@/components/ui/checkbox";
import { Mail, Server } from "lucide-react";
import {
  useSystemSettings,
  useUpdateSystemSettings,
} from "@/hooks/useSettings";
import type { UpdateSystemSettingsRequest } from "@/types/settings";

/**
 * 通知设置面板（管理员）
 * 提供 SMTP 邮件服务器配置
 */
export function NotificationSettingsPanel() {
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

  // 保存通知设置
  const handleSaveNotificationSettings = async () => {
    const port = parseInt(smtpPort);

    if (smtpEnabled) {
      if (!smtpHost.trim()) {
        toast.error("请输入 SMTP 服务器地址");
        return;
      }

      if (isNaN(port) || port < 1 || port > 65535) {
        toast.error("SMTP 端口必须在 1-65535 之间");
        return;
      }

      if (!fromEmail.trim()) {
        toast.error("请输入发件人邮箱");
        return;
      }
    }

    const request: UpdateSystemSettingsRequest = {
      notification: {
        smtpEnabled,
        smtpHost: smtpHost || undefined,
        smtpPort: port,
        smtpUsername: smtpUsername || undefined,
        smtpPassword: smtpPassword || undefined,
        fromEmail: fromEmail || undefined,
        fromName: fromName || undefined,
      },
    };

    try {
      await updateSettings.mutateAsync(request);
      toast.success("通知设置已保存");
      // 清空密码字段
      setSmtpPassword("");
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
        加载通知设置失败，请确保您有管理员权限
      </div>
    );
  }

  return (
    <div className="space-y-6">
      {/* SMTP 设置 */}
      <Card className="p-6">
        <div className="flex items-center gap-2 mb-4">
          <Mail className="h-5 w-5 text-primary" />
          <h3 className="text-lg font-semibold">邮件服务器 (SMTP)</h3>
        </div>
        <div className="space-y-4">
          <div className="flex items-center space-x-2">
            <Checkbox
              id="smtpEnabled"
              checked={smtpEnabled}
              onCheckedChange={(checked) => setSmtpEnabled(checked as boolean)}
            />
            <Label htmlFor="smtpEnabled">启用邮件通知</Label>
          </div>
          <p className="text-sm text-muted-foreground">
            启用后，系统可以发送邮件通知，如密码重置、系统告警等
          </p>

          {smtpEnabled && (
            <div className="space-y-4 pt-4 border-t">
              <div className="flex items-center gap-2 mb-2">
                <Server className="h-4 w-4 text-muted-foreground" />
                <span className="text-sm font-medium">服务器配置</span>
              </div>

              <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                <div className="space-y-2">
                  <Label htmlFor="smtpHost">SMTP 服务器</Label>
                  <Input
                    id="smtpHost"
                    value={smtpHost}
                    onChange={(e) => setSmtpHost(e.target.value)}
                    placeholder="smtp.example.com"
                  />
                </div>
                <div className="space-y-2">
                  <Label htmlFor="smtpPort">端口</Label>
                  <Input
                    id="smtpPort"
                    type="number"
                    min="1"
                    max="65535"
                    value={smtpPort}
                    onChange={(e) => setSmtpPort(e.target.value)}
                    placeholder="587"
                  />
                </div>
              </div>

              <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                <div className="space-y-2">
                  <Label htmlFor="smtpUsername">用户名</Label>
                  <Input
                    id="smtpUsername"
                    value={smtpUsername}
                    onChange={(e) => setSmtpUsername(e.target.value)}
                    placeholder="your-email@example.com"
                  />
                </div>
                <div className="space-y-2">
                  <Label htmlFor="smtpPassword">密码</Label>
                  <Input
                    id="smtpPassword"
                    type="password"
                    value={smtpPassword}
                    onChange={(e) => setSmtpPassword(e.target.value)}
                    placeholder="留空则不修改"
                  />
                </div>
              </div>

              <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                <div className="space-y-2">
                  <Label htmlFor="fromEmail">发件人邮箱</Label>
                  <Input
                    id="fromEmail"
                    type="email"
                    value={fromEmail}
                    onChange={(e) => setFromEmail(e.target.value)}
                    placeholder="noreply@example.com"
                  />
                </div>
                <div className="space-y-2">
                  <Label htmlFor="fromName">发件人名称</Label>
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
          disabled={updateSettings.isPending}
        >
          {updateSettings.isPending ? "保存中..." : "保存通知设置"}
        </Button>
      </div>
    </div>
  );
}
