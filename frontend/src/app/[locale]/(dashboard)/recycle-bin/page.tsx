'use client';

import { useState, useCallback, useEffect } from 'react';
import { useRecycleBin } from '@/hooks/useRecycleBin';
import {
  Trash2,
  RotateCcw,
  Trash,
  RefreshCw,
  CheckSquare,
  Square,
  AlertTriangle,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogDescription,
  DialogFooter,
} from '@/components/ui/dialog';
import { FileIcon } from '@/components/files';
import { Pagination } from '@/components/common';
import { cn } from '@/lib/utils';
import type { FileItem } from '@/types/file';

/**
 * 回收站页面
 * 显示已删除的文件，支持恢复和永久删除
 */
export default function RecycleBinPage() {
  // 选中的文件 ID
  const [selectedIds, setSelectedIds] = useState<Set<string>>(new Set());

  // 当前页码
  const [page, setPage] = useState(1);

  // 确认对话框状态
  const [confirmDialog, setConfirmDialog] = useState<{
    type: 'delete' | 'empty' | null;
    files?: FileItem[];
  }>({ type: null });

  // 使用回收站 Hook
  const {
    files,
    pagination,
    isLoading,
    isFetching,
    restore,
    batchRestore,
    permanentDelete,
    batchPermanentDelete,
    emptyRecycleBin,
    isRestoring,
    isDeleting,
    isEmptying,
    refetch,
  } = useRecycleBin({ page, pageSize: 50 });

  // 恢复/删除导致总页数变小时钳位回最后一页；翻页后清空选择
  useEffect(() => {
    if (pagination && pagination.totalPages > 0 && page > pagination.totalPages) {
      setPage(pagination.totalPages);
    }
  }, [pagination, page]);

  useEffect(() => {
    setSelectedIds(new Set());
  }, [page]);

  // 选择/取消选择文件
  const toggleSelect = useCallback((id: string, isMultiSelect = false) => {
    setSelectedIds(prev => {
      const newSet = new Set(prev);
      if (isMultiSelect) {
        if (newSet.has(id)) {
          newSet.delete(id);
        } else {
          newSet.add(id);
        }
      } else {
        if (newSet.has(id) && newSet.size === 1) {
          newSet.clear();
        } else {
          newSet.clear();
          newSet.add(id);
        }
      }
      return newSet;
    });
  }, []);

  // 全选/取消全选
  const toggleSelectAll = useCallback(() => {
    if (selectedIds.size === files.length) {
      setSelectedIds(new Set());
    } else {
      setSelectedIds(new Set(files.map(f => f.id)));
    }
  }, [selectedIds.size, files]);

  // 清除选择
  const clearSelection = useCallback(() => {
    setSelectedIds(new Set());
  }, []);

  // 获取选中的文件
  const getSelectedFiles = useCallback(() => {
    return files.filter(f => selectedIds.has(f.id));
  }, [files, selectedIds]);

  // 恢复选中的文件
  const handleRestore = useCallback(async () => {
    const ids = Array.from(selectedIds);
    if (ids.length === 0) return;

    try {
      if (ids.length === 1) {
        await restore(ids[0]);
      } else {
        await batchRestore(ids);
      }
      clearSelection();
    } catch (error) {
      console.error('恢复文件失败:', error);
    }
  }, [selectedIds, restore, batchRestore, clearSelection]);

  // 永久删除选中的文件
  const handlePermanentDelete = useCallback(async () => {
    const ids = Array.from(selectedIds);
    if (ids.length === 0) return;

    try {
      if (ids.length === 1) {
        await permanentDelete(ids[0]);
      } else {
        await batchPermanentDelete(ids);
      }
      clearSelection();
      setConfirmDialog({ type: null });
    } catch (error) {
      console.error('永久删除失败:', error);
    }
  }, [selectedIds, permanentDelete, batchPermanentDelete, clearSelection]);

  // 清空回收站
  const handleEmptyRecycleBin = useCallback(async () => {
    try {
      await emptyRecycleBin();
      clearSelection();
      setConfirmDialog({ type: null });
    } catch (error) {
      console.error('清空回收站失败:', error);
    }
  }, [emptyRecycleBin, clearSelection]);

  // 键盘快捷键
  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.target instanceof HTMLInputElement || e.target instanceof HTMLTextAreaElement) {
        return;
      }

      // Delete - 永久删除
      if (e.key === 'Delete' && selectedIds.size > 0) {
        e.preventDefault();
        setConfirmDialog({ type: 'delete', files: getSelectedFiles() });
      }

      // Ctrl/Cmd + A - 全选
      if ((e.ctrlKey || e.metaKey) && e.key === 'a') {
        e.preventDefault();
        toggleSelectAll();
      }

      // Escape - 取消选择
      if (e.key === 'Escape') {
        clearSelection();
      }
    };

    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [selectedIds, getSelectedFiles, toggleSelectAll, clearSelection]);

  return (
    <div className="flex flex-col gap-4 h-full">
      {/* 页面标题 */}
      <div className="flex items-center justify-between">
        <div className="flex items-center gap-3">
          <Trash2 className="h-6 w-6 text-muted-foreground" />
          <h1 className="text-2xl font-bold">回收站</h1>
        </div>
        <div className="flex items-center gap-2">
          <Button
            variant="outline"
            size="sm"
            onClick={() => refetch()}
            disabled={isFetching}
          >
            <RefreshCw className={cn('h-4 w-4 mr-2', isFetching && 'animate-spin')} />
            刷新
          </Button>
          {files.length > 0 && (
            <Button
              variant="destructive"
              size="sm"
              onClick={() => setConfirmDialog({ type: 'empty' })}
              disabled={isEmptying}
            >
              <Trash className="h-4 w-4 mr-2" />
              清空回收站
            </Button>
          )}
        </div>
      </div>

      {/* 工具栏 */}
      {files.length > 0 && (
        <div className="flex items-center gap-2 p-2 bg-muted/30 rounded-lg">
          <Button
            variant="ghost"
            size="sm"
            onClick={toggleSelectAll}
          >
            {selectedIds.size === files.length ? (
              <CheckSquare className="h-4 w-4 mr-2" />
            ) : (
              <Square className="h-4 w-4 mr-2" />
            )}
            {selectedIds.size === files.length ? '取消全选' : '全选'}
          </Button>
          
          {selectedIds.size > 0 && (
            <>
              <span className="text-sm text-muted-foreground">
                已选择 {selectedIds.size} 项
              </span>
              <div className="flex-1" />
              <Button
                variant="outline"
                size="sm"
                onClick={handleRestore}
                disabled={isRestoring}
              >
                <RotateCcw className="h-4 w-4 mr-2" />
                恢复
              </Button>
              <Button
                variant="destructive"
                size="sm"
                onClick={() => setConfirmDialog({ type: 'delete', files: getSelectedFiles() })}
                disabled={isDeleting}
              >
                <Trash className="h-4 w-4 mr-2" />
                永久删除
              </Button>
            </>
          )}
        </div>
      )}

      {/* 文件列表 */}
      <div className="flex-1 overflow-auto rounded-lg border bg-card">
        {isLoading ? (
          <div className="flex items-center justify-center h-full">
            <div className="text-center">
              <RefreshCw className="h-8 w-8 animate-spin mx-auto mb-2 text-muted-foreground" />
              <p className="text-sm text-muted-foreground">加载中...</p>
            </div>
          </div>
        ) : files.length === 0 ? (
          <div className="flex flex-col items-center justify-center h-full gap-4">
            <Trash2 className="h-16 w-16 text-muted-foreground/50" />
            <div className="text-center">
              <p className="text-lg font-medium">回收站是空的</p>
              <p className="text-sm text-muted-foreground">删除的文件会显示在这里</p>
            </div>
          </div>
        ) : (
          <div className="divide-y">
            {files.map((file) => (
              <RecycleBinItem
                key={file.id}
                file={file}
                isSelected={selectedIds.has(file.id)}
                onSelect={(isMulti) => toggleSelect(file.id, isMulti)}
                onRestore={() => restore(file.id)}
                onDelete={() => setConfirmDialog({ type: 'delete', files: [file] })}
                isRestoring={isRestoring}
                isDeleting={isDeleting}
              />
            ))}
          </div>
        )}
      </div>

      {/* 分页 */}
      {pagination && pagination.totalPages > 1 && (
        <Pagination
          page={page}
          totalPages={pagination.totalPages}
          total={pagination.total}
          isFetching={isFetching}
          onPageChange={setPage}
        />
      )}

      {/* 永久删除确认对话框 */}
      <Dialog
        open={confirmDialog.type === 'delete'}
        onOpenChange={(open) => !open && setConfirmDialog({ type: null })}
      >
        <DialogContent>
          <DialogHeader>
            <DialogTitle className="flex items-center gap-2">
              <AlertTriangle className="h-5 w-5 text-destructive" />
              确认永久删除
            </DialogTitle>
            <DialogDescription>
              {confirmDialog.files?.length === 1
                ? `确定要永久删除 "${confirmDialog.files[0].name}" 吗？`
                : `确定要永久删除选中的 ${confirmDialog.files?.length} 个项目吗？`}
              <br />
              <span className="text-destructive font-medium">此操作无法撤销！</span>
            </DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <Button
              variant="outline"
              onClick={() => setConfirmDialog({ type: null })}
            >
              取消
            </Button>
            <Button
              variant="destructive"
              onClick={handlePermanentDelete}
              disabled={isDeleting}
            >
              {isDeleting ? '删除中...' : '永久删除'}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* 清空回收站确认对话框 */}
      <Dialog
        open={confirmDialog.type === 'empty'}
        onOpenChange={(open) => !open && setConfirmDialog({ type: null })}
      >
        <DialogContent>
          <DialogHeader>
            <DialogTitle className="flex items-center gap-2">
              <AlertTriangle className="h-5 w-5 text-destructive" />
              确认清空回收站
            </DialogTitle>
            <DialogDescription>
              确定要清空回收站吗？这将永久删除回收站中的所有 {files.length} 个项目。
              <br />
              <span className="text-destructive font-medium">此操作无法撤销！</span>
            </DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <Button
              variant="outline"
              onClick={() => setConfirmDialog({ type: null })}
            >
              取消
            </Button>
            <Button
              variant="destructive"
              onClick={handleEmptyRecycleBin}
              disabled={isEmptying}
            >
              {isEmptying ? '清空中...' : '清空回收站'}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}


/**
 * 回收站项目组件属性
 */
interface RecycleBinItemProps {
  file: FileItem;
  isSelected: boolean;
  onSelect: (isMultiSelect: boolean) => void;
  onRestore: () => void;
  onDelete: () => void;
  isRestoring: boolean;
  isDeleting: boolean;
}

/**
 * 回收站项目组件
 */
function RecycleBinItem({
  file,
  isSelected,
  onSelect,
  onRestore,
  onDelete,
  isRestoring,
  isDeleting,
}: RecycleBinItemProps) {
  // 计算删除时间
  const deletedAt = file.deletedAt ? new Date(file.deletedAt) : null;
  const deletedTimeAgo = deletedAt ? formatTimeAgo(deletedAt) : '未知';

  // 处理点击
  const handleClick = (e: React.MouseEvent) => {
    onSelect(e.ctrlKey || e.metaKey || e.shiftKey);
  };

  return (
    <div
      className={cn(
        'flex items-center gap-4 p-4 hover:bg-muted/50 cursor-pointer transition-colors',
        isSelected && 'bg-primary/10'
      )}
      onClick={handleClick}
    >
      {/* 选择框 */}
      <div
        className={cn(
          'w-5 h-5 rounded border-2 flex items-center justify-center transition-colors',
          isSelected
            ? 'bg-primary border-primary text-primary-foreground'
            : 'border-muted-foreground/30'
        )}
        onClick={(e) => {
          e.stopPropagation();
          onSelect(true);
        }}
      >
        {isSelected && <CheckSquare className="h-3 w-3" />}
      </div>

      {/* 文件图标 */}
      <FileIcon
        type={file.type}
        name={file.name}
        size="md"
      />

      {/* 文件信息 */}
      <div className="flex-1 min-w-0">
        <p className="font-medium truncate">{file.name}</p>
        <div className="flex items-center gap-4 text-sm text-muted-foreground">
          <span>原位置: {file.path}</span>
          <span>删除于: {deletedTimeAgo}</span>
          {file.type === 'file' && <span>{formatFileSize(file.size)}</span>}
        </div>
      </div>

      {/* 操作按钮 */}
      <div className="flex items-center gap-2" onClick={(e) => e.stopPropagation()}>
        <Button
          variant="ghost"
          size="sm"
          onClick={onRestore}
          disabled={isRestoring}
          title="恢复"
        >
          <RotateCcw className="h-4 w-4" />
        </Button>
        <Button
          variant="ghost"
          size="sm"
          onClick={onDelete}
          disabled={isDeleting}
          className="text-destructive hover:text-destructive"
          title="永久删除"
        >
          <Trash className="h-4 w-4" />
        </Button>
      </div>
    </div>
  );
}

/**
 * 格式化文件大小
 */
function formatFileSize(bytes: number): string {
  if (bytes === 0) return '0 B';
  const k = 1024;
  const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return parseFloat((bytes / Math.pow(k, i)).toFixed(2)) + ' ' + sizes[i];
}

/**
 * 格式化时间为相对时间
 */
function formatTimeAgo(date: Date): string {
  const now = new Date();
  const diffMs = now.getTime() - date.getTime();
  const diffSecs = Math.floor(diffMs / 1000);
  const diffMins = Math.floor(diffSecs / 60);
  const diffHours = Math.floor(diffMins / 60);
  const diffDays = Math.floor(diffHours / 24);

  if (diffDays > 30) {
    return date.toLocaleDateString('zh-CN');
  } else if (diffDays > 0) {
    return `${diffDays} 天前`;
  } else if (diffHours > 0) {
    return `${diffHours} 小时前`;
  } else if (diffMins > 0) {
    return `${diffMins} 分钟前`;
  } else {
    return '刚刚';
  }
}
