'use client';

/**
 * 下载中心页面
 * 提供 HTTP/HTTPS 下载任务管理功能
 */

import { useState, useEffect } from 'react';
import { useTranslations } from 'next-intl';
import { Plus, Pause, Play, Trash2, CheckSquare, Square } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader } from '@/components/ui/card';
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs';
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
import {
  DownloadStatsCards,
  DownloadTaskList,
  NewDownloadDialog,
  TorrentTaskPanel,
} from '@/components/download';
import { Pagination } from '@/components/common';
import {
  useDownloadStats,
  useDownloadTasks,
  useCreateDownload,
  usePauseDownload,
  useResumeDownload,
  useCancelDownload,
  useRetryDownload,
  useDeleteDownload,
} from '@/hooks/useDownload';
import type { DownloadStatus } from '@/types/download';

export default function DownloadPage() {
  const t = useTranslations('download');
  const tc = useTranslations('common.actions');

  const [activeTab, setActiveTab] = useState<string>('all');
  const [protocol, setProtocol] = useState<'http' | 'torrent'>('http');
  const [page, setPage] = useState(1);
  const [newDownloadOpen, setNewDownloadOpen] = useState(false);
  const [selectedIds, setSelectedIds] = useState<Set<string>>(new Set());
  const [deleteDialogOpen, setDeleteDialogOpen] = useState(false);

  const statusFilter = activeTab === 'all' ? undefined : (activeTab as DownloadStatus);

  // 查询
  const { data: stats, isLoading: statsLoading } = useDownloadStats();
  const { data: tasksData, isLoading: tasksLoading, isFetching: isTasksFetching } = useDownloadTasks(statusFilter, page);
  const tasks = tasksData?.items ?? [];

  // 切换状态筛选时回到第一页；翻页后清空选择
  useEffect(() => {
    setPage(1);
  }, [activeTab]);

  useEffect(() => {
    setSelectedIds(new Set());
  }, [page]);

  // 操作
  const createDownload = useCreateDownload();
  const pauseDownload = usePauseDownload();
  const resumeDownload = useResumeDownload();
  const cancelDownload = useCancelDownload();
  const retryDownload = useRetryDownload();
  const deleteDownload = useDeleteDownload();

  // 全选/取消全选
  const isAllSelected = tasks.length > 0 && selectedIds.size === tasks.length;

  const handleSelectAll = () => {
    if (isAllSelected) {
      setSelectedIds(new Set());
    } else {
      setSelectedIds(new Set(tasks.map(t => t.id)));
    }
  };

  const handleSelectTask = (id: string, checked: boolean) => {
    const newSelected = new Set(selectedIds);
    if (checked) {
      newSelected.add(id);
    } else {
      newSelected.delete(id);
    }
    setSelectedIds(newSelected);
  };

  // 批量暂停
  const handleBatchPause = async () => {
    const downloadingIds = tasks
      .filter(t => selectedIds.has(t.id) && t.status === 'Downloading')
      .map(t => t.id);
    for (const id of downloadingIds) {
      await pauseDownload.mutateAsync(id);
    }
    setSelectedIds(new Set());
  };

  // 批量继续
  const handleBatchResume = async () => {
    const pausedIds = tasks
      .filter(t => selectedIds.has(t.id) && t.status === 'Paused')
      .map(t => t.id);
    for (const id of pausedIds) {
      await resumeDownload.mutateAsync(id);
    }
    setSelectedIds(new Set());
  };

  // 批量删除
  const handleBatchDelete = async (deleteFile: boolean) => {
    for (const id of selectedIds) {
      await deleteDownload.mutateAsync({ id, deleteFile });
    }
    setSelectedIds(new Set());
    setDeleteDialogOpen(false);
  };

  // 获取选中任务的状态统计
  const selectedTasks = tasks.filter(t => selectedIds.has(t.id));
  const hasDownloading = selectedTasks.some(t => t.status === 'Downloading');
  const hasPaused = selectedTasks.some(t => t.status === 'Paused');

  return (
    <div className="flex flex-col gap-6">
      {/* 页面标题 */}
      <div className="flex items-center justify-between">
        <h1 className="text-2xl font-bold">{t('title')}</h1>
        {protocol === 'http' && (
          <Button onClick={() => setNewDownloadOpen(true)}>
            <Plus className="h-4 w-4 mr-2" />
            {t('actions.newDownload')}
          </Button>
        )}
      </div>

      {/* 协议切换：HTTP 下载 / BT·PT（磁力与种子） */}
      <Tabs value={protocol} onValueChange={(v) => setProtocol(v as 'http' | 'torrent')}>
        <TabsList>
          <TabsTrigger value="http">{t('protocols.http')}</TabsTrigger>
          <TabsTrigger value="torrent">{t('protocols.torrent')}</TabsTrigger>
        </TabsList>
      </Tabs>

      {protocol === 'torrent' && <TorrentTaskPanel />}

      {protocol === 'http' && (
        <>
      {/* 统计卡片 */}
      <DownloadStatsCards stats={stats} isLoading={statsLoading} />

      {/* 下载任务列表 */}
      <Card>
        <CardHeader className="pb-0">
          <div className="flex items-center justify-between">
            <Tabs value={activeTab} onValueChange={setActiveTab}>
              <TabsList>
                <TabsTrigger value="all">{t('tabs.all')}</TabsTrigger>
                <TabsTrigger value="Downloading">{t('tabs.downloading')}</TabsTrigger>
                <TabsTrigger value="Paused">{t('tabs.paused')}</TabsTrigger>
                <TabsTrigger value="Completed">{t('tabs.completed')}</TabsTrigger>
                <TabsTrigger value="Failed">{t('tabs.failed')}</TabsTrigger>
              </TabsList>
            </Tabs>
            
            {/* 批量操作工具栏 */}
            {tasks.length > 0 && (
              <div className="flex items-center gap-2">
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={handleSelectAll}
                  className="gap-2"
                >
                  {isAllSelected ? (
                    <CheckSquare className="h-4 w-4" />
                  ) : (
                    <Square className="h-4 w-4" />
                  )}
                  {isAllSelected ? t('actions.deselectAll') : t('actions.selectAll')}
                </Button>
                
                {selectedIds.size > 0 && (
                  <>
                    <span className="text-sm text-muted-foreground">
                      {t('selected', { count: selectedIds.size })}
                    </span>
                    {hasDownloading && (
                      <Button
                        variant="outline"
                        size="sm"
                        onClick={handleBatchPause}
                        className="gap-1"
                      >
                        <Pause className="h-4 w-4" />
                        {t('actions.pause')}
                      </Button>
                    )}
                    {hasPaused && (
                      <Button
                        variant="outline"
                        size="sm"
                        onClick={handleBatchResume}
                        className="gap-1"
                      >
                        <Play className="h-4 w-4" />
                        {t('actions.resume')}
                      </Button>
                    )}
                    <Button
                      variant="outline"
                      size="sm"
                      onClick={() => setDeleteDialogOpen(true)}
                      className="gap-1 text-destructive hover:text-destructive"
                    >
                      <Trash2 className="h-4 w-4" />
                      {t('actions.delete')}
                    </Button>
                  </>
                )}
              </div>
            )}
          </div>
        </CardHeader>
        <CardContent className="pt-6">
          <DownloadTaskList
            tasks={tasks}
            isLoading={tasksLoading}
            selectedIds={selectedIds}
            onSelectTask={handleSelectTask}
            onPause={(id) => pauseDownload.mutate(id)}
            onResume={(id) => resumeDownload.mutate(id)}
            onCancel={(id) => cancelDownload.mutate(id)}
            onRetry={(id) => retryDownload.mutate(id)}
            onDelete={(id, deleteFile) => deleteDownload.mutate({ id, deleteFile })}
          />

          {/* 分页 */}
          {tasksData && tasksData.pagination.totalPages > 1 && (
            <Pagination
              page={tasksData.pagination.page}
              totalPages={tasksData.pagination.totalPages}
              total={tasksData.pagination.total}
              isFetching={isTasksFetching}
              onPageChange={setPage}
            />
          )}
        </CardContent>
      </Card>
        </>
      )}

      {/* 批量删除确认对话框 */}
      <AlertDialog open={deleteDialogOpen} onOpenChange={setDeleteDialogOpen}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('batchDelete.title')}</AlertDialogTitle>
            <AlertDialogDescription>
              {t('batchDelete.description', { count: selectedIds.size })}
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>{tc('cancel')}</AlertDialogCancel>
            <AlertDialogAction onClick={() => handleBatchDelete(false)}>
              {t('batchDelete.taskOnly')}
            </AlertDialogAction>
            <AlertDialogAction
              onClick={() => handleBatchDelete(true)}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
            >
              {t('batchDelete.taskAndFile')}
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>

      {/* 新建下载对话框 */}
      <NewDownloadDialog
        open={newDownloadOpen}
        onOpenChange={setNewDownloadOpen}
        onSubmit={async (url, fileName, savePath) => {
          await createDownload.mutateAsync({ url, fileName, savePath });
        }}
        isSubmitting={createDownload.isPending}
      />
    </div>
  );
}
