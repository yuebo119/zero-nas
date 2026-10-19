'use client';

/**
 * 备份恢复页面
 * 提供备份计划管理、备份历史查看、数据恢复和健康监控功能
 */

import { useState, useCallback } from 'react';
import { Plus, RefreshCw } from 'lucide-react';
import { useTranslations } from 'next-intl';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader } from '@/components/ui/card';
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs';
import {
  EnhancedStatsCards, BackupPlanList, BackupHistoryList,
  NewBackupPlanDialog, RestoreDialog, RunningTasksPanel, HealthStatusIndicator,
} from '@/components/backup';
import { Pagination } from '@/components/common';
import {
  useBackupStats, useBackupPlans, useBackupHistory, useCreateBackupPlan,
  useUpdateBackupPlan, useDeleteBackupPlan, useToggleBackupPlan, useRunBackup,
  useDeleteBackupHistory, useHealthStatus, useRunHealthCheck, useRunningTasks, useCancelBackupTask,
} from '@/hooks/useBackup';
import { useBackupHub } from '@/hooks/useBackupHub';
import type { BackupPlan, CreateBackupPlanRequest } from '@/types/backup';

export default function BackupPage() {
  const t = useTranslations('backup');
  const [activeTab, setActiveTab] = useState('plans');
  const [newPlanOpen, setNewPlanOpen] = useState(false);
  const [editPlan, setEditPlan] = useState<BackupPlan | null>(null);
  const [restoreBackupId, setRestoreBackupId] = useState<string | null>(null);

  // 查询
  const [plansPage, setPlansPage] = useState(1);
  const [historyPage, setHistoryPage] = useState(1);
  const { data: stats, isLoading: statsLoading, refetch: refetchStats } = useBackupStats();
  const { data: plansData, isLoading: plansLoading, refetch: refetchPlans } = useBackupPlans(plansPage);
  const { data: historyData, isLoading: historyLoading, refetch: refetchHistory } = useBackupHistory(undefined, historyPage);
  const { data: healthStatus, isLoading: healthLoading, refetch: refetchHealth } = useHealthStatus();
  const { data: runningTasks = [], refetch: refetchRunningTasks } = useRunningTasks();
  const plans = plansData?.items ?? [];
  const history = historyData?.items ?? [];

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
    onProgressUpdate: useCallback(() => { refetchRunningTasks(); }, [refetchRunningTasks]),
    onBackupCompleted: useCallback(() => { refetchStats(); refetchPlans(); refetchHistory(); refetchRunningTasks(); }, [refetchStats, refetchPlans, refetchHistory, refetchRunningTasks]),
    onBackupFailed: useCallback(() => { refetchStats(); refetchPlans(); refetchHistory(); refetchRunningTasks(); }, [refetchStats, refetchPlans, refetchHistory, refetchRunningTasks]),
  });

  const handleSubmitPlan = async (request: CreateBackupPlanRequest) => {
    if (editPlan) { await updatePlan.mutateAsync({ id: editPlan.id, request }); }
    else { await createPlan.mutateAsync(request); }
    setEditPlan(null);
  };

  const handleEditPlan = (plan: BackupPlan) => { setEditPlan(plan); setNewPlanOpen(true); };

  const handleRefreshHealth = useCallback(() => {
    runHealthCheck.mutate(undefined, { onSuccess: () => { refetchHealth(); } });
  }, [runHealthCheck, refetchHealth]);

  const handleCancelTask = useCallback((taskId: string) => {
    cancelTask.mutate(taskId, { onSuccess: () => { refetchRunningTasks(); } });
  }, [cancelTask, refetchRunningTasks]);

  const handleRefreshAll = useCallback(() => {
    refetchStats(); refetchPlans(); refetchHistory(); refetchRunningTasks();
  }, [refetchStats, refetchPlans, refetchHistory, refetchRunningTasks]);

  return (
    <div className="flex flex-col gap-6">
      {/* 页面标题和操作 */}
      <div className="flex items-center justify-between">
        <div className="flex items-center gap-3">
          <h1 className="text-2xl font-bold">{t('title')}</h1>
          <HealthStatusIndicator healthStatus={healthStatus} isLoading={healthLoading} onRefresh={handleRefreshHealth} isRefreshing={runHealthCheck.isPending} compact />
        </div>
        <div className="flex items-center gap-2">
          <Button variant="outline" size="sm" onClick={handleRefreshAll} className="gap-1">
            <RefreshCw size={14} />{t('actions.refresh')}
          </Button>
          <Button onClick={() => { setEditPlan(null); setNewPlanOpen(true); }}>
            <Plus className="h-4 w-4 mr-2" />{t('actions.newPlan')}
          </Button>
        </div>
      </div>

      {/* 运行中任务面板 */}
      {runningTasks.length > 0 && (
        <RunningTasksPanel tasks={runningTasks} onCancel={handleCancelTask} onViewDetails={(taskId) => { console.log('查看任务详情:', taskId); }} />
      )}

      {/* 健康状态详情 */}
      <HealthStatusIndicator healthStatus={healthStatus} isLoading={healthLoading} onRefresh={handleRefreshHealth} isRefreshing={runHealthCheck.isPending} showDetails />

      {/* 统计卡片 */}
      <EnhancedStatsCards stats={stats} isLoading={statsLoading} />

      {/* 标签页 */}
      <Card>
        <CardHeader className="pb-0">
          <Tabs value={activeTab} onValueChange={setActiveTab}>
            <TabsList>
              <TabsTrigger value="plans">{t('tabs.plans')}</TabsTrigger>
              <TabsTrigger value="history">{t('tabs.history')}</TabsTrigger>
            </TabsList>
          </Tabs>
        </CardHeader>
        <CardContent className="pt-6">
          {activeTab === 'plans' && (
            <>
              <BackupPlanList plans={plans} isLoading={plansLoading} onToggle={(id, enabled) => togglePlan.mutate({ id, enabled })} onRun={(id) => runBackup.mutate(id)} onEdit={handleEditPlan} onDelete={(id) => deletePlan.mutate(id)} onRestoreVersion={(id) => setRestoreBackupId(id)} />
              {plansData && plansData.pagination.totalPages > 1 && (
                <Pagination
                  page={plansData.pagination.page}
                  totalPages={plansData.pagination.totalPages}
                  total={plansData.pagination.total}
                  onPageChange={setPlansPage}
                />
              )}
            </>
          )}
          {activeTab === 'history' && (
            <>
              <BackupHistoryList history={history} isLoading={historyLoading} onRestore={(id) => setRestoreBackupId(id)} onDelete={(id, deleteFiles) => deleteHistory.mutate({ id, deleteFiles })} />
              {historyData && historyData.pagination.totalPages > 1 && (
                <Pagination
                  page={historyData.pagination.page}
                  totalPages={historyData.pagination.totalPages}
                  total={historyData.pagination.total}
                  onPageChange={setHistoryPage}
                />
              )}
            </>
          )}
        </CardContent>
      </Card>

      {/* 新建/编辑计划对话框 */}
      <NewBackupPlanDialog open={newPlanOpen} onOpenChange={(open) => { setNewPlanOpen(open); if (!open) setEditPlan(null); }} onSubmit={handleSubmitPlan} isSubmitting={createPlan.isPending || updatePlan.isPending} editPlan={editPlan} />

      {/* 恢复对话框 */}
      {restoreBackupId && (
        <RestoreDialog open={!!restoreBackupId} onOpenChange={(open) => !open && setRestoreBackupId(null)} backupId={restoreBackupId} />
      )}
    </div>
  );
}