'use client';

/**
 * 备份计划列表组件
 * 
 * 显示备份计划列表，支持点击行展开显示详情面板。
 * 
 * 特性：
 * - 表格形式展示备份计划
 * - 点击行展开/收起详情面板
 * - 同时只能展开一个计划
 * - 集成 BackupPlanDetailPanel 组件
 * 
 * Feature: backup-restore-enhancement
 * 需求: 2.1
 */

import { useState, useCallback } from 'react';
import { Play, Trash2, Edit, MoreHorizontal, FolderSync, ChevronDown, ChevronRight } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Switch } from '@/components/ui/switch';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu';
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
import { cn } from '@/lib/utils';
import { BackupPlanDetailPanel } from './BackupPlanDetailPanel';
import { useBackupHistory } from '@/hooks/useBackup';
import type { BackupPlan, BackupStatus, BackupHistory } from '@/types/backup';

interface BackupPlanListProps {
  plans: BackupPlan[];
  isLoading: boolean;
  onToggle: (id: string, enabled: boolean) => void;
  onRun: (id: string) => void;
  onEdit: (plan: BackupPlan) => void;
  onDelete: (id: string) => void;
}

/**
 * 计划行组件 Props
 * 用于渲染单个备份计划行及其详情面板
 */
interface PlanRowProps {
  plan: BackupPlan;
  isExpanded: boolean;
  onToggleExpand: () => void;
  onToggle: (id: string, enabled: boolean) => void;
  onRun: (id: string) => void;
  onEdit: (plan: BackupPlan) => void;
  onDelete: (id: string, name: string) => void;
}

// 格式化日期
function formatDate(dateStr: string | null): string {
  if (!dateStr) return '-';
  return new Date(dateStr).toLocaleString('zh-CN');
}

// 获取状态徽章
function getStatusBadge(status: BackupStatus) {
  switch (status) {
    case 'Running':
      return <Badge className="bg-blue-500">运行中</Badge>;
    case 'Completed':
      return <Badge className="bg-green-500">已完成</Badge>;
    case 'Failed':
      return <Badge variant="destructive">失败</Badge>;
    case 'Cancelled':
      return <Badge variant="secondary">已取消</Badge>;
    case 'Pending':
    default:
      return <Badge variant="outline">等待中</Badge>;
  }
}

// 获取频率文本
function getFrequencyText(plan: BackupPlan): string {
  const { schedule } = plan;
  const time = `${schedule.hour.toString().padStart(2, '0')}:${schedule.minute.toString().padStart(2, '0')}`;
  
  switch (schedule.frequency) {
    case 'Hourly':
      return `每小时 ${schedule.minute} 分`;
    case 'Daily':
      return `每天 ${time}`;
    case 'Weekly':
      const days = ['周日', '周一', '周二', '周三', '周四', '周五', '周六'];
      return `每${days[schedule.dayOfWeek ?? 0]} ${time}`;
    case 'Monthly':
      return `每月 ${schedule.dayOfMonth} 日 ${time}`;
    default:
      return '-';
  }
}

/**
 * 计划行组件
 * 
 * 渲染单个备份计划行，支持点击展开详情面板。
 * 使用 useBackupHistory hook 获取该计划的历史记录。
 */
function PlanRow({
  plan,
  isExpanded,
  onToggleExpand,
  onToggle,
  onRun,
  onEdit,
  onDelete,
}: PlanRowProps) {
  // 当展开时获取该计划的历史记录（最近 5 条）
  const { data: historyData, isLoading: isHistoryLoading } = useBackupHistory(
    isExpanded ? plan.id : undefined,
    1,
    5
  );

  // 过滤出该计划的历史记录（API 可能返回所有计划的历史）
  const planHistory: BackupHistory[] = historyData?.filter(
    (h: BackupHistory) => h.planId === plan.id
  ).slice(0, 5) ?? [];

  return (
    <>
      {/* 计划行 */}
      <TableRow
        className={cn(
          'cursor-pointer transition-colors hover:bg-muted/50',
          isExpanded && 'bg-muted/30'
        )}
        onClick={onToggleExpand}
        data-testid={`plan-row-${plan.id}`}
      >
        {/* 展开指示器 */}
        <TableCell className="w-8 px-2">
          <div className="flex items-center justify-center">
            {isExpanded ? (
              <ChevronDown className="h-4 w-4 text-muted-foreground" />
            ) : (
              <ChevronRight className="h-4 w-4 text-muted-foreground" />
            )}
          </div>
        </TableCell>
        <TableCell>
          <div>
            <div className="font-medium">{plan.name}</div>
            <div className="text-xs text-muted-foreground truncate max-w-[200px]">
              {plan.sourcePath}
            </div>
          </div>
        </TableCell>
        <TableCell>
          <Badge variant="outline">
            {plan.type === 'Full' ? '完整' : '增量'}
          </Badge>
        </TableCell>
        <TableCell>{getFrequencyText(plan)}</TableCell>
        <TableCell>{formatDate(plan.lastRunTime)}</TableCell>
        <TableCell>{getStatusBadge(plan.lastStatus)}</TableCell>
        <TableCell onClick={(e) => e.stopPropagation()}>
          <Switch
            checked={plan.isEnabled}
            onCheckedChange={(checked) => onToggle(plan.id, checked)}
          />
        </TableCell>
        <TableCell className="text-right" onClick={(e) => e.stopPropagation()}>
          <DropdownMenu>
            <DropdownMenuTrigger asChild>
              <Button variant="ghost" size="icon">
                <MoreHorizontal className="h-4 w-4" />
              </Button>
            </DropdownMenuTrigger>
            <DropdownMenuContent align="end">
              <DropdownMenuItem onClick={() => onRun(plan.id)}>
                <Play className="h-4 w-4 mr-2" />
                立即执行
              </DropdownMenuItem>
              <DropdownMenuItem onClick={() => onEdit(plan)}>
                <Edit className="h-4 w-4 mr-2" />
                编辑
              </DropdownMenuItem>
              <DropdownMenuItem
                onClick={() => onDelete(plan.id, plan.name)}
                className="text-destructive"
              >
                <Trash2 className="h-4 w-4 mr-2" />
                删除
              </DropdownMenuItem>
            </DropdownMenuContent>
          </DropdownMenu>
        </TableCell>
      </TableRow>

      {/* 详情面板行 */}
      {isExpanded && (
        <TableRow data-testid={`plan-detail-row-${plan.id}`}>
          <TableCell colSpan={8} className="p-0 border-b-0">
            <div className="bg-muted/20 border-t">
              <BackupPlanDetailPanel
                plan={plan}
                isExpanded={isExpanded}
                onToggle={onToggleExpand}
                history={planHistory}
                isHistoryLoading={isHistoryLoading}
                className="px-4"
              />
            </div>
          </TableCell>
        </TableRow>
      )}
    </>
  );
}

/**
 * 备份计划列表组件
 * 
 * 显示备份计划列表，支持点击行展开显示详情面板。
 * 同时只能展开一个计划（单选模式）。
 * 
 * 需求: 2.1 - 用户点击备份计划行时，展开显示详情面板
 */
export function BackupPlanList({
  plans,
  isLoading,
  onToggle,
  onRun,
  onEdit,
  onDelete,
}: BackupPlanListProps) {
  // 展开状态管理：存储当前展开的计划 ID（同时只能展开一个）
  const [expandedPlanId, setExpandedPlanId] = useState<string | null>(null);
  
  // 删除确认对话框状态
  const [deleteDialog, setDeleteDialog] = useState<{ open: boolean; id: string; name: string }>({
    open: false,
    id: '',
    name: '',
  });

  /**
   * 切换计划展开状态
   * 如果点击已展开的计划，则收起；否则展开新计划并收起其他
   */
  const handleToggleExpand = useCallback((planId: string) => {
    setExpandedPlanId((prev) => (prev === planId ? null : planId));
  }, []);

  /**
   * 处理删除按钮点击
   */
  const handleDeleteClick = useCallback((id: string, name: string) => {
    setDeleteDialog({ open: true, id, name });
  }, []);

  if (isLoading) {
    return (
      <div className="space-y-4">
        {[1, 2, 3].map((i) => (
          <div key={i} className="h-16 bg-muted animate-pulse rounded-lg" />
        ))}
      </div>
    );
  }

  if (plans.length === 0) {
    return (
      <div className="text-center py-12 text-muted-foreground">
        <FolderSync className="h-12 w-12 mx-auto mb-4 opacity-50" />
        <p>暂无备份计划</p>
        <p className="text-sm">点击&ldquo;新建计划&rdquo;创建您的第一个备份计划</p>
      </div>
    );
  }

  return (
    <>
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead className="w-8"></TableHead>
            <TableHead>名称</TableHead>
            <TableHead>类型</TableHead>
            <TableHead>调度</TableHead>
            <TableHead>上次运行</TableHead>
            <TableHead>状态</TableHead>
            <TableHead>启用</TableHead>
            <TableHead className="text-right">操作</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {plans.map((plan) => (
            <PlanRow
              key={plan.id}
              plan={plan}
              isExpanded={expandedPlanId === plan.id}
              onToggleExpand={() => handleToggleExpand(plan.id)}
              onToggle={onToggle}
              onRun={onRun}
              onEdit={onEdit}
              onDelete={handleDeleteClick}
            />
          ))}
        </TableBody>
      </Table>

      <AlertDialog
        open={deleteDialog.open}
        onOpenChange={(open) => setDeleteDialog({ ...deleteDialog, open })}
      >
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>删除备份计划</AlertDialogTitle>
            <AlertDialogDescription>
              确定要删除备份计划 &ldquo;{deleteDialog.name}&rdquo; 吗？此操作不可撤销。
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>取消</AlertDialogCancel>
            <AlertDialogAction
              onClick={() => {
                onDelete(deleteDialog.id);
                setDeleteDialog({ open: false, id: '', name: '' });
              }}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
            >
              删除
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </>
  );
}
