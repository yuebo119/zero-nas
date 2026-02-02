'use client';

/**
 * 下载中心页面
 * 提供 HTTP/HTTPS 下载任务管理功能
 */

import { useState } from 'react';
import { Plus } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader } from '@/components/ui/card';
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs';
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
          <Tabs value={activeTab} onValueChange={setActiveTab}>
            <TabsList>
              <TabsTrigger value="all">全部</TabsTrigger>
              <TabsTrigger value="Downloading">下载中</TabsTrigger>
              <TabsTrigger value="Paused">已暂停</TabsTrigger>
              <TabsTrigger value="Completed">已完成</TabsTrigger>
              <TabsTrigger value="Failed">失败</TabsTrigger>
            </TabsList>
          </Tabs>
        </CardHeader>
        <CardContent className="pt-6">
          <DownloadTaskList
            tasks={tasks}
            isLoading={tasksLoading}
            onPause={(id) => pauseDownload.mutate(id)}
            onResume={(id) => resumeDownload.mutate(id)}
            onCancel={(id) => cancelDownload.mutate(id)}
            onRetry={(id) => retryDownload.mutate(id)}
            onDelete={(id, deleteFile) => deleteDownload.mutate({ id, deleteFile })}
          />
        </CardContent>
      </Card>

      {/* 新建下载对话框 */}
      <NewDownloadDialog
        open={newDownloadOpen}
        onOpenChange={setNewDownloadOpen}
        onSubmit={async (url, fileName) => {
          await createDownload.mutateAsync({ url, fileName });
        }}
        isSubmitting={createDownload.isPending}
      />
    </div>
  );
}
