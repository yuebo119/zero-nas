'use client';

// 备份计划列表组件

import { useState } from 'react';
import { Play, Trash2, Edit, MoreHorizontal, FolderSync } from 'lucide-react';
// Pause 已移除，未使用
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
import type { BackupPlan, BackupStatus } from '@/types/backup';

interface BackupPlanListProps {
  plans: BackupPlan[];
  isLoading: boolean;
  onToggle: (id: string, enabled: boolean) => void;
  onRun: (id: string) => void;
  onEdit: (plan: BackupPlan) => void;
  onDelete: (id: string) => void;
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

export function BackupPlanList({
  plans,
  isLoading,
  onToggle,
  onRun,
  onEdit,
  onDelete,
}: BackupPlanListProps) {
  const [deleteDialog, setDeleteDialog] = useState<{ open: boolean; id: string; name: string }>({
    open: false,
    id: '',
    name: '',
  });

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
            <TableRow key={plan.id}>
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
              <TableCell>
                <Switch
                  checked={plan.isEnabled}
                  onCheckedChange={(checked) => onToggle(plan.id, checked)}
                />
              </TableCell>
              <TableCell className="text-right">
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
                      onClick={() => setDeleteDialog({ open: true, id: plan.id, name: plan.name })}
                      className="text-destructive"
                    >
                      <Trash2 className="h-4 w-4 mr-2" />
                      删除
                    </DropdownMenuItem>
                  </DropdownMenuContent>
                </DropdownMenu>
              </TableCell>
            </TableRow>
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
