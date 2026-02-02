'use client';

import { useState } from 'react';
import { HardDrive, Trash2, RefreshCw } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import {
  StorageOverviewCard,
  DiskStatusCard,
  LargeFilesList,
  DuplicateFilesList,
  TempFilesList,
  CleanupDialog,
} from '@/components/storage';
import { useStorageStatus, useDuplicateFiles, useTempFiles } from '@/hooks/useStorage';
import { Loading } from '@/components/common/Loading';

/**
 * 存储管理页面
 * 提供磁盘状态、大文件扫描、重复文件检测、清理功能
 * 
 * 验收标准:
 * - 22.1: 显示磁盘总容量、已用空间、可用空间、健康状态
 * - 22.2: 显示磁盘温度和运行时间
 * - 22.3: 显示实时读写速度
 * - 22.4: 扫描并列出大文件，按大小排序
 * - 22.5: 检测重复文件并计算可节省空间
 * - 22.6: 识别临时文件和缓存文件
 * - 22.7: 提供一键清理功能，清理重复文件和临时文件
 */
export default function StoragePage() {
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

  // 处理删除大文件
  const handleDeleteLargeFiles = (fileIds: string[]) => {
    // TODO: 实现删除大文件功能
    console.log('删除大文件:', fileIds);
  };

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
            存储管理
          </h1>
        </div>
        <Loading text="正在加载存储状态..." />
      </div>
    );
  }

  if (statusError) {
    return (
      <div className="flex flex-col gap-6">
        <div className="flex items-center justify-between">
          <h1 className="text-2xl font-bold flex items-center gap-2">
            <HardDrive className="h-6 w-6" />
            存储管理
          </h1>
        </div>
        <div className="rounded-lg border bg-card p-6">
          <p className="text-destructive">加载失败: {statusError.message}</p>
          <Button variant="outline" className="mt-4" onClick={() => refetchStatus()}>
            <RefreshCw className="h-4 w-4 mr-2" />
            重试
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
          存储管理
        </h1>
        <div className="flex items-center gap-2">
          <Button variant="outline" onClick={() => refetchStatus()}>
            <RefreshCw className="h-4 w-4 mr-2" />
            刷新
          </Button>
          <Button onClick={openCleanupDialog}>
            <Trash2 className="h-4 w-4 mr-2" />
            一键清理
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
        <TabsList className="grid w-full grid-cols-3">
          <TabsTrigger value="large-files">大文件</TabsTrigger>
          <TabsTrigger value="duplicates">重复文件</TabsTrigger>
          <TabsTrigger value="temp-files">临时文件</TabsTrigger>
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
