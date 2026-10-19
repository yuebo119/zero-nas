'use client';

/**
 * 备份版本管理器组件
 * 
 * 显示备份计划的所有版本列表，支持：
 * - 显示版本号、创建时间、大小、文件数量
 * - 高亮即将被清理的版本
 * - 支持删除版本
 * - 支持恢复版本
 * - 支持比较版本
 * 
 * Feature: backup-restore-enhancement
 * 需求: 5.1, 5.2, 5.6
 * **Validates: Requirements 5.1, 5.2, 5.6**
 */

import { useState, useMemo } from 'react';
import { motion, AnimatePresence } from 'framer-motion';
import {
  Layers,
  Calendar,
  HardDrive,
  FileText,
  Trash2,
  RotateCcw,
  GitCompare,
  AlertTriangle,
  Clock,
  Loader2,
  Archive,
  Plus,
  Minus,
  Edit,
  FolderTree,
} from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Checkbox } from '@/components/ui/checkbox';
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
import { ScrollArea } from '@/components/ui/scroll-area';
import { cn } from '@/lib/utils';
import { formatDate, formatStorageSize } from '@/lib/utils';
import { VersionFilesDialog } from './VersionFilesDialog';
import type { BackupVersion } from '@/types/backup';

/**
 * VersionManager 组件 Props
 */
export interface VersionManagerProps {
  /** 备份计划 ID */
  planId: string;
  /** 版本列表 */
  versions: BackupVersion[];
  /** 最大版本数（用于高亮即将清理的版本） */
  maxVersions: number;
  /** 恢复版本回调 */
  onRestore: (versionId: string) => void;
  /** 删除版本回调 */
  onDelete: (versionId: string) => void;
  /** 比较版本回调 */
  onCompare: (versionId1: string, versionId2: string) => void;
  /** 是否正在加载 */
  isLoading?: boolean;
  /** 自定义类名 */
  className?: string;
}

/**
 * 版本项组件 Props
 */
interface VersionItemProps {
  /** 版本数据 */
  version: BackupVersion;
  /** 是否即将被清理 */
  willBeCleanedUp: boolean;
  /** 是否被选中（用于比较） */
  isSelected: boolean;
  /** 选中状态变化回调 */
  onSelectChange: (selected: boolean) => void;
  /** 恢复回调 */
  onRestore: () => void;
  /** 删除回调 */
  onDelete: () => void;
  /** 查看文件回调 */
  onViewFiles: () => void;
  /** 是否可以选择（最多选择 2 个） */
  canSelect: boolean;
  /** 索引（用于动画） */
  index: number;
}

/**
 * 格式化日期时间为友好显示
 * 
 * @param dateStr - ISO 日期字符串
 * @returns 格式化后的日期字符串
 */
function formatDateTime(dateStr: string): string {
  try {
    return formatDate(dateStr, {
      year: 'numeric',
      month: 'short',
      day: 'numeric',
      hour: '2-digit',
      minute: '2-digit',
    });
  } catch {
    return '-';
  }
}

/**
 * 计算相对时间
 * 
 * @param dateStr - ISO 日期字符串
 * @returns 相对时间字符串
 */
function getRelativeTime(dateStr: string, t?: ReturnType<typeof useTranslations>): string {
  try {
    const date = new Date(dateStr);
    const now = new Date();
    const diffMs = now.getTime() - date.getTime();
    
    const minutes = Math.floor(diffMs / (1000 * 60));
    const hours = Math.floor(minutes / 60);
    const days = Math.floor(hours / 24);
    
    if (t) {
      if (days > 30) {
        const months = Math.floor(days / 30);
        return t('time.monthsAgo', { count: months });
      }
      if (days > 0) return t('time.daysAgo', { count: days });
      if (hours > 0) return t('time.hoursAgo', { count: hours });
      if (minutes > 0) return t('time.minutesAgo', { count: minutes });
      return t('time.justNow');
    }
    
    if (days > 30) {
      const months = Math.floor(days / 30);
      return `${months} 个月前`;
    }
    if (days > 0) return `${days} 天前`;
    if (hours > 0) return `${hours} 小时前`;
    if (minutes > 0) return `${minutes} 分钟前`;
    return '刚刚';
  } catch {
    return '-';
  }
}

/**
 * 版本项动画变体
 */
const itemVariants = {
  hidden: { opacity: 0, x: -20 },
  visible: (i: number) => ({
    opacity: 1,
    x: 0,
    transition: {
      delay: i * 0.05,
      duration: 0.3,
      ease: [0.4, 0, 0.2, 1] as const,
    },
  }),
  exit: {
    opacity: 0,
    x: 20,
    transition: { duration: 0.2 },
  },
};

/**
 * 版本项组件
 * 
 * 显示单个版本的详细信息
 */
function VersionItem({
  version,
  willBeCleanedUp,
  isSelected,
  onSelectChange,
  onRestore,
  onDelete,
  onViewFiles,
  canSelect,
  index,
}: VersionItemProps) {
  const [showDeleteConfirm, setShowDeleteConfirm] = useState(false);
  const t = useTranslations('backup');

  return (
    <>
      <motion.div
        custom={index}
        variants={itemVariants}
        initial="hidden"
        animate="visible"
        exit="exit"
        className={cn(
          'group relative p-4 rounded-lg border transition-all duration-200',
          'hover:shadow-md hover:border-primary/30',
          willBeCleanedUp
            ? 'border-yellow-300 bg-yellow-50/50 dark:border-yellow-700 dark:bg-yellow-900/20'
            : 'border-border bg-card',
          isSelected && 'ring-2 ring-primary border-primary'
        )}
      >
        {/* 即将清理标记 */}
        {willBeCleanedUp && (
          <div className="absolute -top-2 -right-2">
            <Tooltip>
              <TooltipTrigger asChild>
                <div className="bg-yellow-500 text-white p-1 rounded-full">
                  <AlertTriangle className="h-3 w-3" />
                </div>
              </TooltipTrigger>
              <TooltipContent>
                <p>{t('versionManager.cleanupTooltip')}</p>
              </TooltipContent>
            </Tooltip>
          </div>
        )}

        <div className="flex items-start gap-4">
          {/* 选择框（用于比较） */}
          <div className="pt-1">
            <Checkbox
              checked={isSelected}
              onCheckedChange={onSelectChange}
              disabled={!canSelect && !isSelected}
              aria-label={t('versionManager.selectForCompare', { version: version.versionNumber })}
            />
          </div>

          {/* 版本信息 */}
          <div className="flex-1 min-w-0">
            {/* 版本号和类型 */}
            <div className="flex items-center gap-2 mb-2">
              <Badge variant="outline" className="font-mono">
                v{version.versionNumber}
              </Badge>
              <Badge
                variant={version.isIncremental ? 'secondary' : 'default'}
                className={cn(
                  version.isIncremental
                    ? 'bg-blue-100 text-blue-700 dark:bg-blue-900/30 dark:text-blue-400'
                    : 'bg-green-100 text-green-700 dark:bg-green-900/30 dark:text-green-400'
                )}
              >
                {version.isIncremental ? t('versionManager.incremental') : t('versionManager.full')}
              </Badge>
              {willBeCleanedUp && (
                <Badge variant="outline" className="text-yellow-600 border-yellow-400">
                  {t('versionManager.willBeCleanedUp')}
                </Badge>
              )}
            </div>

            {/* 详细信息网格 */}
            <div className="grid grid-cols-2 md:grid-cols-4 gap-3 text-sm">
              {/* 创建时间 */}
              <div className="flex items-center gap-2 text-muted-foreground">
                <Calendar className="h-4 w-4 flex-shrink-0" />
                <div className="min-w-0">
                  <p className="truncate">{formatDateTime(version.createdAt)}</p>
                  <p className="text-xs opacity-70">{getRelativeTime(version.createdAt)}</p>
                </div>
              </div>

              {/* 大小 */}
              <div className="flex items-center gap-2 text-muted-foreground">
                <HardDrive className="h-4 w-4 flex-shrink-0" />
                <span>{formatStorageSize(version.size)}</span>
              </div>

              {/* 文件数量 */}
              <div className="flex items-center gap-2 text-muted-foreground">
                <FileText className="h-4 w-4 flex-shrink-0" />
                <span>{t('versionManager.files', { count: version.fileCount.toLocaleString() })}</span>
              </div>

              {/* 变更摘要 */}
              {version.changesSummary && (
                <div className="flex items-center gap-2 text-muted-foreground">
                  <div className="flex items-center gap-1">
                    {version.changesSummary.addedFiles > 0 && (
                      <span className="flex items-center text-green-600">
                        <Plus className="h-3 w-3" />
                        {version.changesSummary.addedFiles}
                      </span>
                    )}
                    {version.changesSummary.modifiedFiles > 0 && (
                      <span className="flex items-center text-blue-600 ml-1">
                        <Edit className="h-3 w-3" />
                        {version.changesSummary.modifiedFiles}
                      </span>
                    )}
                    {version.changesSummary.deletedFiles > 0 && (
                      <span className="flex items-center text-red-600 ml-1">
                        <Minus className="h-3 w-3" />
                        {version.changesSummary.deletedFiles}
                      </span>
                    )}
                  </div>
                </div>
              )}
            </div>
          </div>

          {/* 操作按钮 */}
          <div className="flex items-center gap-2 opacity-0 group-hover:opacity-100 transition-opacity">
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="icon"
                  onClick={onViewFiles}
                  className="h-8 w-8"
                >
                  <FolderTree className="h-4 w-4" />
                </Button>
              </TooltipTrigger>
              <TooltipContent>{t('versionManager.viewFiles')}</TooltipContent>
            </Tooltip>

            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="icon"
                  onClick={onRestore}
                  className="h-8 w-8"
                >
                  <RotateCcw className="h-4 w-4" />
                </Button>
              </TooltipTrigger>
              <TooltipContent>{t('versionManager.restoreVersion')}</TooltipContent>
            </Tooltip>

            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="icon"
                  onClick={() => setShowDeleteConfirm(true)}
                  className="h-8 w-8 text-destructive hover:text-destructive"
                >
                  <Trash2 className="h-4 w-4" />
                </Button>
              </TooltipTrigger>
              <TooltipContent>{t('versionManager.deleteVersion')}</TooltipContent>
            </Tooltip>
          </div>
        </div>
      </motion.div>

      {/* 删除确认对话框 */}
      <AlertDialog open={showDeleteConfirm} onOpenChange={setShowDeleteConfirm}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('versionManager.confirmDelete')}</AlertDialogTitle>
            <AlertDialogDescription>
              {t('versionManager.confirmDeleteDesc', { version: version.versionNumber })}
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>{t('actions.cancel')}</AlertDialogCancel>
            <AlertDialogAction
              onClick={() => {
                onDelete();
                setShowDeleteConfirm(false);
              }}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
            >
              {t('actions.delete')}
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}

/**
 * 空状态组件
 */
function EmptyState() {
  const t = useTranslations('backup');
  return (
    <div className="flex flex-col items-center justify-center py-12 text-muted-foreground">
      <Archive className="h-12 w-12 mb-4 opacity-50" />
      <p className="text-lg font-medium">{t('versionManager.noVersions')}</p>
      <p className="text-sm mt-1">{t('versionManager.noVersionsDesc')}</p>
    </div>
  );
}

/**
 * 加载状态组件
 */
function LoadingState() {
  const t = useTranslations('backup');
  return (
    <div className="flex items-center justify-center py-12">
      <Loader2 className="h-8 w-8 animate-spin text-muted-foreground" />
      <span className="ml-3 text-muted-foreground">{t('versionManager.loading')}</span>
    </div>
  );
}

/**
 * 处理版本列表数据
 * 
 * 按版本号倒序排列（最新的在前）
 * 
 * @param versions - 原始版本列表
 * @returns 排序后的版本列表
 */
export function processVersions(versions: BackupVersion[]): BackupVersion[] {
  return [...versions].sort((a, b) => b.versionNumber - a.versionNumber);
}

/**
 * 判断版本是否即将被清理
 * 
 * 属性 12：超限版本高亮标记
 * 当 versions.length > maxVersions 时，索引 >= maxVersions 的版本应被标记为即将清理
 * 
 * @param index - 版本在排序后列表中的索引
 * @param totalVersions - 版本总数
 * @param maxVersions - 最大版本数限制
 * @returns 是否即将被清理
 */
export function willVersionBeCleanedUp(
  index: number,
  totalVersions: number,
  maxVersions: number
): boolean {
  // 如果版本总数未超过限制，则不会清理任何版本
  if (totalVersions <= maxVersions) {
    return false;
  }
  // 索引 >= maxVersions 的版本将被清理
  return index >= maxVersions;
}

/**
 * 备份版本管理器组件
 * 
 * 显示备份计划的所有版本列表，支持版本管理操作。
 * 
 * 功能：
 * - 显示版本号、创建时间、大小、文件数量（需求 5.2）
 * - 高亮即将被清理的版本（需求 5.6）
 * - 支持删除版本（需求 5.4）
 * - 支持恢复版本（需求 5.3）
 * - 支持选择两个版本进行比较（需求 5.5）
 */
export function VersionManager({
  planId: _planId,
  versions,
  maxVersions,
  onRestore,
  onDelete,
  onCompare,
  isLoading = false,
  className,
}: VersionManagerProps) {
  const t = useTranslations('backup');
  // 选中的版本 ID（用于比较，最多 2 个）
  const [selectedVersionIds, setSelectedVersionIds] = useState<string[]>([]);
  // 正在浏览文件的版本
  const [filesVersion, setFilesVersion] = useState<BackupVersion | null>(null);

  // 处理版本列表：按版本号倒序排列
  const processedVersions = useMemo(() => processVersions(versions), [versions]);

  // 处理版本选择
  const handleSelectChange = (versionId: string, selected: boolean) => {
    if (selected) {
      // 最多选择 2 个版本
      if (selectedVersionIds.length < 2) {
        setSelectedVersionIds([...selectedVersionIds, versionId]);
      }
    } else {
      setSelectedVersionIds(selectedVersionIds.filter((id) => id !== versionId));
    }
  };

  // 执行版本比较
  const handleCompare = () => {
    if (selectedVersionIds.length === 2) {
      onCompare(selectedVersionIds[0], selectedVersionIds[1]);
    }
  };

  // 清除选择
  const handleClearSelection = () => {
    setSelectedVersionIds([]);
  };

  // 加载状态
  if (isLoading) {
    return (
      <div className={className}>
        <LoadingState />
      </div>
    );
  }

  // 空状态
  if (processedVersions.length === 0) {
    return (
      <div className={className}>
        <EmptyState />
      </div>
    );
  }

  return (
    <TooltipProvider>
      <div className={cn('space-y-4', className)}>
        {/* 标题和操作栏 */}
        <div className="flex items-center justify-between">
          <div className="flex items-center gap-2">
            <Layers className="h-5 w-5 text-muted-foreground" />
            <h3 className="text-lg font-medium">{t('versionManager.title')}</h3>
            <Badge variant="secondary" className="ml-2">
              {processedVersions.length} / {maxVersions}
            </Badge>
          </div>

          {/* 比较操作按钮 */}
          <div className="flex items-center gap-2">
            {selectedVersionIds.length > 0 && (
              <Button
                variant="ghost"
                size="sm"
                onClick={handleClearSelection}
              >
                {t('versionManager.clearSelection')}
              </Button>
            )}
            <Button
              variant="outline"
              size="sm"
              onClick={handleCompare}
              disabled={selectedVersionIds.length !== 2}
              className="gap-2"
            >
              <GitCompare className="h-4 w-4" />
              {t('versionManager.compareVersions')}
              {selectedVersionIds.length > 0 && (
                <Badge variant="secondary" className="ml-1">
                  {selectedVersionIds.length}/2
                </Badge>
              )}
            </Button>
          </div>
        </div>

        {/* 提示信息 */}
        {processedVersions.length > maxVersions && (
          <div className="flex items-center gap-2 p-3 bg-yellow-50 dark:bg-yellow-900/20 border border-yellow-200 dark:border-yellow-800 rounded-lg">
            <AlertTriangle className="h-4 w-4 text-yellow-600" />
            <p className="text-sm text-yellow-700 dark:text-yellow-400">
              {t('versionManager.cleanupWarning', { current: processedVersions.length, max: maxVersions })}
            </p>
          </div>
        )}

        {/* 版本列表 */}
        <ScrollArea className="h-[400px] pr-4">
          <AnimatePresence mode="popLayout">
            <div className="space-y-3">
              {processedVersions.map((version, index) => (
                <VersionItem
                  key={version.id}
                  version={version}
                  willBeCleanedUp={willVersionBeCleanedUp(
                    index,
                    processedVersions.length,
                    maxVersions
                  )}
                  isSelected={selectedVersionIds.includes(version.id)}
                  onSelectChange={(selected) =>
                    handleSelectChange(version.id, selected)
                  }
                  onRestore={() => onRestore(version.id)}
                  onDelete={() => onDelete(version.id)}
                  onViewFiles={() => setFilesVersion(version)}
                  canSelect={
                    selectedVersionIds.length < 2 ||
                    selectedVersionIds.includes(version.id)
                  }
                  index={index}
                />
              ))}
            </div>
          </AnimatePresence>
        </ScrollArea>

        {/* 底部统计 */}
        <div className="flex items-center justify-between pt-4 border-t text-sm text-muted-foreground">
          <div className="flex items-center gap-4">
            <span className="flex items-center gap-1">
              <HardDrive className="h-4 w-4" />
              {t('versionManager.totalSize', { size: formatStorageSize(
                processedVersions.reduce((sum, v) => sum + v.size, 0)
              ) })}
            </span>
            <span className="flex items-center gap-1">
              <FileText className="h-4 w-4" />
              {t('versionManager.totalFiles', { count: processedVersions
                .reduce((sum, v) => sum + v.fileCount, 0)
                .toLocaleString() })}
            </span>
          </div>
          <span className="flex items-center gap-1">
            <Clock className="h-4 w-4" />
            {t('versionManager.latestVersion', { time: processedVersions.length > 0
              ? getRelativeTime(processedVersions[0].createdAt, t)
              : '-' })}
          </span>
        </div>
      </div>

      {/* 版本文件浏览对话框（选中版本后才挂载，避免空闲查询） */}
      {filesVersion && (
        <VersionFilesDialog
          versionId={filesVersion.id}
          versionNumber={filesVersion.versionNumber}
          open
          onOpenChange={(open) => { if (!open) setFilesVersion(null); }}
        />
      )}
    </TooltipProvider>
  );
}

