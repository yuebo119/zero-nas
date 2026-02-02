"use client";

import { useState, useEffect } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Label } from "@/components/ui/label";
import { Card } from "@/components/ui/card";
import { Checkbox } from "@/components/ui/checkbox";
import {
  Palette,
  Globe,
  Bell,
  LayoutGrid,
  Sun,
  Moon,
  Monitor,
} from "lucide-react";
import {
  useUserPreferences,
  useUpdateUserPreferences,
} from "@/hooks/useSettings";
import { useThemeStore } from "@/stores/themeStore";
import type { UpdateUserPreferencesRequest } from "@/types/settings";

/**
 * 个人偏好设置面板
 * 提供主题、语言、通知等个人设置
 */
export function UserPreferencesPanel() {
  const { data: preferences, isLoading, error } = useUserPreferences();
  const updatePreferences = useUpdateUserPreferences();
  const { setTheme, setColorMode } = useThemeStore();

  // 表单状态
  const [theme, setThemeState] = useState<"spaceos" | "apple" | "minimal">(
    "spaceos"
  );
  const [colorMode, setColorModeState] = useState<"light" | "dark" | "system">(
    "dark"
  );
  const [language, setLanguage] = useState("zh-CN");
  const [notificationsEnabled, setNotificationsEnabled] = useState(true);
  const [emailNotificationsEnabled, setEmailNotificationsEnabled] =
    useState(false);
  const [desktopNotificationsEnabled, setDesktopNotificationsEnabled] =
    useState(true);
  const [defaultFileView, setDefaultFileView] = useState<"list" | "grid">(
    "list"
  );

  // 初始化表单数据
  useEffect(() => {
    if (preferences) {
      setThemeState(preferences.theme);
      setColorModeState(preferences.colorMode);
      setLanguage(preferences.language);
      setNotificationsEnabled(preferences.notifications.enabled);
      setEmailNotificationsEnabled(preferences.notifications.emailEnabled);
      setDesktopNotificationsEnabled(preferences.notifications.desktopEnabled);
      setDefaultFileView(preferences.fileView.defaultView);
    }
  }, [preferences]);

  // 保存偏好设置
  const handleSavePreferences = async () => {
    const request: UpdateUserPreferencesRequest = {
      theme,
      colorMode,
      language,
      notificationsEnabled,
      emailNotificationsEnabled,
      desktopNotificationsEnabled,
      defaultFileView,
    };

    try {
      await updatePreferences.mutateAsync(request);
      // 同步更新本地主题状态
      setTheme(theme);
      setColorMode(colorMode);
      toast.success("偏好设置已保存");
    } catch {
      toast.error("保存失败，请重试");
    }
  };

  // 主题选项
  const themeOptions = [
    {
      value: "spaceos" as const,
      label: "SpaceOS",
      description: "流体渐变深色主题",
    },
    {
      value: "apple" as const,
      label: "Apple",
      description: "macOS 风格主题",
    },
    {
      value: "minimal" as const,
      label: "Minimal",
      description: "极简浅色主题",
    },
  ];

  // 颜色模式选项
  const colorModeOptions = [
    { value: "light" as const, label: "浅色", icon: Sun },
    { value: "dark" as const, label: "深色", icon: Moon },
    { value: "system" as const, label: "跟随系统", icon: Monitor },
  ];

  // 语言选项
  const languageOptions = [
    { value: "zh-CN", label: "简体中文" },
    { value: "zh-TW", label: "繁體中文" },
    { value: "en-US", label: "English" },
    { value: "ja-JP", label: "日本語" },
  ];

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
        加载偏好设置失败，请刷新页面重试
      </div>
    );
  }

  return (
    <div className="space-y-6">
      {/* 主题设置 */}
      <Card className="p-6">
        <div className="flex items-center gap-2 mb-4">
          <Palette className="h-5 w-5 text-primary" />
          <h3 className="text-lg font-semibold">主题设置</h3>
        </div>
        <div className="space-y-4">
          <div className="space-y-2">
            <Label>主题风格</Label>
            <div className="grid grid-cols-1 md:grid-cols-3 gap-3">
              {themeOptions.map((option) => (
                <button
                  key={option.value}
                  onClick={() => setThemeState(option.value)}
                  className={`p-4 rounded-lg border-2 text-left transition-colors ${
                    theme === option.value
                      ? "border-primary bg-primary/10"
                      : "border-border hover:border-primary/50"
                  }`}
                >
                  <div className="font-medium">{option.label}</div>
                  <div className="text-sm text-muted-foreground">
                    {option.description}
                  </div>
                </button>
              ))}
            </div>
          </div>

          <div className="space-y-2">
            <Label>颜色模式</Label>
            <div className="flex gap-2">
              {colorModeOptions.map((option) => {
                const Icon = option.icon;
                return (
                  <button
                    key={option.value}
                    onClick={() => setColorModeState(option.value)}
                    className={`flex items-center gap-2 px-4 py-2 rounded-lg border-2 transition-colors ${
                      colorMode === option.value
                        ? "border-primary bg-primary/10"
                        : "border-border hover:border-primary/50"
                    }`}
                  >
                    <Icon className="h-4 w-4" />
                    <span>{option.label}</span>
                  </button>
                );
              })}
            </div>
          </div>
        </div>
      </Card>

      {/* 语言设置 */}
      <Card className="p-6">
        <div className="flex items-center gap-2 mb-4">
          <Globe className="h-5 w-5 text-primary" />
          <h3 className="text-lg font-semibold">语言设置</h3>
        </div>
        <div className="space-y-2">
          <Label>界面语言</Label>
          <div className="flex flex-wrap gap-2">
            {languageOptions.map((option) => (
              <button
                key={option.value}
                onClick={() => setLanguage(option.value)}
                className={`px-4 py-2 rounded-lg border-2 transition-colors ${
                  language === option.value
                    ? "border-primary bg-primary/10"
                    : "border-border hover:border-primary/50"
                }`}
              >
                {option.label}
              </button>
            ))}
          </div>
        </div>
      </Card>

      {/* 通知设置 */}
      <Card className="p-6">
        <div className="flex items-center gap-2 mb-4">
          <Bell className="h-5 w-5 text-primary" />
          <h3 className="text-lg font-semibold">通知设置</h3>
        </div>
        <div className="space-y-4">
          <div className="flex items-center space-x-2">
            <Checkbox
              id="notificationsEnabled"
              checked={notificationsEnabled}
              onCheckedChange={(checked) =>
                setNotificationsEnabled(checked as boolean)
              }
            />
            <Label htmlFor="notificationsEnabled">启用通知</Label>
          </div>

          {notificationsEnabled && (
            <div className="ml-6 space-y-3">
              <div className="flex items-center space-x-2">
                <Checkbox
                  id="desktopNotificationsEnabled"
                  checked={desktopNotificationsEnabled}
                  onCheckedChange={(checked) =>
                    setDesktopNotificationsEnabled(checked as boolean)
                  }
                />
                <Label htmlFor="desktopNotificationsEnabled">桌面通知</Label>
              </div>
              <div className="flex items-center space-x-2">
                <Checkbox
                  id="emailNotificationsEnabled"
                  checked={emailNotificationsEnabled}
                  onCheckedChange={(checked) =>
                    setEmailNotificationsEnabled(checked as boolean)
                  }
                />
                <Label htmlFor="emailNotificationsEnabled">邮件通知</Label>
              </div>
            </div>
          )}
        </div>
      </Card>

      {/* 文件浏览设置 */}
      <Card className="p-6">
        <div className="flex items-center gap-2 mb-4">
          <LayoutGrid className="h-5 w-5 text-primary" />
          <h3 className="text-lg font-semibold">文件浏览</h3>
        </div>
        <div className="space-y-2">
          <Label>默认视图</Label>
          <div className="flex gap-2">
            <button
              onClick={() => setDefaultFileView("list")}
              className={`flex items-center gap-2 px-4 py-2 rounded-lg border-2 transition-colors ${
                defaultFileView === "list"
                  ? "border-primary bg-primary/10"
                  : "border-border hover:border-primary/50"
              }`}
            >
              列表视图
            </button>
            <button
              onClick={() => setDefaultFileView("grid")}
              className={`flex items-center gap-2 px-4 py-2 rounded-lg border-2 transition-colors ${
                defaultFileView === "grid"
                  ? "border-primary bg-primary/10"
                  : "border-border hover:border-primary/50"
              }`}
            >
              网格视图
            </button>
          </div>
        </div>
      </Card>

      {/* 保存按钮 */}
      <div className="flex justify-end">
        <Button
          onClick={handleSavePreferences}
          disabled={updatePreferences.isPending}
        >
          {updatePreferences.isPending ? "保存中..." : "保存偏好设置"}
        </Button>
      </div>
    </div>
  );
}
