"use client";

/**
 * Docker 服务状态组件
 * 当 Docker 服务未运行时显示跨平台容器运行时探测结果（Docker / WSL+wslc）、
 * 管理员可从权威来源触发一键下载安装并查看进度。
 */

import { useCallback, useEffect, useRef, useState } from "react";
import { useTranslations } from "next-intl";
import { useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import {
  AlertTriangle,
  CheckCircle2,
  Download,
  ExternalLink,
  Info,
  Loader2,
  Monitor,
  Play,
  RefreshCw,
  Server,
  X,
} from "lucide-react";
import { Card, CardContent } from "@/components/ui/card";
import { Button } from "@/components/ui/button";
import { Badge } from "@/components/ui/badge";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Progress } from "@/components/ui/progress";
import { useAuthStore } from "@/stores/authStore";
import { getErrorMessage } from "@/lib/errorHandler";
import { cn } from "@/lib/utils";
import {
  useCancelRuntimeInstall,
  useDockerServiceInfo,
  useStartDockerService,
  useStartRuntimeInstall,
} from "@/hooks/useDocker";
import type { RuntimeInstallOption } from "@/types/docker";

const ACTIVE_INSTALL_STATES = new Set(["downloading", "installing", "configuring"]);
const EMPTY_INSTALL_OPTIONS: RuntimeInstallOption[] = [];

/**
 * Docker 不可用时的状态面板：运行时探测、启动/安装与进度展示
 */
export function DockerServiceStatus() {
  const t = useTranslations("docker.service");
  const { user } = useAuthStore();
  const isAdmin = user?.role === "admin";
  const queryClient = useQueryClient();
  const { data: serviceInfo, isLoading, refetch } = useDockerServiceInfo();
  const startService = useStartDockerService();
  const startInstall = useStartRuntimeInstall();
  const cancelInstall = useCancelRuntimeInstall();

  const [selectedRuntime, setSelectedRuntime] = useState<string>("");
  const prevInstallStateRef = useRef<string | undefined>(undefined);

  const runtime = serviceInfo?.runtime;
  const progress = serviceInfo?.installProgress;
  const installState = progress?.state ?? "idle";
  const isInstalling = ACTIVE_INSTALL_STATES.has(installState);
  const options = runtime?.installOptions ?? EMPTY_INSTALL_OPTIONS;

  useEffect(() => {
    if (options.length === 0) {
      setSelectedRuntime("");
      return;
    }
    if (!selectedRuntime || !options.some((option) => option.runtime === selectedRuntime)) {
      setSelectedRuntime(options[0].runtime);
    }
  }, [options, selectedRuntime]);

  useEffect(() => {
    const prevState = prevInstallStateRef.current;
    prevInstallStateRef.current = installState;
    if (!prevState || prevState === installState) return;

    const wasActive = ACTIVE_INSTALL_STATES.has(prevState);
    if (!wasActive) return;

    if (installState === "completed") {
      toast.success(t("installCompleted"));
      queryClient.invalidateQueries({ queryKey: ["docker"] });
      void refetch();
    } else if (installState === "failed") {
      toast.error(progress?.error || t("installFailed"));
    } else if (installState === "cancelled") {
      toast.info(t("installCancelled"));
    }
  }, [installState, progress?.error, queryClient, refetch, t]);

  const handleStart = useCallback(async () => {
    try {
      const result = await startService.mutateAsync();
      if (result.success) {
        toast.success(t("startSuccess"));
      } else {
        toast.error(result.message || t("startFailed"));
      }
    } catch (err) {
      toast.error(getErrorMessage(err) || t("startFailed"));
    }
  }, [startService, t]);

  const handleStartInstall = useCallback(() => {
    if (!selectedRuntime) return;
    startInstall.mutate(selectedRuntime, {
      onSuccess: () => {
        queryClient.invalidateQueries({ queryKey: ["docker"] });
      },
      onError: (err) => toast.error(getErrorMessage(err) || t("installFailed")),
    });
  }, [queryClient, selectedRuntime, startInstall, t]);

  const handleCancelInstall = useCallback(() => {
    cancelInstall.mutate(undefined, {
      onError: (err) => toast.error(getErrorMessage(err) || t("installFailed")),
    });
  }, [cancelInstall, t]);

  const handleRetry = useCallback(() => {
    refetch();
    queryClient.invalidateQueries({ queryKey: ["docker", "status"] });
  }, [queryClient, refetch]);

  // Docker 已运行或正在加载时不显示
  if (isLoading || serviceInfo?.available) return null;

  const docker = runtime?.docker;
  const wslc = runtime?.wslc;
  const runtimeState = runtime?.state ?? "docker-stopped";
  const canStartDocker = docker?.installed ?? true;

  const headline =
    runtimeState === "wslc-only"
      ? t("wslcOnlyTitle")
      : runtimeState === "not-installed"
        ? t("noRuntimeTitle")
        : t("notRunning");
  const description =
    runtimeState === "wslc-only"
      ? t("wslcOnlyDesc", { version: wslc?.version ?? "unknown" })
      : runtimeState === "not-installed"
        ? t("noRuntimeDesc")
        : t("notRunningDesc");

  const selectedOption: RuntimeInstallOption | undefined =
    options.find((option) => option.runtime === selectedRuntime) ?? options[0];

  const downloadedMb = ((progress?.downloadedBytes ?? 0) / 1024 / 1024).toFixed(1);
  const totalMb = ((progress?.totalBytes ?? 0) / 1024 / 1024).toFixed(1);
  const percent = Math.max(0, Math.min(100, progress?.percent ?? 0));

  return (
    <Card className="border-amber-200 dark:border-amber-800 bg-amber-50/50 dark:bg-amber-950/20">
      <CardContent className="pt-6">
        <div className="flex flex-col items-center text-center gap-4 py-4">
          {/* 图标 */}
          <div className="p-4 rounded-full bg-amber-100 dark:bg-amber-900/40">
            <AlertTriangle className="h-10 w-10 text-amber-600 dark:text-amber-400" />
          </div>

          {/* 标题和描述 */}
          <div className="space-y-2">
            <h3 className="text-xl font-semibold">{headline}</h3>
            <p className="text-sm text-muted-foreground max-w-xl">{description}</p>
          </div>

          {/* 运行时探测结果 */}
          <div className="w-full max-w-2xl rounded-lg border bg-background/60 p-3 text-left text-sm space-y-2">
            <div className="flex items-center justify-between gap-2">
              <span className="font-medium">{t("runtimeTitle")}</span>
              {runtime && (
                <span className="text-xs text-muted-foreground">
                  <Monitor className="mr-1 inline h-3.5 w-3.5" />
                  {t("platform")}: {runtime.platform}/{runtime.architecture}
                </span>
              )}
            </div>

            <div className="flex flex-wrap items-center gap-2 text-xs">
              <Server className="h-3.5 w-3.5 text-muted-foreground" />
              <span className="font-medium">{t("runtimeDocker")}</span>
              {docker?.daemonAvailable ? (
                <Badge variant="default" className="gap-1 text-xs">
                  <CheckCircle2 className="h-3 w-3" />
                  {t("daemonRunning")}
                </Badge>
              ) : docker?.installed ? (
                <Badge variant="secondary" className="text-xs">
                  {t("daemonStopped")}
                </Badge>
              ) : (
                <Badge variant="outline" className="text-xs">
                  {t("notInstalled")}
                </Badge>
              )}
              {docker?.version && (
                <span className="text-muted-foreground break-all">{docker.version}</span>
              )}
              {docker?.executablePath && (
                <span className="text-[11px] text-muted-foreground break-all">
                  {docker.executablePath}
                </span>
              )}
            </div>

            {runtime?.platform === "windows" && wslc && (
              <div className="flex flex-wrap items-center gap-2 text-xs">
                <Server className="h-3.5 w-3.5 text-muted-foreground" />
                <span className="font-medium">{t("runtimeWslc")}</span>
                {wslc.installed ? (
                  <Badge variant="default" className="gap-1 text-xs">
                    <CheckCircle2 className="h-3 w-3" />
                    {t("installed")} {wslc.version ?? ""}
                  </Badge>
                ) : (
                  <Badge variant="outline" className="text-xs">
                    {t("notInstalled")}
                  </Badge>
                )}
                <span className="text-muted-foreground">
                  {wslc.wslInstalled
                    ? `${t("runtimeWslc")} ${wslc.wslVersion ?? ""}`
                    : t("notInstalled")}
                </span>
              </div>
            )}
          </div>

          {/* 服务启动 / 重试 */}
          <div className="flex items-center gap-3">
            {canStartDocker && (
              <Button
                onClick={handleStart}
                disabled={startService.isPending || isInstalling}
                className="gap-2"
              >
                {startService.isPending ? (
                  <Loader2 className="h-4 w-4 animate-spin" />
                ) : (
                  <Play className="h-4 w-4" />
                )}
                {startService.isPending ? t("starting") : t("startButton")}
              </Button>
            )}
            <Button
              variant="outline"
              onClick={handleRetry}
              disabled={isLoading}
              className="gap-2"
            >
              <RefreshCw className="h-4 w-4" />
              {t("retryButton")}
            </Button>
          </div>

          {/* 安装进度 */}
          {isInstalling && progress && (
            <div className="w-full max-w-2xl rounded-lg border bg-background/60 p-3 text-left space-y-2">
              <div className="flex items-center justify-between gap-2 text-sm font-medium">
                <span className="flex items-center gap-1.5">
                  <Loader2 className="h-4 w-4 animate-spin" />
                  {t(`states.${progress.state}`)}
                </span>
                <span className="text-xs text-muted-foreground">{t("installProgress")}</span>
              </div>
              <Progress value={percent} className="h-2" aria-label={t(`states.${progress.state}`)} />
              <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-muted-foreground">
                <span>
                  {progress.totalBytes > 0
                    ? t("installDownloaded", { done: downloadedMb, total: totalMb })
                    : t("installDownloadedUnknown", { done: downloadedMb })}
                  {" · "}
                  {percent.toFixed(0)}%
                </span>
                {isAdmin && (
                  <Button
                    variant="ghost"
                    size="sm"
                    className="h-7 px-2 text-xs"
                    onClick={handleCancelInstall}
                    disabled={cancelInstall.isPending}
                  >
                    <X className="mr-1 h-3.5 w-3.5" />
                    {cancelInstall.isPending ? t("cancelling") : t("cancel")}
                  </Button>
                )}
              </div>
              {progress.message && (
                <p className="text-xs text-muted-foreground break-all">{progress.message}</p>
              )}
            </div>
          )}

          {/* 上次安装错误 */}
          {installState === "failed" && progress?.error && (
            <div className="w-full max-w-2xl rounded-md border border-destructive/30 bg-destructive/5 p-2 text-left text-xs text-destructive">
              <div className="flex items-start gap-2">
                <AlertTriangle className="mt-0.5 h-3.5 w-3.5 shrink-0" />
                <span className="break-all">{progress.error}</span>
              </div>
            </div>
          )}

          {/* 权威来源安装选项 */}
          {options.length > 0 && !isInstalling && (
            <div className="w-full max-w-2xl rounded-lg border bg-background/60 p-3 text-left space-y-3">
              <p className="text-sm font-medium">{t("installOptionsTitle")}</p>

              {isAdmin ? (
                <>
                  <div className="grid gap-2 sm:grid-cols-2">
                    {options.map((option) => (
                      <button
                        key={option.runtime}
                        type="button"
                        onClick={() => setSelectedRuntime(option.runtime)}
                        aria-pressed={selectedRuntime === option.runtime}
                        className={cn(
                          "flex items-start gap-2 rounded-md border p-2.5 text-left transition-colors",
                          selectedRuntime === option.runtime
                            ? "border-primary bg-primary/5 ring-1 ring-primary"
                            : "bg-background/60 hover:bg-accent"
                        )}
                      >
                        <Download className="mt-0.5 h-4 w-4 shrink-0 text-muted-foreground" />
                        <span className="min-w-0">
                          <span className="block text-sm font-medium">{option.displayName}</span>
                          <span className="block break-all text-[11px] text-muted-foreground">
                            {t("installSource", { source: option.sourceName })}
                          </span>
                        </span>
                      </button>
                    ))}
                  </div>

                  {selectedOption && (
                    <div className="space-y-2 text-xs">
                      <div className="flex flex-wrap items-center gap-2 text-muted-foreground">
                        <span>{selectedOption.command}</span>
                        <Badge variant="outline" className="text-[10px]">
                          {selectedOption.autoInstallSupported
                            ? selectedOption.requiresAdmin
                              ? t("installRequiresAdmin")
                              : t("installNoAdmin")
                            : t("installManualNote")}
                        </Badge>
                      </div>
                      <div className="flex flex-wrap items-center gap-2">
                        {selectedOption.autoInstallSupported ? (
                          <Button
                            size="sm"
                            onClick={handleStartInstall}
                            disabled={startInstall.isPending || isInstalling}
                          >
                            {startInstall.isPending ? (
                              <Loader2 className="mr-1.5 h-3.5 w-3.5 animate-spin" />
                            ) : (
                              <Download className="mr-1.5 h-3.5 w-3.5" />
                            )}
                            {t("installDownload")}
                          </Button>
                        ) : (
                          <Button size="sm" asChild>
                            <a
                              href={selectedOption.sourceUrl}
                              target="_blank"
                              rel="noopener noreferrer"
                            >
                              <ExternalLink className="mr-1.5 h-3.5 w-3.5" />
                              {t("installOpenOfficial")}
                            </a>
                          </Button>
                        )}
                        <a
                          href={selectedOption.sourceUrl}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="inline-flex items-center gap-1 text-[11px] text-muted-foreground underline break-all"
                        >
                          {selectedOption.sourceUrl}
                          <ExternalLink className="h-3 w-3 shrink-0" />
                        </a>
                      </div>
                    </div>
                  )}
                </>
              ) : (
                <p className="text-xs text-muted-foreground">{t("installAdminOnly")}</p>
              )}
            </div>
          )}

          {/* 提示信息 */}
          <Alert className="max-w-xl text-left">
            <Info className="h-4 w-4" />
            <AlertDescription className="text-xs">{t("tip")}</AlertDescription>
          </Alert>
        </div>
      </CardContent>
    </Card>
  );
}
