'use client';

/**
 * ComposeDeployDialog 组件
 *
 * 部署确认对话框，包含三个阶段：
 * 1. confirming - 显示服务预览，等待用户确认部署
 * 2. deploying - 显示实时部署进度（通过 SignalR 推送）
 * 3. completed/failed - 显示部署结果
 *
 * 状态机：idle → confirming → deploying → completed/failed → idle
 *
 * Requirements: 3.1, 3.4
 */

import { useState, useEffect, useCallback, useMemo, useRef } from 'react';
import { useTranslations } from 'next-intl';
import { motion, AnimatePresence } from 'framer-motion';
import {
  Rocket,
  CheckCircle2,
  XCircle,
  Loader2,
  Container,
  Network,
  HardDrive,
  AlertCircle,
  RotateCcw,
  ArrowRight,
} from 'lucide-react';
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogDescription,
  DialogFooter,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Progress } from '@/components/ui/progress';
import { Skeleton } from '@/components/ui/skeleton';
import { cn } from '@/lib/utils';
import { useValidateComposeFile, useDeployComposeProject } from '@/hooks/useCompose';
import { useComposeDeployProgress } from '@/hooks/useComposeLogs';
import type { UseComposeHubReturn } from '@/hooks/useComposeLogs';
import type {
  ComposeServicePreview,
  ComposeDeployProgress,
  ComposeDeployStage,
} from '@/types/compose';

// ============================================
// 类型定义
// ============================================

/** 对话框部署阶段状态 */
type DeployDialogStage = 'idle' | 'confirming' | 'deploying' | 'completed' | 'failed';

/** 组件 Props */
export interface ComposeDeployDialogProps {
  /** 项目 ID */
  projectId: string;
  /** 项目名称（用于显示） */
  projectName: string;
  /** 对话框是否打开 */
  open: boolean;
  /** 对话框打开/关闭回调 */
  onOpenChange: (open: boolean) => void;
  /** useComposeHub 返回的 Hub 实例（用于 SignalR 部署进度监听） */
  hub?: UseComposeHubReturn;
}

// ============================================
// 常量定义
// ============================================

/** 淡入动画配置 */
const FADE_IN = {
  initial: { opacity: 0, y: 8 },
  animate: { opacity: 1, y: 0 },
  exit: { opacity: 0, y: -8 },
  transition: { duration: 0.2, ease: 'easeOut' },
} as const;

/** 部署阶段的翻译 key（在组件内用 t() 解析，避免模块级硬编码中文） */
const STAGE_LABEL_KEYS: Record<ComposeDeployStage, string> = {
  pulling: 'composeStage.pulling',
  creating: 'composeStage.creating',
  starting: 'composeStage.starting',
  completed: 'composeStage.completed',
  failed: 'composeStage.failed',
};

/** 部署阶段图标颜色映射 */
const STAGE_COLORS: Record<ComposeDeployStage, string> = {
  pulling: 'text-blue-500',
  creating: 'text-purple-500',
  starting: 'text-orange-500',
  completed: 'text-green-500',
  failed: 'text-red-500',
};

// ============================================
// 子组件：服务预览加载骨架屏
// ============================================

/** 服务预览加载中的骨架屏 */
function ServicePreviewSkeleton() {
  return (
    <div className="space-y-3">
      {[1, 2, 3].map((i) => (
        <div key={i} className="flex items-center gap-3 p-3 rounded-lg border">
          <Skeleton className="h-8 w-8 rounded" />
          <div className="flex-1 space-y-1.5">
            <Skeleton className="h-4 w-28" />
            <Skeleton className="h-3 w-48" />
          </div>
          <Skeleton className="h-5 w-16" />
        </div>
      ))}
    </div>
  );
}

// ============================================
// 子组件：服务预览卡片
// ============================================

interface ServicePreviewCardProps {
  /** 服务预览数据 */
  service: ComposeServicePreview;
  /** 动画延迟索引 */
  index: number;
}

/** 单个服务预览卡片 */
function ServicePreviewCard({ service, index }: ServicePreviewCardProps) {
  return (
    <motion.div
      initial={{ opacity: 0, x: -12 }}
      animate={{ opacity: 1, x: 0 }}
      transition={{ duration: 0.2, delay: index * 0.05 }}
      className="flex items-start gap-3 p-3 rounded-lg border bg-muted/30 hover:bg-muted/50 transition-colors"
    >
      {/* 服务图标 */}
      <div className="flex items-center justify-center h-9 w-9 rounded-md bg-primary/10 shrink-0">
        <Container className="h-4.5 w-4.5 text-primary" />
      </div>

      {/* 服务信息 */}
      <div className="flex-1 min-w-0 space-y-1">
        {/* 服务名称 */}
        <div className="flex items-center gap-2">
          <span className="font-medium text-sm">{service.name}</span>
        </div>

        {/* 镜像名称 */}
        <p className="text-xs text-muted-foreground font-mono truncate">
          {service.image}
        </p>

        {/* 端口映射和卷挂载 */}
        <div className="flex flex-wrap items-center gap-1.5 mt-1">
          {service.ports.map((port) => (
            <Badge
              key={port}
              variant="outline"
              className="text-[10px] px-1.5 py-0 h-5 font-mono"
            >
              <Network className="h-2.5 w-2.5 mr-1" />
              {port}
            </Badge>
          ))}
          {service.volumes.map((vol) => (
            <Badge
              key={vol}
              variant="outline"
              className="text-[10px] px-1.5 py-0 h-5 font-mono text-muted-foreground"
            >
              <HardDrive className="h-2.5 w-2.5 mr-1" />
              {vol.length > 30 ? `${vol.slice(0, 30)}...` : vol}
            </Badge>
          ))}
        </div>

        {/* 依赖关系 */}
        {service.dependsOn.length > 0 && (
          <p className="text-[10px] text-muted-foreground mt-0.5">
            依赖: {service.dependsOn.join(', ')}
          </p>
        )}
      </div>
    </motion.div>
  );
}

// ============================================
// 子组件：确认阶段内容
// ============================================

interface ConfirmingContentProps {
  /** 项目名称 */
  projectName: string;
  /** 服务预览列表 */
  servicePreviews: ComposeServicePreview[] | null;
  /** 是否正在加载验证结果 */
  isValidating: boolean;
  /** 验证错误信息 */
  validationError: string | null;
}

/** 部署确认阶段：显示服务预览列表 */
function ConfirmingContent({
  projectName,
  servicePreviews,
  isValidating,
  validationError,
}: ConfirmingContentProps) {
  const t = useTranslations('docker');
  return (
    <motion.div {...FADE_IN} className="space-y-4">
      {/* 项目信息 */}
      <div className="flex items-center gap-2 p-3 rounded-lg bg-muted/50">
        <Rocket className="h-4 w-4 text-primary shrink-0" />
        <span className="text-sm">
          即将部署项目{' '}
          <span className="font-semibold">&ldquo;{projectName}&rdquo;</span>
        </span>
      </div>

      {/* 验证错误提示 */}
      {validationError && (
        <motion.div
          initial={{ opacity: 0, scale: 0.95 }}
          animate={{ opacity: 1, scale: 1 }}
          className="flex items-start gap-2 p-3 rounded-lg border border-destructive/30 bg-destructive/5"
        >
          <AlertCircle className="h-4 w-4 text-destructive shrink-0 mt-0.5" />
          <div className="space-y-1">
            <p className="text-sm font-medium text-destructive">{t('composeDeploy.invalid')}</p>
            <p className="text-xs text-destructive/80">{validationError}</p>
          </div>
        </motion.div>
      )}

      {/* 服务预览列表 */}
      <div className="space-y-2">
        <h4 className="text-sm font-medium text-muted-foreground">
          将要创建的服务
          {servicePreviews && (
            <Badge variant="secondary" className="ml-2 text-xs">
              {servicePreviews.length} 个
            </Badge>
          )}
        </h4>

        {isValidating ? (
          <ServicePreviewSkeleton />
        ) : servicePreviews && servicePreviews.length > 0 ? (
          <div className="space-y-2 max-h-[280px] overflow-y-auto pr-1">
            {servicePreviews.map((service, index) => (
              <ServicePreviewCard
                key={service.name}
                service={service}
                index={index}
              />
            ))}
          </div>
        ) : !validationError ? (
          <div className="flex items-center justify-center py-6 text-sm text-muted-foreground">
            无法获取服务预览信息
          </div>
        ) : null}
      </div>
    </motion.div>
  );
}

// ============================================
// 子组件：部署进度阶段内容
// ============================================

interface DeployingContentProps {
  /** 当前部署进度 */
  progress: ComposeDeployProgress | null;
  /** 项目名称 */
  projectName: string;
}

/** 部署进度阶段：显示进度条和阶段信息 */
function DeployingContent({ progress, projectName }: DeployingContentProps) {
  const t = useTranslations('docker');
  const stage = progress?.stage ?? 'pulling';
  const percent = progress?.progressPercent ?? 0;
  const message = progress?.message ?? t('composeDeployDialog.preparing');

  return (
    <motion.div {...FADE_IN} className="space-y-6">
      {/* 部署动画图标 */}
      <div className="flex flex-col items-center gap-3 py-4">
        <motion.div
          animate={{ rotate: 360 }}
          transition={{ duration: 2, repeat: Infinity, ease: 'linear' }}
          className="relative"
        >
          <div className="h-16 w-16 rounded-full border-4 border-primary/20 flex items-center justify-center">
            <Rocket className="h-7 w-7 text-primary" />
          </div>
          {/* 旋转光环效果 */}
          <motion.div
            className="absolute inset-0 rounded-full border-4 border-transparent border-t-primary"
            animate={{ rotate: 360 }}
            transition={{ duration: 1.5, repeat: Infinity, ease: 'linear' }}
          />
        </motion.div>

        <div className="text-center space-y-1">
          <p className="text-sm font-medium">
            正在部署 &ldquo;{projectName}&rdquo;
          </p>
          <p className="text-xs text-muted-foreground">
            部署过程中请勿关闭此对话框
          </p>
        </div>
      </div>

      {/* 进度条 */}
      <div className="space-y-3">
        <div className="flex items-center justify-between text-sm">
          <span className={cn('font-medium', STAGE_COLORS[stage])}>
            {t(STAGE_LABEL_KEYS[stage] as Parameters<typeof t>[0])}
          </span>
          <span className="text-muted-foreground font-mono text-xs">
            {percent}%
          </span>
        </div>

        <Progress value={percent} className="h-2.5" />

        {/* 进度消息 */}
        <motion.p
          key={message}
          initial={{ opacity: 0 }}
          animate={{ opacity: 1 }}
          transition={{ duration: 0.15 }}
          className="text-xs text-muted-foreground text-center truncate"
        >
          {message}
        </motion.p>
      </div>

      {/* 阶段步骤指示器 */}
      <DeployStageIndicator currentStage={stage} />
    </motion.div>
  );
}

// ============================================
// 子组件：部署阶段步骤指示器
// ============================================

/** 部署阶段的有序列表（不含 completed 和 failed） */
const DEPLOY_STEPS: ComposeDeployStage[] = ['pulling', 'creating', 'starting'];

interface DeployStageIndicatorProps {
  /** 当前部署阶段 */
  currentStage: ComposeDeployStage;
}

/** 部署阶段步骤指示器（水平步骤条） */
function DeployStageIndicator({ currentStage }: DeployStageIndicatorProps) {
  const t = useTranslations('docker');
  const currentIndex = DEPLOY_STEPS.indexOf(currentStage);

  return (
    <div className="flex items-center justify-between px-2">
      {DEPLOY_STEPS.map((step, index) => {
        const isCompleted = currentIndex > index;
        const isCurrent = currentIndex === index;
        const isPending = currentIndex < index;

        return (
          <div key={step} className="flex items-center gap-2">
            {/* 步骤圆点 */}
            <div className="flex flex-col items-center gap-1">
              <motion.div
                className={cn(
                  'h-6 w-6 rounded-full flex items-center justify-center text-xs font-medium transition-colors',
                  isCompleted && 'bg-green-500 text-white',
                  isCurrent && 'bg-primary text-primary-foreground',
                  isPending && 'bg-muted text-muted-foreground',
                )}
                animate={isCurrent ? { scale: [1, 1.1, 1] } : {}}
                transition={isCurrent ? { duration: 1.5, repeat: Infinity } : {}}
              >
                {isCompleted ? (
                  <CheckCircle2 className="h-3.5 w-3.5" />
                ) : (
                  <span>{index + 1}</span>
                )}
              </motion.div>
              <span
                className={cn(
                  'text-[10px]',
                  isCurrent ? 'text-foreground font-medium' : 'text-muted-foreground',
                )}
              >
                {t(STAGE_LABEL_KEYS[step] as Parameters<typeof t>[0])}
              </span>
            </div>

            {/* 连接线（最后一个步骤不显示） */}
            {index < DEPLOY_STEPS.length - 1 && (
              <div
                className={cn(
                  'h-0.5 w-8 mx-1 rounded-full transition-colors',
                  isCompleted ? 'bg-green-500' : 'bg-muted',
                )}
              />
            )}
          </div>
        );
      })}
    </div>
  );
}

// ============================================
// 子组件：t('composeStage.completed')内容
// ============================================

interface CompletedContentProps {
  /** 项目名称 */
  projectName: string;
}

/** {t('composeDeploy.success')}阶段：显示成功图标和消息 */
function CompletedContent({ projectName }: CompletedContentProps) {
  const t = useTranslations('docker');
  return (
    <motion.div {...FADE_IN} className="flex flex-col items-center gap-4 py-6">
      {/* 成功图标动画 */}
      <motion.div
        initial={{ scale: 0 }}
        animate={{ scale: 1 }}
        transition={{ type: 'spring', stiffness: 200, damping: 15, delay: 0.1 }}
      >
        <div className="h-16 w-16 rounded-full bg-green-500/10 flex items-center justify-center">
          <CheckCircle2 className="h-8 w-8 text-green-500" />
        </div>
      </motion.div>

      <div className="text-center space-y-1.5">
        <h3 className="text-base font-semibold">{t('composeDeploy.success')}</h3>
        <p className="text-sm text-muted-foreground">
          项目 &ldquo;{projectName}&rdquo; 已成功部署，所有服务已启动。
        </p>
      </div>
    </motion.div>
  );
}

// ============================================
// 子组件：{t('composeDeploy.failed')}内容
// ============================================

interface FailedContentProps {
  /** 项目名称 */
  projectName: string;
  /** 错误消息 */
  errorMessage: string | null;
}

/** {t('composeDeploy.failed')}阶段：显示错误图标和错误消息 */
function FailedContent({ projectName, errorMessage }: FailedContentProps) {
  const t = useTranslations('docker');
  return (
    <motion.div {...FADE_IN} className="flex flex-col items-center gap-4 py-6">
      {/* 失败图标动画 */}
      <motion.div
        initial={{ scale: 0 }}
        animate={{ scale: 1 }}
        transition={{ type: 'spring', stiffness: 200, damping: 15, delay: 0.1 }}
      >
        <div className="h-16 w-16 rounded-full bg-red-500/10 flex items-center justify-center">
          <XCircle className="h-8 w-8 text-red-500" />
        </div>
      </motion.div>

      <div className="text-center space-y-1.5">
        <h3 className="text-base font-semibold text-destructive">{t('composeDeploy.failed')}</h3>
        <p className="text-sm text-muted-foreground">
          项目 &ldquo;{projectName}&rdquo; 部署过程中发生错误。
        </p>
        {errorMessage && (
          <div className="mt-3 p-3 rounded-lg border border-destructive/20 bg-destructive/5 text-left">
            <p className="text-xs text-destructive/90 font-mono break-all">
              {errorMessage}
            </p>
          </div>
        )}
      </div>
    </motion.div>
  );
}

// ============================================
// 主组件：ComposeDeployDialog
// ============================================

/**
 * Compose 部署确认对话框
 *
 * 功能：
 * - 打开时自动调用验证 API 获取服务预览
 * - 显示将要创建的服务列表（服务名、镜像、端口映射、卷挂载、依赖）
 * - {t('composeDeploy.invalid')}时显示错误信息，禁用部署按钮
 * - 点击确认后开始部署，通过 SignalR 监听实时部署进度
 * - 显示进度条、当前阶段、进度百分比和进度消息
 * - {t('composeDeploy.success')}显示成功图标和消息
 * - {t('composeDeploy.failed')}显示错误图标和错误消息，提供重试按钮
 * - 部署过程中禁止关闭对话框（防止误操作）
 *
 * 状态机：
 * idle → confirming（打开对话框，加载服务预览）
 * confirming → deploying（点击确认部署）
 * deploying → completed（{t('composeDeploy.success')}）
 * deploying → failed（{t('composeDeploy.failed')}）
 * completed/failed → idle（关闭对话框）
 *
 * Requirements: 3.1, 3.4
 */
export function ComposeDeployDialog({
  projectId,
  projectName,
  open,
  onOpenChange,
  hub,
}: ComposeDeployDialogProps) {
  const t = useTranslations('docker');
  // ---- 状态管理 ----

  /** 当前对话框阶段 */
  const [stage, setStage] = useState<DeployDialogStage>('idle');

  /** 服务预览列表（验证通过后填充） */
  const [servicePreviews, setServicePreviews] = useState<ComposeServicePreview[] | null>(null);

  /** 验证错误信息 */
  const [validationError, setValidationError] = useState<string | null>(null);

  /** {t('composeDeploy.failed')}错误信息 */
  const [deployError, setDeployError] = useState<string | null>(null);

  /** 部署进度（来自 SignalR 或 mutation 回调） */
  const [deployProgress, setDeployProgress] = useState<ComposeDeployProgress | null>(null);

  /** 防止重复触发部署的标志 */
  const isDeployingRef = useRef(false);

  // ---- API Hooks ----
  const validateMutation = useValidateComposeFile();
  const deployMutation = useDeployComposeProject();

  // ---- SignalR 部署进度监听 ----
  // 仅在 deploying 阶段且 hub 可用时监听
  const deployProgressHook = useComposeDeployProgress(
    stage === 'deploying' ? projectId : null,
    hub ?? {
      isConnected: false,
      connectionState: 'disconnected',
      connect: async () => {},
      disconnect: async () => {},
      subscribeToProject: async () => {},
      unsubscribeFromProject: async () => {},
      subscribeToServiceLogs: async () => {},
      unsubscribeFromServiceLogs: async () => {},
      getConnection: () => null,
    },
    {
      onProgress: (progress) => {
        setDeployProgress(progress);
      },
      onCompleted: () => {
        setStage('completed');
        setDeployProgress(null);
        isDeployingRef.current = false;
      },
      onFailed: (error) => {
        setStage('failed');
        setDeployError(error.message || t('composeDeployDialog.unknownError'));
        setDeployProgress(null);
        isDeployingRef.current = false;
      },
    },
  );

  // ---- 同步 SignalR 进度到本地状态 ----
  useEffect(() => {
    if (deployProgressHook.progress && stage === 'deploying') {
      setDeployProgress(deployProgressHook.progress);

      // 如果 SignalR 推送了 completed/failed 阶段，更新对话框状态
      if (deployProgressHook.progress.stage === 'completed') {
        setStage('completed');
        isDeployingRef.current = false;
      } else if (deployProgressHook.progress.stage === 'failed') {
        setStage('failed');
        setDeployError(deployProgressHook.progress.message || t('composeStage.failed'));
        isDeployingRef.current = false;
      }
    }
  }, [deployProgressHook.progress, stage, t]);

  // ---- 对话框打开时触发验证 ----
  useEffect(() => {
    if (open && stage === 'idle') {
      // 进入确认阶段
      setStage('confirming');
      setServicePreviews(null);
      setValidationError(null);
      setDeployError(null);
      setDeployProgress(null);
      isDeployingRef.current = false;

      // 调用验证 API 获取服务预览
      validateMutation.mutate(projectId, {
        onSuccess: (result) => {
          if (result.isValid && result.servicePreviews) {
            setServicePreviews(result.servicePreviews);
            setValidationError(null);
          } else {
            // {t('composeDeploy.invalid')}，提取错误信息
            const errorMessages = result.errors
              .map((e) => `第 ${e.line} 行: ${e.message}`)
              .join('\n');
            setValidationError(errorMessages || 'Compose 文件验证未通过');
            setServicePreviews(null);
          }
        },
        onError: (error) => {
          setValidationError(
            error instanceof Error
              ? error.message
              : '验证请求失败，请检查网络连接',
          );
          setServicePreviews(null);
        },
      });
    }

    // 对话框关闭时重置状态
    if (!open) {
      // 延迟重置，等待关闭动画完成
      const timer = setTimeout(() => {
        setStage('idle');
        setServicePreviews(null);
        setValidationError(null);
        setDeployError(null);
        setDeployProgress(null);
        isDeployingRef.current = false;
      }, 200);
      return () => clearTimeout(timer);
    }
  }, [open]); // eslint-disable-line react-hooks/exhaustive-deps

  // ---- 操作回调 ----

  /**
   * 确认部署：调用部署 API 并切换到 deploying 阶段
   */
  const handleConfirmDeploy = useCallback(async () => {
    if (isDeployingRef.current) return;
    isDeployingRef.current = true;

    setStage('deploying');
    setDeployError(null);
    setDeployProgress(null);

    try {
      const result = await deployMutation.mutateAsync(projectId);

      // 如果没有 SignalR 连接，直接根据 API 返回结果判断
      if (!hub?.isConnected) {
        if (result.success) {
          setStage('completed');
        } else {
          setStage('failed');
          setDeployError(result.message || t('composeStage.failed'));
        }
        isDeployingRef.current = false;
      }
      // 如果有 SignalR 连接，等待 SignalR 推送 completed/failed 事件
      // （由 useComposeDeployProgress 的回调处理）
    } catch (error) {
      setStage('failed');
      setDeployError(
        error instanceof Error ? error.message : '部署请求失败，请检查网络连接',
      );
      isDeployingRef.current = false;
    }
  }, [projectId, deployMutation, hub?.isConnected, t]);

  /**
   * 重试部署：重置到确认阶段并重新验证
   */
  const handleRetry = useCallback(() => {
    setStage('idle');
    // 触发重新打开流程（通过 stage 变为 idle 后 useEffect 会重新触发）
    // 使用 setTimeout 确保状态更新后再触发
    setTimeout(() => {
      setStage('confirming');
      setServicePreviews(null);
      setValidationError(null);
      setDeployError(null);
      setDeployProgress(null);
      isDeployingRef.current = false;

      validateMutation.mutate(projectId, {
        onSuccess: (result) => {
          if (result.isValid && result.servicePreviews) {
            setServicePreviews(result.servicePreviews);
            setValidationError(null);
          } else {
            const errorMessages = result.errors
              .map((e) => `第 ${e.line} 行: ${e.message}`)
              .join('\n');
            setValidationError(errorMessages || 'Compose 文件验证未通过');
            setServicePreviews(null);
          }
        },
        onError: (error) => {
          setValidationError(
            error instanceof Error
              ? error.message
              : '验证请求失败，请检查网络连接',
          );
          setServicePreviews(null);
        },
      });
    }, 0);
  }, [projectId, validateMutation]);

  /**
   * 关闭对话框（部署中禁止关闭）
   */
  const handleOpenChange = useCallback(
    (newOpen: boolean) => {
      // 部署过程中禁止关闭对话框
      if (stage === 'deploying' && !newOpen) {
        return;
      }
      onOpenChange(newOpen);
    },
    [stage, onOpenChange],
  );

  // ---- 计算派生状态 ----

  /** 是否可以点击确认部署 */
  const canDeploy = useMemo(() => {
    return (
      stage === 'confirming' &&
      !validateMutation.isPending &&
      !validationError &&
      servicePreviews !== null &&
      servicePreviews.length > 0
    );
  }, [stage, validateMutation.isPending, validationError, servicePreviews]);

  /** 对话框标题 */
  const dialogTitle = useMemo(() => {
    switch (stage) {
      case 'confirming':
        return '部署 Compose 项目';
      case 'deploying':
        return '正在部署...';
      case 'completed':
        return t('composeStage.completed');
      case 'failed':
        return t('composeStage.failed');
      default:
        return '部署 Compose 项目';
    }
  }, [stage, t]);

  /** 对话框描述 */
  const dialogDescription = useMemo(() => {
    switch (stage) {
      case 'confirming':
        return '请确认以下服务配置，确认无误后点击部署按钮开始部署。';
      case 'deploying':
        return '部署正在进行中，请耐心等待...';
      case 'completed':
        return '所有服务已成功启动。';
      case 'failed':
        return '部署过程中遇到了问题。';
      default:
        return '';
    }
  }, [stage]);

  // ---- 渲染 ----

  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent
        className={cn(
          'sm:max-w-[520px]',
          // 部署中禁止通过 ESC 或点击遮罩关闭
          stage === 'deploying' && '[&>button]:hidden',
        )}
        onPointerDownOutside={(e) => {
          // 部署中阻止点击遮罩关闭
          if (stage === 'deploying') {
            e.preventDefault();
          }
        }}
        onEscapeKeyDown={(e) => {
          // 部署中阻止 ESC 关闭
          if (stage === 'deploying') {
            e.preventDefault();
          }
        }}
      >
        {/* 对话框头部 */}
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            {stage === 'deploying' && (
              <Loader2 className="h-4 w-4 animate-spin text-primary" />
            )}
            {stage === 'completed' && (
              <CheckCircle2 className="h-4 w-4 text-green-500" />
            )}
            {stage === 'failed' && (
              <XCircle className="h-4 w-4 text-red-500" />
            )}
            {dialogTitle}
          </DialogTitle>
          <DialogDescription>{dialogDescription}</DialogDescription>
        </DialogHeader>

        {/* 对话框内容：根据阶段切换 */}
        <div className="min-h-[200px]">
          <AnimatePresence mode="wait">
            {stage === 'confirming' && (
              <ConfirmingContent
                key="confirming"
                projectName={projectName}
                servicePreviews={servicePreviews}
                isValidating={validateMutation.isPending}
                validationError={validationError}
              />
            )}

            {stage === 'deploying' && (
              <DeployingContent
                key="deploying"
                progress={deployProgress}
                projectName={projectName}
              />
            )}

            {stage === 'completed' && (
              <CompletedContent
                key="completed"
                projectName={projectName}
              />
            )}

            {stage === 'failed' && (
              <FailedContent
                key="failed"
                projectName={projectName}
                errorMessage={deployError}
              />
            )}
          </AnimatePresence>
        </div>

        {/* 对话框底部按钮 */}
        <DialogFooter>
          <AnimatePresence mode="wait">
            {/* 确认阶段：取消 + 确认部署 */}
            {stage === 'confirming' && (
              <motion.div
                key="confirming-footer"
                {...FADE_IN}
                className="flex w-full items-center justify-end gap-2"
              >
                <Button
                  variant="outline"
                  onClick={() => onOpenChange(false)}
                  disabled={validateMutation.isPending}
                >
                  取消
                </Button>
                <Button
                  onClick={handleConfirmDeploy}
                  disabled={!canDeploy}
                  className="gap-1.5"
                >
                  {validateMutation.isPending ? (
                    <>
                      <Loader2 className="h-4 w-4 animate-spin" />
                      验证中...
                    </>
                  ) : (
                    <>
                      <Rocket className="h-4 w-4" />
                      确认部署
                      <ArrowRight className="h-3.5 w-3.5" />
                    </>
                  )}
                </Button>
              </motion.div>
            )}

            {/* 部署中：无按钮（禁止操作） */}
            {stage === 'deploying' && (
              <motion.div
                key="deploying-footer"
                {...FADE_IN}
                className="flex w-full items-center justify-center"
              >
                <p className="text-xs text-muted-foreground">
                  部署过程中请勿关闭此对话框
                </p>
              </motion.div>
            )}

            {/* 完成阶段：关闭按钮 */}
            {stage === 'completed' && (
              <motion.div
                key="completed-footer"
                {...FADE_IN}
                className="flex w-full items-center justify-end"
              >
                <Button onClick={() => onOpenChange(false)}>
                  <CheckCircle2 className="h-4 w-4 mr-1.5" />
                  完成
                </Button>
              </motion.div>
            )}

            {/* 失败阶段：重试 + 关闭 */}
            {stage === 'failed' && (
              <motion.div
                key="failed-footer"
                {...FADE_IN}
                className="flex w-full items-center justify-end gap-2"
              >
                <Button variant="outline" onClick={() => onOpenChange(false)}>
                  关闭
                </Button>
                <Button onClick={handleRetry} className="gap-1.5">
                  <RotateCcw className="h-4 w-4" />
                  重试
                </Button>
              </motion.div>
            )}
          </AnimatePresence>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
