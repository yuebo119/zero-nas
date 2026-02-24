"use client";

/**
 * Docker 服务状态组件
 * 当 Docker 服务未运行时显示状态卡片和启动按钮
 */

import { useCallback } from "react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import {
  AlertTriangle,
  Play,
  RefreshCw,
  Loader2,
  Monitor,
  Server,
  Info,
} from "lucide-react";
import { Card, CardContent } from "@/components/ui/card";
import { Button } from "@/components/ui/button";
import { Badge } from "@/components/ui/badge";
import { Alert, AlertDescription } from "@/components/ui/alert";
import {
  useDockerServiceInfo,
  useStartDockerService,
} from "@/hooks/useDocker";

/**
 * Docker 服务未运行时的状态面板
 * 显示服务状态、平台信息、启动按钮和手动操作提示
 */
export function DockerServiceStatus() {
  const t = useTranslations("docker.service");
  const { data: serviceInfo, isLoading, refetch } = useDockerServiceInfo();
  const startService = useStartDockerService();

  const handleStart = useCallback(async () => {
    try {
      const result = await startService.mutateAsync();
      if (result.success) {
        toast.success(t("startSuccess"));
      } else {
        toast.error(result.message || t("startFailed"));
      }
    } catch {
      toast.error(t("startFailed"));
    }
  }, [startService, t]);

  const handleRetry = useCallback(() => {
    refetch();
  }, [refetch]);

  // Docker 已运行或正在加载时不显示
  if (isLoading || serviceInfo?.available) return null;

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
            <h3 className="text-xl font-semibold">{t("notRunning")}</h3>
            <p className="text-sm text-muted-foreground max-w-md">
              {t("notRunningDesc")}
            </p>
          </div>

          {/* 状态信息 */}
          <div className="flex items-center gap-4 text-sm">
            <div className="flex items-center gap-1.5">
              <Server className="h-4 w-4 text-muted-foreground" />
              <span className="text-muted-foreground">{t("status")}:</span>
              <Badge variant="destructive" className="text-xs">
                {t("statusStopped")}
              </Badge>
            </div>
            {serviceInfo?.platform && (
              <div className="flex items-center gap-1.5">
                <Monitor className="h-4 w-4 text-muted-foreground" />
                <span className="text-muted-foreground">{t("platform")}:</span>
                <span className="font-medium capitalize">
                  {serviceInfo.platform}
                </span>
              </div>
            )}
          </div>

          {/* 操作按钮 */}
          <div className="flex items-center gap-3">
            <Button
              onClick={handleStart}
              disabled={startService.isPending}
              className="gap-2"
            >
              {startService.isPending ? (
                <Loader2 className="h-4 w-4 animate-spin" />
              ) : (
                <Play className="h-4 w-4" />
              )}
              {startService.isPending ? t("starting") : t("startButton")}
            </Button>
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

          {/* 提示信息 */}
          <Alert className="max-w-lg text-left">
            <Info className="h-4 w-4" />
            <AlertDescription className="text-xs">
              {t("tip")}
            </AlertDescription>
          </Alert>
        </div>
      </CardContent>
    </Card>
  );
}
