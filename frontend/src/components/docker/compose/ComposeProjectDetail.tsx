'use client';

// ComposeProjectDetail 组件
// 显示 Compose 项目详情：编辑器、服务状态列表、环境变量、版本历史
// 使用 Tabs 组织不同信息面板，与 useComposeStore 的 activeTab 同步
// Requirements: 4.1, 4.5

import { useState, useMemo, useCallback, memo } from 'react';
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
  Eye,
  EyeOff,
  ArrowLeft,
  ArrowUpDown,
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
  useComposeEnvironment,
  useDeployComposeProject,
  useStopComposeProject,
  useRestartComposeProject,
} from '@/hooks/useCompose';
import { ComposeEditor } from './ComposeEditor';
import { ComposeEnvEditor } from './ComposeEnvEditor';
import { ComposeVersionHistory } from './ComposeVersionHistory';
import type {
  ComposeProjectDetail as ComposeProjectDetailType,
  ComposeService,
  ComposeProjectStatus,
  ComposeEnvVar,
} from '@/types/compose';

// ============================================
// 常量定义
// ============================================

/** 敏感变量掩码显示文本 */
const SENSITIVE_MASK = '••••••••';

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
function getStatusBadgeConfig(status: ComposeProjectStatus): {
  label: string;
  className: string;
} {
  switch (status) {
    case 'running':
      return {
        label: '运行中',
        className: 'bg-green-500 hover:bg-green-500/80 text-white',
      };
    case 'stopped':
      return {
        label: '已停止',
        className: 'bg-gray-500 hover:bg-gray-500/80 text-white',
      };
    case 'partial':
      return {
        label: '部分运行',
        className: 'bg-yellow-500 hover:bg-yellow-500/80 text-white',
      };
    case 'error':
      return {
        label: '错误',
        className: 'bg-red-500 hover:bg-red-500/80 text-white',
      };
    default:
      return { label: '未知', className: '' };
  }
}

/**
 * 获取服务状态对应的 Badge 样式和文本
 */
function getServiceStatusBadgeConfig(status: ComposeService['status']): {
  label: string;
  className: string;
} {
  switch (status) {
    case 'running':
      return {
        label: '运行中',
        className:
          'bg-green-500/15 text-green-700 dark:text-green-400 border-green-500/20',
      };
    case 'stopped':
      return {
        label: '已停止',
        className:
          'bg-gray-500/15 text-gray-700 dark:text-gray-400 border-gray-500/20',
      };
    case 'error':
      return {
        label: '错误',
        className:
          'bg-red-500/15 text-red-700 dark:text-red-400 border-red-500/20',
      };
    default:
      return { label: '未知', className: '' };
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
  return (
    <motion.div
      {...FADE_IN}
      className="flex flex-col items-center justify-center py-16 text-center"
    >
      <div className="rounded-full bg-muted p-4 mb-4">
        <AlertCircle className="h-8 w-8 text-muted-foreground" />
      </div>
      <h3 className="text-lg font-medium mb-2">项目未找到</h3>
      <p className="text-sm text-muted-foreground max-w-md mb-4">
        该 Compose 项目不存在或已被删除。
      </p>
      {onBack && (
        <Button variant="outline" size="sm" onClick={onBack}>
          <ArrowLeft className="h-4 w-4 mr-2" />
          返回项目列表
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
  const statusConfig = getStatusBadgeConfig(project.status);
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
              /{project.serviceCount} 个服务
            </span>
          </div>

          {/* 最后部署时间 */}
          <div className="flex items-center gap-1.5">
            <Clock className="h-3.5 w-3.5" />
            <span>
              {project.lastDeployedAt
                ? `最后部署: ${formatRelativeTime(project.lastDeployedAt)}`
                : '从未部署'}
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
              <TooltipContent>部署项目 (docker compose up -d)</TooltipContent>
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
              <TooltipContent>停止项目 (docker compose down)</TooltipContent>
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
              <TooltipContent>重启项目</TooltipContent>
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
  const { data: services, isLoading, isError } = useComposeServices(projectId);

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
        <span className="text-sm">加载服务信息失败，请稍后重试。</span>
      </div>
    );
  }

  // 空状态
  if (!services || services.length === 0) {
    return (
      <div className="flex flex-col items-center justify-center py-12 text-center">
        <Layers className="h-8 w-8 text-muted-foreground mb-3" />
        <p className="text-sm text-muted-foreground">暂无服务信息</p>
        <p className="text-xs text-muted-foreground mt-1">
          部署项目后将在此显示服务状态
        </p>
      </div>
    );
  }

  return (
    <motion.div {...FADE_IN}>
      <div className="rounded-md border">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead className="w-[160px]">服务名称</TableHead>
              <TableHead className="w-[200px]">镜像</TableHead>
              <TableHead className="w-[90px]">状态</TableHead>
              <TableHead className="w-[80px]">副本</TableHead>
              <TableHead className="w-[160px]">端口映射</TableHead>
              <TableHead className="w-[80px]">CPU</TableHead>
              <TableHead className="w-[90px]">内存</TableHead>
              <TableHead className="w-[120px] text-right">操作</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {services.map((service) => (
              <ServiceRow key={service.name} service={service} />
            ))}
          </TableBody>
        </Table>
      </div>
    </motion.div>
  );
});

// ============================================
// 子组件：单个服务行
// ============================================

interface ServiceRowProps {
  /** 服务数据 */
  service: ComposeService;
}

/** 服务列表中的单行 */
const ServiceRow = memo(function ServiceRow({ service }: ServiceRowProps) {
  const statusConfig = getServiceStatusBadgeConfig(service.status);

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

      {/* 操作按钮（扩缩容、日志 - 后续任务实现） */}
      <TableCell className="py-2.5 text-right">
        <TooltipProvider delayDuration={300}>
          <div className="flex items-center justify-end gap-1">
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="icon"
                  className="h-7 w-7"
                  disabled
                >
                  <ArrowUpDown className="h-3.5 w-3.5" />
                </Button>
              </TooltipTrigger>
              <TooltipContent>扩缩容（即将推出）</TooltipContent>
            </Tooltip>
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="icon"
                  className="h-7 w-7"
                  disabled
                >
                  <FileCode2 className="h-3.5 w-3.5" />
                </Button>
              </TooltipTrigger>
              <TooltipContent>查看日志（即将推出）</TooltipContent>
            </Tooltip>
          </div>
        </TooltipProvider>
      </TableCell>
    </TableRow>
  );
});

// ============================================
// 子组件：环境变量 Tab（占位，后续任务 15.1 实现完整编辑器）
// ============================================

interface EnvironmentTabContentProps {
  /** 项目 ID */
  projectId: string;
}

/** 环境变量 Tab 内容（只读展示，敏感变量掩码） */
const _EnvironmentTabContent = memo(function EnvironmentTabContent({
  projectId,
}: EnvironmentTabContentProps) {
  const { data: envVars, isLoading, isError } = useComposeEnvironment(projectId);

  // 用于切换敏感变量显示/隐藏的状态
  const [revealedKeys, setRevealedKeys] = useState<Set<string>>(new Set());

  /** 切换某个敏感变量的显示/隐藏 */
  const toggleReveal = useCallback((key: string) => {
    setRevealedKeys((prev) => {
      const next = new Set(prev);
      if (next.has(key)) {
        next.delete(key);
      } else {
        next.add(key);
      }
      return next;
    });
  }, []);

  // 加载状态
  if (isLoading) {
    return (
      <div className="space-y-3 p-4">
        {[1, 2, 3, 4].map((i) => (
          <div key={i} className="flex items-center gap-4">
            <Skeleton className="h-5 w-40" />
            <Skeleton className="h-5 w-60" />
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
        <span className="text-sm">加载环境变量失败，请稍后重试。</span>
      </div>
    );
  }

  // 空状态
  if (!envVars || envVars.length === 0) {
    return (
      <div className="flex flex-col items-center justify-center py-12 text-center">
        <KeyRound className="h-8 w-8 text-muted-foreground mb-3" />
        <p className="text-sm text-muted-foreground">暂无环境变量</p>
        <p className="text-xs text-muted-foreground mt-1">
          后续版本将支持完整的环境变量编辑功能
        </p>
      </div>
    );
  }

  return (
    <motion.div {...FADE_IN}>
      <div className="rounded-md border">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead className="w-[280px]">变量名</TableHead>
              <TableHead>变量值</TableHead>
              <TableHead className="w-[80px]">类型</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {envVars.map((envVar) => (
              <EnvironmentRow
                key={envVar.key}
                envVar={envVar}
                isRevealed={revealedKeys.has(envVar.key)}
                onToggleReveal={() => toggleReveal(envVar.key)}
              />
            ))}
          </TableBody>
        </Table>
      </div>
      <p className="text-xs text-muted-foreground mt-3 px-1">
        💡 完整的环境变量编辑功能将在后续版本中提供。
      </p>
    </motion.div>
  );
});

// ============================================
// 子组件：环境变量行
// ============================================

interface EnvironmentRowProps {
  /** 环境变量数据 */
  envVar: ComposeEnvVar;
  /** 敏感变量是否已显示 */
  isRevealed: boolean;
  /** 切换显示/隐藏回调 */
  onToggleReveal: () => void;
}

/** 环境变量列表中的单行 */
const EnvironmentRow = memo(function EnvironmentRow({
  envVar,
  isRevealed,
  onToggleReveal,
}: EnvironmentRowProps) {
  /** 获取显示的变量值（敏感变量根据 isRevealed 决定是否掩码） */
  const displayValue = useMemo(() => {
    if (envVar.isSensitive && !isRevealed) {
      return SENSITIVE_MASK;
    }
    return envVar.value;
  }, [envVar.isSensitive, envVar.value, isRevealed]);

  return (
    <TableRow className="hover:bg-muted/30">
      {/* 变量名 */}
      <TableCell className="py-2.5">
        <span className="font-mono text-sm font-medium">{envVar.key}</span>
      </TableCell>

      {/* 变量值 */}
      <TableCell className="py-2.5">
        <div className="flex items-center gap-2">
          <span
            className={cn(
              'text-sm font-mono truncate max-w-[400px]',
              envVar.isSensitive && !isRevealed
                ? 'text-muted-foreground tracking-wider'
                : 'text-foreground',
            )}
          >
            {displayValue}
          </span>
          {envVar.isSensitive && (
            <TooltipProvider delayDuration={300}>
              <Tooltip>
                <TooltipTrigger asChild>
                  <Button
                    variant="ghost"
                    size="icon"
                    className="h-6 w-6 shrink-0"
                    onClick={onToggleReveal}
                  >
                    {isRevealed ? (
                      <EyeOff className="h-3.5 w-3.5" />
                    ) : (
                      <Eye className="h-3.5 w-3.5" />
                    )}
                  </Button>
                </TooltipTrigger>
                <TooltipContent>
                  {isRevealed ? '隐藏值' : '显示值'}
                </TooltipContent>
              </Tooltip>
            </TooltipProvider>
          )}
        </div>
      </TableCell>

      {/* 类型标签 */}
      <TableCell className="py-2.5">
        {envVar.isSensitive ? (
          <Badge
            variant="outline"
            className="text-xs text-yellow-600 dark:text-yellow-400 border-yellow-500/30"
          >
            敏感
          </Badge>
        ) : (
          <Badge variant="outline" className="text-xs">
            普通
          </Badge>
        )}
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
        toast.success('部署成功', {
          description: result.message || '项目已成功部署',
        });
      } else {
        toast.error('部署失败', {
          description: result.message || '部署过程中发生错误',
        });
      }
    } catch (err) {
      toast.error('部署失败', {
        description:
          err instanceof Error ? err.message : '未知错误',
      });
    }
  }, [projectId, deployMutation]);

  /** 停止项目 */
  const handleStop = useCallback(async () => {
    try {
      const result = await stopMutation.mutateAsync(projectId);
      if (result.success) {
        toast.success('停止成功', {
          description: result.message || '项目已成功停止',
        });
      } else {
        toast.error('停止失败', {
          description: result.message || '停止过程中发生错误',
        });
      }
    } catch (err) {
      toast.error('停止失败', {
        description:
          err instanceof Error ? err.message : '未知错误',
      });
    }
  }, [projectId, stopMutation]);

  /** 重启项目 */
  const handleRestart = useCallback(async () => {
    try {
      const result = await restartMutation.mutateAsync(projectId);
      if (result.success) {
        toast.success('重启成功', {
          description: result.message || '项目已成功重启',
        });
      } else {
        toast.error('重启失败', {
          description: result.message || '重启过程中发生错误',
        });
      }
    } catch (err) {
      toast.error('重启失败', {
        description:
          err instanceof Error ? err.message : '未知错误',
      });
    }
  }, [projectId, restartMutation]);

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
        <h3 className="text-lg font-medium mb-1">加载失败</h3>
        <p className="text-sm text-muted-foreground">
          {error instanceof Error
            ? error.message
            : '获取项目详情时发生错误'}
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
            <span className="hidden sm:inline">编辑器</span>
          </TabsTrigger>
          <TabsTrigger value="services" className="gap-1.5">
            <Layers className="h-3.5 w-3.5" />
            <span className="hidden sm:inline">服务</span>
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
            <span className="hidden sm:inline">环境变量</span>
          </TabsTrigger>
          <TabsTrigger value="versions" className="gap-1.5">
            <History className="h-3.5 w-3.5" />
            <span className="hidden sm:inline">版本</span>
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
