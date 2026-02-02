'use client';

import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';
import { Trash2, AlertTriangle, X } from 'lucide-react';
import type { FileItem } from '@/types/file';

/**
 * 删除确认对话框组件
 */

interface DeleteConfirmDialogProps {
  /** 是否显示对话框 */
  isOpen: boolean;
  /** 要删除的文件列表 */
  files: FileItem[];
  /** 是否正在删除 */
  isDeleting: boolean;
  /** 关闭对话框回调 */
  onClose: () => void;
  /** 确认删除回调 */
  onConfirm: () => void;
}

export function DeleteConfirmDialog({
  isOpen,
  files,
  isDeleting,
  onClose,
  onConfirm,
}: DeleteConfirmDialogProps) {
  if (!isOpen || files.length === 0) return null;

  const isSingle = files.length === 1;
  const hasFolder = files.some((f) => f.type === 'folder');

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center">
      {/* 遮罩层 */}
      <div
        className="absolute inset-0 bg-black/50 backdrop-blur-sm"
        onClick={onClose}
      />

      {/* 对话框 */}
      <div
        className={cn(
          'relative z-10 w-full max-w-md rounded-lg border bg-card p-6 shadow-lg',
          'animate-in fade-in-0 zoom-in-95'
        )}
        role="alertdialog"
        aria-labelledby="delete-title"
        aria-describedby="delete-description"
      >
        {/* 关闭按钮 */}
        <button
          className="absolute right-4 top-4 rounded-sm opacity-70 hover:opacity-100"
          onClick={onClose}
          aria-label="关闭"
        >
          <X className="h-4 w-4" />
        </button>

        {/* 图标和标题 */}
        <div className="flex items-center gap-3 mb-4">
          <div className="flex h-10 w-10 items-center justify-center rounded-full bg-destructive/10">
            <Trash2 className="h-5 w-5 text-destructive" />
          </div>
          <h2 id="delete-title" className="text-lg font-semibold">
            确认删除
          </h2>
        </div>

        {/* 描述 */}
        <div id="delete-description" className="space-y-3 mb-6">
          <p className="text-muted-foreground">
            {isSingle ? (
              <>
                确定要删除{' '}
                <span className="font-medium text-foreground">
                  {files[0].name}
                </span>{' '}
                吗？
              </>
            ) : (
              <>
                确定要删除选中的{' '}
                <span className="font-medium text-foreground">
                  {files.length} 个项目
                </span>{' '}
                吗？
              </>
            )}
          </p>

          {/* 警告提示 */}
          {hasFolder && (
            <div className="flex items-start gap-2 rounded-md bg-amber-500/10 p-3 text-sm">
              <AlertTriangle className="h-4 w-4 text-amber-500 mt-0.5 flex-shrink-0" />
              <p className="text-amber-600 dark:text-amber-400">
                选中的项目包含文件夹，文件夹内的所有内容也将被删除。
              </p>
            </div>
          )}

          <p className="text-sm text-muted-foreground">
            删除的文件将移动到回收站，您可以在回收站中恢复。
          </p>
        </div>

        {/* 文件列表预览（最多显示 5 个） */}
        {files.length > 1 && (
          <div className="mb-6 max-h-32 overflow-y-auto rounded-md border bg-muted/50 p-2">
            <ul className="space-y-1 text-sm">
              {files.slice(0, 5).map((file) => (
                <li key={file.id} className="truncate">
                  {file.type === 'folder' ? '📁' : '📄'} {file.name}
                </li>
              ))}
              {files.length > 5 && (
                <li className="text-muted-foreground">
                  ...还有 {files.length - 5} 个项目
                </li>
              )}
            </ul>
          </div>
        )}

        {/* 操作按钮 */}
        <div className="flex justify-end gap-2">
          <Button
            variant="outline"
            onClick={onClose}
            disabled={isDeleting}
          >
            取消
          </Button>
          <Button
            variant="destructive"
            onClick={onConfirm}
            disabled={isDeleting}
          >
            {isDeleting ? '删除中...' : '删除'}
          </Button>
        </div>
      </div>
    </div>
  );
}
