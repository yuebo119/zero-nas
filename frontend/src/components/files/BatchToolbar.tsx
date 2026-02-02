'use client';

/**
 * 批量操作工具栏组件
 * 当选中多个文件时显示，提供批量操作功能
 */

import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import {
  Tooltip,
  TooltipContent,
  TooltipProvider,
  TooltipTrigger,
} from '@/components/ui/tooltip';
import {
  Download,
  Trash2,
  Copy,
  Scissors,
  Share2,
  X,
  FolderInput,
} from 'lucide-react';
import { cn } from '@/lib/utils';

interface BatchToolbarProps {
  /** 选中的文件数量 */
  selectedCount: number;
  /** 总文件数量 */
  totalCount: number;
  /** 是否全选 */
  isAllSelected: boolean;
  /** 是否有剪贴板内容 */
  hasClipboard: boolean;
  /** 剪贴板操作类型 */
  clipboardOperation: 'copy' | 'cut' | null;
  /** 是否正在执行操作 */
  isLoading: boolean;
  /** 全选/取消全选回调 */
  onToggleSelectAll: () => void;
  /** 清除选择回调 */
  onClearSelection: () => void;
  /** 批量下载回调 */
  onBatchDownload: () => void;
  /** 批量删除回调 */
  onBatchDelete: () => void;
  /** 批量复制回调 */
  onBatchCopy: () => void;
  /** 批量剪切回调 */
  onBatchCut: () => void;
  /** 批量分享回调 */
  onBatchShare: () => void;
  /** 粘贴回调 */
  onPaste: () => void;
  /** 自定义类名 */
  className?: string;
}

export function BatchToolbar({
  selectedCount,
  totalCount,
  isAllSelected,
  hasClipboard,
  clipboardOperation,
  isLoading,
  onToggleSelectAll,
  onClearSelection,
  onBatchDownload,
  onBatchDelete,
  onBatchCopy,
  onBatchCut,
  onBatchShare,
  onPaste,
  className,
}: BatchToolbarProps) {
  // 如果没有选中任何文件，不显示工具栏
  if (selectedCount === 0 && !hasClipboard) {
    return null;
  }

  return (
    <TooltipProvider delayDuration={300}>
      <div
        className={cn(
          'flex items-center gap-3 rounded-lg border bg-primary/5 border-primary/20 p-2',
          'animate-in slide-in-from-top-2 duration-200',
          className
        )}
      >
        {/* 全选复选框 */}
        <div className="flex items-center gap-2">
          <Checkbox
            id="select-all"
            checked={isAllSelected}
            onCheckedChange={onToggleSelectAll}
            aria-label={isAllSelected ? '取消全选' : '全选'}
          />
          <label
            htmlFor="select-all"
            className="text-sm font-medium cursor-pointer select-none"
          >
            {isAllSelected ? '取消全选' : '全选'}
          </label>
        </div>

        {/* 分隔线 */}
        <div className="h-6 w-px bg-border" />

        {/* 选中数量 */}
        <span className="text-sm text-muted-foreground">
          已选择 <span className="font-medium text-foreground">{selectedCount}</span> / {totalCount} 项
        </span>

        {/* 分隔线 */}
        {selectedCount > 0 && <div className="h-6 w-px bg-border" />}

        {/* 批量操作按钮 */}
        {selectedCount > 0 && (
          <div className="flex items-center gap-1">
            {/* 批量下载 */}
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={onBatchDownload}
                  disabled={isLoading}
                  className="gap-1.5"
                >
                  <Download className="h-4 w-4" />
                  <span className="hidden sm:inline">下载</span>
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>批量下载（打包为 ZIP）</p>
              </TooltipContent>
            </Tooltip>

            {/* 批量复制 */}
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={onBatchCopy}
                  disabled={isLoading}
                  className="gap-1.5"
                >
                  <Copy className="h-4 w-4" />
                  <span className="hidden sm:inline">复制</span>
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>复制到剪贴板</p>
              </TooltipContent>
            </Tooltip>

            {/* 批量剪切 */}
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={onBatchCut}
                  disabled={isLoading}
                  className="gap-1.5"
                >
                  <Scissors className="h-4 w-4" />
                  <span className="hidden sm:inline">剪切</span>
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>剪切到剪贴板</p>
              </TooltipContent>
            </Tooltip>

            {/* 批量分享 */}
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={onBatchShare}
                  disabled={isLoading || selectedCount > 1}
                  className="gap-1.5"
                >
                  <Share2 className="h-4 w-4" />
                  <span className="hidden sm:inline">分享</span>
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>{selectedCount > 1 ? '暂不支持批量分享' : '分享文件'}</p>
              </TooltipContent>
            </Tooltip>

            {/* 批量删除 */}
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={onBatchDelete}
                  disabled={isLoading}
                  className="gap-1.5 text-destructive hover:text-destructive hover:bg-destructive/10"
                >
                  <Trash2 className="h-4 w-4" />
                  <span className="hidden sm:inline">删除</span>
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>移动到回收站</p>
              </TooltipContent>
            </Tooltip>
          </div>
        )}

        {/* 粘贴按钮（当有剪贴板内容时显示） */}
        {hasClipboard && (
          <>
            <div className="h-6 w-px bg-border" />
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="outline"
                  size="sm"
                  onClick={onPaste}
                  disabled={isLoading}
                  className="gap-1.5"
                >
                  <FolderInput className="h-4 w-4" />
                  <span className="hidden sm:inline">
                    粘贴{clipboardOperation === 'cut' ? '（移动）' : ''}
                  </span>
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>粘贴到当前目录{clipboardOperation === 'cut' ? '（移动文件）' : '（复制文件）'}</p>
              </TooltipContent>
            </Tooltip>
          </>
        )}

        {/* 清除选择按钮 */}
        {selectedCount > 0 && (
          <>
            <div className="flex-1" />
            <Tooltip>
              <TooltipTrigger asChild>
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={onClearSelection}
                  className="gap-1.5"
                >
                  <X className="h-4 w-4" />
                  <span className="hidden sm:inline">取消</span>
                </Button>
              </TooltipTrigger>
              <TooltipContent>
                <p>清除选择</p>
              </TooltipContent>
            </Tooltip>
          </>
        )}
      </div>
    </TooltipProvider>
  );
}
