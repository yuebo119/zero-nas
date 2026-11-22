"use client";

import { useState, useEffect, useMemo, useCallback, memo } from "react";
import { useTranslations } from "next-intl";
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
  Check,
} from "lucide-react";
import {
  useUserPreferences,
  useUpdateUserPreferences,
} from "@/hooks/useSettings";
import { useThemeStore } from "@/stores/themeStore";
import {
  useLocaleStore,
  SUPPORTED_LOCALES,
  LOCALE_NAMES,
  type SupportedLocale,
} from "@/stores/localeStore";
import { useRouter, usePathname } from "@/i18n/navigation";
import type { UpdateUserPreferencesRequest } from "@/types/settings";

// 主题类型
type ThemeType = "spaceos" | "apple" | "minimal";
type ColorModeType = "light" | "dark" | "system";
type FileViewType = "list" | "grid";

// 语言选项配置（与 localeStore 支持的 locale 保持一致）
const LANGUAGE_OPTIONS = SUPPORTED_LOCALES.map((locale) => ({
  value: locale,
  label: LOCALE_NAMES[locale],
}));

/**
 * 主题选择按钮组件
 */
const ThemeButton = memo(function ThemeButton({
  label,
  description,
  isSelected,
  onClick,
}: {
  label: string;
  description: string;
  isSelected: boolean;
  onClick: () => void;
}) {
  return (
    <button
      onClick={onClick}
      className={`p-4 rounded-lg border-2 text-left transition-all duration-200 relative ${
        isSelected
          ? "border-primary bg-primary/10 shadow-sm"
          : "border-border hover:border-primary/50 hover:bg-accent/50"
      }`}
    >
      {isSelected && (
        <div className="absolute top-2 right-2">
          <Check className="h-4 w-4 text-primary" />
        </div>
      )}
      <div className="font-medium">{label}</div>
      <div className="text-sm text-muted-foreground">
        {description}
      </div>
    </button>
  );
});

/**
 * 颜色模式按钮组件
 */
const ColorModeButton = memo(function ColorModeButton({
  label,
  icon: Icon,
  isSelected,
  onClick,
}: {
  label: string;
  icon: typeof Sun;
  isSelected: boolean;
  onClick: () => void;
}) {
  return (
    <button
      onClick={onClick}
      className={`flex items-center gap-2 px-4 py-2 rounded-lg border-2 transition-all duration-200 ${
        isSelected
          ? "border-primary bg-primary/10 shadow-sm"
          : "border-border hover:border-primary/50 hover:bg-accent/50"
      }`}
    >
      <Icon className={`h-4 w-4 ${isSelected ? "text-primary" : ""}`} />
      <span>{label}</span>
    </button>
  );
});

/**
 * 个人偏好设置面板
 * 提供主题、语言、通知等个人设置
 */
export function UserPreferencesPanel() {
  const t = useTranslations('settings');
  const { data: preferences, isLoading, error } = useUserPreferences();
  const updatePreferences = useUpdateUserPreferences();
  const { setTheme, setColorMode } = useThemeStore();
  const router = useRouter();
  const pathname = usePathname();
  const setLocale = useLocaleStore((s) => s.setLocale);

  // 表单状态
  const [theme, setThemeState] = useState<ThemeType>("spaceos");
  const [colorMode, setColorModeState] = useState<ColorModeType>("dark");
  const [language, setLanguage] = useState<SupportedLocale>("zh-CN");
  const [notificationsEnabled, setNotificationsEnabled] = useState(true);
  const [emailNotificationsEnabled, setEmailNotificationsEnabled] = useState(false);
  const [desktopNotificationsEnabled, setDesktopNotificationsEnabled] = useState(true);
  const [defaultFileView, setDefaultFileView] = useState<FileViewType>("list");
  const [defaultSortBy, setDefaultSortBy] = useState("name");
  const [defaultSortOrder, setDefaultSortOrder] = useState<"asc" | "desc">("asc");

  // 初始化表单数据
  useEffect(() => {
    if (preferences) {
      setThemeState(preferences.theme);
      setColorModeState(preferences.colorMode);
      // 将后端存储的语言映射到支持的 locale
      const lang = SUPPORTED_LOCALES.includes(preferences.language as SupportedLocale)
        ? (preferences.language as SupportedLocale)
        : "zh-CN";
      setLanguage(lang);
      setNotificationsEnabled(preferences.notifications.enabled);
      setEmailNotificationsEnabled(preferences.notifications.emailEnabled);
      setDesktopNotificationsEnabled(preferences.notifications.desktopEnabled);
      setDefaultFileView(preferences.fileView.defaultView);
      setDefaultSortBy(preferences.fileView.sortBy || "name");
      setDefaultSortOrder(preferences.fileView.sortOrder === "desc" ? "desc" : "asc");
    }
  }, [preferences]);

  // 主题选择处理（即时预览）
  const handleThemeChange = useCallback((value: ThemeType) => {
    setThemeState(value);
    setTheme(value);
  }, [setTheme]);

  // 颜色模式选择处理（即时预览）
  const handleColorModeChange = useCallback((value: ColorModeType) => {
    setColorModeState(value);
    setColorMode(value);
  }, [setColorMode]);

  // 语言选择处理（即时切换）
  const handleLanguageChange = useCallback((value: SupportedLocale) => {
    setLanguage(value);
    setLocale(value);
    router.replace(pathname, { locale: value });
  }, [setLocale, router, pathname]);

  // 文件视图选择处理
  const handleFileViewChange = useCallback((value: FileViewType) => {
    setDefaultFileView(value);
  }, []);

  // 保存偏好设置
  const handleSavePreferences = useCallback(async () => {
    const request: UpdateUserPreferencesRequest = {
      theme,
      colorMode,
      language,
      notificationsEnabled,
      emailNotificationsEnabled,
      desktopNotificationsEnabled,
      defaultFileView,
      defaultSortBy,
      defaultSortOrder,
    };

    try {
      await updatePreferences.mutateAsync(request);
      toast.success(t('preferences.toast.saved'));
    } catch {
      toast.error(t('preferences.toast.saveFailed'));
    }
  }, [
    theme,
    colorMode,
    language,
    notificationsEnabled,
    emailNotificationsEnabled,
    desktopNotificationsEnabled,
    defaultFileView,
    defaultSortBy,
    defaultSortOrder,
    updatePreferences,
    t,
  ]);

  // 主题选项配置（使用翻译）
  const themeOptions = useMemo(() => [
    { value: "spaceos" as const, label: t('preferences.theme.spaceos'), description: t('preferences.theme.spaceosDesc') },
    { value: "apple" as const, label: t('preferences.theme.apple'), description: t('preferences.theme.appleDesc') },
    { value: "minimal" as const, label: t('preferences.theme.minimal'), description: t('preferences.theme.minimalDesc') },
  ], [t]);

  // 颜色模式选项配置（使用翻译）
  const colorModeOptions = useMemo(() => [
    { value: "light" as const, label: t('preferences.theme.light'), icon: Sun },
    { value: "dark" as const, label: t('preferences.theme.dark'), icon: Moon },
    { value: "system" as const, label: t('preferences.theme.system'), icon: Monitor },
  ], [t]);

  // 渲染主题选项
  const themeButtons = useMemo(() => (
    <div className="grid grid-cols-1 md:grid-cols-3 gap-3">
      {themeOptions.map((option) => (
        <ThemeButton
          key={option.value}
          label={option.label}
          description={option.description}
          isSelected={theme === option.value}
          onClick={() => handleThemeChange(option.value)}
        />
      ))}
    </div>
  ), [theme, handleThemeChange, themeOptions]);

  // 渲染颜色模式选项
  const colorModeButtons = useMemo(() => (
    <div className="flex flex-wrap gap-2">
      {colorModeOptions.map((option) => (
        <ColorModeButton
          key={option.value}
          label={option.label}
          icon={option.icon}
          isSelected={colorMode === option.value}
          onClick={() => handleColorModeChange(option.value)}
        />
      ))}
    </div>
  ), [colorMode, handleColorModeChange, colorModeOptions]);

  // 渲染语言选项
  const languageButtons = useMemo(() => (
    <div className="flex flex-wrap gap-2">
      {LANGUAGE_OPTIONS.map((option) => (
        <button
          key={option.value}
          onClick={() => handleLanguageChange(option.value)}
          className={`px-4 py-2 rounded-lg border-2 transition-all duration-200 ${
            language === option.value
              ? "border-primary bg-primary/10 shadow-sm"
              : "border-border hover:border-primary/50 hover:bg-accent/50"
          }`}
        >
          {option.label}
        </button>
      ))}
    </div>
  ), [language, handleLanguageChange]);

  // 渲染文件视图选项
  const fileViewButtons = useMemo(() => (
    <div className="flex gap-2">
      <button
        onClick={() => handleFileViewChange("list")}
        className={`flex items-center gap-2 px-4 py-2 rounded-lg border-2 transition-all duration-200 ${
          defaultFileView === "list"
            ? "border-primary bg-primary/10 shadow-sm"
            : "border-border hover:border-primary/50 hover:bg-accent/50"
        }`}
      >
        {t('preferences.fileBrowsing.listView')}
      </button>
      <button
        onClick={() => handleFileViewChange("grid")}
        className={`flex items-center gap-2 px-4 py-2 rounded-lg border-2 transition-all duration-200 ${
          defaultFileView === "grid"
            ? "border-primary bg-primary/10 shadow-sm"
            : "border-border hover:border-primary/50 hover:bg-accent/50"
        }`}
      >
        {t('preferences.fileBrowsing.gridView')}
      </button>
    </div>
  ), [defaultFileView, handleFileViewChange, t]);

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
        {t('preferences.loadFailed')}
      </div>
    );
  }

  return (
    <div className="space-y-6">
      {/* 主题设置 */}
      <Card className="p-6">
        <div className="flex items-center gap-2 mb-4">
          <Palette className="h-5 w-5 text-primary" />
          <h3 className="text-lg font-semibold">{t('preferences.theme.title')}</h3>
        </div>
        <div className="space-y-4">
          <div className="space-y-2">
            <Label>{t('preferences.theme.themeStyle')}</Label>
            {themeButtons}
          </div>

          <div className="space-y-2">
            <Label>{t('preferences.theme.colorMode')}</Label>
            {colorModeButtons}
          </div>
        </div>
      </Card>

      {/* 语言设置 */}
      <Card className="p-6">
        <div className="flex items-center gap-2 mb-4">
          <Globe className="h-5 w-5 text-primary" />
          <h3 className="text-lg font-semibold">{t('preferences.language.title')}</h3>
        </div>
        <div className="space-y-2">
          <Label>{t('preferences.language.interfaceLanguage')}</Label>
          {languageButtons}
        </div>
      </Card>

      {/* 通知设置 */}
      <Card className="p-6">
        <div className="flex items-center gap-2 mb-4">
          <Bell className="h-5 w-5 text-primary" />
          <h3 className="text-lg font-semibold">{t('preferences.notifications.title')}</h3>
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
            <Label htmlFor="notificationsEnabled">{t('preferences.notifications.enableNotifications')}</Label>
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
                <Label htmlFor="desktopNotificationsEnabled">{t('preferences.notifications.desktopNotifications')}</Label>
              </div>
              <div className="flex items-center space-x-2">
                <Checkbox
                  id="emailNotificationsEnabled"
                  checked={emailNotificationsEnabled}
                  onCheckedChange={(checked) =>
                    setEmailNotificationsEnabled(checked as boolean)
                  }
                />
                <Label htmlFor="emailNotificationsEnabled">{t('preferences.notifications.emailNotifications')}</Label>
              </div>
            </div>
          )}
        </div>
      </Card>

      {/* 文件浏览设置 */}
      <Card className="p-6">
        <div className="flex items-center gap-2 mb-4">
          <LayoutGrid className="h-5 w-5 text-primary" />
          <h3 className="text-lg font-semibold">{t('preferences.fileBrowsing.title')}</h3>
        </div>
        <div className="space-y-4">
          <div className="space-y-2">
            <Label>{t('preferences.fileBrowsing.defaultView')}</Label>
            {fileViewButtons}
          </div>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div className="space-y-2">
              <Label htmlFor="defaultSortBy">{t('preferences.fileBrowsing.defaultSortBy')}</Label>
              <select
                id="defaultSortBy"
                value={defaultSortBy}
                onChange={(e) => setDefaultSortBy(e.target.value)}
                className="flex h-10 w-full rounded-md border border-input bg-transparent px-3 py-2 text-sm shadow-sm focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
              >
                <option value="name">{t('preferences.fileBrowsing.sortName')}</option>
                <option value="size">{t('preferences.fileBrowsing.sortSize')}</option>
                <option value="createdAt">{t('preferences.fileBrowsing.sortCreatedAt')}</option>
                <option value="updatedAt">{t('preferences.fileBrowsing.sortUpdatedAt')}</option>
              </select>
            </div>
            <div className="space-y-2">
              <Label htmlFor="defaultSortOrder">{t('preferences.fileBrowsing.defaultSortOrder')}</Label>
              <select
                id="defaultSortOrder"
                value={defaultSortOrder}
                onChange={(e) => setDefaultSortOrder(e.target.value as "asc" | "desc")}
                className="flex h-10 w-full rounded-md border border-input bg-transparent px-3 py-2 text-sm shadow-sm focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
              >
                <option value="asc">{t('preferences.fileBrowsing.sortAsc')}</option>
                <option value="desc">{t('preferences.fileBrowsing.sortDesc')}</option>
              </select>
            </div>
          </div>
        </div>
      </Card>

      {/* 保存按钮 */}
      <div className="flex justify-end">
        <Button
          onClick={handleSavePreferences}
          disabled={updatePreferences.isPending}
        >
          {updatePreferences.isPending ? t('preferences.saving') : t('preferences.saveButton')}
        </Button>
      </div>
    </div>
  );
}
