'use client';

/**
 * 执行日志时间线组件
 * 
 * 以时间线形式显示备份/恢复操作的详细执行日志。
 * 
 * 特性：
 * - 时间线形式展示日志
 * - 支持按级别筛选（info/warning/error）
 * - 错误日志显示详细信息
 * - 支持导出日志为文本文件
 * - Framer Motion 动画效果
 * - 适配三种主题风格
 * 
 * Feature: backup-restore-enhancement
 * 需求: 4.2, 4.3, 4.4
 */

import { useState, useMemo, useCallback } from 'react';
import { motion, AnimatePresence } from 'framer-motion';
import {
  Info,
  AlertTriangle,
  XCircle,
  Download,
  Filter,
  ChevronDown,
  ChevronUp,
  Clock,
  Loader2,
  FileText,
  RefreshCw,
} from 'lucide-react';
import { useTranslations, useLocale } from 'next-intl';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuCheckboxItem,
  DropdownMenuTrigger,
  DropdownMenuSeparator,
  DropdownMenuLabel,
} from '@/components/ui/dropdown-menu';
import { ScrollArea } from '@/components/ui/scroll-area';
import { Skeleton } from '@/components/ui/skeleton';
import { Pagination } from '@/components/common';
import { cn } from '@/lib/utils';
import { useExecutionLogs, useExportExecutionLogs, useExecutionLogStats } from '@/hooks/useBackup';
import type { ExecutionLogEntry, ExecutionLogLevel } from '@/types/backup';

/**
 * ExecutionTimeline 组件 Props
 */
export interface ExecutionTimelineProps {
  /** 任务 ID */
  taskId: string;
  /** 任务类型 */
  taskType: 'backup' | 'restore';
  /** 自定义类名 */
  className?: string;
  /** 最大高度（默认 400px） */
  maxHeight?: number;
  /** 是否显示标题 */
  showHeader?: boolean;
  /** 是否自动刷新 */
  autoRefresh?: boolean;
  /** 刷新间隔（毫秒，默认 5000） */
  refreshInterval?: number;
}

/**
 * 日志级别配置
 */
interface LogLevelConfig {
  icon: React.ElementType;
  color: string;
  bgColor: string;
  borderColor: string;
  label: string;
}

/**
 * 获取日志级别配置
 * 
 * @param level - 日志级别
 * @returns 日志级别配置
 */
function getLogLevelConfig(level: ExecutionLogLevel): LogLevelConfig {
  switch (level) {
    case 'info':
      return {
        icon: Info,
        color: 'text-blue-500',
        bgColor: 'bg-blue-500/10',
        borderColor: 'border-blue-500/30',
        label: '', // 将在组件中使用翻译
      };
    case 'warning':
      return {
        icon: AlertTriangle,
        color: 'text-yellow-500',
        bgColor: 'bg-yellow-500/10',
        borderColor: 'border-yellow-500/30',
        label: '',
      };
    case 'error':
      return {
        icon: XCircle,
        color: 'text-red-500',
        bgColor: 'bg-red-500/10',
        borderColor: 'border-red-500/30',
        label: '',
      };
    default:
      return {
        icon: Info,
        color: 'text-gray-500',
        bgColor: 'bg-gray-500/10',
        borderColor: 'border-gray-500/30',
        label: level,
      };
  }
}

/**
 * 格式化时间戳
 * 
 * @param timestamp - ISO 8601 时间戳
 * @returns 格式化后的时间字符串
 */
export function formatLogTimestamp(timestamp: string, locale?: string): string {
  if (!timestamp || timestamp.trim() === '') {
    return timestamp;
  }
  
  try {
    const date = new Date(timestamp);
    // 检查日期是否有效
    if (isNaN(date.getTime())) {
      return timestamp;
    }
    return date.toLocaleString(locale, {
      month: '2-digit',
      day: '2-digit',
      hour: '2-digit',
      minute: '2-digit',
      second: '2-digit',
    });
  } catch {
    return timestamp;
  }
}

/**
 * 格式化详细时间戳（包含毫秒）
 * 
 * @param timestamp - ISO 8601 时间戳
 * @returns 格式化后的详细时间字符串
 */
export function formatDetailedTimestamp(timestamp: string, locale?: string): string {
  if (!timestamp || timestamp.trim() === '') {
    return timestamp;
  }
  
  try {
    const date = new Date(timestamp);
    // 检查日期是否有效
    if (isNaN(date.getTime())) {
      return timestamp;
    }
    return date.toLocaleString(locale, {
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
      hour: '2-digit',
      minute: '2-digit',
      second: '2-digit',
    }) + '.' + date.getMilliseconds().toString().padStart(3, '0');
  } catch {
    return timestamp;
  }
}

/**
 * 筛选日志条目
 * 
 * 根据指定的日志级别筛选日志条目。
 * 
 * @param logs - 日志条目列表
 * @param levels - 要显示的日志级别集合
 * @returns 筛选后的日志条目列表
 * 
 * **验证: 需求 4.3**
 * **属性 7: 日志筛选正确性**
 */
export function filterLogsByLevel(
  logs: ExecutionLogEntry[],
  levels: Set<ExecutionLogLevel>
): ExecutionLogEntry[] {
  // 如果没有指定筛选条件，返回所有日志
  if (levels.size === 0) {
    return logs;
  }
  
  // 筛选指定级别的日志
  return logs.filter(log => levels.has(log.level));
}

/**
 * 验证日志条目完整性
 * 
 * 检查日志条目是否包含所有必要字段。
 * 
 * @param log - 日志条目
 * @returns 是否完整
 * 
 * **验证: 需求 4.2, 4.4**
 * **属性 8: 日志条目完整性**
 */
export function isLogEntryComplete(log: ExecutionLogEntry): boolean {
  // 必须包含：时间戳、事件级别、消息内容
  const hasRequiredFields = 
    log.timestamp !== undefined && 
    log.timestamp.trim() !== '' &&
    log.level !== undefined && 
    ['info', 'warning', 'error'].includes(log.level) &&
    log.message !== undefined && 
    log.message !== '';
  
  // 当 level='error' 时，details 应该存在（但不强制要求）
  // 这里只检查必要字段
  return hasRequiredFields;
}

/**
 * 单个日志条目组件 Props
 */
interface LogEntryItemProps {
  /** 日志条目 */
  log: ExecutionLogEntry;
  /** 是否是最后一个条目 */
  isLast: boolean;
  /** 动画索引 */
  index: number;
}

/**
 * 单个日志条目组件
 */
function LogEntryItem({ log, isLast, index }: LogEntryItemProps) {
  const t = useTranslations('backup');
  const locale = useLocale();
  const [isExpanded, setIsExpanded] = useState(false);
  const config = getLogLevelConfig(log.level);
  const Icon = config.icon;
  
  // 获取翻译后的级别标签
  const levelLabel = log.level === 'info' ? t('timeline.info') 
    : log.level === 'warning' ? t('timeline.warning') 
    : log.level === 'error' ? t('timeline.error') 
    : log.level;
  
  // 是否有详细信息
  const hasDetails = log.details && log.details.trim() !== '';
  
  // 错误日志默认展开详情
  const showDetails = log.level === 'error' && hasDetails;
  
  // 是否显示详情内容
  const isDetailsVisible = showDetails || isExpanded;

  return (
    <motion.div
      initial={{ opacity: 0, x: -20 }}
      animate={{ opacity: 1, x: 0 }}
      transition={{ duration: 0.2, delay: index * 0.03 }}
      className="relative flex gap-3"
    >
      {/* 时间线 */}
      <div className="flex flex-col items-center">
        {/* 图标节点 */}
        <div
          className={cn(
            'flex items-center justify-center w-8 h-8 rounded-full border-2',
            config.bgColor,
            config.borderColor
          )}
        >
          <Icon className={cn('h-4 w-4', config.color)} />
        </div>
        {/* 连接线 */}
        {!isLast && (
          <div className="w-0.5 flex-1 bg-border mt-2" />
        )}
      </div>

      {/* 内容 */}
      <div className={cn('flex-1 pb-4', isLast && 'pb-0')}>
        {/* 时间和级别 */}
        <div className="flex items-center gap-2 mb-1">
          <span className="text-xs text-muted-foreground font-mono">
            {formatLogTimestamp(log.timestamp, locale)}
          </span>
          <Badge
            variant="outline"
            className={cn(
              'text-xs px-1.5 py-0',
              config.color,
              config.borderColor
            )}
          >
            {levelLabel}
          </Badge>
        </div>

        {/* 消息内容 */}
        <p className="text-sm">{log.message}</p>

        {/* 详细信息（错误日志或展开时显示） - 需求 4.4 */}
        {hasDetails && (
          <div>
            {/* 展开/收起按钮（非错误日志时显示） */}
            {!showDetails && (
              <Button
                variant="ghost"
                size="sm"
                onClick={() => setIsExpanded(!isExpanded)}
                className="h-6 px-2 mt-1 text-xs"
              >
                {isExpanded ? (
                  <>
                    <ChevronUp className="h-3 w-3 mr-1" />
                    {t('timeline.collapseDetails')}
                  </>
                ) : (
                  <>
                    <ChevronDown className="h-3 w-3 mr-1" />
                    {t('timeline.expandDetails')}
                  </>
                )}
              </Button>
            )}
            
            {/* 详情内容 */}
            <AnimatePresence>
              {isDetailsVisible && (
                <motion.div
                  initial={{ opacity: 0, height: 0 }}
                  animate={{ opacity: 1, height: 'auto' }}
                  exit={{ opacity: 0, height: 0 }}
                  transition={{ duration: 0.2 }}
                  className={cn(
                    'mt-2 p-3 rounded-lg border text-xs font-mono whitespace-pre-wrap overflow-x-auto',
                    config.bgColor,
                    config.borderColor
                  )}
                >
                  {log.details}
                </motion.div>
              )}
            </AnimatePresence>
          </div>
        )}
      </div>
    </motion.div>
  );
}

/**
 * 加载骨架屏组件
 */
function TimelineSkeleton() {
  return (
    <div className="space-y-4">
      {[1, 2, 3].map((i) => (
        <div key={i} className="flex gap-3">
          <Skeleton className="w-8 h-8 rounded-full" />
          <div className="flex-1 space-y-2">
            <Skeleton className="h-4 w-32" />
            <Skeleton className="h-4 w-full" />
          </div>
        </div>
      ))}
    </div>
  );
}

/**
 * 空状态组件
 */
function EmptyState({ hasFilter }: { hasFilter: boolean }) {
  const t = useTranslations('backup');
  return (
    <div className="flex flex-col items-center justify-center py-8 text-center">
      <FileText className="h-12 w-12 text-muted-foreground/50 mb-3" />
      <p className="text-sm text-muted-foreground">
        {hasFilter ? t('timeline.noFilteredLogs') : t('timeline.noLogs')}
      </p>
    </div>
  );
}

/**
 * 动画配置
 */
const containerVariants = {
  hidden: { opacity: 0 },
  visible: {
    opacity: 1,
    transition: {
      staggerChildren: 0.05,
    },
  },
};

/**
 * 执行日志时间线组件
 * 
 * 以时间线形式显示备份/恢复操作的详细执行日志。
 * 
 * 功能：
 * - 时间线形式展示（需求 4.2）
 * - 按级别筛选（需求 4.3）
 * - 错误详情显示（需求 4.4）
 * - 导出日志（需求 4.5）
 */
export function ExecutionTimeline({
  taskId,
  taskType: _taskType,
  className,
  maxHeight = 400,
  showHeader = true,
  autoRefresh = false,
  refreshInterval = 5000,
}: ExecutionTimelineProps) {
  // 筛选状态
  const [selectedLevels, setSelectedLevels] = useState<Set<ExecutionLogLevel>>(
    new Set(['info', 'warning', 'error'])
  );

  // 当前页码
  const [page, setPage] = useState(1);

  // 翻译函数
  const t = useTranslations('backup');
  
  // 获取日志数据
  const {
    data: logsData,
    isLoading,
    isError,
    refetch,
    isFetching,
  } = useExecutionLogs(taskId, undefined, {
    enabled: !!taskId,
    refetchInterval: autoRefresh ? refreshInterval : false,
    page,
  });

  // 任务级日志统计（跨分页的全量口径，来自 /backup/tasks/{id}/logs/stats）
  const { data: taskLogStats } = useExecutionLogStats(taskId);

  const logs = useMemo(() => logsData?.items ?? [], [logsData]);
  
  // 导出日志
  const { mutate: exportLogs, isPending: isExporting } = useExportExecutionLogs();

  // 筛选后的日志
  const filteredLogs = useMemo(() => {
    return filterLogsByLevel(logs, selectedLevels);
  }, [logs, selectedLevels]);

  // 日志统计
  const logStats = useMemo(() => {
    return {
      total: logs.length,
      info: logs.filter(l => l.level === 'info').length,
      warning: logs.filter(l => l.level === 'warning').length,
      error: logs.filter(l => l.level === 'error').length,
    };
  }, [logs]);

  // 切换筛选级别
  const toggleLevel = useCallback((level: ExecutionLogLevel) => {
    setSelectedLevels(prev => {
      const next = new Set(prev);
      if (next.has(level)) {
        next.delete(level);
      } else {
        next.add(level);
      }
      return next;
    });
  }, []);

  // 全选/取消全选
  const toggleAll = useCallback(() => {
    if (selectedLevels.size === 3) {
      setSelectedLevels(new Set());
    } else {
      setSelectedLevels(new Set(['info', 'warning', 'error']));
    }
  }, [selectedLevels.size]);

  // 处理导出
  const handleExport = useCallback(() => {
    exportLogs(taskId);
  }, [exportLogs, taskId]);

  // 是否有筛选
  const hasFilter = selectedLevels.size < 3;

  return (
    <Card className={cn('overflow-hidden', className)}>
      {showHeader && (
        <CardHeader className="pb-3">
          <div className="flex items-center justify-between">
            <div className="flex items-center gap-2">
              <Clock className="h-5 w-5 text-muted-foreground" />
              <CardTitle className="text-base">
                {t('timeline.title')}
              </CardTitle>
              {logs.length > 0 && (
                <Badge variant="secondary" className="text-xs">
                  {filteredLogs.length} / {logs.length}
                </Badge>
              )}
            </div>
            
            <div className="flex items-center gap-2">
              {/* 刷新按钮 */}
              <Button
                variant="ghost"
                size="icon"
                onClick={() => refetch()}
                disabled={isFetching}
                className="h-8 w-8"
              >
                <RefreshCw
                  className={cn(
                    'h-4 w-4',
                    isFetching && 'animate-spin'
                  )}
                />
              </Button>

              {/* 筛选下拉菜单 - 需求 4.3 */}
              <DropdownMenu>
                <DropdownMenuTrigger asChild>
                  <Button
                    variant="outline"
                    size="sm"
                    className={cn(
                      'h-8',
                      hasFilter && 'border-primary'
                    )}
                  >
                    <Filter className="h-4 w-4 mr-1" />
                    {t('timeline.filter')}
                    {hasFilter && (
                      <Badge
                        variant="secondary"
                        className="ml-1 h-4 px-1 text-xs"
                      >
                        {selectedLevels.size}
                      </Badge>
                    )}
                  </Button>
                </DropdownMenuTrigger>
                <DropdownMenuContent align="end" className="w-48">
                  <DropdownMenuLabel>{t('timeline.logLevel')}</DropdownMenuLabel>
                  <DropdownMenuSeparator />
                  <DropdownMenuCheckboxItem
                    checked={selectedLevels.has('info')}
                    onCheckedChange={() => toggleLevel('info')}
                  >
                    <div className="flex items-center gap-2">
                      <Info className="h-4 w-4 text-blue-500" />
                      <span>{t('timeline.info')}</span>
                      <Badge variant="outline" className="ml-auto text-xs">
                        {logStats.info}
                      </Badge>
                    </div>
                  </DropdownMenuCheckboxItem>
                  <DropdownMenuCheckboxItem
                    checked={selectedLevels.has('warning')}
                    onCheckedChange={() => toggleLevel('warning')}
                  >
                    <div className="flex items-center gap-2">
                      <AlertTriangle className="h-4 w-4 text-yellow-500" />
                      <span>{t('timeline.warning')}</span>
                      <Badge variant="outline" className="ml-auto text-xs">
                        {logStats.warning}
                      </Badge>
                    </div>
                  </DropdownMenuCheckboxItem>
                  <DropdownMenuCheckboxItem
                    checked={selectedLevels.has('error')}
                    onCheckedChange={() => toggleLevel('error')}
                  >
                    <div className="flex items-center gap-2">
                      <XCircle className="h-4 w-4 text-red-500" />
                      <span>{t('timeline.error')}</span>
                      <Badge variant="outline" className="ml-auto text-xs">
                        {logStats.error}
                      </Badge>
                    </div>
                  </DropdownMenuCheckboxItem>
                  <DropdownMenuSeparator />
                  <DropdownMenuCheckboxItem
                    checked={selectedLevels.size === 3}
                    onCheckedChange={toggleAll}
                  >
                    {t('timeline.showAll')}
                  </DropdownMenuCheckboxItem>
                </DropdownMenuContent>
              </DropdownMenu>

              {/* 导出按钮 - 需求 4.5 */}
              <Button
                variant="outline"
                size="sm"
                onClick={handleExport}
                disabled={isExporting || logs.length === 0}
                className="h-8"
              >
                {isExporting ? (
                  <Loader2 className="h-4 w-4 mr-1 animate-spin" />
                ) : (
                  <Download className="h-4 w-4 mr-1" />
                )}
                {t('timeline.export')}
              </Button>
            </div>
          </div>
        </CardHeader>
      )}

      <CardContent className={cn(!showHeader && 'pt-4')}>
        {/* 任务级统计条 */}
        {taskLogStats && taskLogStats.totalCount > 0 && (
          <p className="mb-3 text-xs text-muted-foreground">
            {t('timeline.taskStats', {
              total: taskLogStats.totalCount,
              info: taskLogStats.infoCount,
              warning: taskLogStats.warningCount,
              error: taskLogStats.errorCount,
            })}
          </p>
        )}

        {/* 加载状态 */}
        {isLoading && <TimelineSkeleton />}

        {/* 错误状态 */}
        {isError && (
          <div className="flex flex-col items-center justify-center py-8 text-center">
            <XCircle className="h-12 w-12 text-red-500/50 mb-3" />
            <p className="text-sm text-muted-foreground">{t('timeline.loadFailed')}</p>
            <Button
              variant="outline"
              size="sm"
              onClick={() => refetch()}
              className="mt-2"
            >
              {t('timeline.retry')}
            </Button>
          </div>
        )}

        {/* 空状态 */}
        {!isLoading && !isError && filteredLogs.length === 0 && (
          <EmptyState hasFilter={hasFilter} />
        )}

        {/* 日志列表 - 需求 4.2 */}
        {!isLoading && !isError && filteredLogs.length > 0 && (
          <ScrollArea
            className="pr-4"
            style={{ maxHeight: `${maxHeight}px` }}
          >
            <AnimatePresence mode="wait">
              <motion.div
                key={`logs-${selectedLevels.size}`}
                variants={containerVariants}
                initial="hidden"
                animate="visible"
                className="space-y-0"
              >
                {filteredLogs.map((log, index) => (
                  <LogEntryItem
                    key={log.id}
                    log={log}
                    isLast={index === filteredLogs.length - 1}
                    index={index}
                  />
                ))}
              </motion.div>
            </AnimatePresence>
          </ScrollArea>
        )}

        {/* 分页 */}
        {logsData && logsData.pagination.totalPages > 1 && (
          <Pagination
            page={logsData.pagination.page}
            totalPages={logsData.pagination.totalPages}
            total={logsData.pagination.total}
            isFetching={isFetching}
            onPageChange={setPage}
          />
        )}
      </CardContent>
    </Card>
  );
}

