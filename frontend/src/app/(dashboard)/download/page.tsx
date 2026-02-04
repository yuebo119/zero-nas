'use client';

/**
 * 下载中心页面
 * 提供 HTTP/HTTPS 下载任务管理功能
 */

import { useState } from 'react';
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
} from '@/components/download';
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
  const [activeTab, setActiveTab] = useState<string>('all');
  const [newDownloadOpen, setNewDownloadOpen] = useState(false);
  const [selectedIds, setSelectedIds] = useState<Set<string>>(new Set());
  const [deleteDialogOpen, setDeleteDialogOpen] = useState(false);

  // 查询
  const { data: stats, isLoading: statsLoading } = useDownloadStats();
  const { data: tasks = [], isLoading: tasksLoading } = useDownloadTasks(
    activeTab === 'all' ? undefined : (activeTab as DownloadStatus)
  );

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
        <h1 className="text-2xl font-bold">下载中心</h1>
        <Button onClick={() => setNewDownloadOpen(true)}>
          <Plus className="h-4 w-4 mr-2" />
          新建下载
        </Button>
      </div>

      {/* 统计卡片 */}
      <DownloadStatsCards stats={stats} isLoading={statsLoading} />

      {/* 下载任务列表 */}
      <Card>
        <CardHeader className="pb-0">
          <div className="flex items-center justify-between">
            <Tabs value={activeTab} onValueChange={setActiveTab}>
              <TabsList>
                <TabsTrigger value="all">全部</TabsTrigger>
                <TabsTrigger value="Downloading">下载中</TabsTrigger>
                <TabsTrigger value="Paused">已暂停</TabsTrigger>
                <TabsTrigger value="Completed">已完成</TabsTrigger>
                <TabsTrigger value="Failed">失败</TabsTrigger>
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
                  {isAllSelected ? '取消全选' : '全选'}
                </Button>
                
                {selectedIds.size > 0 && (
                  <>
                    <span className="text-sm text-muted-foreground">
                      已选 {selectedIds.size} 项
                    </span>
                    {hasDownloading && (
                      <Button
                        variant="outline"
                        size="sm"
                        onClick={handleBatchPause}
                        className="gap-1"
                      >
                        <Pause className="h-4 w-4" />
                        暂停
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
                        继续
                      </Button>
                    )}
                    <Button
                      variant="outline"
                      size="sm"
                      onClick={() => setDeleteDialogOpen(true)}
                      className="gap-1 text-destructive hover:text-destructive"
                    >
                      <Trash2 className="h-4 w-4" />
                      删除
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
        </CardContent>
      </Card>

      {/* 批量删除确认对话框 */}
      <AlertDialog open={deleteDialogOpen} onOpenChange={setDeleteDialogOpen}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>批量删除下载任务</AlertDialogTitle>
            <AlertDialogDescription>
              确定要删除选中的 {selectedIds.size} 个下载任务吗？
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>取消</AlertDialogCancel>
            <AlertDialogAction onClick={() => handleBatchDelete(false)}>
              仅删除任务
            </AlertDialogAction>
            <AlertDialogAction
              onClick={() => handleBatchDelete(true)}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
            >
              删除任务和文件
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
