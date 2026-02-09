'use client';

/**
 * 审计日志页面
 * 提供审计日志的查看、筛选、导出功能
 * 
 * 验收标准:
 * - 15.3: 能够按时间范围、用户、操作类型筛选日志
 * - 15.4: 能够导出日志为 CSV 格式
 */

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import { toast } from 'sonner';
import { Download, Settings, Trash2, RefreshCw } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import {
  AlertDialog,
  AlertDialogAction,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
  AlertDialogTrigger,
} from '@/components/ui/alert-dialog';
import {
  Sheet,
  SheetContent,
  SheetDescription,
  SheetHeader,
  SheetTitle,
  SheetTrigger,
} from '@/components/ui/sheet';
import { Label } from '@/components/ui/label';
import { Input } from '@/components/ui/input';
import { Switch } from '@/components/ui/switch';
import {
  AuditLogList,
  AuditLogFilters,
  AuditLogDetails,
  AuditStatsCards,
} from '@/components/audit';
import {
  useAuditLogs,
  useAuditStats,
  useActionTypes,
  useEntityTypes,
  useCleanupSettings,
  useUpdateCleanupSettings,
  useExecuteCleanup,
  useExportAuditLogs,
} from '@/hooks/useAudit';
import type { AuditLog, GetAuditLogsParams } from '@/types/audit';

export default function AuditPage() {
  const t = useTranslations('audit');
  const tCommon = useTranslations('common.actions');

  // 筛选参数
  const [filters, setFilters] = useState<GetAuditLogsParams>({
    page: 1,
    pageSize: 20,
  });

  // 详情弹窗
  const [selectedLog, setSelectedLog] = useState<AuditLog | null>(null);
  const [detailsOpen, setDetailsOpen] = useState(false);

  // 设置面板
  const [settingsOpen, setSettingsOpen] = useState(false);
  const [retentionDays, setRetentionDays] = useState<number>(90);

  // 数据查询
  const { data: logsData, isLoading: logsLoading, refetch: refetchLogs } = useAuditLogs(filters);
  const { data: stats, isLoading: statsLoading } = useAuditStats();
  const { data: actionTypes } = useActionTypes();
  const { data: entityTypes } = useEntityTypes();
  const { data: cleanupSettings, isLoading: settingsLoading } = useCleanupSettings();

  // 操作
  const updateSettings = useUpdateCleanupSettings();
  const executeCleanup = useExecuteCleanup();
  const exportLogs = useExportAuditLogs();

  // 处理页码变化
  const handlePageChange = (page: number) => {
    setFilters((prev) => ({ ...prev, page }));
  };

  // 处理筛选变化
  const handleFiltersChange = (newFilters: GetAuditLogsParams) => {
    setFilters(newFilters);
  };

  // 查看详情
  const handleViewDetails = (log: AuditLog) => {
    setSelectedLog(log);
    setDetailsOpen(true);
  };

  // 导出日志
  const handleExport = async () => {
    try {
      await exportLogs.mutateAsync({
        userId: filters.userId,
        action: filters.action,
        entityType: filters.entityType,
        startTime: filters.startTime,
        endTime: filters.endTime,
      });
      toast.success(t('actions.exportSuccess'), {
        description: t('actions.exportSuccessDesc'),
      });
    } catch {
      toast.error(t('actions.exportFailed'), {
        description: t('actions.exportFailedDesc'),
      });
    }
  };

  // 更新清理设置
  const handleUpdateSettings = async (enabled: boolean) => {
    try {
      await updateSettings.mutateAsync({ enabled });
      toast.success(t('cleanup.settingsUpdated'));
    } catch {
      toast.error(t('cleanup.settingsUpdateFailed'));
    }
  };

  // 更新保留天数
  const handleUpdateRetentionDays = async () => {
    if (retentionDays < 1) {
      toast.error(t('cleanup.retentionMinError'));
      return;
    }
    try {
      await updateSettings.mutateAsync({ retentionDays });
      toast.success(t('cleanup.retentionUpdated'));
    } catch {
      toast.error(t('cleanup.settingsUpdateFailed'));
    }
  };

  // 执行清理
  const handleCleanup = async () => {
    try {
      const result = await executeCleanup.mutateAsync(undefined);
      toast.success(t('cleanup.cleanupSuccess'), {
        description: t('cleanup.cleanupSuccessDesc', { count: result.deletedCount }),
      });
      refetchLogs();
    } catch {
      toast.error(t('cleanup.cleanupFailed'), {
        description: t('cleanup.cleanupFailedDesc'),
      });
    }
  };

  // 初始化保留天数
  if (cleanupSettings && retentionDays !== cleanupSettings.retentionDays) {
    setRetentionDays(cleanupSettings.retentionDays);
  }

  return (
    <div className="flex-1 space-y-6 p-6">
      {/* 页面标题 */}
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-3xl font-bold tracking-tight">{t('title')}</h1>
          <p className="text-muted-foreground">
            {t('description')}
          </p>
        </div>
        <div className="flex items-center gap-2">
          {/* 刷新按钮 */}
          <Button
            variant="outline"
            size="icon"
            onClick={() => refetchLogs()}
            disabled={logsLoading}
          >
            <RefreshCw className={`h-4 w-4 ${logsLoading ? 'animate-spin' : ''}`} />
          </Button>

          {/* 导出按钮 */}
          <Button
            variant="outline"
            onClick={handleExport}
            disabled={exportLogs.isPending}
          >
            <Download className="mr-2 h-4 w-4" />
            {t('actions.exportCsv')}
          </Button>

          {/* 设置按钮 */}
          <Sheet open={settingsOpen} onOpenChange={setSettingsOpen}>
            <SheetTrigger asChild>
              <Button variant="outline" size="icon">
                <Settings className="h-4 w-4" />
              </Button>
            </SheetTrigger>
            <SheetContent>
              <SheetHeader>
                <SheetTitle>{t('cleanup.title')}</SheetTitle>
                <SheetDescription>
                  {t('cleanup.description')}
                </SheetDescription>
              </SheetHeader>
              <div className="mt-6 space-y-6">
                {/* 自动清理开关 */}
                <div className="flex items-center justify-between">
                  <div className="space-y-0.5">
                    <Label>{t('cleanup.autoCleanup')}</Label>
                    <p className="text-sm text-muted-foreground">
                      {t('cleanup.autoCleanupDesc')}
                    </p>
                  </div>
                  <Switch
                    checked={cleanupSettings?.enabled ?? true}
                    onCheckedChange={handleUpdateSettings}
                    disabled={settingsLoading || updateSettings.isPending}
                  />
                </div>

                {/* 保留天数 */}
                <div className="space-y-2">
                  <Label>{t('cleanup.retentionDays')}</Label>
                  <div className="flex gap-2">
                    <Input
                      type="number"
                      min={1}
                      value={retentionDays}
                      onChange={(e) => setRetentionDays(parseInt(e.target.value) || 90)}
                      className="w-24"
                    />
                    <Button
                      variant="outline"
                      onClick={handleUpdateRetentionDays}
                      disabled={updateSettings.isPending}
                    >
                      {tCommon('save')}
                    </Button>
                  </div>
                  <p className="text-sm text-muted-foreground">
                    {t('cleanup.retentionDaysHint')}
                  </p>
                </div>

                {/* 上次清理信息 */}
                {cleanupSettings?.lastCleanupTime && (
                  <div className="rounded-md bg-muted p-4 space-y-1">
                    <p className="text-sm font-medium">{t('cleanup.lastCleanup')}</p>
                    <p className="text-sm text-muted-foreground">
                      {t('cleanup.lastCleanupTime', { time: new Date(cleanupSettings.lastCleanupTime).toLocaleString() })}
                    </p>
                    {cleanupSettings.lastCleanupCount !== undefined && (
                      <p className="text-sm text-muted-foreground">
                        {t('cleanup.lastCleanupCount', { count: cleanupSettings.lastCleanupCount })}
                      </p>
                    )}
                  </div>
                )}

                {/* 手动清理 */}
                <div className="pt-4 border-t">
                  <AlertDialog>
                    <AlertDialogTrigger asChild>
                      <Button variant="destructive" className="w-full">
                        <Trash2 className="mr-2 h-4 w-4" />
                        {t('cleanup.executeCleanup')}
                      </Button>
                    </AlertDialogTrigger>
                    <AlertDialogContent>
                      <AlertDialogHeader>
                        <AlertDialogTitle>{t('cleanup.confirmCleanup')}</AlertDialogTitle>
                        <AlertDialogDescription>
                          {t('cleanup.confirmCleanupDesc', { days: retentionDays })}
                        </AlertDialogDescription>
                      </AlertDialogHeader>
                      <AlertDialogFooter>
                        <AlertDialogCancel>{tCommon('cancel')}</AlertDialogCancel>
                        <AlertDialogAction
                          onClick={handleCleanup}
                          className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
                        >
                          {t('cleanup.confirmAction')}
                        </AlertDialogAction>
                      </AlertDialogFooter>
                    </AlertDialogContent>
                  </AlertDialog>
                </div>
              </div>
            </SheetContent>
          </Sheet>
        </div>
      </div>

      {/* 统计卡片 */}
      <AuditStatsCards stats={stats} isLoading={statsLoading} />

      {/* 日志列表卡片 */}
      <Card>
        <CardHeader>
          <CardTitle>{t('list.title')}</CardTitle>
          <CardDescription>
            {t('list.description')}
          </CardDescription>
        </CardHeader>
        <CardContent className="space-y-4">
          {/* 筛选器 */}
          <AuditLogFilters
            filters={filters}
            onFiltersChange={handleFiltersChange}
            actionTypes={actionTypes}
            entityTypes={entityTypes}
            isLoading={logsLoading}
          />

          {/* 日志列表 */}
          <AuditLogList
            logs={logsData?.items ?? []}
            pagination={logsData?.pagination ?? { page: 1, pageSize: 20, total: 0, totalPages: 0 }}
            onPageChange={handlePageChange}
            onViewDetails={handleViewDetails}
            isLoading={logsLoading}
          />
        </CardContent>
      </Card>

      {/* 详情弹窗 */}
      <AuditLogDetails
        log={selectedLog}
        open={detailsOpen}
        onClose={() => setDetailsOpen(false)}
      />
    </div>
  );
}
