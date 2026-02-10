'use client';

/**
 * Docker 管理页面
 *
 * 提供容器、镜像、网络、卷和 Compose 项目的管理功能。
 * 使用 Tabs 组织 5 个标签页：
 * 1. Containers - 容器管理
 * 2. Images - 镜像管理
 * 3. Networks - 网络管理
 * 4. Volumes - 卷管理
 * 5. Compose - Docker Compose 项目管理（Requirements: 10.1）
 */

import { useState, useCallback } from 'react';
import {
  Box,
  Image,
  Download,
  Trash2,
  AlertCircle,
  Network,
  HardDrive,
  Plus,
  Layers,
  FileUp,
} from 'lucide-react';
import { useTranslations } from 'next-intl';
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
import { ComposeTab } from '@/components/docker/compose';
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
import { CreateComposeProjectDialog } from '@/components/docker/compose/CreateComposeProjectDialog';
import { ComposeTemplateGallery, ComposeTemplateDeployDialog } from '@/components/docker/compose';
import type { ComposeTemplate } from '@/types/compose';

// ============================================
// Docker 管理页面标签页类型
// ============================================

/** Docker 管理页面支持的标签页 */
type DockerTab = 'containers' | 'images' | 'networks' | 'volumes' | 'compose';

// ============================================
// 子组件：Docker 操作按钮组（容器/镜像/网络/卷）
// ============================================

interface DockerActionButtonsProps {
  /** 打开创建容器对话框 */
  onCreateContainer: () => void;
  /** 打开拉取镜像对话框 */
  onPullImage: () => void;
  /** 清理未使用镜像 */
  onPruneImages: () => void;
  /** 清理操作是否进行中 */
  isPruning: boolean;
}

/**
 * Docker 默认操作按钮组
 * 在 containers/images/networks/volumes 标签页时显示
 */
function DockerActionButtons({
  onCreateContainer,
  onPullImage,
  onPruneImages,
  isPruning,
}: DockerActionButtonsProps) {
  const t = useTranslations('docker');

  return (
    <>
      <Button onClick={onCreateContainer}>
        <Plus className="h-4 w-4 mr-2" />
        {t('actions.createContainer')}
      </Button>
      <Button variant="outline" onClick={onPullImage}>
        <Download className="h-4 w-4 mr-2" />
        {t('actions.pullImage')}
      </Button>
      <Button
        variant="outline"
        onClick={onPruneImages}
        disabled={isPruning}
      >
        <Trash2 className="h-4 w-4 mr-2" />
        {t('actions.pruneImages')}
      </Button>
    </>
  );
}

// ============================================
// 子组件：Compose 操作按钮组
// ============================================

interface ComposeActionButtonsProps {
  /** 打开创建 Compose 项目对话框 */
  onCreateProject: () => void;
  /** 打开模板部署流程 */
  onDeployFromTemplate: () => void;
}

/**
 * Compose 操作按钮组
 * 在 compose 标签页时显示
 */
function ComposeActionButtons({
  onCreateProject,
  onDeployFromTemplate,
}: ComposeActionButtonsProps) {
  return (
    <>
      <Button onClick={onCreateProject}>
        <Plus className="h-4 w-4 mr-2" />
        创建 Compose 项目
      </Button>
      <Button variant="outline" onClick={onDeployFromTemplate}>
        <FileUp className="h-4 w-4 mr-2" />
        从模板部署
      </Button>
    </>
  );
}

// ============================================
// 主组件：DockerPage
// ============================================

export default function DockerPage() {
  const t = useTranslations('docker');
  const [activeTab, setActiveTab] = useState<DockerTab>('containers');
  const [logsDialog, setLogsDialog] = useState<{ open: boolean; id: string; name: string }>({
    open: false,
    id: '',
    name: '',
  });
  const [pullDialog, setPullDialog] = useState(false);
  const [createContainerDialog, setCreateContainerDialog] = useState(false);

  // ---- Compose 相关对话框状态 ----
  /** 创建 Compose 项目对话框 */
  const [createComposeDialog, setCreateComposeDialog] = useState(false);
  /** 模板选择画廊对话框 */
  const [templateGalleryOpen, setTemplateGalleryOpen] = useState(false);
  /** 模板部署对话框：当前选中的模板 */
  const [selectedTemplate, setSelectedTemplate] = useState<ComposeTemplate | null>(null);

  // ---- 查询 ----
  const { data: status } = useDockerStatus();
  const { data: stats, isLoading: statsLoading } = useDockerStats();
  const { data: containers = [], isLoading: containersLoading } = useContainers();
  const { data: images = [], isLoading: imagesLoading } = useImages();

  // ---- 操作 ----
  const startContainer = useStartContainer();
  const stopContainer = useStopContainer();
  const restartContainer = useRestartContainer();
  const removeContainer = useRemoveContainer();
  const removeImage = useRemoveImage();
  const pullImage = usePullImage();
  const pruneImages = usePruneImages();

  // ---- Compose 回调 ----

  /** 打开模板选择画廊 */
  const handleOpenTemplateGallery = useCallback(() => {
    setTemplateGalleryOpen(true);
  }, []);

  /** 选择模板后打开模板部署对话框 */
  const handleSelectTemplate = useCallback((template: ComposeTemplate) => {
    setSelectedTemplate(template);
    setTemplateGalleryOpen(false);
  }, []);

  /** 关闭模板部署对话框 */
  const handleCloseTemplateDialog = useCallback(() => {
    setSelectedTemplate(null);
  }, []);

  // ---- Docker 不可用时显示提示 ----
  if (status && !status.available) {
    return (
      <div className="flex flex-col gap-6">
        <div className="flex items-center justify-between">
          <h1 className="text-2xl font-bold">{t('title')}</h1>
        </div>
        <Card>
          <CardContent className="flex flex-col items-center justify-center py-12">
            <AlertCircle className="h-12 w-12 text-muted-foreground mb-4" />
            <h3 className="text-lg font-medium mb-2">{t('unavailable.title')}</h3>
            <p className="text-muted-foreground text-center max-w-md">
              {t('unavailable.description')}
            </p>
          </CardContent>
        </Card>
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-6">
      {/* 页面标题和操作按钮 */}
      <div className="flex items-center justify-between">
        <h1 className="text-2xl font-bold">{t('title')}</h1>
        <div className="flex items-center gap-2">
          {activeTab === 'compose' ? (
            <ComposeActionButtons
              onCreateProject={() => setCreateComposeDialog(true)}
              onDeployFromTemplate={handleOpenTemplateGallery}
            />
          ) : (
            <DockerActionButtons
              onCreateContainer={() => setCreateContainerDialog(true)}
              onPullImage={() => setPullDialog(true)}
              onPruneImages={() => pruneImages.mutate()}
              isPruning={pruneImages.isPending}
            />
          )}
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
          }
        }}
      />

      {/* 标签页：容器、镜像、网络、卷、Compose */}
      <Card>
        <CardHeader className="pb-0">
          <Tabs value={activeTab} onValueChange={(v) => setActiveTab(v as DockerTab)}>
            <TabsList>
              <TabsTrigger value="containers" className="flex items-center gap-2">
                <Box className="h-4 w-4" />
                {t('tabs.containers')}
              </TabsTrigger>
              <TabsTrigger value="images" className="flex items-center gap-2">
                <Image className="h-4 w-4" />
                {t('tabs.images')}
              </TabsTrigger>
              <TabsTrigger value="networks" className="flex items-center gap-2">
                <Network className="h-4 w-4" />
                {t('tabs.networks')}
              </TabsTrigger>
              <TabsTrigger value="volumes" className="flex items-center gap-2">
                <HardDrive className="h-4 w-4" />
                {t('tabs.volumes')}
              </TabsTrigger>
              <TabsTrigger value="compose" className="flex items-center gap-2">
                <Layers className="h-4 w-4" />
                Compose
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
          {activeTab === 'compose' && <ComposeTab />}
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

      {/* 创建 Compose 项目对话框 */}
      <CreateComposeProjectDialog
        open={createComposeDialog}
        onOpenChange={setCreateComposeDialog}
      />

      {/* 模板选择画廊对话框 */}
      {templateGalleryOpen && (
        <TemplateGalleryDialog
          open={templateGalleryOpen}
          onOpenChange={setTemplateGalleryOpen}
          onSelectTemplate={handleSelectTemplate}
        />
      )}

      {/* 模板部署对话框 */}
      <ComposeTemplateDeployDialog
        template={selectedTemplate}
        onClose={handleCloseTemplateDialog}
      />
    </div>
  );
}

// ============================================
// 子组件：模板选择画廊对话框
// ============================================

import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';

interface TemplateGalleryDialogProps {
  /** 对话框是否打开 */
  open: boolean;
  /** 对话框打开/关闭回调 */
  onOpenChange: (open: boolean) => void;
  /** 选择模板回调 */
  onSelectTemplate: (template: ComposeTemplate) => void;
}

/**
 * 模板选择画廊对话框
 * 在对话框中展示模板库，用户选择模板后关闭并打开模板部署对话框
 */
function TemplateGalleryDialog({
  open,
  onOpenChange,
  onSelectTemplate,
}: TemplateGalleryDialogProps) {
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-4xl max-h-[80vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle>从模板部署</DialogTitle>
        </DialogHeader>
        <ComposeTemplateGallery onDeploy={onSelectTemplate} />
      </DialogContent>
    </Dialog>
  );
}
