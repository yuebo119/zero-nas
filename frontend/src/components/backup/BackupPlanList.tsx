'use client';

/**
 * 备份计划列表组件
 * 显示备份计划列表，支持点击行展开显示详情面板。
 */

import { useState, useCallback } from 'react';
import { Play, Trash2, Edit, MoreHorizontal, FolderSync, ChevronDown, ChevronRight } from 'lucide-react';
import { useTranslations, useLocale } from 'next-intl';
import { formatDateByLocale, formatDateTimeByLocale } from '@/lib/i18n-utils';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Switch } from '@/components/ui/switch';
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table';
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from '@/components/ui/dropdown-menu';
import {
  AlertDialog, AlertDialogAction, AlertDialogCancel, AlertDialogContent,
  AlertDialogDescription, AlertDialogFooter, AlertDialogHeader, AlertDialogTitle,
} from '@/components/ui/alert-dialog';
import { cn } from '@/lib/utils';
import { BackupPlanDetailPanel } from './BackupPlanDetailPanel';
import { useBackupHistory, useBackupVersions, useDeleteVersion, useCompareVersions } from '@/hooks/useBackup';
import { toast } from 'sonner';
import type { BackupPlan, BackupStatus, BackupHistory } from '@/types/backup';

interface BackupPlanListProps {
  plans: BackupPlan[];
  isLoading: boolean;
  onToggle: (id: string, enabled: boolean) => void;
  onRun: (id: string) => void;
  onEdit: (plan: BackupPlan) => void;
  onDelete: (id: string) => void;
  /** 从版本恢复（版本 ID 即历史记录 ID，复用恢复对话框） */
  onRestoreVersion?: (versionId: string) => void;
}

interface PlanRowProps {
  plan: BackupPlan;
  isExpanded: boolean;
  onToggleExpand: () => void;
  onToggle: (id: string, enabled: boolean) => void;
  onRun: (id: string) => void;
  onEdit: (plan: BackupPlan) => void;
  onDelete: (id: string, name: string) => void;
  onRestoreVersion?: (versionId: string) => void;
}

function formatDate(dateStr: string | null, locale: string): string {
  if (!dateStr) return '-';
  return formatDateTimeByLocale(dateStr, locale);
}

function PlanRow({ plan, isExpanded, onToggleExpand, onToggle, onRun, onEdit, onDelete, onRestoreVersion }: PlanRowProps) {
  const t = useTranslations('backup');
  const locale = useLocale();
  const { data: historyData, isLoading: isHistoryLoading } = useBackupHistory(isExpanded ? plan.id : undefined, 1, 5);
  const planHistory: BackupHistory[] = historyData?.items.filter((h: BackupHistory) => h.planId === plan.id).slice(0, 5) ?? [];

  // 版本链：仅展开时拉取（传空串利用 enabled: !!planId 禁用查询）
  const { data: versions = [], isLoading: isVersionsLoading } = useBackupVersions(isExpanded ? plan.id : '');
  const deleteVersion = useDeleteVersion();
  const compareVersions = useCompareVersions();

  const handleDeleteVersion = useCallback((versionId: string) => {
    deleteVersion.mutate(versionId, {
      onSuccess: () => toast.success(t('versionManager.deleteSuccess')),
      onError: () => toast.error(t('versionManager.deleteFailed')),
    });
  }, [deleteVersion, t]);

  const handleCompareVersions = useCallback(
    (versionId1: string, versionId2: string) =>
      compareVersions.mutateAsync({ versionId1, versionId2 }),
    [compareVersions]
  );

  // 获取状态徽章
  function getStatusBadge(status: BackupStatus) {
    switch (status) {
      case 'Running': return <Badge className="bg-blue-500">{t('status.running')}</Badge>;
      case 'Completed': return <Badge className="bg-green-500">{t('status.completed')}</Badge>;
      case 'Failed': return <Badge variant="destructive">{t('status.failed')}</Badge>;
      case 'Cancelled': return <Badge variant="secondary">{t('status.cancelled')}</Badge>;
      case 'Pending': default: return <Badge variant="outline">{t('status.pending')}</Badge>;
    }
  }

  // 获取频率文本
  function getFrequencyText(p: BackupPlan): string {
    const { schedule } = p;
    const time = `${schedule.hour.toString().padStart(2, '0')}:${schedule.minute.toString().padStart(2, '0')}`;
    const dayKeys = ['schedule.sun', 'schedule.mon', 'schedule.tue', 'schedule.wed', 'schedule.thu', 'schedule.fri', 'schedule.sat'] as const;
    switch (schedule.frequency) {
      case 'Hourly': return t('schedule.hourlyAt', { minute: schedule.minute });
      case 'Daily': return t('schedule.dailyAt', { time });
      case 'Weekly': return t('schedule.weeklyAt', { day: t(dayKeys[schedule.dayOfWeek ?? 0]), time });
      case 'Monthly': return t('schedule.monthlyAt', { date: schedule.dayOfMonth ?? 1, time });
      default: return '-';
    }
  }

  return (
    <>
      <TableRow data-testid={`plan-row-${plan.id}`} className={cn('cursor-pointer transition-colors hover:bg-muted/50', isExpanded && 'bg-muted/30')} onClick={onToggleExpand}>
        <TableCell className="w-8 px-2">
          <div className="flex items-center justify-center">
            {isExpanded ? <ChevronDown className="h-4 w-4 text-muted-foreground" /> : <ChevronRight className="h-4 w-4 text-muted-foreground" />}
          </div>
        </TableCell>
        <TableCell>
          <div>
            <div className="font-medium">{plan.name}</div>
            <div className="text-xs text-muted-foreground truncate max-w-[200px]">{plan.sourcePath}</div>
          </div>
        </TableCell>
        <TableCell><Badge variant="outline">{plan.type === 'Full' ? t('plan.full') : t('plan.incremental')}</Badge></TableCell>
        <TableCell>{getFrequencyText(plan)}</TableCell>
        <TableCell>{formatDate(plan.lastRunTime, locale)}</TableCell>
        <TableCell>{getStatusBadge(plan.lastStatus)}</TableCell>
        <TableCell onClick={(e) => e.stopPropagation()}>
          <Switch checked={plan.isEnabled} onCheckedChange={(checked) => onToggle(plan.id, checked)} />
        </TableCell>
        <TableCell className="text-right" onClick={(e) => e.stopPropagation()}>
          <DropdownMenu>
            <DropdownMenuTrigger asChild><Button variant="ghost" size="icon"><MoreHorizontal className="h-4 w-4" /></Button></DropdownMenuTrigger>
            <DropdownMenuContent align="end">
              <DropdownMenuItem onClick={() => onRun(plan.id)}><Play className="h-4 w-4 mr-2" />{t('actions.run')}</DropdownMenuItem>
              <DropdownMenuItem onClick={() => onEdit(plan)}><Edit className="h-4 w-4 mr-2" />{t('actions.edit')}</DropdownMenuItem>
              <DropdownMenuItem onClick={() => onDelete(plan.id, plan.name)} className="text-destructive"><Trash2 className="h-4 w-4 mr-2" />{t('actions.delete')}</DropdownMenuItem>
            </DropdownMenuContent>
          </DropdownMenu>
        </TableCell>
      </TableRow>
      {isExpanded && (
        <TableRow data-testid={`plan-detail-row-${plan.id}`}>
          <TableCell colSpan={8} className="p-0 border-b-0">
            <div className="bg-muted/20 border-t">
              <BackupPlanDetailPanel plan={plan} isExpanded={isExpanded} onToggle={onToggleExpand} history={planHistory} isHistoryLoading={isHistoryLoading} versions={versions} isVersionsLoading={isVersionsLoading} onRestoreVersion={onRestoreVersion} onDeleteVersion={handleDeleteVersion} onCompareVersions={handleCompareVersions} className="px-4" />
            </div>
          </TableCell>
        </TableRow>
      )}
    </>
  );
}

export function BackupPlanList({ plans, isLoading, onToggle, onRun, onEdit, onDelete, onRestoreVersion }: BackupPlanListProps) {
  const t = useTranslations('backup');
  const [expandedPlanId, setExpandedPlanId] = useState<string | null>(null);
  const [deleteDialog, setDeleteDialog] = useState<{ open: boolean; id: string; name: string }>({ open: false, id: '', name: '' });

  const handleToggleExpand = useCallback((planId: string) => {
    setExpandedPlanId((prev) => (prev === planId ? null : planId));
  }, []);

  const handleDeleteClick = useCallback((id: string, name: string) => {
    setDeleteDialog({ open: true, id, name });
  }, []);

  if (isLoading) {
    return (<div className="space-y-4">{[1, 2, 3].map((i) => (<div key={i} className="h-16 bg-muted animate-pulse rounded-lg" />))}</div>);
  }

  if (plans.length === 0) {
    return (<div className="text-center py-12 text-muted-foreground"><FolderSync className="h-12 w-12 mx-auto mb-4 opacity-50" /><p>{t('plan.noPlans')}</p><p className="text-sm">{t('plan.noPlansDesc')}</p></div>);
  }

  return (
    <>
      <Table>
        <TableHeader><TableRow>
          <TableHead className="w-8"></TableHead>
          <TableHead>{t('plan.name')}</TableHead><TableHead>{t('plan.type')}</TableHead>
          <TableHead>{t('plan.schedule')}</TableHead><TableHead>{t('plan.lastRun')}</TableHead>
          <TableHead>{t('plan.status')}</TableHead><TableHead>{t('plan.enabled')}</TableHead>
          <TableHead className="text-right">{t('plan.operations')}</TableHead>
        </TableRow></TableHeader>
        <TableBody>
          {plans.map((plan) => (
            <PlanRow key={plan.id} plan={plan} isExpanded={expandedPlanId === plan.id} onToggleExpand={() => handleToggleExpand(plan.id)} onToggle={onToggle} onRun={onRun} onEdit={onEdit} onDelete={handleDeleteClick} onRestoreVersion={onRestoreVersion} />
          ))}
        </TableBody>
      </Table>
      <AlertDialog open={deleteDialog.open} onOpenChange={(open) => setDeleteDialog({ ...deleteDialog, open })}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('plan.confirmDelete')}</AlertDialogTitle>
            <AlertDialogDescription>{t('plan.confirmDeleteDesc', { name: deleteDialog.name })}</AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>{t('actions.cancel')}</AlertDialogCancel>
            <AlertDialogAction onClick={() => { onDelete(deleteDialog.id); setDeleteDialog({ open: false, id: '', name: '' }); }} className="bg-destructive text-destructive-foreground hover:bg-destructive/90">{t('actions.delete')}</AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}