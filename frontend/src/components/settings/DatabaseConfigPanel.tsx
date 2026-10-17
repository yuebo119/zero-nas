"use client";

/**
 * 数据库配置面板
 *
 * 统一管理 nexus.db 与 hangfire.db 两个 SQLite 库：
 * 查看运行状态（路径/大小/日志模式/配置来源）、修改连接串、
 * 调整 PRAGMA 性能优化参数。配置保存于数据目录 database.json。
 */

import { useState, useEffect, useCallback } from "react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import {
  Database,
  HardDrive,
  Loader2,
  Save,
  CheckCircle2,
  XCircle,
  AlertTriangle,
  Server,
  RefreshCw,
} from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Alert, AlertDescription } from "@/components/ui/alert";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { Switch } from "@/components/ui/switch";
import { cn } from "@/lib/utils";
import {
  useDatabaseConfig,
  useUpdateDatabaseConfig,
  useValidateDatabaseConnection,
  formatFileSize,
} from "@/hooks/useSettings";
import type {
  DatabaseConfigResponse,
  DatabaseInstanceInfo,
  PragmaSettings,
  ValidateConnectionStringResponse,
} from "@/types/settings";

/** 配置来源徽标配色 */
const SOURCE_BADGE_CLASS: Record<string, string> = {
  environment: "bg-amber-500/15 text-amber-600 border-amber-500/30",
  file: "bg-emerald-500/15 text-emerald-600 border-emerald-500/30",
  appsettings: "bg-muted text-muted-foreground border-border",
};

export function DatabaseConfigPanel() {
  const t = useTranslations("settings.database");
  const { data, isLoading, error, refetch } = useDatabaseConfig();
  const updateMutation = useUpdateDatabaseConfig();
  const validateMutation = useValidateDatabaseConnection();

  const [nexusCs, setNexusCs] = useState("");
  const [hangfireCs, setHangfireCs] = useState("");
  const [pragmas, setPragmas] = useState<PragmaSettings | null>(null);
  const [validation, setValidation] = useState<
    Record<"nexus" | "hangfire", ValidateConnectionStringResponse | null>
  >({ nexus: null, hangfire: null });

  // 数据加载后同步表单
  useEffect(() => {
    if (!data) return;
    setNexusCs(data.nexus.connectionString);
    setHangfireCs(data.hangfire.connectionString);
    setPragmas(data.pragmas);
    setValidation({ nexus: null, hangfire: null });
  }, [data]);

  const dirty =
    data !== undefined &&
    pragmas !== null &&
    (nexusCs !== data.nexus.connectionString ||
      hangfireCs !== data.hangfire.connectionString ||
      JSON.stringify(pragmas) !== JSON.stringify(data.pragmas));

  const handleValidate = useCallback(
    async (target: "nexus" | "hangfire", connectionString: string) => {
      if (!connectionString.trim()) return;
      try {
        const result = await validateMutation.mutateAsync({ connectionString });
        setValidation((prev) => ({ ...prev, [target]: result }));
        if (result.isValid) {
          toast.success(result.warningMessage ?? t("validate.okWithWarning"));
        } else {
          toast.error(result.errorMessage ?? t("validate.failed"));
        }
      } catch {
        toast.error(t("validate.failed"));
      }
    },
    [validateMutation, t]
  );

  const handleSave = useCallback(async () => {
    if (!pragmas) return;
    try {
      const result = await updateMutation.mutateAsync({
        nexusConnectionString: nexusCs,
        hangfireConnectionString: hangfireCs,
        pragmas,
      });
      toast.success(result.message ?? t("saved"));
      if (result.requiresRestart) toast.info(t("restartRequired"), { duration: 8000 });
    } catch {
      toast.error(t("saveFailed"));
    }
  }, [pragmas, nexusCs, hangfireCs, updateMutation, t]);

  if (isLoading) {
    return (
      <div className="flex items-center justify-center py-12">
        <Loader2 className="h-6 w-6 animate-spin text-muted-foreground" />
      </div>
    );
  }

  if (error || !data || !pragmas) {
    return (
      <Alert variant="destructive">
        <AlertTriangle className="h-4 w-4" />
        <AlertDescription>{t("loadFailed")}</AlertDescription>
      </Alert>
    );
  }

  return (
    <div className="flex flex-col gap-6">
      {/* 环境变量覆盖提示 */}
      {data.message && (
        <Alert>
          <AlertTriangle className="h-4 w-4" />
          <AlertDescription>{data.message}</AlertDescription>
        </Alert>
      )}

      {/* 数据库实例卡片 */}
      <DatabaseInstanceCard
        title={t("nexus.title")}
        description={t("nexus.description")}
        icon={Database}
        info={data.nexus}
        value={nexusCs}
        onChange={setNexusCs}
        onValidate={() => handleValidate("nexus", nexusCs)}
        validating={validateMutation.isPending}
        validation={validation.nexus}
        t={t}
      />

      <DatabaseInstanceCard
        title={t("hangfire.title")}
        description={t("hangfire.description")}
        icon={Server}
        info={data.hangfire}
        value={hangfireCs}
        onChange={setHangfireCs}
        onValidate={() => handleValidate("hangfire", hangfireCs)}
        validating={validateMutation.isPending}
        validation={validation.hangfire}
        t={t}
      />

      {/* PRAGMA 优化配置 */}
      <Card>
        <CardHeader>
          <CardTitle className="flex items-center gap-2">
            <RefreshCw className="h-5 w-5" />
            {t("pragmas.title")}
          </CardTitle>
          <CardDescription>{t("pragmas.description")}</CardDescription>
        </CardHeader>
        <CardContent className="grid gap-4 sm:grid-cols-2">
          <div className="grid gap-2">
            <Label htmlFor="busy-timeout">{t("pragmas.busyTimeout")}</Label>
            <Input
              id="busy-timeout"
              type="number"
              min={0}
              max={60000}
              value={pragmas.busyTimeoutMs}
              onChange={(e) =>
                setPragmas({ ...pragmas, busyTimeoutMs: Number(e.target.value) })
              }
            />
            <p className="text-xs text-muted-foreground">{t("pragmas.busyTimeoutHint")}</p>
          </div>

          <div className="grid gap-2">
            <Label htmlFor="cache-size">{t("pragmas.cacheSize")}</Label>
            <Input
              id="cache-size"
              type="number"
              value={pragmas.cacheSizeKb}
              onChange={(e) => setPragmas({ ...pragmas, cacheSizeKb: Number(e.target.value) })}
            />
            <p className="text-xs text-muted-foreground">{t("pragmas.cacheSizeHint")}</p>
          </div>

          <div className="grid gap-2">
            <Label htmlFor="mmap-size">{t("pragmas.mmapSize")}</Label>
            <Input
              id="mmap-size"
              type="number"
              min={0}
              value={pragmas.mmapSizeBytes}
              onChange={(e) =>
                setPragmas({ ...pragmas, mmapSizeBytes: Number(e.target.value) })
              }
            />
            <p className="text-xs text-muted-foreground">{t("pragmas.mmapSizeHint")}</p>
          </div>

          <div className="grid gap-2">
            <Label>{t("pragmas.synchronous")}</Label>
            <Select
              value={pragmas.synchronous}
              onValueChange={(v) => setPragmas({ ...pragmas, synchronous: v })}
            >
              <SelectTrigger>
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                <SelectItem value="OFF">OFF</SelectItem>
                <SelectItem value="NORMAL">NORMAL</SelectItem>
                <SelectItem value="FULL">FULL</SelectItem>
                <SelectItem value="EXTRA">EXTRA</SelectItem>
              </SelectContent>
            </Select>
            <p className="text-xs text-muted-foreground">{t("pragmas.synchronousHint")}</p>
          </div>

          <div className="grid gap-2">
            <Label>{t("pragmas.tempStore")}</Label>
            <Select
              value={pragmas.tempStore}
              onValueChange={(v) => setPragmas({ ...pragmas, tempStore: v })}
            >
              <SelectTrigger>
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                <SelectItem value="DEFAULT">DEFAULT</SelectItem>
                <SelectItem value="FILE">FILE</SelectItem>
                <SelectItem value="MEMORY">MEMORY</SelectItem>
              </SelectContent>
            </Select>
          </div>

          <div className="flex items-center justify-between rounded-lg border p-3">
            <div className="grid gap-0.5">
              <Label htmlFor="foreign-keys">{t("pragmas.foreignKeys")}</Label>
              <p className="text-xs text-muted-foreground">{t("pragmas.foreignKeysHint")}</p>
            </div>
            <Switch
              id="foreign-keys"
              checked={pragmas.foreignKeys}
              onCheckedChange={(v) => setPragmas({ ...pragmas, foreignKeys: v })}
            />
          </div>
        </CardContent>
      </Card>

      {/* 保存操作 */}
      <div className="flex items-center justify-between gap-4">
        <p className="text-xs text-muted-foreground">{t("applyHint")}</p>
        <div className="flex gap-2">
          <Button variant="outline" onClick={() => refetch()} disabled={updateMutation.isPending}>
            <RefreshCw className="mr-2 h-4 w-4" />
            {t("reset")}
          </Button>
          <Button onClick={handleSave} disabled={!dirty || updateMutation.isPending}>
            {updateMutation.isPending ? (
              <Loader2 className="mr-2 h-4 w-4 animate-spin" />
            ) : (
              <Save className="mr-2 h-4 w-4" />
            )}
            {t("save")}
          </Button>
        </div>
      </div>

      {data.configFilePath && (
        <p className="text-xs text-muted-foreground">
          {t("configFile")}: <code className="rounded bg-muted px-1 py-0.5">{data.configFilePath}</code>
        </p>
      )}
    </div>
  );
}

/** 单个数据库实例卡片：状态展示 + 连接串编辑 */
function DatabaseInstanceCard({
  title,
  description,
  icon: Icon,
  info,
  value,
  onChange,
  onValidate,
  validating,
  validation,
  t,
}: {
  title: string;
  description: string;
  icon: React.ElementType;
  info: DatabaseInstanceInfo;
  value: string;
  onChange: (v: string) => void;
  onValidate: () => void;
  validating: boolean;
  validation: ValidateConnectionStringResponse | null;
  t: (key: string) => string;
}) {
  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          <Icon className="h-5 w-5" />
          {title}
        </CardTitle>
        <CardDescription>{description}</CardDescription>
      </CardHeader>
      <CardContent className="grid gap-4">
        {/* 状态网格 */}
        <div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
          <StatusItem label={t("status.path")} value={info.databasePath} mono />
          <StatusItem
            label={t("status.size")}
            value={info.fileExists ? formatFileSize(info.fileSizeBytes) : t("status.notCreated")}
          />
          <StatusItem
            label={t("status.journalMode")}
            value={info.journalMode ?? t("status.unknown")}
          />
          <div className="grid gap-1">
            <span className="text-xs text-muted-foreground">{t("status.source")}</span>
            <span
              className={cn(
                "inline-flex w-fit items-center rounded-md border px-2 py-0.5 text-xs font-medium",
                SOURCE_BADGE_CLASS[info.source] ?? SOURCE_BADGE_CLASS.appsettings
              )}
            >
              {t(`source.${info.source}`)}
            </span>
          </div>
        </div>

        {/* 连接串编辑 */}
        <div className="grid gap-2">
          <Label htmlFor={`cs-${title}`}>{t("connectionString")}</Label>
          <div className="flex gap-2">
            <Input
              id={`cs-${title}`}
              value={value}
              onChange={(e) => onChange(e.target.value)}
              placeholder="Data Source=/path/to/database.db"
              className="font-mono text-sm"
            />
            <Button
              variant="outline"
              onClick={onValidate}
              disabled={validating || !value.trim()}
              title={t("validate.button")}
            >
              {validating ? (
                <Loader2 className="h-4 w-4 animate-spin" />
              ) : (
                <CheckCircle2 className="h-4 w-4" />
              )}
            </Button>
          </div>
          {validation && (
            <div
              className={cn(
                "flex items-start gap-2 text-xs",
                validation.isValid ? "text-emerald-600" : "text-destructive"
              )}
            >
              {validation.isValid ? (
                <CheckCircle2 className="mt-0.5 h-3.5 w-3.5 shrink-0" />
              ) : (
                <XCircle className="mt-0.5 h-3.5 w-3.5 shrink-0" />
              )}
              <span>
                {validation.isValid
                  ? validation.warningMessage ?? t("validate.ok")
                  : validation.errorMessage ?? t("validate.failed")}
              </span>
            </div>
          )}
          {info.overriddenByEnvironment && (
            <p className="flex items-center gap-1 text-xs text-amber-600">
              <AlertTriangle className="h-3.5 w-3.5" />
              {t("envOverride")}
            </p>
          )}
        </div>
      </CardContent>
    </Card>
  );
}

/** 状态网格项 */
function StatusItem({
  label,
  value,
  mono = false,
}: {
  label: string;
  value: string;
  mono?: boolean;
}) {
  return (
    <div className="grid gap-1">
      <span className="text-xs text-muted-foreground">{label}</span>
      <span
        className={cn(
          "flex items-center gap-1 truncate text-sm font-medium",
          mono && "font-mono text-xs"
        )}
        title={value}
      >
        <HardDrive className="h-3.5 w-3.5 shrink-0 text-muted-foreground" />
        {value}
      </span>
    </div>
  );
}
