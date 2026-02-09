'use client';

/**
 * 版本比较对话框组件
 * 
 * 用于选择两个版本进行比较，并显示比较结果。
 * 
 * 特性：
 * - 选择两个版本进行比较
 * - 显示新增/删除/修改的文件列表
 * - 显示大小变化统计
 * - 支持文件列表搜索和筛选
 * 
 * Feature: backup-restore-enhancement
 * 需求: 5.5
 * **Validates: Requirements 5.5**
 */

import { useState, useMemo } from 'react';
import { motion, AnimatePresence } from 'framer-motion';
import {
  GitCompare,
  Plus,
  Minus,
  Edit,
  ArrowRight,
  Search,
  Loader2,
  AlertCircle,
  CheckCircle2,
} from 'lucide-react';
import { useTranslations } from 'next-intl';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Input } from '@/components/ui/input';
import { ScrollArea } from '@/components/ui/scroll-area';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { cn } from '@/lib/utils';
import { formatDate, formatStorageSize } from '@/lib/utils';
import type { BackupVersion, VersionComparison } from '@/types/backup';

/**
 * VersionCompareDialog 组件 Props
 */
export interface VersionCompareDialogProps {
  /** 对话框是否打开 */
  open: boolean;
  /** 打开状态变化回调 */
  onOpenChange: (open: boolean) => void;
  /** 可用的版本列表 */
  versions: BackupVersion[];
  /** 比较回调（返回比较结果） */
  onCompare: (versionId1: string, versionId2: string) => Promise<VersionComparison>;
  /** 预选的版本 ID（可选） */
  preselectedVersionIds?: [string, string];
}

/**
 * 文件变更类型
 */
type ChangeType = 'added' | 'removed' | 'modified' | 'all';

/**
 * 文件列表项组件 Props
 */
interface FileListItemProps {
  /** 文件路径 */
  path: string;
  /** 变更类型 */
  type: 'added' | 'removed' | 'modified';
  /** 索引（用于动画） */
  index: number;
}

/**
 * 格式化日期时间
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
 * 获取变更类型配置
 */
function getChangeTypeConfig(type: 'added' | 'removed' | 'modified') {
  switch (type) {
    case 'added':
      return {
        icon: Plus,
        color: 'text-green-600',
        bgColor: 'bg-green-100 dark:bg-green-900/30',
        labelKey: 'versionCompare.added',
      };
    case 'removed':
      return {
        icon: Minus,
        color: 'text-red-600',
        bgColor: 'bg-red-100 dark:bg-red-900/30',
        labelKey: 'versionCompare.removed',
      };
    case 'modified':
      return {
        icon: Edit,
        color: 'text-blue-600',
        bgColor: 'bg-blue-100 dark:bg-blue-900/30',
        labelKey: 'versionCompare.modified',
      };
  }
}

/**
 * 文件列表项动画变体
 */
const itemVariants = {
  hidden: { opacity: 0, x: -10 },
  visible: (i: number) => ({
    opacity: 1,
    x: 0,
    transition: {
      delay: i * 0.02,
      duration: 0.2,
    },
  }),
};

/**
 * 文件列表项组件
 */
function FileListItem({ path, type, index }: FileListItemProps) {
  const config = getChangeTypeConfig(type);
  const Icon = config.icon;

  return (
    <motion.div
      custom={index}
      variants={itemVariants}
      initial="hidden"
      animate="visible"
      className={cn(
        'flex items-center gap-2 px-3 py-2 rounded-md text-sm',
        config.bgColor
      )}
    >
      <Icon className={cn('h-4 w-4 flex-shrink-0', config.color)} />
      <span className="font-mono text-xs truncate flex-1" title={path}>
        {path}
      </span>
    </motion.div>
  );
}

/**
 * 空状态组件
 */
function EmptyFileList({ type }: { type: string }) {
  const t = useTranslations('backup');
  return (
    <div className="flex flex-col items-center justify-center py-8 text-muted-foreground">
      <CheckCircle2 className="h-8 w-8 mb-2 opacity-50" />
      <p className="text-sm">{t('versionCompare.noChanges', { type })}</p>
    </div>
  );
}

/**
 * 版本选择器组件
 */
function VersionSelector({
  label,
  value,
  onChange,
  versions,
  excludeId,
}: {
  label: string;
  value: string;
  onChange: (value: string) => void;
  versions: BackupVersion[];
  excludeId?: string;
}) {
  const availableVersions = versions.filter((v) => v.id !== excludeId);

  return (
    <div className="space-y-2">
      <label className="text-sm font-medium">{label}</label>
      <Select value={value} onValueChange={onChange}>
        <SelectTrigger>
          <SelectValue placeholder={label} />
        </SelectTrigger>
        <SelectContent>
          {availableVersions.map((version) => (
            <SelectItem key={version.id} value={version.id}>
              <div className="flex items-center gap-2">
                <Badge variant="outline" className="font-mono">
                  v{version.versionNumber}
                </Badge>
                <span className="text-xs text-muted-foreground">
                  {formatDateTime(version.createdAt)}
                </span>
              </div>
            </SelectItem>
          ))}
        </SelectContent>
      </Select>
    </div>
  );
}

/**
 * 比较结果统计卡片
 */
function ComparisonStats({ comparison }: { comparison: VersionComparison }) {
  const t = useTranslations('backup');
  const stats = [
    {
      label: t('versionCompare.addedFiles'),
      count: comparison.addedFiles.length,
      size: comparison.addedSize,
      color: 'text-green-600',
      bgColor: 'bg-green-100 dark:bg-green-900/30',
      icon: Plus,
    },
    {
      label: t('versionCompare.removedFiles'),
      count: comparison.removedFiles.length,
      size: comparison.removedSize,
      color: 'text-red-600',
      bgColor: 'bg-red-100 dark:bg-red-900/30',
      icon: Minus,
    },
    {
      label: t('versionCompare.modifiedFiles'),
      count: comparison.modifiedFiles.length,
      size: null,
      color: 'text-blue-600',
      bgColor: 'bg-blue-100 dark:bg-blue-900/30',
      icon: Edit,
    },
  ];

  return (
    <div className="grid grid-cols-3 gap-4">
      {stats.map((stat) => (
        <div
          key={stat.label}
          className={cn('p-4 rounded-lg', stat.bgColor)}
        >
          <div className="flex items-center gap-2 mb-2">
            <stat.icon className={cn('h-4 w-4', stat.color)} />
            <span className="text-sm font-medium">{stat.label}</span>
          </div>
          <p className={cn('text-2xl font-bold', stat.color)}>
            {stat.count}
          </p>
          {stat.size !== null && (
            <p className="text-xs text-muted-foreground mt-1">
              {formatStorageSize(stat.size)}
            </p>
          )}
        </div>
      ))}
    </div>
  );
}

/**
 * 版本比较对话框组件
 * 
 * 用于选择两个版本进行比较，显示文件差异。
 * 
 * 功能：
 * - 选择两个版本进行比较（需求 5.5）
 * - 显示新增/删除/修改的文件列表（需求 5.5）
 * - 显示大小变化统计
 * - 支持文件列表搜索
 */
export function VersionCompareDialog({
  open,
  onOpenChange,
  versions,
  onCompare,
  preselectedVersionIds,
}: VersionCompareDialogProps) {
  // 选中的版本 ID
  const [version1Id, setVersion1Id] = useState<string>(
    preselectedVersionIds?.[0] ?? ''
  );
  const [version2Id, setVersion2Id] = useState<string>(
    preselectedVersionIds?.[1] ?? ''
  );

  // 比较结果
  const [comparison, setComparison] = useState<VersionComparison | null>(null);
  const [isComparing, setIsComparing] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // 搜索和筛选
  const [searchQuery, setSearchQuery] = useState('');
  const [activeTab, setActiveTab] = useState<ChangeType>('all');
  
  // 翻译函数
  const t = useTranslations('backup');

  // 获取选中的版本信息
  const version1 = versions.find((v) => v.id === version1Id);
  const version2 = versions.find((v) => v.id === version2Id);

  // 执行比较
  const handleCompare = async () => {
    if (!version1Id || !version2Id) return;

    setIsComparing(true);
    setError(null);
    setComparison(null);

    try {
      const result = await onCompare(version1Id, version2Id);
      setComparison(result);
    } catch (err) {
      setError(err instanceof Error ? err.message : t('versionCompare.compareFailed'));
    } finally {
      setIsComparing(false);
    }
  };

  // 筛选文件列表
  const filteredFiles = useMemo(() => {
    if (!comparison) return { added: [], removed: [], modified: [] };

    const filterBySearch = (files: string[]) =>
      files.filter((f) =>
        f.toLowerCase().includes(searchQuery.toLowerCase())
      );

    return {
      added: filterBySearch(comparison.addedFiles),
      removed: filterBySearch(comparison.removedFiles),
      modified: filterBySearch(comparison.modifiedFiles),
    };
  }, [comparison, searchQuery]);

  // 获取当前标签页的文件列表
  const currentFiles = useMemo(() => {
    if (activeTab === 'all') {
      return [
        ...filteredFiles.added.map((f) => ({ path: f, type: 'added' as const })),
        ...filteredFiles.modified.map((f) => ({ path: f, type: 'modified' as const })),
        ...filteredFiles.removed.map((f) => ({ path: f, type: 'removed' as const })),
      ];
    }
    return filteredFiles[activeTab].map((f) => ({
      path: f,
      type: activeTab as 'added' | 'removed' | 'modified',
    }));
  }, [activeTab, filteredFiles]);

  // 重置状态
  const handleClose = () => {
    onOpenChange(false);
    // 延迟重置状态，避免关闭动画时看到状态变化
    setTimeout(() => {
      setComparison(null);
      setError(null);
      setSearchQuery('');
      setActiveTab('all');
    }, 200);
  };

  return (
    <Dialog open={open} onOpenChange={handleClose}>
      <DialogContent className="max-w-3xl max-h-[90vh] flex flex-col">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <GitCompare className="h-5 w-5" />
            {t('versionCompare.title')}
          </DialogTitle>
          <DialogDescription>
            {t('versionCompare.description')}
          </DialogDescription>
        </DialogHeader>

        <div className="flex-1 overflow-hidden flex flex-col gap-4">
          {/* 版本选择器 */}
          <div className="grid grid-cols-2 gap-4 items-end">
            <VersionSelector
              label={t('versionCompare.baseVersion')}
              value={version1Id}
              onChange={setVersion1Id}
              versions={versions}
              excludeId={version2Id}
            />
            <VersionSelector
              label={t('versionCompare.compareVersion')}
              value={version2Id}
              onChange={setVersion2Id}
              versions={versions}
              excludeId={version1Id}
            />
          </div>

          {/* 版本信息摘要 */}
          {version1 && version2 && (
            <div className="flex items-center justify-center gap-4 p-3 bg-muted rounded-lg">
              <div className="text-center">
                <Badge variant="outline" className="font-mono">
                  v{version1.versionNumber}
                </Badge>
                <p className="text-xs text-muted-foreground mt-1">
                  {formatDateTime(version1.createdAt)}
                </p>
              </div>
              <ArrowRight className="h-5 w-5 text-muted-foreground" />
              <div className="text-center">
                <Badge variant="outline" className="font-mono">
                  v{version2.versionNumber}
                </Badge>
                <p className="text-xs text-muted-foreground mt-1">
                  {formatDateTime(version2.createdAt)}
                </p>
              </div>
            </div>
          )}

          {/* 比较按钮 */}
          {!comparison && (
            <Button
              onClick={handleCompare}
              disabled={!version1Id || !version2Id || isComparing}
              className="w-full"
            >
              {isComparing ? (
                <>
                  <Loader2 className="h-4 w-4 mr-2 animate-spin" />
                  {t('versionCompare.comparing')}
                </>
              ) : (
                <>
                  <GitCompare className="h-4 w-4 mr-2" />
                  {t('versionCompare.startCompare')}
                </>
              )}
            </Button>
          )}

          {/* 错误提示 */}
          {error && (
            <div className="flex items-center gap-2 p-3 bg-red-50 dark:bg-red-900/20 border border-red-200 dark:border-red-800 rounded-lg">
              <AlertCircle className="h-4 w-4 text-red-600" />
              <p className="text-sm text-red-700 dark:text-red-400">{error}</p>
            </div>
          )}

          {/* 比较结果 */}
          {comparison && (
            <div className="flex-1 overflow-hidden flex flex-col gap-4">
              {/* 统计卡片 */}
              <ComparisonStats comparison={comparison} />

              {/* 搜索框 */}
              <div className="relative">
                <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
                <Input
                  placeholder={t('versionCompare.searchFiles')}
                  value={searchQuery}
                  onChange={(e) => setSearchQuery(e.target.value)}
                  className="pl-9"
                />
              </div>

              {/* 文件列表标签页 */}
              <Tabs
                value={activeTab}
                onValueChange={(v) => setActiveTab(v as ChangeType)}
                className="flex-1 flex flex-col overflow-hidden"
              >
                <TabsList className="grid grid-cols-4">
                  <TabsTrigger value="all" className="gap-1">
                    {t('versionCompare.all')}
                    <Badge variant="secondary" className="ml-1">
                      {filteredFiles.added.length +
                        filteredFiles.removed.length +
                        filteredFiles.modified.length}
                    </Badge>
                  </TabsTrigger>
                  <TabsTrigger value="added" className="gap-1">
                    <Plus className="h-3 w-3" />
                    {t('versionCompare.added')}
                    <Badge variant="secondary" className="ml-1">
                      {filteredFiles.added.length}
                    </Badge>
                  </TabsTrigger>
                  <TabsTrigger value="modified" className="gap-1">
                    <Edit className="h-3 w-3" />
                    {t('versionCompare.modified')}
                    <Badge variant="secondary" className="ml-1">
                      {filteredFiles.modified.length}
                    </Badge>
                  </TabsTrigger>
                  <TabsTrigger value="removed" className="gap-1">
                    <Minus className="h-3 w-3" />
                    {t('versionCompare.removed')}
                    <Badge variant="secondary" className="ml-1">
                      {filteredFiles.removed.length}
                    </Badge>
                  </TabsTrigger>
                </TabsList>

                <TabsContent value={activeTab} className="flex-1 mt-4">
                  <ScrollArea className="h-[200px]">
                    {currentFiles.length === 0 ? (
                      <EmptyFileList
                        type={
                          activeTab === 'all'
                            ? t('versionCompare.changeType')
                            : activeTab === 'added'
                            ? t('versionCompare.added')
                            : activeTab === 'removed'
                            ? t('versionCompare.removed')
                            : t('versionCompare.modified')
                        }
                      />
                    ) : (
                      <div className="space-y-2 pr-4">
                        <AnimatePresence mode="popLayout">
                          {currentFiles.map((file, index) => (
                            <FileListItem
                              key={`${file.type}-${file.path}`}
                              path={file.path}
                              type={file.type}
                              index={index}
                            />
                          ))}
                        </AnimatePresence>
                      </div>
                    )}
                  </ScrollArea>
                </TabsContent>
              </Tabs>

              {/* 重新比较按钮 */}
              <Button
                variant="outline"
                onClick={() => {
                  setComparison(null);
                  setSearchQuery('');
                  setActiveTab('all');
                }}
              >
                {t('versionCompare.reselect')}
              </Button>
            </div>
          )}
        </div>
      </DialogContent>
    </Dialog>
  );
}

export default VersionCompareDialog;
