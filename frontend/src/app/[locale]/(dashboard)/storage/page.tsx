'use client';

import { useState, useCallback } from 'react';
import { useTranslations } from 'next-intl';
import { HardDrive, Trash2, RefreshCw } from 'lucide-react';
import { toast } from 'sonner';
import { Button } from '@/components/ui/button';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { SnapshotPanel } from '@/components/storage/SnapshotPanel';
import { TemperaturePanel } from '@/components/storage/TemperaturePanel';
import {
  StorageOverviewCard,
  DiskStatusCard,
  LargeFilesList,
  DuplicateFilesList,
  TempFilesList,
  CleanupDialog,
} from '@/components/storage';
import { useStorageStatus, useDuplicateFiles, useTempFiles, useCleanup } from '@/hooks/useStorage';
import { api } from '@/lib/api';
import type { ApiResponse } from '@/types';
import { Loading } from '@/components/common/Loading';

/**
 * 存储管理页面
 * 提供磁盘状态、大文件扫描、重复文件检测、清理功能
 */
export default function StoragePage() {
  const t = useTranslations('storage');
  const _tc = useTranslations('common.actions');

  const [cleanupDialogOpen, setCleanupDialogOpen] = useState(false);
  const [selectedDuplicateIds, setSelectedDuplicateIds] = useState<string[]>([]);
  const [selectedTempPaths, setSelectedTempPaths] = useState<string[]>([]);

  // 获取存储状态
  const {
    data: storageStatus,
    isLoading: isLoadingStatus,
    error: statusError,
    refetch: refetchStatus,
  } = useStorageStatus();

  // 获取重复文件（用于计算可节省空间）
  const { data: duplicatesData } = useDuplicateFiles();

  // 获取临时文件（用于计算可节省空间）
  const { data: tempFilesData } = useTempFiles();

  // 计算预估可节省空间
  const estimatedSavings =
    (duplicatesData?.totalSavableSpace || 0) + (tempFilesData?.totalSize || 0);

  // 打开清理对话框
  const openCleanupDialog = () => {
    // 收集所有可删除的重复文件 ID（每组保留第一个）
    const duplicateIds: string[] = [];
    duplicatesData?.groups.forEach((group) => {
      group.files.slice(1).forEach((file) => {
        duplicateIds.push(file.id);
      });
    });

    // 收集所有临时文件路径
    const tempPaths = tempFilesData?.files.map((f) => f.path) || [];

    setSelectedDuplicateIds(duplicateIds);
    setSelectedTempPaths(tempPaths);
    setCleanupDialogOpen(true);
  };

  // 处理删除大文件（移动到回收站）
  const [, setIsDeletingLargeFiles] = useState(false);
  const handleDeleteLargeFiles = useCallback(async (fileIds: string[]) => {
    if (fileIds.length === 0) return;
    setIsDeletingLargeFiles(true);
    try {
      await api.post<ApiResponse<{ successCount: number; failCount: number }>>('/files/batch-delete', {
        fileIds,
        permanent: false,
      });
      toast.success(t('largeFiles.deleteSuccess', { count: fileIds.length }));
      refetchStatus();
    } catch {
      toast.error(t('largeFiles.deleteFailed'));
    } finally {
      setIsDeletingLargeFiles(false);
    }
  }, [t, refetchStatus]);

  // 处理删除重复文件
  const handleDeleteDuplicates = (fileIds: string[]) => {
    setSelectedDuplicateIds(fileIds);
    setCleanupDialogOpen(true);
  };

  // 处理删除临时文件
  const handleDeleteTempFiles = (filePaths: string[]) => {
    setSelectedTempPaths(filePaths);
    setCleanupDialogOpen(true);
  };

  if (isLoadingStatus) {
    return (
      <div className="flex flex-col gap-6">
        <div className="flex items-center justify-between">
          <h1 className="text-2xl font-bold flex items-center gap-2">
            <HardDrive className="h-6 w-6" />
            {t('title')}
          </h1>
        </div>
        <Loading text={t('loading')} />
      </div>
    );
  }

  if (statusError) {
    return (
      <div className="flex flex-col gap-6">
        <div className="flex items-center justify-between">
          <h1 className="text-2xl font-bold flex items-center gap-2">
            <HardDrive className="h-6 w-6" />
            {t('title')}
          </h1>
        </div>
        <div className="rounded-lg border bg-card p-6">
          <p className="text-destructive">{t('loadFailed', { message: statusError.message })}</p>
          <Button variant="outline" className="mt-4" onClick={() => refetchStatus()}>
            <RefreshCw className="h-4 w-4 mr-2" />
            {t('actions.retry')}
          </Button>
        </div>
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-6">
      {/* 页面标题 */}
      <div className="flex items-center justify-between">
        <h1 className="text-2xl font-bold flex items-center gap-2">
          <HardDrive className="h-6 w-6" />
          {t('title')}
        </h1>
        <div className="flex items-center gap-2">
          <Button variant="outline" onClick={() => refetchStatus()}>
            <RefreshCw className="h-4 w-4 mr-2" />
            {t('actions.refresh')}
          </Button>
          <Button onClick={openCleanupDialog}>
            <Trash2 className="h-4 w-4 mr-2" />
            {t('actions.cleanup')}
          </Button>
        </div>
      </div>

      {/* 存储概览 */}
      {storageStatus && (
        <StorageOverviewCard
          totalCapacity={storageStatus.totalCapacity}
          usedSpace={storageStatus.usedSpace}
          availableSpace={storageStatus.availableSpace}
          usagePercent={storageStatus.usagePercent}
          healthStatus={storageStatus.healthStatus}
          readSpeed={storageStatus.readSpeed}
          writeSpeed={storageStatus.writeSpeed}
        />
      )}

      {/* 磁盘列表 */}
      {storageStatus && storageStatus.disks.length > 1 && (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
          {storageStatus.disks.map((disk) => (
            <DiskStatusCard key={disk.name} disk={disk} />
          ))}
        </div>
      )}

      {/* 分析标签页 */}
      <Tabs defaultValue="large-files" className="w-full">
        <TabsList className="grid w-full grid-cols-5">
          <TabsTrigger value="large-files">{t('tabs.largeFiles')}</TabsTrigger>
          <TabsTrigger value="duplicates">{t('tabs.duplicates')}</TabsTrigger>
          <TabsTrigger value="temp-files">{t('tabs.tempFiles')}</TabsTrigger>
          <TabsTrigger value="snapshots">{t('tabs.snapshots')}</TabsTrigger>
          <TabsTrigger value="temperature">{t('tabs.temperature')}</TabsTrigger>
        </TabsList>

        <TabsContent value="large-files" className="mt-4">
          <LargeFilesList onDeleteFiles={handleDeleteLargeFiles} />
        </TabsContent>

        <TabsContent value="duplicates" className="mt-4">
          <DuplicateFilesList onDeleteFiles={handleDeleteDuplicates} />
        </TabsContent>

        <TabsContent value="temp-files" className="mt-4">
          <TempFilesList onDeleteFiles={handleDeleteTempFiles} />
        </TabsContent>

        <TabsContent value="snapshots" className="mt-4">
          <SnapshotPanel />
        </TabsContent>

        <TabsContent value="temperature" className="mt-4">
          <TemperaturePanel />
        </TabsContent>
      </Tabs>

      {/* 清理对话框 */}
      <CleanupDialog
        open={cleanupDialogOpen}
        onOpenChange={setCleanupDialogOpen}
        duplicateFileIds={selectedDuplicateIds}
        tempFilePaths={selectedTempPaths}
        estimatedSavings={estimatedSavings}
      />
    </div>
  );
}
