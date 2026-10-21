'use client';

// ComposeProjectDetail 组件
// 显示 Compose 项目详情：编辑器、服务状态列表、环境变量、版本历史
// 使用 Tabs 组织不同信息面板，与 useComposeStore 的 activeTab 同步
// Requirements: 4.1, 4.5

import { useState, useMemo, useCallback, memo } from 'react';
import { useTranslations } from 'next-intl';
import { motion } from 'framer-motion';
import {
  Play,
  Square,
  RotateCcw,
  Loader2,
  Container,
  Clock,
  AlertCircle,
  FileCode2,
  Layers,
  KeyRound,
  History,
  ArrowLeft,
  ArrowUpDown,
  ScrollText,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Skeleton } from '@/components/ui/skeleton';
import { Tabs, TabsList, TabsTrigger, TabsContent } from '@/components/ui/tabs';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import { toast } from 'sonner';
import { cn } from '@/lib/utils';
import { formatRelativeTime } from '@/lib/utils';
import { useComposeStore } from '@/stores/useComposeStore';
import type { ComposeTab } from '@/stores/useComposeStore';
import {
  useComposeProject,
  useComposeServices,
  useDeployComposeProject,
  useStopComposeProject,
  useRestartComposeProject,
} from '@/hooks/useCompose';
import { ComposeEditor } from './ComposeEditor';
import { ComposeEnvEditor } from './ComposeEnvEditor';
import { ComposeVersionHistory } from './ComposeVersionHistory';
import { ComposeScaleDialog } from './ComposeScaleDialog';
import { ComposeServiceLogs } from './ComposeServiceLogs';
import type {
  ComposeProjectDetail as ComposeProjectDetailType,
  ComposeService,
  ComposeProjectStatus,
} from '@/types/compose';

// ============================================
// 常量定义
// ============================================

/** 淡入动画配置 */
const FADE_IN = {
  initial: { opacity: 0, y: 6 },
  animate: { opacity: 1, y: 0 },
  transition: { duration: 0.2 },
} as const;

// ============================================
// 辅助函数
// ============================================

/**
 * 获取项目状态对应的 Badge 样式和文本
 * running=绿色, stopped=灰色, partial=黄色, error=红色
 */
function getStatusBadgeConfig(status: ComposeProjectStatus, t: ReturnType<typeof useTranslations>): {
  label: string;
  className: string;
} {
  switch (status) {
    case 'running':
      return {
        label: t('composeDetail.running'),
        className: 'bg-green-500 hover:bg-green-500/80 text-white',
      };
    case 'stopped':
      return {
        label: t('composeDetail.stopped'),
        className: 'bg-gray-500 hover:bg-gray-500/80 text-white',
      };
    case 'partial':
      return {
        label: t('composeDetail.partial'),
        className: 'bg-yellow-500 hover:bg-yellow-500/80 text-white',
      };
    case 'error':
      return {
        label: t('composeDetail.error'),
        className: 'bg-red-500 hover:bg-red-500/80 text-white',
      };
    default:
      return { label: t('composeDetail.unknown'), className: '' };
  }
}

/**
 * 获取服务状态对应的 Badge 样式和文本
 */
function getServiceStatusBadgeConfig(status: ComposeService['status'], t: ReturnType<typeof useTranslations>): {
  label: string;
  className: string;
} {
  switch (status) {
    case 'running':
      return {
        label: t('composeDetail.running'),
        className:
          'bg-green-500/15 text-green-700 dark:text-green-400 border-green-500/20',
      };
    case 'stopped':
      return {
        label: t('composeDetail.stopped'),
        className:
          'bg-gray-500/15 text-gray-700 dark:text-gray-400 border-gray-500/20',
      };
    case 'error':
      return {
        label: t('composeDetail.error'),
        className:
          'bg-red-500/15 text-red-700 dark:text-red-400 border-red-500/20',
      };
    default:
      return { label: t('composeDetail.unknown'), className: '' };
  }
}

/**
 * 格式化内存使用量（字节 -> 人类可读格式）
 */
function formatMemory(bytes: number | null): string {
  if (bytes === null || bytes === 0) return '-';
  const mb = bytes / (1024 * 1024);
  if (mb < 1024) return `${mb.toFixed(1)} MB`;
  return `${(mb / 1024).toFixed(2)} GB`;
}

/**
 * 格式化 CPU 使用率
 */
function formatCpu(cpuPercent: number | null): string {
  if (cpuPercent === null) return '-';
  return `${cpuPercent.toFixed(1)}%`;
}

// ============================================
// 子组件：项目详情骨架屏
// ============================================

/** 项目详情加载中的骨架屏 */
const DetailSkeleton = memo(function DetailSkeleton() {
  return (
    <div className="space-y-6">
      {/* 头部骨架 */}
      <div className="flex items-start justify-between">
        <div className="space-y-2">
          <Skeleton className="h-7 w-48" />
          <Skeleton className="h-4 w-64" />
          <div className="flex items-center gap-4 mt-3">
            <Skeleton className="h-5 w-16" />
            <Skeleton className="h-5 w-24" />
            <Skeleton className="h-5 w-32" />
          </div>
        </div>
        <div className="flex gap-2">
          <Skeleton className="h-9 w-20" />
          <Skeleton className="h-9 w-20" />
          <Skeleton className="h-9 w-20" />
        </div>
      </div>
      {/* Tabs 骨架 */}
      <Skeleton className="h-10 w-96" />
      {/* 内容骨架 */}
      <div className="space-y-3">
        <Skeleton className="h-64 w-full" />
      </div>
    </div>
  );
});

// ============================================
// 子组件：项目未找到提示
// ============================================

interface ProjectNotFoundProps {
  /** 返回列表回调 */
  onBack?: () => void;
}

/** 项目不存在时的 404 提示 */
const ProjectNotFound = memo(function ProjectNotFound({
  onBack,
}: ProjectNotFoundProps) {
  const t = useTranslations('docker');
  return (
    <motion.div
      {...FADE_IN}
      className="flex flex-col items-center justify-center py-16 text-center"
    >
      <div className="rounded-full bg-muted p-4 mb-4">
        <AlertCircle className="h-8 w-8 text-muted-foreground" />
      </div>
      <h3 className="text-lg font-medium mb-2">{t('composeDetail.notFound')}</h3>
      <p className="text-sm text-muted-foreground max-w-md mb-4">
        {t('composeDetail.notFoundDesc')}
      </p>
      {onBack && (
        <Button variant="outline" size="sm" onClick={onBack}>
          <ArrowLeft className="h-4 w-4 mr-2" />
          {t('composeDetail.backToList')}
        </Button>
      )}
    </motion.div>
  );
});

// ============================================
// 子组件：项目信息头部
// ============================================

interface ProjectHeaderProps {
  /** 项目详情数据 */
  project: ComposeProjectDetailType;
  /** 是否有操作正在进行 */
  isOperating: boolean;
  /** 部署回调 */
  onDeploy: () => void;
  /** 停止回调 */
  onStop: () => void;
  /** 重启回调 */
  onRestart: () => void;
  /** 返回列表回调 */
  onBack?: () => void;
}

/** 项目信息头部：名称、状态、描述、服务数量、最后部署时间、操作按钮 */
const ProjectHeader = memo(function ProjectHeader({
  project,
  isOperating,
  onDeploy,
  onStop,
  onRestart,
  onBack,
}: ProjectHeaderProps) {
  const t = useTranslations('docker');
  const statusConfig = getStatusBadgeConfig(project.status, t);
  const canDeploy = project.status === 'stopped' || project.status === 'error';
  const canStop =
    project.status === 'running' || project.status === 'partial';
  const canRestart =
    project.status === 'running' || project.status === 'partial';

  return (
    <div className="flex items-start justify-between gap-4">
      {/* 左侧：项目信息 */}
      <div className="min-w-0 flex-1">
        <div className="flex items-center gap-3 mb-1">
          {onBack && (
            <Button
              variant="ghost"
              size="icon"
              className="h-8 w-8 shrink-0"
              onClick={onBack}
            >
              <ArrowLeft className="h-4 w-4" />
            </Button>
          )}
          <h2 className="text-xl font-semibold truncate">{project.name}</h2>
          <Badge className={statusConfig.className}>{statusConfig.label}</Badge>
        </div>

        {project.description && (
          <p className="text-sm text-muted-foreground mb-2 ml-0">
            {project.description}
          </p>
        )}

        <div className="flex items-center gap-4 text-sm text-muted-foreground">
          {/* 服务数量 */}
          <div className="flex items-center gap-1.5">
            <Container className="h-3.5 w-3.5" />
            <span>
              <span
                className={cn(
                  'font-medium',
                  project.runningServiceCount > 0
                    ? 'text-green-600 dark:text-green-400'
                    : '',
                )}
              >
                {project.runningServiceCount}
              </span>
              /{t('composeDetail.serviceCount', { count: project.serviceCount })}
            </span>
          </div>

          {/* 最后部署时间 */}
          <div className="flex items-center gap-1.5">
            <Clock className="h-3.5 w-3.5" />
            <span>
              {project.lastDeployedAt
                ? t('composeDetail.lastDeployed', { time: formatRelativeTime(project.lastDeployedAt) })
                : t('composeDetail.neverDeployed')}
            </span>
          </div>

          {/* 版本号 */}
          <div className="flex items-center gap-1.5">
            <History className="h-3.5 w-3.5" />
            <span>v{project.currentVersion}</span>
          </div>
        </div>
      </div>

      {/* 右侧：操作按钮 */}
      <TooltipProvider delayDuration={300}>
        <div className="flex items-center gap-2 shrink-0">
          {canDeploy && (
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="default"
                  size="sm"
                  onClick={onDeploy}
                  disabled={isOperating}
                  className="gap-1.5"
                >
                  {isOperating ? (
                    <Loader2 className="h-4 w-4 animate-spin" />
                  ) : (
                    <Play className="h-4 w-4" />
                  )}
                  部署
                </Button>
              </TooltipTrigger>
              <TooltipContent>{t('composeDetail.deploy')}</TooltipContent>
            </Tooltip>
          )}

          {canStop && (
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="outline"
                  size="sm"
                  onClick={onStop}
                  disabled={isOperating}
                  className="gap-1.5"
                >
                  {isOperating ? (
                    <Loader2 className="h-4 w-4 animate-spin" />
                  ) : (
                    <Square className="h-4 w-4" />
                  )}
                  停止
                </Button>
              </TooltipTrigger>
              <TooltipContent>{t('composeDetail.stop')}</TooltipContent>
            </Tooltip>
          )}

          {canRestart && (
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="outline"
                  size="sm"
                  onClick={onRestart}
                  disabled={isOperating}
                  className="gap-1.5"
                >
                  {isOperating ? (
                    <Loader2 className="h-4 w-4 animate-spin" />
                  ) : (
                    <RotateCcw className="h-4 w-4" />
                  )}
                  重启
                </Button>
              </TooltipTrigger>
              <TooltipContent>{t('composeDetail.restart')}</TooltipContent>
            </Tooltip>
          )}
        </div>
      </TooltipProvider>
    </div>
  );
});

// ============================================
// 子组件：服务状态列表 Tab
// ============================================

interface ServicesTabContentProps {
  /** 项目 ID */
  projectId: string;
}

/** 服务状态列表 Tab 内容 */
const ServicesTabContent = memo(function ServicesTabContent({
  projectId,
}: ServicesTabContentProps) {
  const t = useTranslations('docker');
  const { data: services, isLoading, isError } = useComposeServices(projectId);

  // 扩缩容对话框目标服务
  const [scaleTarget, setScaleTarget] = useState<ComposeService | null>(null);
  // 日志面板开关与初始预选服务
  const [logsOpen, setLogsOpen] = useState(false);
  const [logsInitialService, setLogsInitialService] = useState<string | null>(null);

  const handleViewLogs = useCallback((serviceName: string) => {
    setLogsInitialService(serviceName);
    setLogsOpen(true);
  }, []);

  // 加载状态
  if (isLoading) {
    return (
      <div className="space-y-3 p-4">
        {[1, 2, 3].map((i) => (
          <div key={i} className="flex items-center gap-4">
            <Skeleton className="h-5 w-28" />
            <Skeleton className="h-5 w-36" />
            <Skeleton className="h-5 w-16" />
            <Skeleton className="h-5 w-12" />
            <Skeleton className="h-5 w-24" />
            <Skeleton className="h-5 w-16" />
            <Skeleton className="h-5 w-16" />
          </div>
        ))}
      </div>
    );
  }

  // 错误状态
  if (isError) {
    return (
      <div className="flex items-center gap-2 p-6 text-destructive">
        <AlertCircle className="h-4 w-4 shrink-0" />
        <span className="text-sm">{t('composeDetail.loadServicesFailed')}</span>
      </div>
    );
  }

  // 空状态
  if (!services || services.length === 0) {
    return (
      <div className="flex flex-col items-center justify-center py-12 text-center">
        <Layers className="h-8 w-8 text-muted-foreground mb-3" />
        <p className="text-sm text-muted-foreground">{t('composeDetail.noServices')}</p>
        <p className="text-xs text-muted-foreground mt-1">
          {t('composeDetail.noServicesHint')}
        </p>
      </div>
    );
  }

  return (
    <motion.div {...FADE_IN}>
      {/* 工具栏：日志面板开关 */}
      <div className="mb-3 flex justify-end">
        <Button
          variant="outline"
          size="sm"
          className="gap-1.5"
          onClick={() => { setLogsInitialService(null); setLogsOpen((v) => !v); }}
        >
          <ScrollText className="h-3.5 w-3.5" />
          {logsOpen ? t('composeDetail.hideLogs') : t('composeDetail.showLogs')}
        </Button>
      </div>

      <div className="rounded-md border">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead className="w-[160px]">{t('composeDetail.colService')}</TableHead>
              <TableHead className="w-[200px]">{t('composeDetail.colImage')}</TableHead>
              <TableHead className="w-[90px]">{t('composeDetail.colStatus')}</TableHead>
              <TableHead className="w-[80px]">{t('composeDetail.colReplicas')}</TableHead>
              <TableHead className="w-[160px]">{t('composeDetail.colPorts')}</TableHead>
              <TableHead className="w-[80px]">CPU</TableHead>
              <TableHead className="w-[90px]">{t('composeDetail.colMemory')}</TableHead>
              <TableHead className="w-[120px] text-right">{t('composeDetail.colActions')}</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {services.map((service) => (
              <ServiceRow
                key={service.name}
                service={service}
                onScale={() => setScaleTarget(service)}
                onViewLogs={() => handleViewLogs(service.name)}
              />
            ))}
          </TableBody>
        </Table>
      </div>

      {/* 扩缩容对话框 */}
      {scaleTarget && (
        <ComposeScaleDialog
          projectId={projectId}
          serviceName={scaleTarget.name}
          currentReplicas={scaleTarget.replicas}
          open={scaleTarget !== null}
          onOpenChange={(open) => { if (!open) setScaleTarget(null); }}
        />
      )}

      {/* 服务实时日志面板（打开时挂载，预选行内带入的服务） */}
      {logsOpen && (
        <div className="mt-4">
          <ComposeServiceLogs
            projectId={projectId}
            services={services}
            initialSelectedServices={logsInitialService ? [logsInitialService] : []}
          />
        </div>
      )}
    </motion.div>
  );
});

// ============================================
// 子组件：单个服务行
// ============================================

interface ServiceRowProps {
  /** 服务数据 */
  service: ComposeService;
  /** 打开扩缩容对话框回调 */
  onScale: () => void;
  /** 查看该服务日志回调（打开日志面板并预选） */
  onViewLogs: () => void;
}

/** 服务列表中的单行 */
const ServiceRow = memo(function ServiceRow({ service, onScale, onViewLogs }: ServiceRowProps) {
  const t = useTranslations('docker');
  const statusConfig = getServiceStatusBadgeConfig(service.status, t);

  return (
    <TableRow className="hover:bg-muted/30">
      {/* 服务名称 */}
      <TableCell className="py-2.5">
        <div className="flex items-center gap-2">
          <Container className="h-3.5 w-3.5 text-muted-foreground shrink-0" />
          <span className="font-medium text-sm">{service.name}</span>
        </div>
      </TableCell>

      {/* 镜像 */}
      <TableCell className="py-2.5">
        <span className="text-sm text-muted-foreground font-mono truncate block max-w-[180px]">
          {service.image}
        </span>
      </TableCell>

      {/* 状态 */}
      <TableCell className="py-2.5">
        <Badge
          variant="outline"
          className={cn('text-xs', statusConfig.className)}
        >
          {statusConfig.label}
        </Badge>
      </TableCell>

      {/* 副本数 */}
      <TableCell className="py-2.5">
        <span className="text-sm">
          <span
            className={cn(
              'font-medium',
              service.runningReplicas > 0
                ? 'text-green-600 dark:text-green-400'
                : 'text-muted-foreground',
            )}
          >
            {service.runningReplicas}
          </span>
          <span className="text-muted-foreground">/{service.replicas}</span>
        </span>
      </TableCell>

      {/* 端口映射 */}
      <TableCell className="py-2.5">
        <span className="text-sm text-muted-foreground">
          {service.ports.length > 0 ? service.ports.join(', ') : '-'}
        </span>
      </TableCell>

      {/* CPU */}
      <TableCell className="py-2.5">
        <span className="text-sm text-muted-foreground">
          {formatCpu(service.cpuPercent)}
        </span>
      </TableCell>

      {/* 内存 */}
      <TableCell className="py-2.5">
        <span className="text-sm text-muted-foreground">
          {formatMemory(service.memoryUsage)}
        </span>
      </TableCell>

      {/* 操作按钮（扩缩容、查看日志） */}
      <TableCell className="py-2.5 text-right">
        <TooltipProvider delayDuration={300}>
          <div className="flex items-center justify-end gap-1">
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="icon"
                  className="h-7 w-7"
                  onClick={onScale}
                >
                  <ArrowUpDown className="h-3.5 w-3.5" />
                </Button>
              </TooltipTrigger>
              <TooltipContent>{t('composeDetail.scale')}</TooltipContent>
            </Tooltip>
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="icon"
                  className="h-7 w-7"
                  onClick={onViewLogs}
                >
                  <FileCode2 className="h-3.5 w-3.5" />
                </Button>
              </TooltipTrigger>
              <TooltipContent>{t('composeDetail.viewLogs')}</TooltipContent>
            </Tooltip>
          </div>
        </TooltipProvider>
      </TableCell>
    </TableRow>
  );
});

// ============================================
// 主组件 Props 接口
// ============================================

export interface ComposeProjectDetailProps {
  /** 项目 ID */
  projectId: string;
  /** 返回列表回调（可选，用于导航） */
  onBack?: () => void;
  /** 自定义类名 */
  className?: string;
}

// ============================================
// 主组件：ComposeProjectDetail
// ============================================

/**
 * Compose 项目详情组件
 *
 * 功能：
 * - 显示项目信息头部（名称、状态、描述、服务数量、最后部署时间）
 * - 操作按钮（部署、停止、重启）
 * - 使用 Tabs 组织 4 个面板：
 *   1. 编辑器 - 使用已实现的 ComposeEditor 组件
 *   2. 服务 - 显示服务状态列表（名称、镜像、状态、副本、端口、CPU、内存）
 *   3. 环境变量 - 只读展示，敏感变量掩码（占位，后续 15.1 实现完整编辑器）
 *   4. 版本历史 - 显示版本号、时间、摘要（占位，后续 15.2 实现完整组件）
 * - Tab 切换与 useComposeStore 的 activeTab 同步
 * - 项目数据加载中显示骨架屏
 * - 项目不存在显示 404 提示
 * - 各 Tab 内容独立加载状态
 *
 * Requirements: 4.1, 4.5
 */
export function ComposeProjectDetail({
  projectId,
  onBack,
  className,
}: ComposeProjectDetailProps) {
  const t = useTranslations('docker');
  // ---- Store 状态 ----
  const activeTab = useComposeStore((s) => s.activeTab);
  const setActiveTab = useComposeStore((s) => s.setActiveTab);
  const selectProject = useComposeStore((s) => s.selectProject);

  // ---- 数据获取 ----
  const {
    data: project,
    isLoading,
    isError,
    error,
  } = useComposeProject(projectId);

  // ---- Mutations ----
  const deployMutation = useDeployComposeProject();
  const stopMutation = useStopComposeProject();
  const restartMutation = useRestartComposeProject();

  // ---- 操作状态 ----
  const isOperating =
    deployMutation.isPending ||
    stopMutation.isPending ||
    restartMutation.isPending;

  // ---- Tab 切换处理 ----
  const handleTabChange = useCallback(
    (value: string) => {
      setActiveTab(value as ComposeTab);
    },
    [setActiveTab],
  );

  // ---- 操作回调 ----

  /** 部署项目 */
  const handleDeploy = useCallback(async () => {
    try {
      const result = await deployMutation.mutateAsync(projectId);
      if (result.success) {
        toast.success(t('composeDetail.deploySuccess'), {
          description: result.message || t('composeDetail.deploySuccessDesc'),
        });
      } else {
        toast.error(t('composeDetail.deployFailed'), {
          description: result.message || t('composeDetail.deployFailedDesc'),
        });
      }
    } catch (err) {
      toast.error(t('composeDetail.deployFailed'), {
        description:
          err instanceof Error ? err.message : t('composeDetail.unknownError'),
      });
    }
  }, [projectId, deployMutation, t]);

  /** 停止项目 */
  const handleStop = useCallback(async () => {
    try {
      const result = await stopMutation.mutateAsync(projectId);
      if (result.success) {
        toast.success(t('composeDetail.stopSuccess'), {
          description: result.message || t('composeDetail.stopSuccessDesc'),
        });
      } else {
        toast.error(t('composeDetail.stopFailed'), {
          description: result.message || t('composeDetail.stopFailedDesc'),
        });
      }
    } catch (err) {
      toast.error(t('composeDetail.stopFailed'), {
        description:
          err instanceof Error ? err.message : t('composeDetail.unknownError'),
      });
    }
  }, [projectId, stopMutation, t]);

  /** 重启项目 */
  const handleRestart = useCallback(async () => {
    try {
      const result = await restartMutation.mutateAsync(projectId);
      if (result.success) {
        toast.success(t('composeDetail.restartSuccess'), {
          description: result.message || t('composeDetail.restartSuccessDesc'),
        });
      } else {
        toast.error(t('composeDetail.restartFailed'), {
          description: result.message || t('composeDetail.restartFailedDesc'),
        });
      }
    } catch (err) {
      toast.error(t('composeDetail.restartFailed'), {
        description:
          err instanceof Error ? err.message : t('composeDetail.unknownError'),
      });
    }
  }, [projectId, restartMutation, t]);

  /** 返回列表（清除选中状态） */
  const handleBack = useCallback(() => {
    selectProject(null);
    onBack?.();
  }, [selectProject, onBack]);

  // ---- 当项目数据加载完成后，同步编辑器内容到 store ----
  // 使用 useMemo 避免不必要的重渲染
  useMemo(() => {
    if (project) {
      // 仅在项目 ID 变化时同步内容（selectProject 会重置 activeTab 和 editorContent）
      selectProject(project.id, project.composeContent);
    }
    // 仅在 project.id 变化时触发
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [project?.id]);

  // ---- 渲染：加载状态 ----
  if (isLoading) {
    return (
      <div className={cn('space-y-6', className)}>
        <DetailSkeleton />
      </div>
    );
  }

  // ---- 渲染：错误状态 ----
  if (isError) {
    // 404 错误 -> 项目未找到
    const is404 =
      error instanceof Error && error.message.includes('404');
    if (is404) {
      return (
        <div className={className}>
          <ProjectNotFound onBack={handleBack} />
        </div>
      );
    }

    return (
      <div
        className={cn(
          'flex flex-col items-center justify-center py-12 text-center',
          className,
        )}
      >
        <AlertCircle className="h-8 w-8 text-destructive mb-3" />
        <h3 className="text-lg font-medium mb-1">{t('composeDetail.loadFailed')}</h3>
        <p className="text-sm text-muted-foreground">
          {error instanceof Error
            ? error.message
            : t('composeDetail.loadFailedDesc')}
        </p>
      </div>
    );
  }

  // ---- 渲染：项目不存在 ----
  if (!project) {
    return (
      <div className={className}>
        <ProjectNotFound onBack={handleBack} />
      </div>
    );
  }

  // ---- 渲染：项目详情 ----
  return (
    <div className={cn('space-y-6', className)}>
      {/* 项目信息头部 */}
      <ProjectHeader
        project={project}
        isOperating={isOperating}
        onDeploy={handleDeploy}
        onStop={handleStop}
        onRestart={handleRestart}
        onBack={handleBack}
      />

      {/* Tabs 面板 */}
      <Tabs value={activeTab} onValueChange={handleTabChange}>
        <TabsList className="grid w-full grid-cols-4 max-w-lg">
          <TabsTrigger value="editor" className="gap-1.5">
            <FileCode2 className="h-3.5 w-3.5" />
            <span className="hidden sm:inline">{t('composeDetail.tabEditor')}</span>
          </TabsTrigger>
          <TabsTrigger value="services" className="gap-1.5">
            <Layers className="h-3.5 w-3.5" />
            <span className="hidden sm:inline">{t('composeDetail.tabServices')}</span>
            {project.serviceCount > 0 && (
              <Badge
                variant="secondary"
                className="ml-1 h-5 min-w-[20px] px-1 text-xs"
              >
                {project.serviceCount}
              </Badge>
            )}
          </TabsTrigger>
          <TabsTrigger value="environment" className="gap-1.5">
            <KeyRound className="h-3.5 w-3.5" />
            <span className="hidden sm:inline">{t('composeDetail.tabEnv')}</span>
          </TabsTrigger>
          <TabsTrigger value="versions" className="gap-1.5">
            <History className="h-3.5 w-3.5" />
            <span className="hidden sm:inline">{t('composeDetail.tabVersions')}</span>
          </TabsTrigger>
        </TabsList>

        {/* 编辑器 Tab */}
        <TabsContent value="editor">
          <ComposeEditor
            projectId={project.id}
            initialContent={project.composeContent}
            minHeight="400px"
            maxHeight="600px"
          />
        </TabsContent>

        {/* 服务 Tab */}
        <TabsContent value="services">
          <ServicesTabContent projectId={project.id} />
        </TabsContent>

        {/* 环境变量 Tab */}
        <TabsContent value="environment">
          <ComposeEnvEditor
            projectId={project.id}
            projectName={project.name}
          />
        </TabsContent>

        {/* 版本历史 Tab */}
        <TabsContent value="versions">
          <ComposeVersionHistory
            projectId={project.id}
            currentVersion={project.currentVersion}
          />
        </TabsContent>
      </Tabs>
    </div>
  );
}
