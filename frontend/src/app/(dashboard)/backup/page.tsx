'use client';

/**
 * 备份恢复页面
 * 提供备份计划管理、备份历史查看、数据恢复和健康监控功能
 * 
 * 需求: 全部
 */

import { useState, useCallback } from 'react';
import { Plus, RefreshCw } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader } from '@/components/ui/card';
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs';
import {
  EnhancedStatsCards,
  BackupPlanList,
  BackupHistoryList,
  NewBackupPlanDialog,
  RestoreDialog,
  RunningTasksPanel,
  HealthStatusIndicator,
} from '@/components/backup';
import {
  useBackupStats,
  useBackupPlans,
  useBackupHistory,
  useCreateBackupPlan,
  useUpdateBackupPlan,
  useDeleteBackupPlan,
  useToggleBackupPlan,
  useRunBackup,
  useDeleteBackupHistory,
  useHealthStatus,
  useRunHealthCheck,
  useRunningTasks,
  useCancelBackupTask,
} from '@/hooks/useBackup';
import { useBackupHub } from '@/hooks/useBackupHub';
import type { BackupPlan, CreateBackupPlanRequest } from '@/types/backup';

export default function BackupPage() {
  const [activeTab, setActiveTab] = useState('plans');
  const [newPlanOpen, setNewPlanOpen] = useState(false);
  const [editPlan, setEditPlan] = useState<BackupPlan | null>(null);
  const [restoreBackupId, setRestoreBackupId] = useState<string | null>(null);

  // 查询
  const { data: stats, isLoading: statsLoading, refetch: refetchStats } = useBackupStats();
  const { data: plans = [], isLoading: plansLoading, refetch: refetchPlans } = useBackupPlans();
  const { data: history = [], isLoading: historyLoading, refetch: refetchHistory } = useBackupHistory();
  const { data: healthStatus, isLoading: healthLoading, refetch: refetchHealth } = useHealthStatus();
  const { data: runningTasks = [], refetch: refetchRunningTasks } = useRunningTasks();

  // 操作
  const createPlan = useCreateBackupPlan();
  const updatePlan = useUpdateBackupPlan();
  const deletePlan = useDeleteBackupPlan();
  const togglePlan = useToggleBackupPlan();
  const runBackup = useRunBackup();
  const deleteHistory = useDeleteBackupHistory();
  const runHealthCheck = useRunHealthCheck();
  const cancelTask = useCancelBackupTask();

  // SignalR 连接（用于实时进度更新）
  useBackupHub({
    onProgressUpdate: useCallback(() => {
      // 进度更新时刷新运行中任务列表
      refetchRunningTasks();
    }, [refetchRunningTasks]),
    onBackupCompleted: useCallback(() => {
      // 备份完成时刷新相关数据
      refetchStats();
      refetchPlans();
      refetchHistory();
      refetchRunningTasks();
    }, [refetchStats, refetchPlans, refetchHistory, refetchRunningTasks]),
    onBackupFailed: useCallback(() => {
      // 备份失败时刷新相关数据
      refetchStats();
      refetchPlans();
      refetchHistory();
      refetchRunningTasks();
    }, [refetchStats, refetchPlans, refetchHistory, refetchRunningTasks]),
  });

  const handleSubmitPlan = async (request: CreateBackupPlanRequest) => {
    if (editPlan) {
      await updatePlan.mutateAsync({ id: editPlan.id, request });
    } else {
      await createPlan.mutateAsync(request);
    }
    setEditPlan(null);
  };

  const handleEditPlan = (plan: BackupPlan) => {
    setEditPlan(plan);
    setNewPlanOpen(true);
  };

  const handleRefreshHealth = useCallback(() => {
    runHealthCheck.mutate(undefined, {
      onSuccess: () => {
        refetchHealth();
      },
    });
  }, [runHealthCheck, refetchHealth]);

  const handleCancelTask = useCallback((taskId: string) => {
    cancelTask.mutate(taskId, {
      onSuccess: () => {
        refetchRunningTasks();
      },
    });
  }, [cancelTask, refetchRunningTasks]);

  const handleRefreshAll = useCallback(() => {
    refetchStats();
    refetchPlans();
    refetchHistory();
    refetchRunningTasks();
  }, [refetchStats, refetchPlans, refetchHistory, refetchRunningTasks]);

  return (
    <div className="flex flex-col gap-6">
      {/* 页面标题和操作 */}
      <div className="flex items-center justify-between">
        <div className="flex items-center gap-3">
          <h1 className="text-2xl font-bold">备份恢复</h1>
          {/* 健康状态指示器（紧凑模式） */}
          <HealthStatusIndicator
            healthStatus={healthStatus}
            isLoading={healthLoading}
            onRefresh={handleRefreshHealth}
            isRefreshing={runHealthCheck.isPending}
            compact
          />
        </div>
        <div className="flex items-center gap-2">
          <Button
            variant="outline"
            size="sm"
            onClick={handleRefreshAll}
            className="gap-1"
          >
            <RefreshCw size={14} />
            刷新
          </Button>
          <Button onClick={() => { setEditPlan(null); setNewPlanOpen(true); }}>
            <Plus className="h-4 w-4 mr-2" />
            新建计划
          </Button>
        </div>
      </div>

      {/* 运行中任务面板 */}
      {runningTasks.length > 0 && (
        <RunningTasksPanel
          tasks={runningTasks}
          onCancel={handleCancelTask}
          onViewDetails={(taskId) => {
            // 查看任务详情 - 可以在这里添加导航或弹窗逻辑
            console.log('查看任务详情:', taskId);
          }}
        />
      )}

      {/* 健康状态详情（完整模式） */}
      <HealthStatusIndicator
        healthStatus={healthStatus}
        isLoading={healthLoading}
        onRefresh={handleRefreshHealth}
        isRefreshing={runHealthCheck.isPending}
        showDetails
      />

      {/* 统计卡片 */}
      <EnhancedStatsCards stats={stats} isLoading={statsLoading} />

      {/* 标签页 */}
      <Card>
        <CardHeader className="pb-0">
          <Tabs value={activeTab} onValueChange={setActiveTab}>
            <TabsList>
              <TabsTrigger value="plans">备份计划</TabsTrigger>
              <TabsTrigger value="history">备份历史</TabsTrigger>
            </TabsList>
          </Tabs>
        </CardHeader>
        <CardContent className="pt-6">
          {activeTab === 'plans' && (
            <BackupPlanList
              plans={plans}
              isLoading={plansLoading}
              onToggle={(id, enabled) => togglePlan.mutate({ id, enabled })}
              onRun={(id) => runBackup.mutate(id)}
              onEdit={handleEditPlan}
              onDelete={(id) => deletePlan.mutate(id)}
            />
          )}
          {activeTab === 'history' && (
            <BackupHistoryList
              history={history}
              isLoading={historyLoading}
              onRestore={(id) => setRestoreBackupId(id)}
              onDelete={(id, deleteFiles) => deleteHistory.mutate({ id, deleteFiles })}
            />
          )}
        </CardContent>
      </Card>

      {/* 新建/编辑计划对话框 */}
      <NewBackupPlanDialog
        open={newPlanOpen}
        onOpenChange={(open) => {
          setNewPlanOpen(open);
          if (!open) setEditPlan(null);
        }}
        onSubmit={handleSubmitPlan}
        isSubmitting={createPlan.isPending || updatePlan.isPending}
        editPlan={editPlan}
      />

      {/* 恢复对话框 */}
      {restoreBackupId && (
        <RestoreDialog
          open={!!restoreBackupId}
          onOpenChange={(open) => !open && setRestoreBackupId(null)}
          backupId={restoreBackupId}
        />
      )}
    </div>
  );
}
