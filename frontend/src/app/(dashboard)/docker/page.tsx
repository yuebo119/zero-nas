'use client';

/**
 * Docker 管理页面
 * 提供容器、镜像、网络和卷的管理功能
 */

import { useState } from 'react';
import { Box, Image, Download, Trash2, AlertCircle, Network, HardDrive, Plus } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader } from '@/components/ui/card';
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs';
import {
  DockerStatsCards,
  ContainerList,
  ImageList,
  ContainerLogsDialog,
  PullImageDialog,
  CreateContainerDialog,
  NetworkList,
  VolumeList,
} from '@/components/docker';
import {
  useDockerStatus,
  useDockerStats,
  useContainers,
  useImages,
  useStartContainer,
  useStopContainer,
  useRestartContainer,
  useRemoveContainer,
  useRemoveImage,
  usePullImage,
  usePruneImages,
} from '@/hooks/useDocker';

export default function DockerPage() {
  const [activeTab, setActiveTab] = useState('containers');
  const [logsDialog, setLogsDialog] = useState<{ open: boolean; id: string; name: string }>({
    open: false,
    id: '',
    name: '',
  });
  const [pullDialog, setPullDialog] = useState(false);
  const [createContainerDialog, setCreateContainerDialog] = useState(false);

  // 查询
  const { data: status } = useDockerStatus();
  const { data: stats, isLoading: statsLoading } = useDockerStats();
  const { data: containers = [], isLoading: containersLoading } = useContainers();
  const { data: images = [], isLoading: imagesLoading } = useImages();

  // 操作
  const startContainer = useStartContainer();
  const stopContainer = useStopContainer();
  const restartContainer = useRestartContainer();
  const removeContainer = useRemoveContainer();
  const removeImage = useRemoveImage();
  const pullImage = usePullImage();
  const pruneImages = usePruneImages();

  // Docker 不可用时显示提示
  if (status && !status.available) {
    return (
      <div className="flex flex-col gap-6">
        <div className="flex items-center justify-between">
          <h1 className="text-2xl font-bold">Docker 管理</h1>
        </div>
        <Card>
          <CardContent className="flex flex-col items-center justify-center py-12">
            <AlertCircle className="h-12 w-12 text-muted-foreground mb-4" />
            <h3 className="text-lg font-medium mb-2">Docker 服务不可用</h3>
            <p className="text-muted-foreground text-center max-w-md">
              无法连接到 Docker 服务。请确保 Docker Desktop 已启动，或者 Docker 守护进程正在运行。
            </p>
          </CardContent>
        </Card>
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-6">
      {/* 页面标题 */}
      <div className="flex items-center justify-between">
        <h1 className="text-2xl font-bold">Docker 管理</h1>
        <div className="flex items-center gap-2">
          <Button onClick={() => setCreateContainerDialog(true)}>
            <Plus className="h-4 w-4 mr-2" />
            创建容器
          </Button>
          <Button variant="outline" onClick={() => setPullDialog(true)}>
            <Download className="h-4 w-4 mr-2" />
            拉取镜像
          </Button>
          <Button
            variant="outline"
            onClick={() => pruneImages.mutate()}
            disabled={pruneImages.isPending}
          >
            <Trash2 className="h-4 w-4 mr-2" />
            清理未使用镜像
          </Button>
        </div>
      </div>

      {/* 统计卡片 */}
      <DockerStatsCards 
        stats={stats} 
        isLoading={statsLoading} 
        onCardClick={(filter) => {
          if (filter === 'images') {
            setActiveTab('images');
          } else {
            setActiveTab('containers');
            // 可以通过 URL 参数或状态传递筛选条件
          }
        }}
      />

      {/* 容器、镜像、网络和卷标签页 */}
      <Card>
        <CardHeader className="pb-0">
          <Tabs value={activeTab} onValueChange={setActiveTab}>
            <TabsList>
              <TabsTrigger value="containers" className="flex items-center gap-2">
                <Box className="h-4 w-4" />
                容器
              </TabsTrigger>
              <TabsTrigger value="images" className="flex items-center gap-2">
                <Image className="h-4 w-4" />
                镜像
              </TabsTrigger>
              <TabsTrigger value="networks" className="flex items-center gap-2">
                <Network className="h-4 w-4" />
                网络
              </TabsTrigger>
              <TabsTrigger value="volumes" className="flex items-center gap-2">
                <HardDrive className="h-4 w-4" />
                卷
              </TabsTrigger>
            </TabsList>
          </Tabs>
        </CardHeader>
        <CardContent className="pt-6">
          {activeTab === 'containers' && (
            <ContainerList
              containers={containers}
              isLoading={containersLoading}
              onStart={(id) => startContainer.mutate(id)}
              onStop={(id) => stopContainer.mutate(id)}
              onRestart={(id) => restartContainer.mutate(id)}
              onRemove={(id, force) => removeContainer.mutate({ id, force })}
              onViewLogs={(id) => {
                const container = containers.find((c) => c.id === id);
                setLogsDialog({
                  open: true,
                  id,
                  name: container?.name || id,
                });
              }}
            />
          )}
          {activeTab === 'images' && (
            <ImageList
              images={images}
              isLoading={imagesLoading}
              onRemove={(id, force) => removeImage.mutate({ id, force })}
            />
          )}
          {activeTab === 'networks' && <NetworkList />}
          {activeTab === 'volumes' && <VolumeList />}
        </CardContent>
      </Card>

      {/* 容器日志对话框 */}
      <ContainerLogsDialog
        containerId={logsDialog.id}
        containerName={logsDialog.name}
        open={logsDialog.open}
        onOpenChange={(open) => setLogsDialog({ ...logsDialog, open })}
      />

      {/* 拉取镜像对话框 */}
      <PullImageDialog
        open={pullDialog}
        onOpenChange={setPullDialog}
        onPull={async (imageName, tag) => {
          await pullImage.mutateAsync({ imageName, tag });
        }}
        isPulling={pullImage.isPending}
      />

      {/* 创建容器对话框 */}
      <CreateContainerDialog
        open={createContainerDialog}
        onOpenChange={setCreateContainerDialog}
      />
    </div>
  );
}
