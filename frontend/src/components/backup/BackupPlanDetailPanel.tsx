'use client';

/**
 * 备份计划详情面板组件
 * 
 * 可展开/收起的详情面板，显示备份计划的完整配置信息和执行历史。
 * 
 * 特性：
 * - 展开/收起动画（Framer Motion）
 * - 完整配置信息显示
 * - 最近 5 次执行历史记录显示
 * - 版本管理标签页（需求 2.4）
 * - 适配三种主题风格
 * 
 * Feature: backup-restore-enhancement
 * 需求: 2.1, 2.2, 2.3, 2.4, 2.5
 */

import { useState, useCallback } from 'react';
import { motion, AnimatePresence } from 'framer-motion';
import {
  FolderInput,
  FolderOutput,
  Clock,
  Calendar,
  Archive,
  Layers,
  Power,
  CalendarPlus,
  ChevronDown,
  ChevronUp,
  HardDrive,
  Timer,
  History,
} from 'lucide-react';
import { useTranslations, useLocale } from 'next-intl';
import { Badge } from '@/components/ui/badge';
import { Separator } from '@/components/ui/separator';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { cn } from '@/lib/utils';
import { formatDate } from '@/lib/utils';
import type { BackupPlan, BackupSchedule, ScheduleFrequency, BackupType, BackupHistory, BackupVersion, VersionComparison } from '@/types/backup';
import { PlanHistoryList } from './PlanHistoryList';
import { VersionManager } from './VersionManager';
import { VersionCompareDialog } from './VersionCompareDialog';

/**
 * BackupPlanDetailPanel 组件 Props
 */
export interface BackupPlanDetailPanelProps {
  /** 备份计划数据 */
  plan: BackupPlan;
  /** 是否展开 */
  isExpanded: boolean;
  /** 切换展开状态回调 */
  onToggle: () => void;
  /** 历史记录数据（可选） */
  history?: BackupHistory[];
  /** 历史记录是否正在加载 */
  isHistoryLoading?: boolean;
  /** 版本列表数据（可选） */
  versions?: BackupVersion[];
  /** 版本列表是否正在加载 */
  isVersionsLoading?: boolean;
  /** 恢复版本回调 */
  onRestoreVersion?: (versionId: string) => void;
  /** 删除版本回调 */
  onDeleteVersion?: (versionId: string) => void;
  /** 比较版本回调 */
  onCompareVersions?: (versionId1: string, versionId2: string) => Promise<VersionComparison>;
  /** 自定义类名 */
  className?: string;
}

/**
 * 配置项组件 Props
 */
interface ConfigItemProps {
  /** 图标组件 */
  icon: React.ElementType;
  /** 标签文本 */
  label: string;
  /** 值 */
  value: React.ReactNode;
  /** 图标颜色类名 */
  iconColor?: string;
  /** 自定义类名 */
  className?: string;
}

/**
 * 配置项组件
 * 
 * 显示单个配置项，包含图标、标签和值
 */
function ConfigItem({
  icon: Icon,
  label,
  value,
  iconColor = 'text-muted-foreground',
  className,
}: ConfigItemProps) {
  return (
    <div className={cn('flex items-start gap-3', className)}>
      <div className={cn('mt-0.5', iconColor)}>
        <Icon className="h-4 w-4" />
      </div>
      <div className="flex-1 min-w-0">
        <p className="text-xs text-muted-foreground">{label}</p>
        <div className="text-sm font-medium break-all">{value}</div>
      </div>
    </div>
  );
}

/**
 * 获取备份类型显示文本和样式
 * 
 * @param type - 备份类型
 * @returns 显示文本和样式配置
 */
function getBackupTypeDisplay(type: BackupType): { textKey: string; variant: 'default' | 'secondary' } {
  switch (type) {
    case 'Full':
      return { textKey: 'detail.fullBackup', variant: 'default' };
    case 'Incremental':
      return { textKey: 'detail.incrementalBackup', variant: 'secondary' };
    default:
      return { textKey: type, variant: 'default' };
  }
}

/**
 * 获取调度频率显示文本
 * 
 * @param frequency - 调度频率
 * @param t - 翻译函数
 * @returns 显示文本
 */
function getFrequencyText(frequency: ScheduleFrequency, t: ReturnType<typeof useTranslations>): string {
  switch (frequency) {
    case 'Hourly':
      return t('detail.frequencyHourly');
    case 'Daily':
      return t('detail.frequencyDaily');
    case 'Weekly':
      return t('detail.frequencyWeekly');
    case 'Monthly':
      return t('detail.frequencyMonthly');
    default:
      return frequency;
  }
}

/**
 * 获取星期几显示文本
 * 
 * @param dayOfWeek - 星期几（0-6，0 为周日）
 * @param t - 翻译函数
 * @returns 显示文本
 */
function getDayOfWeekText(dayOfWeek: number, t: ReturnType<typeof useTranslations>): string {
  const dayKeys = ['schedule.sun', 'schedule.mon', 'schedule.tue', 'schedule.wed', 'schedule.thu', 'schedule.fri', 'schedule.sat'] as const;
  return t(dayKeys[dayOfWeek] ?? dayKeys[0]);
}

/**
 * 格式化调度策略为完整描述
 * 
 * @param schedule - 调度配置
 * @param t - 翻译函数
 * @returns 完整的调度描述文本
 */
export function formatScheduleDescription(schedule: BackupSchedule, t?: ReturnType<typeof useTranslations>): string {
  const time = `${schedule.hour.toString().padStart(2, '0')}:${schedule.minute.toString().padStart(2, '0')}`;
  
  if (t) {
    switch (schedule.frequency) {
      case 'Hourly':
        return t('detail.hourlyDesc', { minute: schedule.minute });
      case 'Daily':
        return t('detail.dailyDesc', { time });
      case 'Weekly':
        return t('detail.weeklyDesc', { day: getDayOfWeekText(schedule.dayOfWeek ?? 0, t), time });
      case 'Monthly':
        return t('detail.monthlyDesc', { date: schedule.dayOfMonth ?? 1, time });
      default:
        return t('detail.defaultDesc', { time });
    }
  }
  
  // 回退：无翻译函数时使用中文
  switch (schedule.frequency) {
    case 'Hourly':
      return `每小时的第 ${schedule.minute} 分钟执行`;
    case 'Daily':
      return `每天 ${time} 执行`;
    case 'Weekly': {
      const days = ['周日', '周一', '周二', '周三', '周四', '周五', '周六'];
      return `每${days[schedule.dayOfWeek ?? 0]} ${time} 执行`;
    }
    case 'Monthly':
      return `每月 ${schedule.dayOfMonth ?? 1} 日 ${time} 执行`;
    default:
      return `${time} 执行`;
  }
}

/**
 * 格式化日期时间为友好显示
 * 
 * @param dateStr - ISO 日期字符串或 null
 * @returns 格式化后的日期字符串
 */
function formatDateTime(dateStr: string | null, t: ReturnType<typeof useTranslations>, locale: string): string {
  if (!dateStr) return t('time.none');
  
  try {
    return formatDate(dateStr, {
      locale,
      year: 'numeric',
      month: 'short',
      day: 'numeric',
      hour: '2-digit',
      minute: '2-digit',
    });
  } catch {
    return t('time.none');
  }
}

/**
 * 展开动画配置
 */
const expandVariants = {
  collapsed: {
    height: 0,
    opacity: 0,
    transition: {
      height: { duration: 0.3, ease: [0.4, 0, 0.2, 1] as const },
      opacity: { duration: 0.2 },
    },
  },
  expanded: {
    height: 'auto',
    opacity: 1,
    transition: {
      height: { duration: 0.3, ease: [0.4, 0, 0.2, 1] as const },
      opacity: { duration: 0.2, delay: 0.1 },
    },
  },
};

/**
 * 内容动画配置
 */
const contentVariants = {
  collapsed: {
    y: -10,
    opacity: 0,
  },
  expanded: {
    y: 0,
    opacity: 1,
    transition: {
      duration: 0.3,
      delay: 0.1,
    },
  },
};

/**
 * 备份计划详情面板组件
 * 
 * 显示备份计划的完整配置信息和执行历史，支持展开/收起动画。
 * 
 * 显示内容：
 * - 源路径（需求 2.2）
 * - 目标路径（需求 2.2）
 * - 备份类型（Full/Incremental）
 * - 调度策略（频率、时间）
 * - 保留天数
 * - 最大版本数
 * - 启用状态
 * - 创建时间
 * - 上次运行时间
 * - 下次运行时间
 * - 最近 5 次执行历史（需求 2.3）
 * - 版本管理标签页（需求 2.4）
 */
export function BackupPlanDetailPanel({
  plan,
  isExpanded,
  onToggle,
  history = [],
  isHistoryLoading = false,
  versions = [],
  isVersionsLoading = false,
  onRestoreVersion,
  onDeleteVersion,
  onCompareVersions,
  className,
}: BackupPlanDetailPanelProps) {
  const t = useTranslations('backup');
  const locale = useLocale();
  const backupTypeDisplay = getBackupTypeDisplay(plan.type);
  
  // 版本比较对话框状态
  const [compareDialogOpen, setCompareDialogOpen] = useState(false);
  const [selectedVersionsForCompare, setSelectedVersionsForCompare] = useState<[string, string] | undefined>();

  // 处理版本比较
  const handleCompare = useCallback((versionId1: string, versionId2: string) => {
    setSelectedVersionsForCompare([versionId1, versionId2]);
    setCompareDialogOpen(true);
  }, []);

  // 执行版本比较
  const handleCompareVersions = useCallback(async (versionId1: string, versionId2: string) => {
    if (onCompareVersions) {
      return onCompareVersions(versionId1, versionId2);
    }
    // 默认返回空比较结果
    return {
      addedFiles: [],
      removedFiles: [],
      modifiedFiles: [],
      addedSize: 0,
      removedSize: 0,
    };
  }, [onCompareVersions]);

  // 处理恢复版本
  const handleRestoreVersion = useCallback((versionId: string) => {
    if (onRestoreVersion) {
      onRestoreVersion(versionId);
    }
  }, [onRestoreVersion]);

  // 处理删除版本
  const handleDeleteVersion = useCallback((versionId: string) => {
    if (onDeleteVersion) {
      onDeleteVersion(versionId);
    }
  }, [onDeleteVersion]);
  
  return (
    <div className={cn('w-full', className)}>
      {/* 展开/收起按钮 */}
      <button
        type="button"
        onClick={onToggle}
        className={cn(
          'w-full flex items-center justify-center gap-2 py-2 px-4',
          'text-sm text-muted-foreground hover:text-foreground',
          'hover:bg-muted/50 transition-colors duration-200',
          'focus:outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-offset-2',
          'rounded-md'
        )}
        aria-expanded={isExpanded}
        aria-controls={`plan-detail-${plan.id}`}
      >
        {isExpanded ? (
          <>
            <ChevronUp className="h-4 w-4" />
            <span>{t('detail.collapse')}</span>
          </>
        ) : (
          <>
            <ChevronDown className="h-4 w-4" />
            <span>{t('detail.expand')}</span>
          </>
        )}
      </button>

      {/* 详情面板内容 */}
      <AnimatePresence initial={false}>
        {isExpanded && (
          <motion.div
            id={`plan-detail-${plan.id}`}
            variants={expandVariants}
            initial="collapsed"
            animate="expanded"
            exit="collapsed"
            className="overflow-hidden"
          >
            <motion.div
              variants={contentVariants}
              initial="collapsed"
              animate="expanded"
              exit="collapsed"
              className="pt-4 pb-2"
            >
              <Separator className="mb-4" />
              
              {/* 配置信息网格 */}
              <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4 px-2">
                {/* 源路径 */}
                <ConfigItem
                  icon={FolderInput}
                  label={t('detail.sourcePath')}
                  value={
                    <span className="font-mono text-xs bg-muted px-2 py-1 rounded">
                      {plan.sourcePath}
                    </span>
                  }
                  iconColor="text-blue-500"
                />

                {/* 目标路径 */}
                <ConfigItem
                  icon={FolderOutput}
                  label={t('detail.destinationPath')}
                  value={
                    <span className="font-mono text-xs bg-muted px-2 py-1 rounded">
                      {plan.destinationPath}
                    </span>
                  }
                  iconColor="text-green-500"
                />

                {/* 备份类型 */}
                <ConfigItem
                  icon={HardDrive}
                  label={t('detail.backupType')}
                  value={
                    <Badge variant={backupTypeDisplay.variant}>
                      {t(backupTypeDisplay.textKey)}
                    </Badge>
                  }
                  iconColor="text-purple-500"
                />

                {/* 调度策略 */}
                <ConfigItem
                  icon={Calendar}
                  label={t('detail.schedulePolicy')}
                  value={
                    <div className="space-y-1">
                      <Badge variant="outline" className="mr-2">
                        {getFrequencyText(plan.schedule.frequency, t)}
                      </Badge>
                      <p className="text-xs text-muted-foreground">
                        {formatScheduleDescription(plan.schedule, t)}
                      </p>
                    </div>
                  }
                  iconColor="text-orange-500"
                />

                {/* 保留天数 */}
                <ConfigItem
                  icon={Clock}
                  label={t('detail.retentionDays')}
                  value={
                    <span>
                      {t('detail.retentionDaysValue', { days: plan.retentionDays })}
                      <span className="text-xs text-muted-foreground ml-2">
                        {t('detail.retentionDaysHint')}
                      </span>
                    </span>
                  }
                  iconColor="text-cyan-500"
                />

                {/* 最大版本数 */}
                <ConfigItem
                  icon={Layers}
                  label={t('detail.maxVersions')}
                  value={
                    <span>
                      {t('detail.maxVersionsValue', { count: plan.maxVersions })}
                      <span className="text-xs text-muted-foreground ml-2">
                        {t('detail.maxVersionsHint')}
                      </span>
                    </span>
                  }
                  iconColor="text-indigo-500"
                />

                {/* 启用状态 */}
                <ConfigItem
                  icon={Power}
                  label={t('detail.enabledStatus')}
                  value={
                    <Badge
                      variant={plan.isEnabled ? 'default' : 'secondary'}
                      className={cn(
                        plan.isEnabled
                          ? 'bg-green-500 hover:bg-green-600'
                          : 'bg-gray-500 hover:bg-gray-600'
                      )}
                    >
                      {plan.isEnabled ? t('detail.enabled') : t('detail.disabled')}
                    </Badge>
                  }
                  iconColor={plan.isEnabled ? 'text-green-500' : 'text-gray-500'}
                />

                {/* 创建时间 */}
                <ConfigItem
                  icon={CalendarPlus}
                  label={t('detail.createdAt')}
                  value={formatDateTime(plan.createdAt, t, locale)}
                  iconColor="text-teal-500"
                />

                {/* 上次运行时间 */}
                <ConfigItem
                  icon={Timer}
                  label={t('detail.lastRun')}
                  value={
                    plan.lastRunTime ? (
                      <span>{formatDateTime(plan.lastRunTime, t, locale)}</span>
                    ) : (
                      <span className="text-muted-foreground">{t('time.neverRun')}</span>
                    )
                  }
                  iconColor="text-amber-500"
                />

                {/* 下次运行时间 */}
                <ConfigItem
                  icon={Archive}
                  label={t('detail.nextRun')}
                  value={
                    plan.nextRunTime ? (
                      <span>{formatDateTime(plan.nextRunTime, t, locale)}</span>
                    ) : (
                      <span className="text-muted-foreground">
                        {plan.isEnabled ? t('time.calculating') : t('time.planDisabled')}
                      </span>
                    )
                  }
                  iconColor="text-rose-500"
                />
              </div>

              {/* 历史记录和版本管理标签页（需求 2.3, 2.4） */}
              <Separator className="my-4" />
              <div className="px-2">
                <Tabs defaultValue="history" className="w-full">
                  <TabsList className="grid w-full grid-cols-2">
                    <TabsTrigger value="history" className="gap-2">
                      <History className="h-4 w-4" />
                      {t('detail.executionHistory')}
                      {history.length > 0 && (
                        <Badge variant="secondary" className="ml-1">
                          {history.length}
                        </Badge>
                      )}
                    </TabsTrigger>
                    <TabsTrigger value="versions" className="gap-2">
                      <Layers className="h-4 w-4" />
                      {t('detail.backupVersions')}
                      {versions.length > 0 && (
                        <Badge variant="secondary" className="ml-1">
                          {versions.length}
                        </Badge>
                      )}
                    </TabsTrigger>
                  </TabsList>
                  
                  {/* 执行历史标签页 */}
                  <TabsContent value="history" className="mt-4">
                    <PlanHistoryList
                      history={history}
                      isLoading={isHistoryLoading}
                    />
                  </TabsContent>
                  
                  {/* 版本管理标签页（需求 2.4） */}
                  <TabsContent value="versions" className="mt-4">
                    <VersionManager
                      planId={plan.id}
                      versions={versions}
                      maxVersions={plan.maxVersions}
                      onRestore={handleRestoreVersion}
                      onDelete={handleDeleteVersion}
                      onCompare={handleCompare}
                      isLoading={isVersionsLoading}
                    />
                  </TabsContent>
                </Tabs>
              </div>

              {/* 底部提示 */}
              <div className="mt-4 px-2">
                <p className="text-xs text-muted-foreground text-center">
                  {t('detail.planId')}: <code className="bg-muted px-1 rounded">{plan.id}</code>
                </p>
              </div>
            </motion.div>
          </motion.div>
        )}
      </AnimatePresence>

      {/* 版本比较对话框 */}
      <VersionCompareDialog
        open={compareDialogOpen}
        onOpenChange={setCompareDialogOpen}
        versions={versions}
        onCompare={handleCompareVersions}
        preselectedVersionIds={selectedVersionsForCompare}
      />
    </div>
  );
}

