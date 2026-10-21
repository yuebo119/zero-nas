'use client';

// ComposeVersionHistory 组件
// 版本历史列表，显示版本号、创建时间（相对时间）、{t('composeVersions.colSummary')}
// 最新版本标记"最新" Badge，非最新版本提供回滚按钮
// 回滚操作通过确认对话框确认后执行，成功/失败显示 toast 通知
// Requirements: 8.2, 8.3

import { useState, useCallback, memo } from 'react';
import { useTranslations } from 'next-intl';
import { motion, AnimatePresence } from 'framer-motion';
import {
  History,
  RotateCcw,
  Loader2,
  Clock,
  AlertCircle,
  AlertTriangle,
  CheckCircle2,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Skeleton } from '@/components/ui/skeleton';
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
import { toast } from 'sonner';
import { cn } from '@/lib/utils';
import { formatRelativeTime } from '@/lib/utils';
import {
  useComposeVersions,
  useRollbackComposeVersion,
} from '@/hooks/useCompose';
import type { ComposeVersion } from '@/types/compose';

// ============================================
// 常量定义
// ============================================

/** 淡入动画配置 */
const FADE_IN = {
  initial: { opacity: 0, y: 6 },
  animate: { opacity: 1, y: 0 },
  transition: { duration: 0.2 },
} as const;

/** 行动画配置 */
const ROW_ANIMATION = {
  initial: { opacity: 0, x: -8 },
  animate: { opacity: 1, x: 0 },
  exit: { opacity: 0, x: 8 },
  transition: { duration: 0.15, ease: 'easeOut' },
} as const;

// ============================================
// 子组件：加载骨架屏
// ============================================

/** 版本历史加载中的骨架屏 */
const VersionHistorySkeleton = memo(function VersionHistorySkeleton() {
  return (
    <div className="space-y-3">
      {/* 表头骨架 */}
      <div className="flex items-center gap-4 px-4 py-2">
        <Skeleton className="h-4 w-16" />
        <Skeleton className="h-4 w-32" />
        <Skeleton className="h-4 w-48 flex-1" />
        <Skeleton className="h-4 w-16" />
      </div>
      {/* 行骨架 */}
      {[1, 2, 3, 4, 5].map((i) => (
        <div key={i} className="flex items-center gap-4 px-4 py-3">
          <Skeleton className="h-5 w-14" />
          <Skeleton className="h-5 w-28" />
          <Skeleton className="h-5 w-40 flex-1" />
          <Skeleton className="h-8 w-16" />
        </div>
      ))}
    </div>
  );
});

// ============================================
// 子组件：空状态
// ============================================

/** 无版本历史时的空状态提示 */
const EmptyState = memo(function EmptyState() {
  const t = useTranslations('docker');

  return (
    <motion.div
      {...FADE_IN}
      className="flex flex-col items-center justify-center py-16 text-center"
    >
      <div className="rounded-full bg-muted p-4 mb-4">
        <History className="h-8 w-8 text-muted-foreground" />
      </div>
      <h3 className="text-sm font-medium mb-1">{t('composeVersions.empty')}</h3>
      <p className="text-xs text-muted-foreground max-w-sm">
        {t('composeVersions.emptyHint')}
      </p>
    </motion.div>
  );
});

// ============================================
// 子组件：版本历史行
// ============================================

interface VersionRowProps {
  /** 版本数据 */
  version: ComposeVersion;
  /** 是否为最新版本 */
  isLatest: boolean;
  /** 是否为当前正在回滚的目标版本 */
  isRollingBack: boolean;
  /** 是否有任何回滚操作正在进行（用于禁用其他行的按钮） */
  isAnyRollingBack: boolean;
  /** 回滚按钮点击回调 */
  onRollback: (version: ComposeVersion) => void;
  /** 动画延迟索引 */
  index: number;
}

/** 版本历史列表中的单行 */
const VersionRow = memo(function VersionRow({
  version,
  isLatest,
  isRollingBack,
  isAnyRollingBack,
  onRollback,
  index,
}: VersionRowProps) {
  const t = useTranslations('docker');
  return (
    <motion.tr
      initial={ROW_ANIMATION.initial}
      animate={ROW_ANIMATION.animate}
      transition={{
        ...ROW_ANIMATION.transition,
        delay: index * 0.03,
      }}
      className={cn(
        'hover:bg-muted/30 transition-colors border-b last:border-b-0',
        isRollingBack && 'bg-yellow-50/50 dark:bg-yellow-950/20',
      )}
    >
      {/* 版本号 */}
      <TableCell className="py-3">
        <div className="flex items-center gap-2">
          <span className="font-mono text-sm font-medium">
            v{version.versionNumber}
          </span>
          {isLatest && (
            <Badge
              variant="outline"
              className="text-xs text-green-600 dark:text-green-400 border-green-500/30 gap-1"
            >
              <CheckCircle2 className="h-3 w-3" />
              最新
            </Badge>
          )}
        </div>
      </TableCell>

      {/* 创建时间 */}
      <TableCell className="py-3">
        <div className="flex items-center gap-1.5">
          <Clock className="h-3.5 w-3.5 text-muted-foreground shrink-0" />
          <span className="text-sm text-muted-foreground">
            {formatRelativeTime(version.createdAt)}
          </span>
        </div>
      </TableCell>

      {/* {t('composeVersions.colSummary')} */}
      <TableCell className="py-3">
        <span className="text-sm text-muted-foreground line-clamp-1">
          {version.changeSummary || t('composeVersions.noSummary')}
        </span>
      </TableCell>

      {/* 操作 */}
      <TableCell className="py-3 text-right">
        {!isLatest && (
          <TooltipProvider delayDuration={300}>
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => onRollback(version)}
                  disabled={isAnyRollingBack}
                  className={cn(
                    'gap-1.5 h-8 text-xs',
                    isRollingBack &&
                      'border-yellow-500/50 text-yellow-600 dark:text-yellow-400',
                  )}
                >
                  {isRollingBack ? (
                    <Loader2 className="h-3.5 w-3.5 animate-spin" />
                  ) : (
                    <RotateCcw className="h-3.5 w-3.5" />
                  )}
                  {isRollingBack ? t('composeVersions.rollingBack') : t('composeVersions.rollback')}
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                回滚到 v{version.versionNumber} 版本
              </TooltipContent>
            </Tooltip>
          </TooltipProvider>
        )}
      </TableCell>
    </motion.tr>
  );
});

// ============================================
// 子组件：回滚确认对话框
// ============================================

interface RollbackConfirmDialogProps {
  /** 目标版本（null 时对话框关闭） */
  targetVersion: ComposeVersion | null;
  /** 是否正在执行回滚 */
  isRollingBack: boolean;
  /** 确认回滚回调 */
  onConfirm: () => void;
  /** 取消回滚回调 */
  onCancel: () => void;
}

/** 回滚确认对话框 */
const RollbackConfirmDialog = memo(function RollbackConfirmDialog({
  targetVersion,
  isRollingBack,
  onConfirm,
  onCancel,
}: RollbackConfirmDialogProps) {
  const t = useTranslations('docker');
  return (
    <AlertDialog
      open={targetVersion !== null}
      onOpenChange={(open) => {
        if (!open && !isRollingBack) onCancel();
      }}
    >
      <AlertDialogContent>
        <AlertDialogHeader>
          <AlertDialogTitle className="flex items-center gap-2">
            <AlertTriangle className="h-5 w-5 text-yellow-500" />
            确认回滚版本
          </AlertDialogTitle>
          <AlertDialogDescription asChild>
            <div className="space-y-3">
              <p>
                确定要将项目回滚到{' '}
                <span className="font-mono font-semibold text-foreground">
                  v{targetVersion?.versionNumber}
                </span>{' '}
                版本吗？
              </p>
              <div className="rounded-md bg-yellow-50 dark:bg-yellow-950/30 border border-yellow-200 dark:border-yellow-800 p-3 space-y-1.5">
                <p className="text-xs font-medium text-yellow-800 dark:text-yellow-300">
                  ⚠️ 注意事项
                </p>
                <ul className="text-xs text-yellow-700 dark:text-yellow-400 space-y-1 list-disc list-inside">
                  <li>{t('composeVersions.rollbackWarn1')}</li>
                  <li>{t('composeVersions.rollbackWarn2')}</li>
                  <li>{t('composeVersions.rollbackWarn3')}</li>
                </ul>
              </div>
              {targetVersion?.changeSummary && (
                <p className="text-xs text-muted-foreground">
                  目标版本摘要：{targetVersion.changeSummary}
                </p>
              )}
            </div>
          </AlertDialogDescription>
        </AlertDialogHeader>
        <AlertDialogFooter>
          <AlertDialogCancel onClick={onCancel} disabled={isRollingBack}>
            取消
          </AlertDialogCancel>
          <AlertDialogAction
            onClick={onConfirm}
            disabled={isRollingBack}
            className="bg-yellow-600 text-white hover:bg-yellow-700 dark:bg-yellow-600 dark:hover:bg-yellow-700 gap-1.5"
          >
            {isRollingBack ? (
              <>
                <Loader2 className="h-4 w-4 animate-spin" />
                t('composeVersions.rollingBack')
              </>
            ) : (
              <>
                <RotateCcw className="h-4 w-4" />
                确认回滚
              </>
            )}
          </AlertDialogAction>
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
  );
});

// ============================================
// 主组件 Props 接口
// ============================================

export interface ComposeVersionHistoryProps {
  /** 项目 ID */
  projectId: string;
  /** 当前版本号（用于标记最新版本，可选） */
  currentVersion?: number;
  /** 自定义类名 */
  className?: string;
}

// ============================================
// 主组件：ComposeVersionHistory
// ============================================

/**
 * Compose 版本历史组件
 *
 * 功能：
 * - 版本历史列表（版本号、创建时间（相对时间）、{t('composeVersions.colSummary')}）
 * - 最新版本标记"最新" Badge
 * - 非最新版本提供"回滚"按钮
 * - 点击回滚按钮打开确认对话框，显示目标版本号和警告信息
 * - 确认后调用 useRollbackComposeVersion mutation 执行回滚
 * - t('composeVersions.rollbackSuccess')/失败显示 toast 通知
 * - 回滚过程中显示 loading 状态，禁用其他回滚按钮
 * - 空状态提示（无版本历史时显示引导信息）
 * - 加载中显示骨架屏
 * - Framer Motion 行入场动画
 *
 * Requirements: 8.2, 8.3
 */
export function ComposeVersionHistory({
  projectId,
  currentVersion,
  className,
}: ComposeVersionHistoryProps) {
  const t = useTranslations('docker');
  // ---- 数据获取 ----
  const {
    data: versions,
    isLoading,
    isError,
  } = useComposeVersions(projectId);

  // ---- Mutation ----
  const rollbackMutation = useRollbackComposeVersion();

  // ---- 回滚确认对话框状态 ----
  const [rollbackTarget, setRollbackTarget] = useState<ComposeVersion | null>(
    null,
  );

  // ---- 正在回滚的版本 ID（用于行级 loading 状态） ----
  const [rollingBackVersionId, setRollingBackVersionId] = useState<
    string | null
  >(null);

  // ---- 回滚操作回调 ----

  /** 点击回滚按钮，打开确认对话框 */
  const handleRollbackRequest = useCallback((version: ComposeVersion) => {
    setRollbackTarget(version);
  }, []);

  /** 确认回滚 */
  const handleRollbackConfirm = useCallback(async () => {
    if (!rollbackTarget) return;

    const targetVersion = rollbackTarget;
    setRollingBackVersionId(targetVersion.id);

    try {
      const result = await rollbackMutation.mutateAsync({
        projectId,
        versionId: targetVersion.id,
      });

      if (result.success) {
        toast.success(t('composeVersions.rollbackSuccess'), {
          description: t('composeVersions.rollbackSuccessDesc', { version: targetVersion.versionNumber }),
        });
      } else {
        toast.error(t('composeVersions.rollbackFailed'), {
          description: result.message || t('composeVersions.rollbackFailedDesc'),
        });
      }
    } catch (err) {
      toast.error(t('composeVersions.rollbackFailed'), {
        description: err instanceof Error ? err.message : t('composeVersions.rollbackUnknownError'),
      });
    } finally {
      setRollbackTarget(null);
      setRollingBackVersionId(null);
    }
  }, [rollbackTarget, projectId, rollbackMutation, t]);

  /** 取消回滚 */
  const handleRollbackCancel = useCallback(() => {
    if (!rollbackMutation.isPending) {
      setRollbackTarget(null);
    }
  }, [rollbackMutation.isPending]);

  // ---- 渲染：加载状态 ----
  if (isLoading) {
    return (
      <div className={cn('space-y-4', className)}>
        <VersionHistorySkeleton />
      </div>
    );
  }

  // ---- 渲染：错误状态 ----
  if (isError) {
    return (
      <div
        className={cn(
          'flex items-center gap-2 p-6 text-destructive',
          className,
        )}
      >
        <AlertCircle className="h-4 w-4 shrink-0" />
        <span className="text-sm">{t('composeVersions.loadFailed')}</span>
      </div>
    );
  }

  // ---- 渲染：空状态 ----
  if (!versions || versions.length === 0) {
    return (
      <div className={cn(className)}>
        <EmptyState />
      </div>
    );
  }

  // ---- 渲染：版本历史列表 ----
  return (
    <div className={cn('space-y-4', className)}>
      {/* 统计信息 */}
      <div className="flex items-center justify-between">
        <div className="flex items-center gap-3 text-sm text-muted-foreground">
          <span>
            共{' '}
            <span className="font-medium text-foreground">
              {versions.length}
            </span>{' '}
            个版本
          </span>
          {currentVersion !== undefined && (
            <Badge variant="outline" className="text-xs gap-1">
              <History className="h-3 w-3" />
              当前 v{currentVersion}
            </Badge>
          )}
        </div>
      </div>

      {/* 版本历史表格 */}
      <motion.div {...FADE_IN}>
        <div className="rounded-md border">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead className="w-[120px]">{t('composeVersions.colVersion')}</TableHead>
                <TableHead className="w-[180px]">{t('composeVersions.colTime')}</TableHead>
                <TableHead>{t('composeVersions.colSummary')}</TableHead>
                <TableHead className="w-[100px] text-right">{t('composeVersions.colActions')}</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              <AnimatePresence initial={true}>
                {versions.map((version, index) => (
                  <VersionRow
                    key={version.id}
                    version={version}
                    isLatest={index === 0}
                    isRollingBack={rollingBackVersionId === version.id}
                    isAnyRollingBack={rollingBackVersionId !== null}
                    onRollback={handleRollbackRequest}
                    index={index}
                  />
                ))}
              </AnimatePresence>
            </TableBody>
          </Table>
        </div>
      </motion.div>

      {/* 底部提示 */}
      <p className="text-xs text-muted-foreground px-1">
        💡 每次部署都会自动保存版本记录，最多保留 20 个历史版本。回滚操作将使用目标版本的配置重新部署项目。
      </p>

      {/* 回滚确认对话框 */}
      <RollbackConfirmDialog
        targetVersion={rollbackTarget}
        isRollingBack={rollbackMutation.isPending}
        onConfirm={handleRollbackConfirm}
        onCancel={handleRollbackCancel}
      />
    </div>
  );
}
