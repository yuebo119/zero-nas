'use client';

// Compose 项目列表组件
// 显示所有 Compose 项目的状态概览，支持搜索过滤、展开服务详情和生命周期操作
// Requirements: 10.1, 10.2, 10.3, 10.4

import { useState, useMemo, useCallback, useEffect } from 'react';
import { useTranslations } from 'next-intl';
import { motion, AnimatePresence } from 'framer-motion';
import {
  Search,
  Play,
  Square,
  RotateCcw,
  Trash2,
  ChevronDown,
  ChevronRight,
  Loader2,
  Container,
  Layers,
  Clock,
  AlertCircle,
  MoreHorizontal,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Input } from '@/components/ui/input';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import {
  AlertDialog,
  AlertDialogAction,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from '@/components/ui/alert-dialog';
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
  DropdownMenuSeparator,
} from '@/components/ui/dropdown-menu';
import { Skeleton } from '@/components/ui/skeleton';
import { Pagination } from '@/components/common';
import { toast } from 'sonner';
import { cn } from '@/lib/utils';
import { formatRelativeTime } from '@/lib/utils';
import {
  useComposeProjects,
  useComposeServices,
  useDeployComposeProject,
  useStopComposeProject,
  useRestartComposeProject,
  useDeleteComposeProject,
} from '@/hooks/useCompose';
import { useComposeStore } from '@/stores/useComposeStore';
import type { ComposeProject, ComposeProjectStatus, ComposeService } from '@/types/compose';

// ============================================
// 常量定义
// ============================================

/** 展开/折叠动画配置 */
const EXPAND_ANIMATION = {
  initial: { height: 0, opacity: 0 },
  animate: { height: 'auto', opacity: 1 },
  exit: { height: 0, opacity: 0 },
  transition: { duration: 0.25, ease: 'easeInOut' },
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
      return { label: t('composeStatus.running'), className: 'bg-green-500 hover:bg-green-500/80 text-white' };
    case 'stopped':
      return { label: t('composeStatus.stopped'), className: 'bg-gray-500 hover:bg-gray-500/80 text-white' };
    case 'partial':
      return { label: t('composeStatus.partial'), className: 'bg-yellow-500 hover:bg-yellow-500/80 text-white' };
    case 'error':
      return { label: t('composeStatus.error'), className: 'bg-red-500 hover:bg-red-500/80 text-white' };
    default:
      return { label: t('composeStatus.unknown'), className: '' };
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
      return { label: t('composeStatus.running'), className: 'bg-green-500/15 text-green-700 dark:text-green-400 border-green-500/20' };
    case 'stopped':
      return { label: t('composeStatus.stopped'), className: 'bg-gray-500/15 text-gray-700 dark:text-gray-400 border-gray-500/20' };
    case 'error':
      return { label: t('composeStatus.error'), className: 'bg-red-500/15 text-red-700 dark:text-red-400 border-red-500/20' };
    default:
      return { label: t('composeStatus.unknown'), className: '' };
  }
}

/**
 * 格式化内存使用量
 */
function formatMemory(bytes: number | null): string {
  if (bytes === null || bytes === 0) return '-';
  const mb = bytes / (1024 * 1024);
  if (mb < 1024) return `${mb.toFixed(1)} MB`;
  return `${(mb / 1024).toFixed(2)} GB`;
}

// ============================================
// 子组件：项目状态徽章
// ============================================

/** 项目状态徽章 */
function ProjectStatusBadge({ status }: { status: ComposeProjectStatus }) {
  const t = useTranslations('docker');
  const config = getStatusBadgeConfig(status, t);
  return <Badge className={config.className}>{config.label}</Badge>;
}

// ============================================
// 子组件：服务详情展开面板
// ============================================

interface ServiceDetailPanelProps {
  /** 项目 ID */
  projectId: string;
}

/** 展开后显示的服务详情面板 */
function ServiceDetailPanel({ projectId }: ServiceDetailPanelProps) {
  const t = useTranslations('docker');
  const { data: services, isLoading, isError } = useComposeServices(projectId);

  if (isLoading) {
    return (
      <div className="p-4 space-y-2">
        {[1, 2].map((i) => (
          <div key={i} className="flex items-center gap-4">
            <Skeleton className="h-4 w-24" />
            <Skeleton className="h-4 w-32" />
            <Skeleton className="h-4 w-16" />
            <Skeleton className="h-4 w-20" />
          </div>
        ))}
      </div>
    );
  }

  if (isError) {
    return (
      <div className="p-4 flex items-center gap-2 text-destructive">
        <AlertCircle className="h-4 w-4" />
        <span className="text-sm">{t('composeList.loadServicesFailed')}</span>
      </div>
    );
  }

  if (!services || services.length === 0) {
    return (
      <div className="p-4 text-sm text-muted-foreground">
        暂无服务信息
      </div>
    );
  }

  return (
    <div className="p-4">
      <Table>
        <TableHeader>
          <TableRow className="hover:bg-transparent">
            <TableHead className="h-8 text-xs">{t('composeDetail.colService')}</TableHead>
            <TableHead className="h-8 text-xs">{t('composeDetail.colImage')}</TableHead>
            <TableHead className="h-8 text-xs">{t('composeDetail.colStatus')}</TableHead>
            <TableHead className="h-8 text-xs">{t('composeDetail.colReplicas')}</TableHead>
            <TableHead className="h-8 text-xs">{t('composeDetail.colPorts')}</TableHead>
            <TableHead className="h-8 text-xs">CPU</TableHead>
            <TableHead className="h-8 text-xs">{t('composeDetail.colMemory')}</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {services.map((service) => {
            const statusConfig = getServiceStatusBadgeConfig(service.status, t);
            return (
              <TableRow key={service.name} className="hover:bg-muted/30">
                <TableCell className="py-2">
                  <div className="flex items-center gap-2">
                    <Container className="h-3.5 w-3.5 text-muted-foreground" />
                    <span className="font-medium text-sm">{service.name}</span>
                  </div>
                </TableCell>
                <TableCell className="py-2">
                  <span className="text-sm text-muted-foreground">{service.image}</span>
                </TableCell>
                <TableCell className="py-2">
                  <Badge variant="outline" className={cn('text-xs', statusConfig.className)}>
                    {statusConfig.label}
                  </Badge>
                </TableCell>
                <TableCell className="py-2">
                  <span className="text-sm">
                    {service.runningReplicas}/{service.replicas}
                  </span>
                </TableCell>
                <TableCell className="py-2">
                  <span className="text-sm text-muted-foreground">
                    {service.ports.length > 0 ? service.ports.join(', ') : '-'}
                  </span>
                </TableCell>
                <TableCell className="py-2">
                  <span className="text-sm text-muted-foreground">
                    {service.cpuPercent !== null ? `${service.cpuPercent.toFixed(1)}%` : '-'}
                  </span>
                </TableCell>
                <TableCell className="py-2">
                  <span className="text-sm text-muted-foreground">
                    {formatMemory(service.memoryUsage)}
                  </span>
                </TableCell>
              </TableRow>
            );
          })}
        </TableBody>
      </Table>
    </div>
  );
}

// ============================================
// 子组件：项目操作按钮
// ============================================

interface ProjectActionsProps {
  /** 项目数据 */
  project: ComposeProject;
  /** 部署操作回调 */
  onDeploy: (id: string) => void;
  /** 停止操作回调 */
  onStop: (id: string) => void;
  /** 重启操作回调 */
  onRestart: (id: string) => void;
  /** 删除操作回调（打开确认对话框） */
  onDelete: (project: ComposeProject) => void;
  /** 是否有操作正在进行中 */
  isOperating: boolean;
}

/** 项目操作按钮组 */
function ProjectActions({
  project,
  onDeploy,
  onStop,
  onRestart,
  onDelete,
  isOperating,
}: ProjectActionsProps) {
  const t = useTranslations('docker');
  const { status, id } = project;

  // 根据状态判断可用操作
  const canDeploy = status === 'stopped' || status === 'error';
  const canStop = status === 'running' || status === 'partial';
  const canRestart = status === 'running' || status === 'partial';
  const canDelete = status === 'stopped';

  return (
    <TooltipProvider delayDuration={300}>
      <div className="flex items-center justify-end gap-1">
        {/* 主要操作按钮：根据状态显示部署或停止 */}
        {canDeploy && (
          <Tooltip>
            <TooltipTrigger asChild>
              <Button
                variant="ghost"
                size="icon"
                className="h-8 w-8"
                onClick={() => onDeploy(id)}
                disabled={isOperating}
              >
                {isOperating ? (
                  <Loader2 className="h-4 w-4 animate-spin" />
                ) : (
                  <Play className="h-4 w-4 text-green-600" />
                )}
              </Button>
            </TooltipTrigger>
            <TooltipContent>{t('composeList.deploy')}</TooltipContent>
          </Tooltip>
        )}

        {canStop && (
          <Tooltip>
            <TooltipTrigger asChild>
              <Button
                variant="ghost"
                size="icon"
                className="h-8 w-8"
                onClick={() => onStop(id)}
                disabled={isOperating}
              >
                {isOperating ? (
                  <Loader2 className="h-4 w-4 animate-spin" />
                ) : (
                  <Square className="h-4 w-4 text-orange-600" />
                )}
              </Button>
            </TooltipTrigger>
            <TooltipContent>{t('composeList.stop')}</TooltipContent>
          </Tooltip>
        )}

        {/* 更多操作下拉菜单 */}
        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <Button
              variant="ghost"
              size="icon"
              className="h-8 w-8"
              disabled={isOperating}
            >
              <MoreHorizontal className="h-4 w-4" />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end">
            {canDeploy && (
              <DropdownMenuItem onClick={() => onDeploy(id)}>
                <Play className="h-4 w-4 mr-2 text-green-600" />
                部署
              </DropdownMenuItem>
            )}
            {canStop && (
              <DropdownMenuItem onClick={() => onStop(id)}>
                <Square className="h-4 w-4 mr-2 text-orange-600" />
                停止
              </DropdownMenuItem>
            )}
            {canRestart && (
              <DropdownMenuItem onClick={() => onRestart(id)}>
                <RotateCcw className="h-4 w-4 mr-2 text-blue-600" />
                重启
              </DropdownMenuItem>
            )}
            <DropdownMenuSeparator />
            <DropdownMenuItem
              onClick={() => onDelete(project)}
              disabled={!canDelete}
              className={cn(
                canDelete
                  ? 'text-destructive focus:text-destructive'
                  : 'text-muted-foreground cursor-not-allowed',
              )}
            >
              <Trash2 className="h-4 w-4 mr-2" />
              {canDelete ? '删除' : '删除（需先停止）'}
            </DropdownMenuItem>
          </DropdownMenuContent>
        </DropdownMenu>
      </div>
    </TooltipProvider>
  );
}

// ============================================
// 子组件：空状态
// ============================================

/** 无项目时的空状态提示 */
function EmptyState() {
  const t = useTranslations('docker');
  return (
    <motion.div
      initial={{ opacity: 0, y: 10 }}
      animate={{ opacity: 1, y: 0 }}
      transition={{ duration: 0.3 }}
      className="flex flex-col items-center justify-center py-16 text-center"
    >
      <div className="rounded-full bg-muted p-4 mb-4">
        <Layers className="h-8 w-8 text-muted-foreground" />
      </div>
      <h3 className="text-lg font-medium mb-2">{t('composeList.empty')}</h3>
      <p className="text-sm text-muted-foreground max-w-md">
        创建一个新的 Compose 项目或从模板库中选择一个应用模板开始部署。
      </p>
    </motion.div>
  );
}

/** 搜索无结果时的提示 */
function NoSearchResults({ keyword }: { keyword: string }) {
  return (
    <motion.div
      initial={{ opacity: 0 }}
      animate={{ opacity: 1 }}
      transition={{ duration: 0.2 }}
      className="flex flex-col items-center justify-center py-12 text-center"
    >
      <Search className="h-8 w-8 text-muted-foreground mb-3" />
      <p className="text-sm text-muted-foreground">
        未找到包含 &ldquo;<span className="font-medium text-foreground">{keyword}</span>&rdquo; 的项目
      </p>
    </motion.div>
  );
}

// ============================================
// 子组件：加载骨架屏
// ============================================

/** 列表加载中的骨架屏 */
function LoadingSkeleton() {
  return (
    <div className="space-y-3">
      {[1, 2, 3, 4].map((i) => (
        <div key={i} className="flex items-center gap-4 p-4 rounded-lg border">
          <Skeleton className="h-5 w-5" />
          <Skeleton className="h-5 w-40" />
          <Skeleton className="h-5 w-16" />
          <Skeleton className="h-5 w-12" />
          <Skeleton className="h-5 w-24" />
          <Skeleton className="h-5 w-24" />
          <div className="ml-auto flex gap-1">
            <Skeleton className="h-8 w-8" />
            <Skeleton className="h-8 w-8" />
          </div>
        </div>
      ))}
    </div>
  );
}

// ============================================
// 子组件：项目行
// ============================================

interface ProjectRowProps {
  /** 项目数据 */
  project: ComposeProject;
  /** 是否展开 */
  isExpanded: boolean;
  /** 切换展开/折叠 */
  onToggleExpand: () => void;
  /** 部署操作 */
  onDeploy: (id: string) => void;
  /** 停止操作 */
  onStop: (id: string) => void;
  /** 重启操作 */
  onRestart: (id: string) => void;
  /** 删除操作 */
  onDelete: (project: ComposeProject) => void;
  /** 是否有操作正在进行 */
  isOperating: boolean;
}

/** 单个项目行 */
function ProjectRow({
  project,
  isExpanded,
  onToggleExpand,
  onDeploy,
  onStop,
  onRestart,
  onDelete,
  isOperating,
}: ProjectRowProps) {
  const tc = useTranslations('common.actions');

  return (
    <>
      <TableRow
        className="cursor-pointer hover:bg-muted/50 transition-colors"
        onClick={onToggleExpand}
      >
        {/* 展开/折叠图标 + {t('composeList.projectName')} */}
        <TableCell>
          <div className="flex items-center gap-2">
            <Button
              variant="ghost"
              size="icon"
              className="h-6 w-6 shrink-0"
              aria-label={isExpanded ? tc('collapse') : tc('expand')}
              aria-expanded={isExpanded}
              onClick={(e) => {
                e.stopPropagation();
                onToggleExpand();
              }}
            >
              {isExpanded ? (
                <ChevronDown className="h-4 w-4" />
              ) : (
                <ChevronRight className="h-4 w-4" />
              )}
            </Button>
            <div className="min-w-0">
              <div className="font-medium truncate">{project.name}</div>
              {project.description && (
                <div className="text-xs text-muted-foreground truncate max-w-[200px]">
                  {project.description}
                </div>
              )}
            </div>
          </div>
        </TableCell>

        {/* 状态徽章 */}
        <TableCell>
          <ProjectStatusBadge status={project.status} />
        </TableCell>

        {/* 服务数量（运行中/总数） */}
        <TableCell>
          <div className="flex items-center gap-1.5">
            <Container className="h-3.5 w-3.5 text-muted-foreground" />
            <span className="text-sm">
              <span className={cn(
                'font-medium',
                project.runningServiceCount > 0 ? 'text-green-600 dark:text-green-400' : 'text-muted-foreground',
              )}>
                {project.runningServiceCount}
              </span>
              <span className="text-muted-foreground">/{project.serviceCount}</span>
            </span>
          </div>
        </TableCell>

        {/* 创建时间 */}
        <TableCell>
          <div className="flex items-center gap-1.5">
            <Clock className="h-3.5 w-3.5 text-muted-foreground" />
            <span className="text-sm text-muted-foreground">
              {formatRelativeTime(project.createdAt)}
            </span>
          </div>
        </TableCell>

        {/* 最后部署时间 */}
        <TableCell>
          <span className="text-sm text-muted-foreground">
            {project.lastDeployedAt
              ? formatRelativeTime(project.lastDeployedAt)
              : '从未部署'}
          </span>
        </TableCell>

        {/* 操作按钮 */}
        <TableCell className="text-right" onClick={(e) => e.stopPropagation()}>
          <ProjectActions
            project={project}
            onDeploy={onDeploy}
            onStop={onStop}
            onRestart={onRestart}
            onDelete={onDelete}
            isOperating={isOperating}
          />
        </TableCell>
      </TableRow>

      {/* 展开的服务详情面板 */}
      <AnimatePresence>
        {isExpanded && (
          <TableRow>
            <TableCell colSpan={7} className="p-0 border-b">
              <motion.div
                {...EXPAND_ANIMATION}
                className="overflow-hidden bg-muted/20"
              >
                <ServiceDetailPanel projectId={project.id} />
              </motion.div>
            </TableCell>
          </TableRow>
        )}
      </AnimatePresence>
    </>
  );
}

// ============================================
// 主组件：ComposeProjectList
// ============================================

/**
 * Compose 项目列表组件
 *
 * 功能：
 * - 显示所有 Compose 项目的列表（名称、状态、服务数量、时间）
 * - 支持按{t('composeList.projectName')}搜索过滤
 * - 点击项目行展开/折叠显示服务详情
 * - 操作按钮（部署、停止、重启、删除）
 * - 空状态引导提示
 * - 加载骨架屏
 * - 删除确认对话框
 * - 操作成功/失败 toast 通知
 *
 * Requirements: 10.1, 10.2, 10.3, 10.4
 */
export function ComposeProjectList() {
  const t = useTranslations('docker');
  // ---- 状态管理 ----
  const searchKeyword = useComposeStore((s) => s.searchKeyword);
  const setSearchKeyword = useComposeStore((s) => s.setSearchKeyword);

  // 展开的项目 ID 集合
  const [expandedIds, setExpandedIds] = useState<Set<string>>(new Set());

  // 删除确认对话框状态
  const [deleteDialog, setDeleteDialog] = useState<{
    open: boolean;
    project: ComposeProject | null;
  }>({ open: false, project: null });

  // 正在操作中的项目 ID 集合（用于显示 loading 状态）
  const [operatingIds, setOperatingIds] = useState<Set<string>>(new Set());

  // 当前页码
  const [page, setPage] = useState(1);

  // ---- 数据获取 ----
  const {
    data: projectsData,
    isLoading,
    isError,
    error,
  } = useComposeProjects(searchKeyword || undefined, page);

  const projects = useMemo(() => projectsData?.items ?? [], [projectsData]);

  // 搜索词变化时回到第一页
  useEffect(() => {
    setPage(1);
  }, [searchKeyword]);

  // ---- Mutations ----
  const deployMutation = useDeployComposeProject();
  const stopMutation = useStopComposeProject();
  const restartMutation = useRestartComposeProject();
  const deleteMutation = useDeleteComposeProject();

  // ---- 操作辅助函数 ----

  /** 标记项目为操作中 */
  const markOperating = useCallback((id: string) => {
    setOperatingIds((prev) => new Set(prev).add(id));
  }, []);

  /** 取消项目操作中标记 */
  const unmarkOperating = useCallback((id: string) => {
    setOperatingIds((prev) => {
      const next = new Set(prev);
      next.delete(id);
      return next;
    });
  }, []);

  // ---- 操作回调 ----

  /** 部署项目 */
  const handleDeploy = useCallback(
    async (id: string) => {
      markOperating(id);
      try {
        const result = await deployMutation.mutateAsync(id);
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
          description: err instanceof Error ? err.message : '未知错误',
        });
      } finally {
        unmarkOperating(id);
      }
    },
    [deployMutation, markOperating, unmarkOperating],
  );

  /** 停止项目 */
  const handleStop = useCallback(
    async (id: string) => {
      markOperating(id);
      try {
        const result = await stopMutation.mutateAsync(id);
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
          description: err instanceof Error ? err.message : '未知错误',
        });
      } finally {
        unmarkOperating(id);
      }
    },
    [stopMutation, markOperating, unmarkOperating],
  );

  /** 重启项目 */
  const handleRestart = useCallback(
    async (id: string) => {
      markOperating(id);
      try {
        const result = await restartMutation.mutateAsync(id);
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
          description: err instanceof Error ? err.message : '未知错误',
        });
      } finally {
        unmarkOperating(id);
      }
    },
    [restartMutation, markOperating, unmarkOperating],
  );

  /** 打开删除确认对话框 */
  const handleDeleteRequest = useCallback((project: ComposeProject) => {
    setDeleteDialog({ open: true, project });
  }, []);

  /** {t('composeList.confirmDelete')} */
  const handleDeleteConfirm = useCallback(async () => {
    const project = deleteDialog.project;
    if (!project) return;

    // 关闭对话框
    setDeleteDialog({ open: false, project: null });

    markOperating(project.id);
    try {
      const result = await deleteMutation.mutateAsync(project.id);
      if (result.success) {
        toast.success('删除成功', {
          description: `项目 "${project.name}" 已成功删除`,
        });
        // 如果删除的项目正在展开，移除展开状态
        setExpandedIds((prev) => {
          const next = new Set(prev);
          next.delete(project.id);
          return next;
        });
      } else {
        toast.error('删除失败', {
          description: result.message || '删除过程中发生错误',
        });
      }
    } catch (err) {
      toast.error('删除失败', {
        description: err instanceof Error ? err.message : '未知错误',
      });
    } finally {
      unmarkOperating(project.id);
    }
  }, [deleteDialog.project, deleteMutation, markOperating, unmarkOperating]);

  /** 切换项目展开/折叠 */
  const toggleExpand = useCallback((projectId: string) => {
    setExpandedIds((prev) => {
      const next = new Set(prev);
      if (next.has(projectId)) {
        next.delete(projectId);
      } else {
        next.add(projectId);
      }
      return next;
    });
  }, []);

  // ---- 搜索过滤（前端二次过滤，确保即时响应） ----
  const filteredProjects = useMemo(() => {
    if (!projects) return [];
    // 后端已通过 search 参数过滤，这里做前端即时过滤以提升体验
    if (!searchKeyword) return projects;
    const keyword = searchKeyword.toLowerCase();
    return projects.filter((p) =>
      p.name.toLowerCase().includes(keyword),
    );
  }, [projects, searchKeyword]);

  // ---- 渲染 ----

  // 加载状态
  if (isLoading) {
    return (
      <div className="space-y-4">
        {/* 搜索框骨架 */}
        <Skeleton className="h-10 w-full max-w-xs" />
        <LoadingSkeleton />
      </div>
    );
  }

  // 错误状态
  if (isError) {
    return (
      <div className="flex flex-col items-center justify-center py-12 text-center">
        <AlertCircle className="h-8 w-8 text-destructive mb-3" />
        <h3 className="text-lg font-medium mb-1">{t('composeList.loadFailed')}</h3>
        <p className="text-sm text-muted-foreground">
          {error instanceof Error ? error.message : '获取 Compose 项目列表时发生错误'}
        </p>
      </div>
    );
  }

  // 无项目（且无搜索关键词）
  const hasProjects = projects && projects.length > 0;
  const hasSearchKeyword = searchKeyword.trim().length > 0;

  if (!hasProjects && !hasSearchKeyword) {
    return <EmptyState />;
  }

  return (
    <div className="space-y-4">
      {/* 搜索工具栏 */}
      <div className="flex items-center gap-4">
        <div className="relative flex-1 max-w-sm">
          <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
          <Input
            placeholder="搜索 Compose 项目..."
            value={searchKeyword}
            onChange={(e) => setSearchKeyword(e.target.value)}
            className="pl-10"
          />
        </div>
        {hasSearchKeyword && (
          <motion.span
            initial={{ opacity: 0 }}
            animate={{ opacity: 1 }}
            className="text-sm text-muted-foreground"
          >
            找到 {filteredProjects.length} 个项目
          </motion.span>
        )}
      </div>

      {/* 搜索无结果 */}
      {hasSearchKeyword && filteredProjects.length === 0 ? (
        <NoSearchResults keyword={searchKeyword} />
      ) : (
        /* 项目列表表格 */
        <div className="rounded-md border">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead className="w-[280px]">{t('composeList.projectName')}</TableHead>
                <TableHead className="w-[100px]">{t('composeDetail.colStatus')}</TableHead>
                <TableHead className="w-[90px]">{t('composeList.colServices')}</TableHead>
                <TableHead className="w-[140px]">{t('composeList.colCreatedAt')}</TableHead>
                <TableHead className="w-[140px]">{t('composeList.colLastDeployed')}</TableHead>
                <TableHead className="w-[120px] text-right">{t('composeList.colActions2')}</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              <AnimatePresence>
                {filteredProjects.map((project) => (
                  <ProjectRow
                    key={project.id}
                    project={project}
                    isExpanded={expandedIds.has(project.id)}
                    onToggleExpand={() => toggleExpand(project.id)}
                    onDeploy={handleDeploy}
                    onStop={handleStop}
                    onRestart={handleRestart}
                    onDelete={handleDeleteRequest}
                    isOperating={operatingIds.has(project.id)}
                  />
                ))}
              </AnimatePresence>
            </TableBody>
          </Table>
        </div>
      )}

      {/* 分页 */}
      {projectsData && projectsData.pagination.totalPages > 1 && (
        <Pagination
          page={projectsData.pagination.page}
          totalPages={projectsData.pagination.totalPages}
          total={projectsData.pagination.total}
          onPageChange={setPage}
        />
      )}

      {/* 删除确认对话框 */}
      <AlertDialog
        open={deleteDialog.open}
        onOpenChange={(open) => {
          if (!open) {
            setDeleteDialog({ open: false, project: null });
          }
        }}
      >
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('composeList.confirmDelete')}</AlertDialogTitle>
            <AlertDialogDescription>
              {t('composeList.deleteDesc', { name: deleteDialog.project?.name ?? '' })}
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>{t('composeList.cancel')}</AlertDialogCancel>
            <AlertDialogAction
              onClick={handleDeleteConfirm}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
            >
              {t('composeList.deleteConfirm')}
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </div>
  );
}
