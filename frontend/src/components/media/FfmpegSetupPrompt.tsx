'use client';

/**
 * ffmpeg 视频封面依赖提示与一键安装面板。
 *
 * - 未安装：提示视频封面暂用占位图，管理员可选择安装位置（项目默认目录推荐 / 系统用户目录），
 *   点击后调用后端从官方推荐构建源下载最新版，并轮询下载/解压/校验进度。
 * - 安装完成后：刷新视频缩略图查询，前端按 version 生成带查询参数的地址重新拉取真实首帧。
 * - 已可用：显示就绪版本，不打扰。
 */

import { useEffect, useRef, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { useTranslations } from 'next-intl';
import { toast } from 'sonner';
import {
  AlertCircle,
  CheckCircle2,
  Download,
  Film,
  Folder,
  Loader2,
  Monitor,
  RefreshCw,
  X,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Progress } from '@/components/ui/progress';
import { useAuthStore } from '@/stores/authStore';
import { useCancelFfmpegDownload, useFfmpegStatus, useStartFfmpegDownload } from '@/hooks/useFfmpeg';
import { getErrorMessage } from '@/lib/errorHandler';
import { cn } from '@/lib/utils';
import type { FfmpegInstallTarget } from '@/types/ffmpeg';

const ACTIVE_STATES = new Set(['downloading', 'extracting', 'verifying']);

interface FfmpegSetupPromptProps {
  className?: string;
}

export function FfmpegSetupPrompt({ className }: FfmpegSetupPromptProps) {
  const t = useTranslations('media.ffmpeg');
  const { user } = useAuthStore();
  const isAdmin = user?.role === 'admin';
  const queryClient = useQueryClient();

  const { data: status, isLoading } = useFfmpegStatus();
  const startMutation = useStartFfmpegDownload();
  const cancelMutation = useCancelFfmpegDownload();

  const [target, setTarget] = useState<FfmpegInstallTarget>('project');
  const targetTouchedRef = useRef(false);
  const prevStateRef = useRef<string | undefined>(undefined);

  const progress = status?.progress;
  const state = progress?.state ?? 'idle';
  const isActive = ACTIVE_STATES.has(state);

  useEffect(() => {
    if (!targetTouchedRef.current && status?.recommendedTarget) {
      setTarget(status.recommendedTarget === 'system' ? 'system' : 'project');
    }
  }, [status?.recommendedTarget]);

  useEffect(() => {
    if (prevStateRef.current === state) return;
    const wasActive = prevStateRef.current ? ACTIVE_STATES.has(prevStateRef.current) : false;
    prevStateRef.current = state;
    if (wasActive && state === 'completed') {
      toast.success(t('installedToast'));
      queryClient.invalidateQueries({ queryKey: ['videos'] });
      queryClient.invalidateQueries({ queryKey: ['media', 'grouped'] });
    } else if (wasActive && state === 'failed') {
      toast.error(progress?.error || t('failedToast'));
    }
  }, [state, progress?.error, queryClient, t]);

  if (isLoading || !status) {
    return null;
  }

  // 已配置可用且无进行中任务：显示一行就绪信息
  if (status.available && !isActive) {
    return (
      <div className={cn('flex items-center gap-1.5 px-4 text-xs text-muted-foreground', className)}>
        <CheckCircle2 className="h-3.5 w-3.5 shrink-0 text-green-600" />
        <span className="truncate">{t('ready', { version: status.version ?? 'ffmpeg' })}</span>
      </div>
    );
  }

  const downloadedMb = ((progress?.downloadedBytes ?? 0) / 1024 / 1024).toFixed(1);
  const totalMb = ((progress?.totalBytes ?? 0) / 1024 / 1024).toFixed(1);
  const percent = Math.max(0, Math.min(100, progress?.percent ?? 0));

  const selectTarget = (value: FfmpegInstallTarget) => {
    targetTouchedRef.current = true;
    setTarget(value);
  };

  const handleStart = () => {
    startMutation.mutate(target, {
      onError: (err) => toast.error(getErrorMessage(err)),
    });
  };

  const handleCancel = () => {
    cancelMutation.mutate(undefined, {
      onError: (err) => toast.error(getErrorMessage(err)),
    });
  };

  return (
    <div
      className={cn(
        'rounded-lg border border-amber-500/40 bg-amber-500/5 p-4',
        className
      )}
      role="region"
      aria-label={t('missingTitle')}
    >
      <div className="flex items-start gap-3">
        <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-amber-500/10 text-amber-600">
          <Film className="h-5 w-5" />
        </div>
        <div className="min-w-0 flex-1">
          <p className="text-sm font-medium">
            {isActive ? t(`states.${state}`) : state === 'failed' ? t('failedTitle') : t('missingTitle')}
          </p>
          <p className="mt-0.5 text-xs text-muted-foreground">
            {isActive
              ? progress?.message || t('missingDescription')
              : t('missingDescription')}
          </p>
        </div>
      </div>

      {isActive ? (
        <div className="mt-3 space-y-2">
          <Progress value={percent} className="h-2" aria-label={t(`states.${state}`)} />
          <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-muted-foreground">
            <span>
              {progress?.totalBytes
                ? t('progressBytes', { done: downloadedMb, total: totalMb })
                : t('progressBytesUnknown', { done: downloadedMb })}
              {' · '}
              {percent.toFixed(0)}%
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
                {t('cancel')}
              </Button>
            )}
          </div>
        </div>
      ) : (
        <div className="mt-3 space-y-3">
          {state === 'failed' && progress?.error && (
            <div className="flex items-start gap-2 rounded-md border border-destructive/30 bg-destructive/5 p-2 text-xs text-destructive">
              <AlertCircle className="mt-0.5 h-3.5 w-3.5 shrink-0" />
              <span className="break-all">{progress.error}</span>
            </div>
          )}

          {isAdmin && status.canAutoInstall ? (
            <>
              <div className="space-y-1.5">
                <p className="text-xs font-medium text-muted-foreground">{t('targetLabel')}</p>
                <div className="grid gap-2 sm:grid-cols-2">
                  <button
                    type="button"
                    onClick={() => selectTarget('project')}
                    aria-pressed={target === 'project'}
                    className={cn(
                      'flex items-start gap-2 rounded-md border p-2.5 text-left transition-colors',
                      target === 'project'
                        ? 'border-primary bg-primary/5 ring-1 ring-primary'
                        : 'bg-background/60 hover:bg-accent'
                    )}
                  >
                    <Folder className="mt-0.5 h-4 w-4 shrink-0 text-muted-foreground" />
                    <span className="min-w-0">
                      <span className="block text-sm font-medium">{t('targetProject')}</span>
                      <span className="block break-all text-[11px] text-muted-foreground">
                        {status.projectInstallDirectory}
                      </span>
                    </span>
                  </button>
                  <button
                    type="button"
                    onClick={() => selectTarget('system')}
                    aria-pressed={target === 'system'}
                    className={cn(
                      'flex items-start gap-2 rounded-md border p-2.5 text-left transition-colors',
                      target === 'system'
                        ? 'border-primary bg-primary/5 ring-1 ring-primary'
                        : 'bg-background/60 hover:bg-accent'
                    )}
                  >
                    <Monitor className="mt-0.5 h-4 w-4 shrink-0 text-muted-foreground" />
                    <span className="min-w-0">
                      <span className="block text-sm font-medium">{t('targetSystem')}</span>
                      <span className="block break-all text-[11px] text-muted-foreground">
                        {status.systemInstallDirectory}
                      </span>
                    </span>
                  </button>
                </div>
              </div>
              <Button size="sm" onClick={handleStart} disabled={startMutation.isPending}>
                {startMutation.isPending ? (
                  <Loader2 className="mr-1.5 h-3.5 w-3.5 animate-spin" />
                ) : state === 'failed' ? (
                  <RefreshCw className="mr-1.5 h-3.5 w-3.5" />
                ) : (
                  <Download className="mr-1.5 h-3.5 w-3.5" />
                )}
                {state === 'failed' ? t('retry') : t('downloadStart')}
              </Button>
              <p className="text-[11px] text-muted-foreground">{t('sourceHint')}</p>
            </>
          ) : !isAdmin ? (
            <p className="text-xs text-muted-foreground">{t('adminOnly')}</p>
          ) : (
            <p className="text-xs text-muted-foreground">{t('unsupported')}</p>
          )}
        </div>
      )}
    </div>
  );
}
