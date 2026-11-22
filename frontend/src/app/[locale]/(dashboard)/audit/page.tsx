'use client';

/**
 * 审计日志页面
 * 提供审计日志的查看、筛选、导出功能
 *
 * 验收标准:
 * - 15.3: 能够按时间范围、用户、操作类型筛选日志
 * - 15.4: 能够导出日志为 CSV 格式
 */

import { useState, useMemo } from 'react';
import { useTranslations } from 'next-intl';
import { toast } from 'sonner';
import {
  Download, Settings, Trash2, RefreshCw, Shield, Activity,
  Clock, AlertTriangle, Search, SlidersHorizontal, X,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Switch } from '@/components/ui/switch';
import { Separator } from '@/components/ui/separator';
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs';
import {
  AlertDialog, AlertDialogAction, AlertDialogCancel,
  AlertDialogContent, AlertDialogDescription, AlertDialogFooter,
  AlertDialogHeader, AlertDialogTitle, AlertDialogTrigger,
} from '@/components/ui/alert-dialog';
import {
  Sheet, SheetContent, SheetDescription, SheetHeader, SheetTitle, SheetTrigger,
} from '@/components/ui/sheet';
import {
  Popover, PopoverContent, PopoverTrigger,
} from '@/components/ui/popover';
import {
  AuditLogList, AuditLogFilters, AuditLogDetails, AuditStatsCards,
} from '@/components/audit';
import {
  useAuditLogs, useAuditStats, useActionTypes, useEntityTypes,
  useCleanupSettings, useUpdateCleanupSettings, useExecuteCleanup,
  useExportAuditLogs,
} from '@/hooks/useAudit';
import type { AuditLog, GetAuditLogsParams } from '@/types/audit';

export default function AuditPage() {
  const t = useTranslations('audit');
  const tCommon = useTranslations('common.actions');

  const [filters, setFilters] = useState<GetAuditLogsParams>({ page: 1, pageSize: 20 });
  const [selectedLog, setSelectedLog] = useState<AuditLog | null>(null);
  const [detailsOpen, setDetailsOpen] = useState(false);
  const [settingsOpen, setSettingsOpen] = useState(false);
  const [retentionDays, setRetentionDays] = useState<number>(90);
  const [searchQuery, setSearchQuery] = useState('');
  const [activeTab, setActiveTab] = useState('all');
  const [filtersVisible, setFiltersVisible] = useState(false);

  const { data: logsData, isLoading: logsLoading, refetch: refetchLogs } = useAuditLogs(filters);
  const { data: stats, isLoading: statsLoading } = useAuditStats();
  const { data: actionTypes } = useActionTypes();
  const { data: entityTypes } = useEntityTypes();
  const { data: cleanupSettings, isLoading: settingsLoading } = useCleanupSettings();

  const updateSettings = useUpdateCleanupSettings();
  const executeCleanup = useExecuteCleanup();
  const exportLogs = useExportAuditLogs();

  // 活跃筛选条件数
  const activeFilterCount = useMemo(() => {
    let count = 0;
    if (filters.userId) count++;
    if (filters.action) count++;
    if (filters.entityType) count++;
    if (filters.startTime) count++;
    if (filters.endTime) count++;
    return count;
  }, [filters]);

  const handlePageChange = (page: number) => setFilters((prev) => ({ ...prev, page }));

  const handleFiltersChange = (newFilters: GetAuditLogsParams) => setFilters(newFilters);

  const handleViewDetails = (log: AuditLog) => {
    setSelectedLog(log);
    setDetailsOpen(true);
  };

  const handleSearch = () => {
    setFilters((prev) => ({ ...prev, search: searchQuery || undefined, page: 1 }));
  };

  const handleTabChange = (tab: string) => {
    setActiveTab(tab);
    if (tab === 'all') {
      setFilters((prev) => ({ ...prev, entityType: undefined, page: 1 }));
    } else {
      setFilters((prev) => ({ ...prev, entityType: tab, page: 1 }));
    }
  };

  const handleClearFilters = () => {
    setFilters({ page: 1, pageSize: 20 });
    setSearchQuery('');
    setActiveTab('all');
  };

  const handleExport = async () => {
    try {
      await exportLogs.mutateAsync({
        userId: filters.userId,
        action: filters.action,
        entityType: filters.entityType,
        startTime: filters.startTime,
        endTime: filters.endTime,
      });
      toast.success(t('actions.exportSuccess'), { description: t('actions.exportSuccessDesc') });
    } catch {
      toast.error(t('actions.exportFailed'), { description: t('actions.exportFailedDesc') });
    }
  };

  const handleUpdateSettings = async (enabled: boolean) => {
    try {
      await updateSettings.mutateAsync({ enabled });
      toast.success(t('cleanup.settingsUpdated'));
    } catch {
      toast.error(t('cleanup.settingsUpdateFailed'));
    }
  };

  const handleUpdateRetentionDays = async () => {
    if (retentionDays < 1) { toast.error(t('cleanup.retentionMinError')); return; }
    try {
      await updateSettings.mutateAsync({ retentionDays });
      toast.success(t('cleanup.retentionUpdated'));
    } catch {
      toast.error(t('cleanup.settingsUpdateFailed'));
    }
  };

  const handleCleanup = async () => {
    try {
      const result = await executeCleanup.mutateAsync(undefined);
      toast.success(t('cleanup.cleanupSuccess'), {
        description: t('cleanup.cleanupSuccessDesc', { count: result.deletedCount }),
      });
      refetchLogs();
    } catch {
      toast.error(t('cleanup.cleanupFailed'), { description: t('cleanup.cleanupFailedDesc') });
    }
  };

  if (cleanupSettings && retentionDays !== cleanupSettings.retentionDays) {
    setRetentionDays(cleanupSettings.retentionDays);
  }

  return (
    <div className="flex-1 space-y-6 p-6">
      {/* ===== 页面 Header ===== */}
      <div className="flex flex-col gap-4 md:flex-row md:items-center md:justify-between">
        <div className="space-y-1">
          <div className="flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-primary/10">
              <Shield className="h-5 w-5 text-primary" />
            </div>
            <div>
              <h1 className="text-2xl font-bold tracking-tight">{t('title')}</h1>
              <p className="text-sm text-muted-foreground">{t('description')}</p>
            </div>
          </div>
        </div>
        <div className="flex items-center gap-2">
          <Button variant="outline" size="sm" onClick={() => refetchLogs()} disabled={logsLoading}>
            <RefreshCw className={`mr-1.5 h-3.5 w-3.5 ${logsLoading ? 'animate-spin' : ''}`} />
            {tCommon('refresh')}
          </Button>
          <Button variant="outline" size="sm" onClick={handleExport} disabled={exportLogs.isPending}>
            <Download className="mr-1.5 h-3.5 w-3.5" />
            {t('actions.exportCsv')}
          </Button>
          <Sheet open={settingsOpen} onOpenChange={setSettingsOpen}>
            <SheetTrigger asChild>
              <Button variant="outline" size="icon" className="h-8 w-8">
                <Settings className="h-3.5 w-3.5" />
              </Button>
            </SheetTrigger>
            <SheetContent>
              <SheetHeader>
                <SheetTitle>{t('cleanup.title')}</SheetTitle>
                <SheetDescription>{t('cleanup.description')}</SheetDescription>
              </SheetHeader>
              <div className="mt-6 space-y-6">
                <div className="flex items-center justify-between">
                  <div className="space-y-0.5">
                    <Label>{t('cleanup.autoCleanup')}</Label>
                    <p className="text-xs text-muted-foreground">{t('cleanup.autoCleanupDesc')}</p>
                  </div>
                  <Switch
                    checked={cleanupSettings?.enabled ?? true}
                    onCheckedChange={handleUpdateSettings}
                    disabled={settingsLoading || updateSettings.isPending}
                  />
                </div>
                <Separator />
                <div className="space-y-2">
                  <Label>{t('cleanup.retentionDays')}</Label>
                  <div className="flex gap-2">
                    <Input type="number" min={1} value={retentionDays}
                      onChange={(e) => setRetentionDays(parseInt(e.target.value) || 90)} className="w-24" />
                    <Button variant="outline" size="sm" onClick={handleUpdateRetentionDays}
                      disabled={updateSettings.isPending}>{tCommon('save')}</Button>
                  </div>
                  <p className="text-xs text-muted-foreground">{t('cleanup.retentionDaysHint')}</p>
                </div>
                {cleanupSettings?.lastCleanupTime && (
                  <div className="rounded-lg border bg-muted/30 p-4 space-y-1">
                    <p className="text-sm font-medium">{t('cleanup.lastCleanup')}</p>
                    <p className="text-xs text-muted-foreground">
                      {t('cleanup.lastCleanupTime', { time: new Date(cleanupSettings.lastCleanupTime).toLocaleString() })}
                    </p>
                    {cleanupSettings.lastCleanupCount !== undefined && (
                      <p className="text-xs text-muted-foreground">
                        {t('cleanup.lastCleanupCount', { count: cleanupSettings.lastCleanupCount })}
                      </p>
                    )}
                  </div>
                )}
                <Separator />
                <AlertDialog>
                  <AlertDialogTrigger asChild>
                    <Button variant="destructive" size="sm" className="w-full">
                      <Trash2 className="mr-2 h-3.5 w-3.5" />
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
                      <AlertDialogAction onClick={handleCleanup}
                        className="bg-destructive text-destructive-foreground hover:bg-destructive/90">
                        {t('cleanup.confirmAction')}
                      </AlertDialogAction>
                    </AlertDialogFooter>
                  </AlertDialogContent>
                </AlertDialog>
              </div>
            </SheetContent>
          </Sheet>
        </div>
      </div>

      {/* ===== 统计概览 ===== */}
      <div className="grid gap-4 md:grid-cols-4">
        <Card>
          <CardHeader className="flex flex-row items-center justify-between pb-2">
            <CardTitle className="text-sm font-medium text-muted-foreground">{t('stats.totalLogs')}</CardTitle>
            <Activity className="h-4 w-4 text-muted-foreground" />
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold">{statsLoading ? '...' : (stats?.totalCount ?? 0).toLocaleString()}</div>
            <p className="mt-1 text-xs text-muted-foreground">{t('stats.totalLogsDesc')}</p>
          </CardContent>
        </Card>
        <Card>
          <CardHeader className="flex flex-row items-center justify-between pb-2">
            <CardTitle className="text-sm font-medium text-muted-foreground">{t('stats.todayLogs')}</CardTitle>
            <Clock className="h-4 w-4 text-blue-500" />
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold text-blue-600">{statsLoading ? '...' : (stats?.todayCount ?? 0).toLocaleString()}</div>
            <p className="mt-1 text-xs text-muted-foreground">{t('stats.todayLogsDesc')}</p>
          </CardContent>
        </Card>
        <Card>
          <CardHeader className="flex flex-row items-center justify-between pb-2">
            <CardTitle className="text-sm font-medium text-muted-foreground">{t('stats.weekLogs')}</CardTitle>
            <Shield className="h-4 w-4 text-green-500" />
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold text-green-600">{statsLoading ? '...' : (stats?.weekCount ?? 0).toLocaleString()}</div>
            <p className="mt-1 text-xs text-muted-foreground">{t('stats.weekLogsDesc')}</p>
          </CardContent>
        </Card>
        <Card>
          <CardHeader className="flex flex-row items-center justify-between pb-2">
            <CardTitle className="text-sm font-medium text-muted-foreground">{t('stats.actionTypes')}</CardTitle>
            <AlertTriangle className="h-4 w-4 text-amber-500" />
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold text-amber-600">
              {statsLoading ? '...' : Object.keys(stats?.byAction ?? {}).length}
            </div>
            <p className="mt-1 text-xs text-muted-foreground">{t('stats.actionTypesDesc')}</p>
          </CardContent>
        </Card>
      </div>

      {/* ===== 命令栏：搜索 + 筛选 + 标签 ===== */}
      <Card>
        <CardContent className="p-4">
          <div className="flex flex-col gap-3">
            {/* 搜索栏 + 操作 */}
            <div className="flex items-center gap-2">
              <div className="relative flex-1">
                <Search className="absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground" />
                <Input
                  placeholder={t('filters.searchPlaceholder')}
                  value={searchQuery}
                  onChange={(e) => setSearchQuery(e.target.value)}
                  onKeyDown={(e) => e.key === 'Enter' && handleSearch()}
                  className="pl-9 h-9"
                />
              </div>
              <Popover open={filtersVisible} onOpenChange={setFiltersVisible}>
                <PopoverTrigger asChild>
                  <Button variant="outline" size="sm" className="relative">
                    <SlidersHorizontal className="mr-1.5 h-3.5 w-3.5" />
                    {t('filters.filter')}
                    {activeFilterCount > 0 && (
                      <Badge variant="secondary" className="ml-1.5 h-5 w-5 rounded-full p-0 text-[10px]">
                        {activeFilterCount}
                      </Badge>
                    )}
                  </Button>
                </PopoverTrigger>
                <PopoverContent className="w-80 p-0" align="end">
                  <div className="p-4">
                    <AuditLogFilters
                      filters={filters}
                      onFiltersChange={(f) => { handleFiltersChange(f); setFiltersVisible(false); }}
                      actionTypes={actionTypes}
                      entityTypes={entityTypes}
                      isLoading={logsLoading}
                    />
                  </div>
                </PopoverContent>
              </Popover>
              {activeFilterCount > 0 && (
                <Button variant="ghost" size="sm" onClick={handleClearFilters} className="text-muted-foreground">
                  <X className="mr-1 h-3.5 w-3.5" />
                  {t('filters.clearFilters')}
                </Button>
              )}
            </div>

            {/* 实体类型标签页 */}
            <Tabs value={activeTab} onValueChange={handleTabChange}>
              <TabsList className="h-8">
                <TabsTrigger value="all" className="text-xs px-3 h-7">{t('filters.entityAll')}</TabsTrigger>
                <TabsTrigger value="User" className="text-xs px-3 h-7">{t('filters.entityUser')}</TabsTrigger>
                <TabsTrigger value="File" className="text-xs px-3 h-7">{t('filters.entityFile')}</TabsTrigger>
                <TabsTrigger value="ShareLink" className="text-xs px-3 h-7">{t('filters.entityShareLink')}</TabsTrigger>
                <TabsTrigger value="System" className="text-xs px-3 h-7">{t('filters.entitySystem')}</TabsTrigger>
                <TabsTrigger value="Setting" className="text-xs px-3 h-7">{t('filters.entitySetting')}</TabsTrigger>
              </TabsList>
            </Tabs>
          </div>
        </CardContent>
      </Card>

      {/* ===== 日志列表 ===== */}
      <Card>
        <CardHeader className="pb-3">
          <div className="flex items-center justify-between">
            <CardTitle className="text-base">
              {t('list.title')}
              {logsData?.pagination && (
                <Badge variant="outline" className="ml-2 font-normal">
                  {t('list.countBadge', { count: logsData.pagination.total.toLocaleString() })}
                </Badge>
              )}
            </CardTitle>
          </div>
        </CardHeader>
        <CardContent className="pt-0">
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
