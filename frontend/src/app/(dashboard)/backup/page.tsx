'use client';

/**
 * 备份恢复页面
 * 提供备份计划管理、备份历史查看和数据恢复功能
 */

import { useState } from 'react';
import { Plus } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader } from '@/components/ui/card';
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs';
import {
  BackupStatsCards,
  BackupPlanList,
  BackupHistoryList,
  NewBackupPlanDialog,
  RestoreDialog,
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
} from '@/hooks/useBackup';
import type { BackupPlan, CreateBackupPlanRequest } from '@/types/backup';

export default function BackupPage() {
  const [activeTab, setActiveTab] = useState('plans');
  const [newPlanOpen, setNewPlanOpen] = useState(false);
  const [editPlan, setEditPlan] = useState<BackupPlan | null>(null);
  const [restoreBackupId, setRestoreBackupId] = useState<string | null>(null);

  // 查询
  const { data: stats, isLoading: statsLoading } = useBackupStats();
  const { data: plans = [], isLoading: plansLoading } = useBackupPlans();
  const { data: history = [], isLoading: historyLoading } = useBackupHistory();

  // 操作
  const createPlan = useCreateBackupPlan();
  const updatePlan = useUpdateBackupPlan();
  const deletePlan = useDeleteBackupPlan();
  const togglePlan = useToggleBackupPlan();
  const runBackup = useRunBackup();
  const deleteHistory = useDeleteBackupHistory();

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

  return (
    <div className="flex flex-col gap-6">
      {/* 页面标题 */}
      <div className="flex items-center justify-between">
        <h1 className="text-2xl font-bold">备份恢复</h1>
        <Button onClick={() => { setEditPlan(null); setNewPlanOpen(true); }}>
          <Plus className="h-4 w-4 mr-2" />
          新建计划
        </Button>
      </div>

      {/* 统计卡片 */}
      <BackupStatsCards stats={stats} isLoading={statsLoading} />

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
