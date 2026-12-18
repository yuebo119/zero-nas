'use client';

import { Suspense, useState, useCallback, useEffect, useRef } from 'react';
import dynamic from 'next/dynamic';
import { useTranslations } from 'next-intl';
import { useSearchParams } from 'next/navigation';
import { useRouter } from '@/i18n/navigation';
import { useFiles, GetFilesParams } from '@/hooks/useFiles';
import { useUploadManager } from '@/hooks/useUploadManager';
import { useFileStore } from '@/stores/fileStore';
import { useRootDirectory, useUserPreferences } from '@/hooks/useSettings';
import {
  Breadcrumbs,
  FileList,
  FileToolbar,
  isPreviewable,
} from '@/components/files';
import { Pagination } from '@/components/common';
import type { FileItem } from '@/types/file';

// 动态导入对话框组件 - 只在需要时加载
const FileContextMenu = dynamic(
  () => import('@/components/files').then(mod => ({ default: mod.FileContextMenu })),
  { ssr: false }
);

const NewFolderDialog = dynamic(
  () => import('@/components/files').then(mod => ({ default: mod.NewFolderDialog })),
  { ssr: false }
);

const RenameDialog = dynamic(
  () => import('@/components/files').then(mod => ({ default: mod.RenameDialog })),
  { ssr: false }
);

const DeleteConfirmDialog = dynamic(
  () => import('@/components/files').then(mod => ({ default: mod.DeleteConfirmDialog })),
  { ssr: false }
);

const UploadDialog = dynamic(
  () => import('@/components/files').then(mod => ({ default: mod.UploadDialog })),
  { ssr: false }
);

const UploadPanel = dynamic(
  () => import('@/components/files').then(mod => ({ default: mod.UploadPanel })),
  { ssr: false }
);

const FilePreview = dynamic(
  () => import('@/components/files').then(mod => ({ default: mod.FilePreview })),
  { ssr: false }
);

const RootDirectorySetup = dynamic(
  () => import('@/components/files').then(mod => ({ default: mod.RootDirectorySetup })),
  { ssr: false }
);

const SyncProgressDialog = dynamic(
  () => import('@/components/files').then(mod => ({ default: mod.SyncProgressDialog })),
  { ssr: false }
);

const ShareDialog = dynamic(
  () => import('@/components/files').then(mod => ({ default: mod.ShareDialog })),
  { ssr: false }
);

const FolderPermissionDialog = dynamic(
  () => import('@/components/files').then(mod => ({ default: mod.FolderPermissionDialog })),
  { ssr: false }
);

// 类型定义
interface ContextMenuPosition {
  x: number;
  y: number;
}

// 每页文件数，需与后端 GetFilesAsync 的 pageSize 行为一致
const PAGE_SIZE = 20;

// 合法排序字段（与后端 GetFilesAsync 的 validSortFields 一致）
const SORT_FIELDS = ['name', 'size', 'createdAt', 'updatedAt'] as const;

/**
 * 文件管理页面
 * 优化：对话框组件使用动态导入，减少首屏加载
 */
function FilesPageContent() {
  const t = useTranslations('files');
  const router = useRouter();
  const searchParams = useSearchParams();
  const folderId = searchParams.get('folderId') || null;

  // 当前页码
  const [page, setPage] = useState(1);

  // 获取根目录配置
  const { data: rootDirectory, isLoading: isLoadingRootDir } = useRootDirectory();

  // 根目录配置对话框状态
  const [isRootDirSetupOpen, setIsRootDirSetupOpen] = useState(false);
  const [isWizardMode, setIsWizardMode] = useState(false);

  // 首次访问检测
  useEffect(() => {
    if (!isLoadingRootDir && rootDirectory && !rootDirectory.isConfigured) {
      setIsWizardMode(true);
      setIsRootDirSetupOpen(true);
    }
  }, [isLoadingRootDir, rootDirectory]);

  // 从 store 获取状态
  const {
    viewMode,
    sortOption,
    searchQuery,
    selectedIds,
    clipboard,
    setViewMode,
    setSortOption,
    setSearchQuery,
    selectFile,
    clearSelection,
    copyToClipboard,
    cutToClipboard,
    clearClipboard,
  } = useFileStore();

  // 首次加载时用服务端保存的默认排序初始化（store 不持久化，每轮会话都需应用；
  // 只应用一次，之后用户的手动调整优先）
  const { data: userPreferences } = useUserPreferences();
  const sortPrefApplied = useRef(false);
  useEffect(() => {
    if (sortPrefApplied.current || !userPreferences) return;
    sortPrefApplied.current = true;
    const savedSortBy = userPreferences.fileView?.sortBy;
    const validSortBy = savedSortBy && SORT_FIELDS.includes(savedSortBy as typeof SORT_FIELDS[number])
      ? (savedSortBy as typeof SORT_FIELDS[number])
      : 'name';
    setSortOption({
      field: validSortBy,
      order: userPreferences.fileView?.sortOrder === 'desc' ? 'desc' : 'asc',
    });
  }, [userPreferences, setSortOption]);

  // 切换文件夹或搜索词时回到第一页（后端不钳位越界页码，会返回空列表）
  useEffect(() => {
    setPage(1);
  }, [folderId, searchQuery]);

  // 构建查询参数
  const queryParams: GetFilesParams = {
    folderId,
    search: searchQuery || undefined,
    sortBy: sortOption.field,
    sortOrder: sortOption.order,
    page,
    pageSize: PAGE_SIZE,
  };

  // 使用文件 Hook
  const {
    files,
    breadcrumbs,
    pagination,
    isLoading,
    isFetching,
    createFolder,
    rename,
    move,
    copy,
    deleteFile,
    batchDelete,
    batchDownload,
    downloadFile,
    refetch,
    isCreatingFolder,
    isRenaming,
    isDeleting,
    startSync,
    getSyncStatus,
  } = useFiles(queryParams);

  // 删除导致总页数变小时，钳位回最后一页，避免停留在空页
  useEffect(() => {
    if (pagination && pagination.totalPages > 0 && page > pagination.totalPages) {
      setPage(pagination.totalPages);
    }
  }, [pagination, page]);

  // 翻页后清空选择，避免工具栏显示已选数量但当前页看不到选中项
  useEffect(() => {
    clearSelection();
  }, [page, clearSelection]);

  // 右键菜单状态
  const [contextMenu, setContextMenu] = useState<{
    position: ContextMenuPosition;
    file: FileItem | null;
  } | null>(null);

  // 对话框状态
  const [isNewFolderOpen, setIsNewFolderOpen] = useState(false);
  const [isUploadOpen, setIsUploadOpen] = useState(false);
  const [renameFile, setRenameFile] = useState<FileItem | null>(null);
  const [deleteFiles, setDeleteFiles] = useState<FileItem[]>([]);
  const [previewFile, setPreviewFile] = useState<FileItem | null>(null);

  // 同步状态
  const [isSyncing, setIsSyncing] = useState(false);
  const [syncTaskId, setSyncTaskId] = useState<string | null>(null);
  const [isSyncDialogOpen, setIsSyncDialogOpen] = useState(false);

  // 分享状态
  const [shareFiles, setShareFiles] = useState<FileItem[]>([]);

  // 文件夹访问权限
  const [permissionFolder, setPermissionFolder] = useState<FileItem | null>(null);

  // 上传管理器
  useUploadManager();

  // 获取选中的文件
  const getSelectedFiles = useCallback(() => {
    return files.filter((f) => selectedIds.has(f.id));
  }, [files, selectedIds]);

  // 导航到文件夹
  const navigateToFolder = useCallback(
    (targetFolderId: string | null) => {
      clearSelection();
      if (targetFolderId) {
        router.push(`/files?folderId=${targetFolderId}`);
      } else {
        router.push('/files');
      }
    },
    [router, clearSelection]
  );

  // 打开文件/文件夹
  const handleOpen = useCallback(
    (file: FileItem) => {
      if (file.type === 'folder') {
        navigateToFolder(file.id);
      } else if (isPreviewable(file)) {
        setPreviewFile(file);
      } else {
        downloadFile(file.id, file.name);
      }
    },
    [navigateToFolder, downloadFile]
  );

  // 显示右键菜单
  const handleContextMenu = useCallback(
    (e: React.MouseEvent, file: FileItem) => {
      setContextMenu({
        position: { x: e.clientX, y: e.clientY },
        file,
      });
    },
    []
  );

  // 显示更多操作菜单
  const handleMoreClick = useCallback(
    (e: React.MouseEvent, file: FileItem) => {
      const rect = (e.target as HTMLElement).getBoundingClientRect();
      setContextMenu({
        position: { x: rect.right, y: rect.bottom },
        file,
      });
    },
    []
  );

  // 关闭右键菜单
  const closeContextMenu = useCallback(() => {
    setContextMenu(null);
  }, []);

  // 处理上传
  const handleUpload = useCallback(() => {
    setIsUploadOpen(true);
  }, []);

  // 处理新建文件夹
  const handleNewFolder = useCallback(() => {
    setIsNewFolderOpen(true);
  }, []);

  // 打开根目录设置
  const handleOpenSettings = useCallback(() => {
    setIsWizardMode(false);
    setIsRootDirSetupOpen(true);
  }, []);

  // 处理文件同步
  const handleSync = useCallback(async () => {
    try {
      setIsSyncing(true);
      const result = await startSync({ recursive: true });
      setSyncTaskId(result.taskId);
      setIsSyncDialogOpen(true);
    } catch (error) {
      console.error(t('sync.startFailed'), error);
      setIsSyncing(false);
    }
  }, [startSync, t]);

  // 同步完成回调
  const handleSyncComplete = useCallback(() => {
    setIsSyncing(false);
    refetch();
  }, [refetch]);

  // 关闭同步对话框
  const handleCloseSyncDialog = useCallback(() => {
    setIsSyncDialogOpen(false);
    setSyncTaskId(null);
    setIsSyncing(false);
  }, []);

  // 根目录配置保存成功
  const handleRootDirSaved = useCallback((_path: string) => {
    setIsWizardMode(false);
    refetch();
  }, [refetch]);

  // 创建文件夹
  const handleCreateFolder = useCallback(
    async (name: string) => {
      try {
        await createFolder({ name, parentId: folderId });
        setIsNewFolderOpen(false);
      } catch (error) {
        console.error(t('errors.createFolderFailed'), error);
      }
    },
    [createFolder, folderId, t]
  );

  // 处理重命名
  const handleRename = useCallback(async (newName: string) => {
    if (!renameFile) return;
    try {
      await rename({ id: renameFile.id, newName });
      setRenameFile(null);
    } catch (error) {
      console.error(t('errors.renameFailed'), error);
    }
  }, [rename, renameFile, t]);

  // 处理删除
  const handleDelete = useCallback(async () => {
    if (deleteFiles.length === 0) return;
    try {
      if (deleteFiles.length === 1) {
        await deleteFile(deleteFiles[0].id);
      } else {
        await batchDelete({ ids: deleteFiles.map((f) => f.id) });
      }
      setDeleteFiles([]);
    } catch (error) {
      console.error(t('errors.deleteFailed'), error);
    }
  }, [deleteFile, batchDelete, deleteFiles, t]);

  // 处理下载
  const handleDownload = useCallback(async () => {
    const selectedFiles = getSelectedFiles();
    if (selectedFiles.length === 0) return;

    try {
      if (selectedFiles.length === 1 && selectedFiles[0].type === 'file') {
        await downloadFile(selectedFiles[0].id, selectedFiles[0].name);
      } else {
        // 文件名由后端 Content-Disposition 决定（单文件夹用文件夹名，
        // 多项目用「首个项目名 等N项.zip」），这里不再传死名。
        const fileIds = selectedFiles.map(f => f.id);
        await batchDownload(fileIds);
      }
    } catch (error) {
      console.error(t('errors.downloadFailed'), error);
    }
  }, [getSelectedFiles, downloadFile, batchDownload, t]);

  // 处理复制
  const handleCopy = useCallback(() => {
    const selectedFiles = getSelectedFiles();
    copyToClipboard(selectedFiles);
    closeContextMenu();
  }, [getSelectedFiles, copyToClipboard, closeContextMenu]);

  // 处理剪切
  const handleCut = useCallback(() => {
    const selectedFiles = getSelectedFiles();
    cutToClipboard(selectedFiles);
    closeContextMenu();
  }, [getSelectedFiles, cutToClipboard, closeContextMenu]);

  // 处理粘贴
  const handlePaste = useCallback(async () => {
    if (clipboard.items.length === 0) return;

    try {
      const itemIds = clipboard.items.map((item) => item.id);
      if (clipboard.operation === 'copy') {
        await copy({ itemIds, targetFolderId: folderId });
      } else if (clipboard.operation === 'cut') {
        await move({ itemIds, targetFolderId: folderId });
        clearClipboard();
      }
    } catch (error) {
      console.error(t('errors.pasteFailed'), error);
    }
    closeContextMenu();
  }, [clipboard, copy, move, folderId, clearClipboard, closeContextMenu, t]);

  // 处理分享
  const handleShare = useCallback(() => {
    const selectedFiles = getSelectedFiles();
    if (selectedFiles.length === 0) return;
    setShareFiles(selectedFiles);
    closeContextMenu();
  }, [getSelectedFiles, closeContextMenu]);

  // 处理查看详情（当前仅关闭菜单，详情展示由各视图自身承载）
  const handleViewDetails = useCallback(() => {
    closeContextMenu();
  }, [closeContextMenu]);

  // 键盘快捷键
  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if (
        e.target instanceof HTMLInputElement ||
        e.target instanceof HTMLTextAreaElement
      ) {
        return;
      }

      const selectedFiles = getSelectedFiles();

      if (e.key === 'Delete' && selectedFiles.length > 0) {
        e.preventDefault();
        setDeleteFiles(selectedFiles);
      }

      if (e.key === 'F2' && selectedFiles.length === 1) {
        e.preventDefault();
        setRenameFile(selectedFiles[0]);
      }

      if ((e.ctrlKey || e.metaKey) && e.key === 'c' && selectedFiles.length > 0) {
        e.preventDefault();
        copyToClipboard(selectedFiles);
      }

      if ((e.ctrlKey || e.metaKey) && e.key === 'x' && selectedFiles.length > 0) {
        e.preventDefault();
        cutToClipboard(selectedFiles);
      }

      if ((e.ctrlKey || e.metaKey) && e.key === 'v' && clipboard.items.length > 0) {
        e.preventDefault();
        handlePaste();
      }

      if ((e.ctrlKey || e.metaKey) && e.key === 'a') {
        e.preventDefault();
        files.forEach((file) => selectFile(file.id, true));
      }

      if (e.key === 'Escape') {
        clearSelection();
        closeContextMenu();
      }

      if (e.key === 'Enter' && selectedFiles.length === 1) {
        e.preventDefault();
        handleOpen(selectedFiles[0]);
      }
    };

    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [
    files,
    clipboard,
    getSelectedFiles,
    selectFile,
    clearSelection,
    copyToClipboard,
    cutToClipboard,
    handlePaste,
    handleOpen,
    closeContextMenu,
  ]);

  return (
    <div className="flex flex-col gap-4 h-full">
      {/* 页面标题和面包屑 */}
      <div className="flex flex-col gap-2">
        <div className="flex items-center justify-between">
          <h1 className="text-2xl font-bold">{t('title')}</h1>
          {rootDirectory?.isConfigured && rootDirectory.path && (
            <div className="flex items-center gap-2 text-sm text-muted-foreground">
              <span>{t('rootDirectory')}:</span>
              <code className="px-2 py-1 bg-muted rounded text-xs font-mono max-w-[300px] truncate" title={rootDirectory.path}>
                {rootDirectory.path}
              </code>
            </div>
          )}
        </div>
        <div className="flex items-center justify-between gap-4">
          <Breadcrumbs
            breadcrumbs={breadcrumbs}
            onNavigate={navigateToFolder}
          />
          {rootDirectory?.isConfigured && rootDirectory.path && (
            <div className="flex items-center gap-1 text-xs text-muted-foreground shrink-0">
              <span>{t('currentPath')}:</span>
              <code 
                className="px-1.5 py-0.5 bg-muted rounded font-mono max-w-[400px] truncate" 
                title={`${rootDirectory.path}${breadcrumbs.length > 0 ? '/' + breadcrumbs.map(b => b.name).join('/') : ''}`}
              >
                {rootDirectory.path}{breadcrumbs.length > 0 ? '/' + breadcrumbs.map(b => b.name).join('/') : ''}
              </code>
            </div>
          )}
        </div>
      </div>

      {/* 工具栏 */}
      <FileToolbar
        viewMode={viewMode}
        sortOption={sortOption}
        searchQuery={searchQuery}
        selectedCount={selectedIds.size}
        isSyncing={isSyncing}
        hasClipboard={clipboard.items.length > 0}
        onViewModeChange={setViewMode}
        onSortChange={setSortOption}
        onSearchChange={setSearchQuery}
        onUpload={handleUpload}
        onNewFolder={handleNewFolder}
        onDeleteSelected={() => setDeleteFiles(getSelectedFiles())}
        onDownloadSelected={handleDownload}
        onCopySelected={handleCopy}
        onCutSelected={handleCut}
        onPaste={handlePaste}
        onShareSelected={handleShare}
        onSync={handleSync}
        onSettings={handleOpenSettings}
        onOpenRecycleBin={() => router.push('/recycle-bin')}
      />

      {/* 文件列表 */}
      <div className="flex-1 overflow-auto rounded-lg border bg-card p-4">
        <FileList
          files={files}
          viewMode={viewMode}
          sortOption={sortOption}
          selectedIds={selectedIds}
          searchQuery={searchQuery}
          isLoading={isLoading}
          onSelect={selectFile}
          onSortChange={setSortOption}
          onToggleSelectAll={() => {
            if (selectedIds.size === files.length) {
              clearSelection();
            } else {
              files.forEach((file) => selectFile(file.id, true));
            }
          }}
          onOpen={handleOpen}
          onContextMenu={handleContextMenu}
          onMoreClick={handleMoreClick}
          onUpload={handleUpload}
          onNewFolder={handleNewFolder}
          onClearSearch={() => setSearchQuery('')}
        />

        {/* 分页控件 */}
        {pagination && pagination.totalPages > 1 && (
          <Pagination
            page={page}
            totalPages={pagination.totalPages}
            total={pagination.total}
            isFetching={isFetching}
            onPageChange={setPage}
          />
        )}
      </div>

      {/* 动态加载的对话框组件 */}
      {contextMenu && (
        <FileContextMenu
          position={contextMenu.position}
          selectedFile={contextMenu.file}
          selectedCount={selectedIds.size}
          hasClipboard={clipboard.items.length > 0}
          onClose={closeContextMenu}
          onOpen={() => {
            if (contextMenu.file) handleOpen(contextMenu.file);
            closeContextMenu();
          }}
          onDownload={() => {
            handleDownload();
            closeContextMenu();
          }}
          onRename={() => {
            if (contextMenu.file) setRenameFile(contextMenu.file);
            closeContextMenu();
          }}
          onCopy={handleCopy}
          onCut={handleCut}
          onPaste={handlePaste}
          onDelete={() => {
            setDeleteFiles(getSelectedFiles());
            closeContextMenu();
          }}
          onShare={handleShare}
          onManagePermission={() => {
            if (contextMenu.file) setPermissionFolder(contextMenu.file);
            closeContextMenu();
          }}
          onViewDetails={handleViewDetails}
        />
      )}

      {isNewFolderOpen && (
        <NewFolderDialog
          isOpen={isNewFolderOpen}
          isCreating={isCreatingFolder}
          onClose={() => setIsNewFolderOpen(false)}
          onCreate={handleCreateFolder}
        />
      )}

      {renameFile && (
        <RenameDialog
          isOpen={!!renameFile}
          file={renameFile}
          isRenaming={isRenaming}
          onClose={() => setRenameFile(null)}
          onRename={handleRename}
        />
      )}

      {deleteFiles.length > 0 && (
        <DeleteConfirmDialog
          isOpen={deleteFiles.length > 0}
          files={deleteFiles}
          isDeleting={isDeleting}
          onClose={() => setDeleteFiles([])}
          onConfirm={handleDelete}
        />
      )}

      {isUploadOpen && (
        <UploadDialog
          isOpen={isUploadOpen}
          targetFolderId={folderId}
          onClose={() => setIsUploadOpen(false)}
        />
      )}

      {previewFile && (
        <FilePreview
          isOpen={!!previewFile}
          file={previewFile}
          files={files}
          onClose={() => setPreviewFile(null)}
          onDownload={(file) => downloadFile(file.id, file.name)}
          onNavigate={(file) => setPreviewFile(file)}
        />
      )}

      <UploadPanel />

      {isRootDirSetupOpen && (
        <RootDirectorySetup
          isOpen={isRootDirSetupOpen}
          currentPath={rootDirectory?.path}
          isWizard={isWizardMode}
          onSave={handleRootDirSaved}
          onClose={() => {
            if (isWizardMode && !rootDirectory?.isConfigured) {
              return;
            }
            setIsRootDirSetupOpen(false);
          }}
        />
      )}

      {isSyncDialogOpen && (
        <SyncProgressDialog
          isOpen={isSyncDialogOpen}
          taskId={syncTaskId}
          onClose={handleCloseSyncDialog}
          onComplete={handleSyncComplete}
          getSyncStatus={getSyncStatus}
        />
      )}

      {shareFiles.length > 0 && (
        <ShareDialog
          open={shareFiles.length > 0}
          files={shareFiles}
          onClose={() => setShareFiles([])}
        />
      )}

      <FolderPermissionDialog
        open={!!permissionFolder}
        onOpenChange={(open) => !open && setPermissionFolder(null)}
        folder={permissionFolder}
      />
    </div>
  );
}

/**
 * 文件管理页面出口：useSearchParams 需要 Suspense 边界（静态导出构建强制要求）
 */
export default function FilesPage() {
  return (
    <Suspense
      fallback={
        <div className="flex items-center justify-center p-8">
          <div className="h-8 w-8 animate-spin rounded-full border-2 border-primary border-t-transparent" />
        </div>
      }
    >
      <FilesPageContent />
    </Suspense>
  );
}
