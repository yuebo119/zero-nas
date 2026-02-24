"use client";

/**
 * 时区和时间设置面板（管理员）
 * 提供时区选择、时间格式、NTP 同步配置
 */

import { useState, useEffect, useCallback, useMemo } from "react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { Clock, Globe, RefreshCw, Loader2, Server } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Switch } from "@/components/ui/switch";
import { Badge } from "@/components/ui/badge";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import {
  useSystemSettings,
  useUpdateSystemSettings,
} from "@/hooks/useSettings";
import type { UpdateSystemSettingsRequest } from "@/types/settings";

/**
 * 常用时区列表
 */
const COMMON_TIMEZONES = [
  { id: "Asia/Shanghai", label: "中国标准时间 (UTC+8)", region: "亚洲" },
  { id: "Asia/Tokyo", label: "日本标准时间 (UTC+9)", region: "亚洲" },
  { id: "Asia/Seoul", label: "韩国标准时间 (UTC+9)", region: "亚洲" },
  { id: "Asia/Singapore", label: "新加坡时间 (UTC+8)", region: "亚洲" },
  { id: "Asia/Hong_Kong", label: "香港时间 (UTC+8)", region: "亚洲" },
  { id: "Asia/Taipei", label: "台北时间 (UTC+8)", region: "亚洲" },
  { id: "Asia/Kolkata", label: "印度标准时间 (UTC+5:30)", region: "亚洲" },
  { id: "Asia/Dubai", label: "海湾标准时间 (UTC+4)", region: "亚洲" },
  { id: "Europe/London", label: "格林威治时间 (UTC+0)", region: "欧洲" },
  { id: "Europe/Paris", label: "中欧时间 (UTC+1)", region: "欧洲" },
  { id: "Europe/Berlin", label: "柏林时间 (UTC+1)", region: "欧洲" },
  { id: "Europe/Moscow", label: "莫斯科时间 (UTC+3)", region: "欧洲" },
  { id: "America/New_York", label: "美国东部时间 (UTC-5)", region: "美洲" },
  { id: "America/Chicago", label: "美国中部时间 (UTC-6)", region: "美洲" },
  { id: "America/Denver", label: "美国山地时间 (UTC-7)", region: "美洲" },
  { id: "America/Los_Angeles", label: "美国太平洋时间 (UTC-8)", region: "美洲" },
  { id: "America/Sao_Paulo", label: "巴西利亚时间 (UTC-3)", region: "美洲" },
  { id: "Australia/Sydney", label: "澳大利亚东部时间 (UTC+10)", region: "大洋洲" },
  { id: "Pacific/Auckland", label: "新西兰标准时间 (UTC+12)", region: "大洋洲" },
  { id: "UTC", label: "协调世界时 (UTC)", region: "通用" },
];

/**
 * 常用 NTP 服务器列表
 */
const NTP_SERVERS = [
  { value: "ntp.aliyun.com", label: "阿里云 NTP" },
  { value: "ntp.tencent.com", label: "腾讯云 NTP" },
  { value: "cn.ntp.org.cn", label: "中国 NTP 池" },
  { value: "pool.ntp.org", label: "全球 NTP 池" },
  { value: "time.windows.com", label: "Windows NTP" },
  { value: "time.apple.com", label: "Apple NTP" },
  { value: "time.google.com", label: "Google NTP" },
];

/**
 * 时区设置面板组件
 */
export function TimeZoneSettingsPanel() {
  const t = useTranslations("settings.timeZone");
  const tCommon = useTranslations("common.actions");
  const { data: settings, isLoading, refetch } = useSystemSettings();
  const updateSettings = useUpdateSystemSettings();

  // 表单状态
  const [timeZoneId, setTimeZoneId] = useState("Asia/Shanghai");
  const [timeFormat, setTimeFormat] = useState("24h");
  const [ntpEnabled, setNtpEnabled] = useState(false);
  const [ntpServer, setNtpServer] = useState("ntp.aliyun.com");

  // 服务器时间显示
  const [serverTime, setServerTime] = useState<string>("");
  const [serverTimeUtc, setServerTimeUtc] = useState<string>("");

  // 初始化表单数据
  useEffect(() => {
    if (settings?.timeZone) {
      setTimeZoneId(settings.timeZone.timeZoneId);
      setTimeFormat(settings.timeZone.timeFormat);
      setNtpEnabled(settings.timeZone.ntpEnabled);
      setNtpServer(settings.timeZone.ntpServer);
      setServerTime(settings.timeZone.serverTimeLocal);
      setServerTimeUtc(settings.timeZone.serverTimeUtc);
    }
  }, [settings]);

  // 实时更新本地时钟显示
  useEffect(() => {
    const timer = setInterval(() => {
      try {
        const now = new Date();
        const formatted = now.toLocaleString("zh-CN", {
          timeZone: timeZoneId,
          year: "numeric",
          month: "2-digit",
          day: "2-digit",
          hour: "2-digit",
          minute: "2-digit",
          second: "2-digit",
          hour12: timeFormat === "12h",
        });
        setServerTime(formatted);
        setServerTimeUtc(now.toISOString());
      } catch {
        setServerTime(new Date().toLocaleString());
      }
    }, 1000);
    return () => clearInterval(timer);
  }, [timeZoneId, timeFormat]);

  // 检查是否有未保存的修改
  const hasChanges = useMemo(() => {
    if (!settings?.timeZone) return false;
    return (
      timeZoneId !== settings.timeZone.timeZoneId ||
      timeFormat !== settings.timeZone.timeFormat ||
      ntpEnabled !== settings.timeZone.ntpEnabled ||
      ntpServer !== settings.timeZone.ntpServer
    );
  }, [settings, timeZoneId, timeFormat, ntpEnabled, ntpServer]);

  // 保存设置
  const handleSave = useCallback(async () => {
    try {
      const request: UpdateSystemSettingsRequest = {
        timeZone: { timeZoneId, timeFormat, ntpEnabled, ntpServer },
      };
      await updateSettings.mutateAsync(request);
      toast.success(t("saveSuccess"));
    } catch {
      toast.error(t("saveFailed"));
    }
  }, [timeZoneId, timeFormat, ntpEnabled, ntpServer, updateSettings, t]);

  // 刷新服务器时间
  const handleRefreshTime = useCallback(async () => {
    await refetch();
    toast.success(t("timeRefreshed"));
  }, [refetch, t]);

  // 当前时区的显示标签
  const currentTimezoneLabel = useMemo(() => {
    return COMMON_TIMEZONES.find((tz) => tz.id === timeZoneId)?.label || timeZoneId;
  }, [timeZoneId]);

  if (isLoading) {
    return (
      <div className="space-y-6">
        {[1, 2, 3].map((i) => (
          <Card key={i}>
            <CardContent className="pt-6">
              <div className="h-24 bg-muted animate-pulse rounded-lg" />
            </CardContent>
          </Card>
        ))}
      </div>
    );
  }

  return (
    <div className="space-y-6">
      {/* 当前时间显示 */}
      <Card>
        <CardHeader>
          <div className="flex items-center justify-between">
            <div className="flex items-center gap-2">
              <Clock className="h-5 w-5 text-primary" />
              <CardTitle className="text-lg">{t("currentTime")}</CardTitle>
            </div>
            <Button
              variant="outline"
              size="sm"
              onClick={handleRefreshTime}
              disabled={isLoading}
            >
              <RefreshCw className="h-3.5 w-3.5 mr-1.5" />
              {t("refresh")}
            </Button>
          </div>
        </CardHeader>
        <CardContent>
          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            <div className="p-4 rounded-lg bg-primary/5 border border-primary/20">
              <div className="flex items-center gap-2 mb-1">
                <Globe className="h-4 w-4 text-primary" />
                <span className="text-sm font-medium text-muted-foreground">{t("localTime")}</span>
              </div>
              <p className="text-2xl font-mono font-bold">{serverTime || "--"}</p>
              <Badge variant="outline" className="mt-2">{currentTimezoneLabel}</Badge>
            </div>
            <div className="p-4 rounded-lg bg-muted/50 border">
              <div className="flex items-center gap-2 mb-1">
                <Server className="h-4 w-4 text-muted-foreground" />
                <span className="text-sm font-medium text-muted-foreground">{t("utcTime")}</span>
              </div>
              <p className="text-2xl font-mono font-bold text-muted-foreground">
                {serverTimeUtc ? new Date(serverTimeUtc).toLocaleString("zh-CN", { timeZone: "UTC", hour12: false }) : "--"}
              </p>
              <Badge variant="secondary" className="mt-2">UTC</Badge>
            </div>
          </div>
        </CardContent>
      </Card>

      {/* 时区设置 */}
      <Card>
        <CardHeader>
          <CardTitle className="text-lg">{t("timezoneConfig")}</CardTitle>
          <CardDescription>{t("timezoneConfigDesc")}</CardDescription>
        </CardHeader>
        <CardContent className="space-y-6">
          {/* 时区选择 */}
          <div className="space-y-2">
            <Label>{t("timezone")}</Label>
            <Select value={timeZoneId} onValueChange={setTimeZoneId}>
              <SelectTrigger>
                <SelectValue placeholder={t("selectTimezone")} />
              </SelectTrigger>
              <SelectContent>
                {COMMON_TIMEZONES.map((tz) => (
                  <SelectItem key={tz.id} value={tz.id}>
                    {tz.label}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>

          {/* 时间格式 */}
          <div className="space-y-2">
            <Label>{t("timeFormat")}</Label>
            <Select value={timeFormat} onValueChange={setTimeFormat}>
              <SelectTrigger>
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                <SelectItem value="24h">{t("format24h")}</SelectItem>
                <SelectItem value="12h">{t("format12h")}</SelectItem>
              </SelectContent>
            </Select>
          </div>
        </CardContent>
      </Card>

      {/* NTP 时间同步 */}
      <Card>
        <CardHeader>
          <CardTitle className="text-lg">{t("ntpSync")}</CardTitle>
          <CardDescription>{t("ntpSyncDesc")}</CardDescription>
        </CardHeader>
        <CardContent className="space-y-6">
          <div className="flex items-center justify-between">
            <div className="space-y-0.5">
              <Label>{t("enableNtp")}</Label>
              <p className="text-xs text-muted-foreground">{t("enableNtpDesc")}</p>
            </div>
            <Switch checked={ntpEnabled} onCheckedChange={setNtpEnabled} />
          </div>

          {ntpEnabled && (
            <div className="space-y-2">
              <Label>{t("ntpServer")}</Label>
              <Select value={ntpServer} onValueChange={setNtpServer}>
                <SelectTrigger>
                  <SelectValue />
                </SelectTrigger>
                <SelectContent>
                  {NTP_SERVERS.map((server) => (
                    <SelectItem key={server.value} value={server.value}>
                      {server.label} ({server.value})
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
              <p className="text-xs text-muted-foreground">{t("ntpServerHint")}</p>
            </div>
          )}
        </CardContent>
      </Card>

      {/* 保存按钮 */}
      <div className="flex justify-end">
        <Button onClick={handleSave} disabled={!hasChanges || updateSettings.isPending}>
          {updateSettings.isPending ? (
            <Loader2 className="h-4 w-4 mr-2 animate-spin" />
          ) : null}
          {tCommon("save")}
        </Button>
      </div>
    </div>
  );
}
