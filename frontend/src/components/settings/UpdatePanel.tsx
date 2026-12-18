'use client';

/**
 * 系统更新面板（管理员设置页 / 页头新版本弹窗复用）：
 * - 显示当前版本、最新版本、上次检查时间与 GitHub 发布状态
 * - 手动检查更新
 * - 下载升级包（进度、取消、重试、SHA-256 校验结果）
 * - 按部署环境生成的完整升级步骤与可下载升级脚本
 */

import { useEffect, useRef, useState } from 'react';
import { useTranslations } from 'next-intl';
import { toast } from 'sonner';
import {
  AlertCircle,
  ArrowUpCircle,
  Check,
  CheckCircle2,
  Copy,
  Download,
  ExternalLink,
  FileArchive,
  Loader2,
  RefreshCw,
  ShieldCheck,
  Terminal,
  X,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Progress } from '@/components/ui/progress';
import { useAuthStore } from '@/stores/authStore';
import {
  useCancelUpdateDownload,
  useCheckUpdate,
  useStartUpdateDownload,
  useUpdateStatus,
  useUpgradeScript,
} from '@/hooks/useUpdate';
import { getErrorMessage } from '@/lib/errorHandler';
import { cn } from '@/lib/utils';
import type { UpdateDownloadState } from '@/types/update';

const ACTIVE_STATES = new Set<UpdateDownloadState>(['downloading', 'verifying']);

function formatMegabytes(bytes: number): string {
  return (bytes / 1024 / 1024).toFixed(1);
}

function triggerTextDownload(fileName: string, content: string) {
  const blob = new Blob([content], { type: 'text/plain;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const anchor = document.createElement('a');
  anchor.href = url;
  anchor.download = fileName;
  document.body.appendChild(anchor);
  anchor.click();
  anchor.remove();
  URL.revokeObjectURL(url);
}

function StepCommands({ commands }: { commands: string[] }) {
  const t = useTranslations('settings.update');
  const [copied, setCopied] = useState(false);

  if (commands.length === 0) {
    return null;
  }

  const text = commands.join('\n');
  const handleCopy = async () => {
    try {
      if (navigator.clipboard?.writeText) {
        await navigator.clipboard.writeText(text);
        setCopied(true);
        toast.success(t('upgrade.copied'));
        setTimeout(() => setCopied(false), 2000);
      }
    } catch {
      toast.error(t('upgrade.copyFailed'));
    }
  };

  return (
    <div className="relative mt-2">
      <pre className="overflow-x-auto rounded-md border bg-muted/60 p-2.5 pr-10 text-xs leading-relaxed">
        <code>{text}</code>
      </pre>
      <Button
        type="button"
        variant="ghost"
        size="icon"
        className="absolute right-1 top-1 h-7 w-7"
        onClick={handleCopy}
        aria-label={t('upgrade.copy')}
      >
        {copied ? <Check className="h-3.5 w-3.5" /> : <Copy className="h-3.5 w-3.5" />}
      </Button>
    </div>
  );
}

interface UpdatePanelProps {
  className?: string;
  /** 弹窗内已提供标题与描述时隐藏面板顶部介绍 */
  hideIntro?: boolean;
}

export function UpdatePanel({ className, hideIntro = false }: UpdatePanelProps) {
  const t = useTranslations('settings.update');
  const { user } = useAuthStore();
  const isAdmin = user?.role === 'admin';

  const { data: status, isLoading, error } = useUpdateStatus();
  const checkMutation = useCheckUpdate();
  const downloadMutation = useStartUpdateDownload();
  const cancelMutation = useCancelUpdateDownload();
  const scriptMutation = useUpgradeScript();
  const prevDownloadState = useRef<string | undefined>(undefined);

  const latest = status?.latestRelease ?? null;
  const download = status?.download;
  const downloadState = download?.state ?? 'idle';
  const isDownloadActive = ACTIVE_STATES.has(downloadState);
  const matchesLatest = Boolean(download && latest && download.version === latest.version);

  useEffect(() => {
    if (!download) return;
    const previous = prevDownloadState.current;
    if (previous === download.state) return;
    prevDownloadState.current = download.state;
    if (!previous) return;
    if (download.state === 'completed') {
      toast.success(t('download.completedToast'));
    } else if (download.state === 'failed') {
      toast.error(download.error || t('download.failedToast'));
    }
  }, [download, t]);

  if (isLoading) {
    return (
      <Card className={cn('p-6', className)}>
        <div className="flex items-center gap-2 text-sm text-muted-foreground">
          <Loader2 className="h-4 w-4 animate-spin" />
          {t('loading')}
        </div>
      </Card>
    );
  }

  if (error || !status) {
    return (
      <Card className={cn('p-6', className)}>
        <div className="flex items-center gap-2 text-sm text-destructive">
          <AlertCircle className="h-4 w-4" />
          {t('loadFailed')}
        </div>
      </Card>
    );
  }

  const checking = status.checking || checkMutation.isPending;
  const modeLabel = status.environment.deploymentMode === 'docker'
    ? t('upgrade.deploymentDocker')
    : t('upgrade.deploymentNative');

  const handleCheck = () => {
    checkMutation.mutate(undefined, {
      onSuccess: (next) => {
        if (next.updateAvailable) {
          toast.success(t('checkFoundToast', { version: next.latestRelease?.version ?? '' }));
        } else {
          toast.success(t('checkLatestToast'));
        }
      },
      onError: (err) => toast.error(getErrorMessage(err)),
    });
  };

  const handleDownload = () => {
    downloadMutation.mutate(undefined, {
      onSuccess: () => toast.success(t('download.startedToast')),
      onError: (err) => toast.error(getErrorMessage(err)),
    });
  };

  const handleCancel = () => {
    cancelMutation.mutate(undefined, {
      onError: (err) => toast.error(getErrorMessage(err)),
    });
  };

  const handleScript = () => {
    scriptMutation.mutate(undefined, {
      onSuccess: (script) => {
        triggerTextDownload(script.fileName, script.content);
        toast.success(t('upgrade.scriptDownloaded', { fileName: script.fileName }));
      },
      onError: (err) => toast.error(getErrorMessage(err)),
    });
  };

  const renderDownloadSection = () => {
    if (!download) return null;

    if (isDownloadActive) {
      const percent = Math.max(0, Math.min(100, download.percent ?? 0));
      const done = formatMegabytes(download.downloadedBytes ?? 0);
      const total = formatMegabytes(download.totalBytes ?? 0);
      return (
        <div className="mt-3 space-y-2">
          <Progress value={percent} className="h-2" aria-label={t('download.inProgress')} />
          <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-muted-foreground">
            <span>
              {downloadState === 'verifying'
                ? t('download.verifying')
                : download.totalBytes > 0
                  ? t('download.progress', { done, total })
                  : t('download.progressUnknown', { done })}
              {downloadState === 'downloading' && ` · ${percent.toFixed(0)}%`}
            </span>
            {isAdmin && (
              <Button
                variant="ghost"
                size="sm"
                className="h-7 px-2 text-xs"
                onClick={handleCancel}
                disabled={cancelMutation.isPending}
              >
                <X className="mr-1 h-3.5 w-3.5" />
                {t('download.cancel')}
              </Button>
            )}
          </div>
        </div>
      );
    }

    if (downloadState === 'completed' && matchesLatest) {
      return (
        <div className="mt-3 space-y-3">
          <div className="flex items-start gap-2 rounded-md border border-green-500/30 bg-green-500/5 p-3 text-xs">
            <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-green-600" />
            <div className="min-w-0 flex-1 space-y-1.5">
              <p className="font-medium text-green-700 dark:text-green-400">
                {download.verified ? t('download.completedVerified') : t('download.completedComputed')}
              </p>
              {download.savedPath && (
                <p className="break-all text-muted-foreground">
                  <span className="font-medium">{t('download.savedPath')}: </span>
                  <code>{download.savedPath}</code>
                </p>
              )}
              {download.sha256 && (
                <p className="break-all text-muted-foreground">
                  <span className="font-medium">{t('download.sha256')}: </span>
                  <code>{download.sha256}</code>
                </p>
              )}
              <p className="flex items-center gap-1 text-muted-foreground">
                <ShieldCheck className="h-3.5 w-3.5" />
                {download.verified ? t('download.verified') : t('download.recomputed')}
              </p>
            </div>
          </div>
          <Button
            variant="outline"
            size="sm"
            onClick={handleDownload}
            disabled={downloadMutation.isPending}
          >
            <RefreshCw className="h-3.5 w-3.5" />
            {t('download.restart')}
          </Button>
        </div>
      );
    }

    if (downloadState === 'failed' && matchesLatest) {
      return (
        <div className="mt-3 space-y-3">
          <div className="flex items-start gap-2 rounded-md border border-destructive/30 bg-destructive/5 p-2 text-xs text-destructive">
            <AlertCircle className="mt-0.5 h-3.5 w-3.5 shrink-0" />
            <span className="break-all">{download.error || t('download.failed')}</span>
          </div>
          <Button size="sm" onClick={handleDownload} disabled={downloadMutation.isPending}>
            <RefreshCw className="h-3.5 w-3.5" />
            {t('download.restart')}
          </Button>
        </div>
      );
    }

    if (downloadState === 'cancelled' && matchesLatest) {
      return (
        <div className="mt-3 space-y-3">
          <p className="text-xs text-muted-foreground">{t('download.cancelled')}</p>
          <Button size="sm" onClick={handleDownload} disabled={downloadMutation.isPending}>
            <Download className="h-3.5 w-3.5" />
            {t('download.start')}
          </Button>
        </div>
      );
    }

    return (
      <div className="mt-3 space-y-3">
        <Button size="sm" onClick={handleDownload} disabled={downloadMutation.isPending || !isAdmin}>
          {downloadMutation.isPending ? (
            <Loader2 className="h-3.5 w-3.5 animate-spin" />
          ) : (
            <Download className="h-3.5 w-3.5" />
          )}
          {t('download.start')}
        </Button>
        <p className="text-[11px] text-muted-foreground">{t('download.sourceHint')}</p>
      </div>
    );
  };

  return (
    <div className={cn('space-y-4', className)}>
      {/* 版本状态 */}
      <Card className="p-4 sm:p-6">
        <div className="flex flex-wrap items-start justify-between gap-4">
          {!hideIntro && (
            <div className="space-y-1">
              <h3 className="text-lg font-semibold">{t('title')}</h3>
              <p className="text-sm text-muted-foreground">{t('description')}</p>
            </div>
          )}
          {isAdmin && status.enabled && (
            <Button
              variant="outline"
              size="sm"
              onClick={handleCheck}
              disabled={checking}
              className="ml-auto"
            >
              <RefreshCw className={cn('h-3.5 w-3.5', checking && 'animate-spin')} />
              {checking ? t('checking') : t('checkNow')}
            </Button>
          )}
        </div>

        <div className="mt-4 grid gap-3 sm:grid-cols-2">
          <div className="rounded-lg border bg-muted/30 p-3">
            <p className="text-xs text-muted-foreground">{t('currentVersion')}</p>
            <p className="mt-1 font-mono text-lg font-semibold">v{status.currentVersion}</p>
          </div>
          <div className="rounded-lg border bg-muted/30 p-3">
            <p className="text-xs text-muted-foreground">{t('latestVersion')}</p>
            <p className="mt-1 font-mono text-lg font-semibold">
              {latest ? `v${latest.version}` : '—'}
            </p>
          </div>
        </div>

        <div className="mt-3 space-y-1 text-xs text-muted-foreground">
          <p>
            {t('repositoryLabel', { repository: status.repository })}
            {status.includePrereleases ? ` · ${t('includePrereleases')}` : ''}
          </p>
          <p>
            {status.checkedAt
              ? t('lastChecked', { time: new Date(status.checkedAt).toLocaleString() })
              : t('neverChecked')}
            {' · '}
            {t('autoCheckInterval', { hours: Math.max(1, Math.round(status.checkIntervalMinutes / 60)) })}
          </p>
        </div>

        {!status.enabled && (
          <div className="mt-3 rounded-md border bg-muted/40 p-3 text-sm text-muted-foreground">
            {t('disabled')}
          </div>
        )}

        {status.error && (
          <div className="mt-3 flex items-start gap-2 rounded-md border border-destructive/30 bg-destructive/5 p-2 text-xs text-destructive">
            <AlertCircle className="mt-0.5 h-3.5 w-3.5 shrink-0" />
            <span className="break-all">{status.error}</span>
          </div>
        )}

        {status.updateAvailable && latest ? (
          <div className="mt-4 flex items-center gap-2 rounded-lg border border-amber-500/40 bg-amber-500/5 p-3 text-sm font-medium text-amber-700 dark:text-amber-400">
            <ArrowUpCircle className="h-4 w-4 shrink-0" />
            {t('updateAvailable', { version: latest.version })}
          </div>
        ) : status.checkedAt && latest ? (
          <div className="mt-4 flex items-center gap-2 rounded-lg border border-green-500/30 bg-green-500/5 p-3 text-sm font-medium text-green-700 dark:text-green-400">
            <CheckCircle2 className="h-4 w-4 shrink-0" />
            {t('upToDate')}
          </div>
        ) : status.checkedAt ? (
          <div className="mt-4 rounded-lg border bg-muted/30 p-3 text-sm text-muted-foreground">
            {t('noRelease')}
          </div>
        ) : null}
      </Card>

      {/* 发布说明 */}
      {status.updateAvailable && latest && (
        <Card className="p-4 sm:p-6">
          <div className="flex flex-wrap items-start justify-between gap-3">
            <div className="space-y-1">
              <h3 className="flex flex-wrap items-center gap-2 text-base font-semibold">
                {t('releaseNotes')}
                <span className="font-mono text-sm font-normal text-muted-foreground">
                  v{latest.version}
                </span>
                {latest.prerelease && (
                  <span className="rounded bg-amber-500/10 px-1.5 py-0.5 text-[11px] font-medium text-amber-700 dark:text-amber-400">
                    {t('prerelease')}
                  </span>
                )}
              </h3>
              {latest.publishedAt && (
                <p className="text-xs text-muted-foreground">
                  {t('publishedAt', { time: new Date(latest.publishedAt).toLocaleString() })}
                </p>
              )}
            </div>
            <Button variant="outline" size="sm" asChild>
              <a href={latest.htmlUrl} target="_blank" rel="noopener noreferrer">
                <ExternalLink className="h-3.5 w-3.5" />
                {t('viewRelease')}
              </a>
            </Button>
          </div>
          <pre className="mt-3 max-h-72 overflow-y-auto whitespace-pre-wrap break-words rounded-md border bg-muted/40 p-3 text-xs leading-relaxed">
            {latest.notes || t('noReleaseNotes')}
          </pre>
        </Card>
      )}

      {/* 升级包下载 */}
      {status.updateAvailable && latest && status.enabled && (
        <Card className="p-4 sm:p-6">
          <h3 className="flex items-center gap-2 text-base font-semibold">
            <FileArchive className="h-4 w-4" />
            {t('download.title')}
          </h3>
          <p className="mt-1 text-xs text-muted-foreground">{t('download.description')}</p>
          {renderDownloadSection()}
        </Card>
      )}

      {/* 完整升级流程 */}
      {status.updateAvailable && latest && status.upgradeSteps.length > 0 && (
        <Card className="p-4 sm:p-6">
          <div className="flex flex-wrap items-start justify-between gap-3">
            <div className="space-y-1">
              <h3 className="flex items-center gap-2 text-base font-semibold">
                <Terminal className="h-4 w-4" />
                {t('upgrade.title')}
              </h3>
              <p className="text-xs text-muted-foreground">{t('upgrade.description')}</p>
            </div>
            {isAdmin && (
              <Button
                variant="outline"
                size="sm"
                onClick={handleScript}
                disabled={scriptMutation.isPending}
              >
                {scriptMutation.isPending ? (
                  <Loader2 className="h-3.5 w-3.5 animate-spin" />
                ) : (
                  <Download className="h-3.5 w-3.5" />
                )}
                {scriptMutation.isPending
                  ? t('upgrade.downloadingScript')
                  : t('upgrade.downloadScript')}
              </Button>
            )}
          </div>

          <div className="mt-3 flex flex-wrap gap-2 text-[11px] text-muted-foreground">
            <span className="rounded-md border bg-muted/30 px-2 py-1">{modeLabel}</span>
            <span className="rounded-md border bg-muted/30 px-2 py-1">
              {status.environment.operatingSystem}/{status.environment.architecture}
            </span>
            <span className="break-all rounded-md border bg-muted/30 px-2 py-1">
              {t('upgrade.dataDirectory')}: {status.environment.dataDirectory}
            </span>
            <span className="break-all rounded-md border bg-muted/30 px-2 py-1">
              {t('upgrade.updateDirectory')}: {status.environment.updateDirectory}
            </span>
          </div>
          <p className="mt-2 text-[11px] text-muted-foreground">{t('upgrade.scriptHint')}</p>

          <ol className="mt-4 space-y-4">
            {status.upgradeSteps.map((step, index) => (
              <li key={step.id} className="flex gap-3">
                <span className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-primary/10 text-xs font-semibold text-primary">
                  {index + 1}
                </span>
                <div className="min-w-0 flex-1">
                  <p className="text-sm font-medium">{t(`upgrade.steps.${step.id}.title`)}</p>
                  <p className="mt-0.5 text-xs text-muted-foreground">
                    {t(`upgrade.steps.${step.id}.description`, { version: latest.version })}
                  </p>
                  <StepCommands commands={step.commands} />
                </div>
              </li>
            ))}
          </ol>
        </Card>
      )}
    </div>
  );
}
